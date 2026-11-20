using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Square.Application;
using Innovayse.Hostpanel.Plugins.Square.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Application;

/// <summary>
/// The settings: defaults, trimming, and what is refused before any call so the two environments never mix.
/// </summary>
public sealed class SquarePaymentGatewayConfigurationTests
{
    /// <summary>The plugin charges in US dollars until another currency is chosen.</summary>
    /// <param name="setting">The currency setting; <see langword="null"/> removes it.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void CurrencyCode_NoCurrencySetting_DefaultsToUsDollars(string? setting)
    {
        Assert.Equal("840", GatewayHarness.With(SquareConfigKeys.Currency, setting).Gateway.CurrencyCode);
    }

    /// <summary>The configured currency, in any case and with spaces around it, gives its numeric code.</summary>
    /// <param name="setting">The setting value.</param>
    /// <param name="numeric">The expected ISO 4217 numeric code.</param>
    [Theory]
    [InlineData("JPY", "392")]
    [InlineData(" cad ", "124")]
    [InlineData("eur", "978")]
    public void CurrencyCode_ConfiguredCurrency_GivesItsNumericCode(string setting, string numeric)
    {
        Assert.Equal(numeric, GatewayHarness.With(SquareConfigKeys.Currency, setting).Gateway.CurrencyCode);
    }

    /// <summary>A currency the plugin does not charge in is refused, with the code in the message.</summary>
    [Fact]
    public void CurrencyCode_UnsupportedCurrency_ThrowsNamingTheCode()
    {
        var gateway = GatewayHarness.With(SquareConfigKeys.Currency, "AMD").Gateway;

        var ex = Assert.Throws<SquareRefusalException>(() => gateway.CurrencyCode);

        Assert.Equal("Square: 'AMD' is not a currency this plugin charges in.", ex.Message);
    }

    /// <summary>The host asks whether an invoice currency is accepted; only the configured one is.</summary>
    [Fact]
    public void AcceptsCurrency_ConfiguredAndOtherCurrency_AcceptsOnlyTheConfiguredOne()
    {
        IPaymentPlugin plugin = new GatewayHarness().Gateway;

        Assert.True(plugin.AcceptsCurrency("840"));
        Assert.False(plugin.AcceptsCurrency("978"));
    }

    /// <summary>An empty mode means the sandbox, so a half-configured plugin moves no real money.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NoModeSetting_UsesTheSandbox()
    {
        var harness = GatewayHarness.With(SquareConfigKeys.Mode, null);
        harness.Handler.Reply(
            HttpMethod.Post, SquareSamples.PaymentLinksPath, HttpStatusCode.OK, SquareSamples.PaymentLink());

        await harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None);

        Assert.Equal("connect.squareupsandbox.com", Assert.Single(harness.Handler.Requests).Host);
    }

    /// <summary>The mode is read without case and spaces.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ModeWithCaseAndSpaces_IsReadWithoutThem()
    {
        var harness = GatewayHarness.With(SquareConfigKeys.Mode, "  Production ");
        harness.Handler.Reply(
            HttpMethod.Post,
            SquareSamples.PaymentLinksPath,
            HttpStatusCode.OK,
            SquareSamples.PaymentLink(url: "https://square.link/u/SyntheticLink"));

        await harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None);

        Assert.Equal("connect.squareup.com", Assert.Single(harness.Handler.Requests).Host);
    }

    /// <summary>A mode that is neither sandbox nor production is refused by every operation before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task AnyOperation_ModeThatIsNotAMode_ThrowsBeforeAnyCall()
    {
        var harness = GatewayHarness.With(SquareConfigKeys.Mode, "live");

        var ex = await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None));
        await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None));
        await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.RefundAsync(SquareSamples.RefundInstruction(), CancellationToken.None));

        Assert.Equal("Square: the 'mode' setting must be 'sandbox' or 'production'.", ex.Message);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A missing token of the current mode is refused, and the token of the other mode is never borrowed.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_NoTokenForTheMode_ThrowsAndDoesNotBorrowTheOtherModesToken()
    {
        var harness = GatewayHarness.With(SquareConfigKeys.SandboxAccessToken, " ");

        var ex = await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal("Square: 'sandbox_access_token' setting is required.", ex.Message);
        Assert.DoesNotContain(GatewayHarness.ProductionToken, ex.ToString(), StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A token with a space or a line break inside is refused before any call, and is not repeated.</summary>
    /// <param name="token">The malformed token.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("two words")]
    [InlineData("line\nbreak")]
    public async Task GetStatusAsync_MalformedToken_ThrowsBeforeAnyCallWithoutRepeatingIt(string token)
    {
        var harness = GatewayHarness.With(SquareConfigKeys.SandboxAccessToken, token);

        var ex = await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal("Square: the 'sandbox_access_token' setting is not a valid access token.", ex.Message);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The spaces a pasted token carries are trimmed before it is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_TokenWithSurroundingSpaces_IsTrimmedBeforeItIsSent()
    {
        var harness = GatewayHarness.With(
            SquareConfigKeys.SandboxAccessToken, "  " + GatewayHarness.SandboxToken + "\t");
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.Order("OPEN"));

        await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal("Bearer " + GatewayHarness.SandboxToken, request.Headers["Authorization"]);
    }

    /// <summary>A payment is not started without the location of the mode, and no call is made.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NoLocationForTheMode_ThrowsBeforeAnyCall()
    {
        var harness = GatewayHarness.With(SquareConfigKeys.SandboxLocationId, null);

        var ex = await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None));

        Assert.Equal("Square: 'sandbox_location_id' setting is required.", ex.Message);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The location id is trimmed before it is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_LocationWithSurroundingSpaces_IsTrimmedBeforeItIsSent()
    {
        var harness = GatewayHarness.With(
            SquareConfigKeys.SandboxLocationId, "  " + GatewayHarness.SandboxLocation + " ");
        harness.Handler.Reply(
            HttpMethod.Post, SquareSamples.PaymentLinksPath, HttpStatusCode.OK, SquareSamples.PaymentLink());

        await harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None);

        var body = Assert.Single(harness.Handler.Requests).Read<SquarePaymentLinkRequestWire>();
        Assert.Equal(GatewayHarness.SandboxLocation, body.QuickPay.LocationId);
    }

    /// <summary>
    /// The factory constructor, the one the host calls, takes its HTTP client from the factory under the plugin id.
    /// </summary>
    [Fact]
    public void Constructor_HostFactory_AsksForTheClientUnderThePluginId()
    {
        var factory = new RecordingHttpClientFactory();

        var gateway = new SquarePaymentGateway(
            new ConfigurationBuilder().Build(), NullLogger<SquarePaymentGateway>.Instance, factory);

        Assert.NotNull(gateway);
        Assert.Equal(SquarePaymentGateway.PluginId, factory.RequestedName);
    }
}
