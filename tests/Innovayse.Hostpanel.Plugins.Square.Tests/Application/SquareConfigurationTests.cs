using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Square.Application;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Application;

/// <summary>The settings: defaults, trimming, and what is refused before any call so the two environments never mix.</summary>
public sealed class SquareConfigurationTests
{
    /// <summary>The sample instruction every call in this class carries.</summary>
    private static readonly PaymentInstruction Instruction = new("INV-1", 1050, "https://panel.example.test/return", "Hosting", "en");

    /// <summary>Builds a harness with some settings replaced.</summary>
    /// <param name="name">The setting key.</param>
    /// <param name="value">The value, or <see langword="null"/> to remove the setting.</param>
    /// <returns>The harness.</returns>
    private static GatewayHarness With(string name, string? value)
    {
        return new GatewayHarness(new Dictionary<string, string?> { [name] = value });
    }

    /// <summary>The plugin charges in US dollars until another currency is chosen.</summary>
    [Fact]
    public void CurrencyCode_DefaultsToUsDollars()
    {
        Assert.Equal("840", With(SquareConfigKeys.Currency, null).Gateway.CurrencyCode);
        Assert.Equal("840", With(SquareConfigKeys.Currency, "  ").Gateway.CurrencyCode);
    }

    /// <summary>The configured currency, in any case and with spaces around it, gives its numeric code.</summary>
    /// <param name="setting">The setting value.</param>
    /// <param name="numeric">The expected ISO 4217 numeric code.</param>
    [Theory]
    [InlineData("JPY", "392")]
    [InlineData(" cad ", "124")]
    [InlineData("eur", "978")]
    public void CurrencyCode_FollowsTheSetting(string setting, string numeric)
    {
        Assert.Equal(numeric, With(SquareConfigKeys.Currency, setting).Gateway.CurrencyCode);
    }

    /// <summary>A currency the plugin does not charge in is refused, with the code in the message.</summary>
    [Fact]
    public void CurrencyCode_RefusesAnUnsupportedCurrency()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => With(SquareConfigKeys.Currency, "AMD").Gateway.CurrencyCode);

        Assert.Contains("AMD", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>The host asks whether an invoice currency is accepted; only the configured one is.</summary>
    [Fact]
    public void AcceptsCurrency_AcceptsOnlyTheConfiguredCurrency()
    {
        IPaymentPlugin plugin = new GatewayHarness().Gateway;

        Assert.True(plugin.AcceptsCurrency("840"));
        Assert.False(plugin.AcceptsCurrency("978"));
    }

    /// <summary>An empty mode means the sandbox, so a half-configured plugin moves no real money.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Mode_DefaultsToTheSandbox()
    {
        var harness = With(SquareConfigKeys.Mode, null);
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.PaymentLinksPath, HttpStatusCode.OK, SquareSamples.PaymentLink());

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal("connect.squareupsandbox.com", Assert.Single(harness.Handler.Requests).Host);
    }

    /// <summary>The mode is read without case and spaces.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Mode_IsReadWithoutCaseAndSpaces()
    {
        var harness = With(SquareConfigKeys.Mode, "  Production ");
        harness.Handler.Reply(
            HttpMethod.Post, SquareSamples.PaymentLinksPath, HttpStatusCode.OK, SquareSamples.PaymentLink(url: "https://square.link/u/SyntheticLink"));

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal("connect.squareup.com", Assert.Single(harness.Handler.Requests).Host);
    }

    /// <summary>A mode that is neither sandbox nor production is refused by every operation before any call, so a typo cannot reach real money.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Mode_RefusesAnythingElseBeforeAnyCall()
    {
        var harness = With(SquareConfigKeys.Mode, "live");

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(SquareSamples.OrderId, 300, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The token of the other mode is never borrowed: a missing token of the current mode is refused, and the message names the setting and not a token.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task AccessToken_OfTheModeIsRequiredAndTheOtherModesIsNotBorrowed()
    {
        var harness = With(SquareConfigKeys.SandboxAccessToken, " ");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Contains(SquareConfigKeys.SandboxAccessToken, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.ProductionToken, ex.ToString(), StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A token with a space or a line break inside is refused before any call, and the message does not repeat it.</summary>
    /// <param name="token">The malformed token.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("two words")]
    [InlineData("line\nbreak")]
    public async Task AccessToken_ThatIsMalformedIsRefusedBeforeAnyCall(string token)
    {
        var harness = With(SquareConfigKeys.SandboxAccessToken, token);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Contains(SquareConfigKeys.SandboxAccessToken, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("words", ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("break", ex.ToString(), StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The spaces a pasted token carries are trimmed before it is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task AccessToken_IsTrimmedBeforeItIsSent()
    {
        var harness = With(SquareConfigKeys.SandboxAccessToken, "  " + GatewayHarness.SandboxToken + "\t");
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.Order("OPEN"));

        await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal("Bearer " + GatewayHarness.SandboxToken, Assert.Single(harness.Handler.Requests).Headers["Authorization"]);
    }

    /// <summary>A payment is not started without the location of the mode, and the location of the other mode is not borrowed.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task LocationId_OfTheModeIsRequiredBeforeAPaymentIsStarted()
    {
        var harness = With(SquareConfigKeys.SandboxLocationId, null);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Contains(SquareConfigKeys.SandboxLocationId, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The location id is trimmed before it is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task LocationId_IsTrimmedBeforeItIsSent()
    {
        var harness = With(SquareConfigKeys.SandboxLocationId, "  " + GatewayHarness.SandboxLocation + " ");
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.PaymentLinksPath, HttpStatusCode.OK, SquareSamples.PaymentLink());

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Contains("\"location_id\":\"" + GatewayHarness.SandboxLocation + "\"", Assert.Single(harness.Handler.Requests).Body, StringComparison.Ordinal);
    }

    /// <summary>The factory constructor, the one the host calls, takes its HTTP client from the factory under the plugin id.</summary>
    [Fact]
    public void Constructor_TakesTheClientFromTheFactoryUnderThePluginId()
    {
        var factory = new RecordingHttpClientFactory();

        var gateway = new SquarePaymentGateway(new ConfigurationBuilder().Build(), NullLogger<SquarePaymentGateway>.Instance, factory);

        Assert.NotNull(gateway);
        Assert.Equal(SquarePaymentGateway.PluginId, factory.RequestedName);
    }
}
