using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Application;

/// <summary>
/// The check behind the Test Connection button: it reads the location of the settings and tells a token Square
/// refuses, a location that is not usable and a currency that differs from the location's.
/// </summary>
public sealed class SquarePaymentGatewayConnectionCheckTests
{
    /// <summary>The capability words of a location that takes card payments.</summary>
    private static readonly string[] CardCapabilities = ["CREDIT_CARD_PROCESSING", "AUTOMATIC_TRANSFERS"];

    /// <summary>Serves the sandbox location.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="location">The retrieve-location answer.</param>
    private static void ServeLocation(GatewayHarness harness, string location)
    {
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.LocationPath, HttpStatusCode.OK, location);
    }

    /// <summary>An active location in the currency of the settings that takes cards is healthy.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_UsableLocation_IsHealthyAndNamesNoToken()
    {
        var harness = new GatewayHarness();
        ServeLocation(harness, SquareSamples.Location(capabilities: CardCapabilities));

        var report = await harness.Gateway.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Healthy, report.Health);
        Assert.Contains("sandbox", report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, report.Detail, StringComparison.Ordinal);
        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal(SquareSamples.LocationPath, request.Path);
        Assert.Equal("Bearer " + GatewayHarness.SandboxToken, request.Headers["Authorization"]);
    }

    /// <summary>A location that is not active, or an answer for another location, is unavailable.</summary>
    /// <param name="status">The status of the location.</param>
    /// <param name="id">The id the answer carries.</param>
    [Theory]
    [InlineData("INACTIVE", GatewayHarness.SandboxLocation)]
    [InlineData("active", GatewayHarness.SandboxLocation)]
    [InlineData("ACTIVE", "ANOTHERLOCATION01")]
    public async Task GetStatusAsync_LocationNotActiveOrNotTheOneAsked_IsUnavailable(string status, string id)
    {
        var harness = new GatewayHarness();
        ServeLocation(harness, SquareSamples.Location(status, capabilities: CardCapabilities, id: id));

        var report = await harness.Gateway.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Contains("not active", report.Detail, StringComparison.Ordinal);
    }

    /// <summary>A currency setting that differs from the one of the location is unavailable, naming both.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_CurrencyDiffersFromTheLocation_IsUnavailableNamingBoth()
    {
        var harness = new GatewayHarness();
        ServeLocation(harness, SquareSamples.Location(currency: "EUR", capabilities: CardCapabilities));

        var report = await harness.Gateway.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Contains("EUR", report.Detail, StringComparison.Ordinal);
        Assert.Contains("USD", report.Detail, StringComparison.Ordinal);
    }

    /// <summary>A location that does not list card processing, or lists no capability, is degraded.</summary>
    /// <param name="capability">The one capability the location lists, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData("AUTOMATIC_TRANSFERS")]
    [InlineData(null)]
    public async Task GetStatusAsync_LocationWithoutCardProcessing_IsDegraded(string? capability)
    {
        var harness = new GatewayHarness();
        string[]? capabilities = capability is null ? null : [capability];
        ServeLocation(harness, SquareSamples.Location(capabilities: capabilities));

        var report = await harness.Gateway.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Degraded, report.Health);
        Assert.Contains("cannot take card payments", report.Detail, StringComparison.Ordinal);
    }

    /// <summary>A token Square rejects is unavailable, and the detail repeats neither it nor Square's text.</summary>
    /// <param name="status">The rejecting status.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task GetStatusAsync_TokenRejected_IsUnavailableWithoutLeaking(HttpStatusCode status)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.LocationPath, status, SquareSamples.Error("UNAUTHORIZED"));

        var report = await harness.Gateway.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Contains("rejected the access token", report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(SquareSamples.Detail, report.Detail, StringComparison.Ordinal);
    }

    /// <summary>A location Square does not know is unavailable.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_UnknownLocation_IsUnavailable()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.LocationPath, HttpStatusCode.NotFound, SquareSamples.Error("NOT_FOUND"));

        var report = await harness.Gateway.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Contains("does not know the location", report.Detail, StringComparison.Ordinal);
    }

    /// <summary>An outage is unavailable with the typed message and nothing from the answer.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_Outage_IsUnavailable()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            SquareSamples.LocationPath,
            HttpStatusCode.ServiceUnavailable,
            SquareSamples.Error("SERVICE_UNAVAILABLE"));

        var report = await harness.Gateway.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Contains("HTTP 503", report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(SquareSamples.Detail, report.Detail, StringComparison.Ordinal);
    }

    /// <summary>A setting that is missing or wrong is unavailable, names the setting and calls nothing.</summary>
    /// <param name="key">The setting to break.</param>
    /// <param name="value">The value to give it, or <see langword="null"/> to remove it.</param>
    [Theory]
    [InlineData(SquareConfigKeys.SandboxAccessToken, null)]
    [InlineData(SquareConfigKeys.SandboxLocationId, null)]
    [InlineData(SquareConfigKeys.Currency, "XXX")]
    [InlineData(SquareConfigKeys.Mode, "staging")]
    [InlineData(SquareConfigKeys.MerchantSupportEmail, "not an address")]
    public async Task GetStatusAsync_BrokenSetting_IsUnavailableAndCallsNothing(string key, string? value)
    {
        var harness = GatewayHarness.With(key, value);

        var report = await harness.Gateway.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.NotNull(report.Detail);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A wallet setting that is neither true nor false is unavailable, and no call is made.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_WalletSettingNotTrueOrFalse_IsUnavailableWithoutACall()
    {
        var harness = GatewayHarness.With(SquareConfigKeys.AcceptCashAppPay, "sometimes");

        var report = await harness.Gateway.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Contains(SquareConfigKeys.AcceptCashAppPay, report.Detail, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }
}
