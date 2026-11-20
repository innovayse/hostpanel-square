using System.Net;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Square.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Application;

/// <summary>
/// The refusals of the gateway carry a kind, so the caller and these tests decide by the kind and never by a sentence.
/// </summary>
public sealed class SquarePaymentGatewayRefusalKindTests
{
    /// <summary>Starts a payment on a harness and returns what it refused with.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The refusal.</returns>
    private static async Task<SquareRefusalException> CreateRefusalAsync(GatewayHarness harness)
    {
        var refusal = await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None));
        Assert.Empty(harness.Handler.Requests);
        return refusal;
    }

    /// <summary>A missing token, a location or a location setting is refused as a missing setting.</summary>
    /// <param name="key">The setting to remove.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(SquareConfigKeys.SandboxAccessToken)]
    [InlineData(SquareConfigKeys.SandboxLocationId)]
    public async Task CreatePaymentAsync_SettingMissing_IsRefusedAsSettingMissing(string key)
    {
        var refusal = await CreateRefusalAsync(GatewayHarness.With(key, null));

        Assert.Equal(SquareRefusalKind.SettingMissing, refusal.Kind);
        Assert.Contains(key, refusal.Message, StringComparison.Ordinal);
    }

    /// <summary>A token that cannot be a header value is refused without repeating it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_TokenWithASpace_IsRefusedAsAnInvalidTokenWithoutRepeatingIt()
    {
        var refusal = await CreateRefusalAsync(GatewayHarness.With(SquareConfigKeys.SandboxAccessToken, "bad token"));

        Assert.Equal(SquareRefusalKind.AccessTokenInvalid, refusal.Kind);
        Assert.DoesNotContain("bad token", refusal.Message, StringComparison.Ordinal);
    }

    /// <summary>A mode that is not a mode name is refused, and the sentence lists the names that are.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_UnknownMode_IsRefusedAsAnInvalidMode()
    {
        var refusal = await CreateRefusalAsync(GatewayHarness.With(SquareConfigKeys.Mode, "staging"));

        Assert.Equal(SquareRefusalKind.ModeSettingInvalid, refusal.Kind);
        Assert.Contains("'sandbox' or 'production'", refusal.Message, StringComparison.Ordinal);
    }

    /// <summary>A currency the plugin does not charge in is refused with the code that was saved.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_UnsupportedCurrency_IsRefusedAsAnUnsupportedCurrency()
    {
        var refusal = await CreateRefusalAsync(GatewayHarness.With(SquareConfigKeys.Currency, "XXX"));

        Assert.Equal(SquareRefusalKind.UnsupportedCurrency, refusal.Kind);
        Assert.Contains("'XXX'", refusal.Message, StringComparison.Ordinal);
    }

    /// <summary>An order that was not paid is refused as not paid, and nothing is refunded.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_OrderNotPaid_IsRefusedAsNotPaid()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.Order("OPEN"));

        var refusal = await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.RefundAsync(SquareSamples.RefundInstruction(), CancellationToken.None));

        Assert.Equal(SquareRefusalKind.OrderNotPaid, refusal.Kind);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == SquareSamples.RefundsPath);
    }

    /// <summary>A refunded total in another currency cannot be read, and the refund is not sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefundedTotalInAnotherCurrency_IsRefusedAsUnreadable()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.PaidOrder());
        harness.Handler.Reply(
            HttpMethod.Get,
            SquareSamples.PaymentPath,
            HttpStatusCode.OK,
            SquareSamples.Payment(refunded: 300, refundedCurrency: "EUR"));

        var refusal = await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.RefundAsync(SquareSamples.RefundInstruction(), CancellationToken.None));

        Assert.Equal(SquareRefusalKind.RefundedTotalUnreadable, refusal.Kind);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == SquareSamples.RefundsPath);
    }

    /// <summary>A refund Square rejects is refused as not accepted, naming the payment and the status.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefundRejected_IsRefusedAsNotAccepted()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.PaidOrder());
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, SquareSamples.Payment());
        harness.Handler.Reply(
            HttpMethod.Post, SquareSamples.RefundsPath, HttpStatusCode.OK, SquareSamples.Refund("REJECTED"));

        var refusal = await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.RefundAsync(SquareSamples.RefundInstruction(), CancellationToken.None));

        Assert.Equal(SquareRefusalKind.RefundNotAccepted, refusal.Kind);
        Assert.Contains(SquareSamples.PaymentId, refusal.Message, StringComparison.Ordinal);
        Assert.Contains("Rejected", refusal.Message, StringComparison.Ordinal);
    }

    /// <summary>An order that exists in the other mode is refused as a mode mismatch, naming both modes.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_OrderOfTheOtherMode_IsRefusedAsAModeMismatch()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            SquareSamples.OrderPath,
            HttpStatusCode.NotFound,
            SquareSamples.Error("NOT_FOUND"),
            GatewayHarness.SandboxToken);
        harness.Handler.Reply(
            HttpMethod.Get,
            SquareSamples.OrderPath,
            HttpStatusCode.OK,
            SquareSamples.PaidOrder(),
            GatewayHarness.ProductionToken);

        var refusal = await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(SquareRefusalKind.ModeMismatch, refusal.Kind);
        Assert.Contains("production", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("sandbox", refusal.Message, StringComparison.Ordinal);
    }
}
