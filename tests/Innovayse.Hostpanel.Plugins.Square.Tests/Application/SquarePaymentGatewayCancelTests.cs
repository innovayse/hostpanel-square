using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Square.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Application;

/// <summary>
/// Cancelling the order of a payment link: only an open order with nothing paid on it is cancelled, so an old link no
/// longer pays an invoice that was cancelled, and money that moved goes back through a refund.
/// </summary>
public sealed class SquarePaymentGatewayCancelTests
{
    /// <summary>Serves the order the tests cancel.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="order">The retrieve-order answer.</param>
    private static void ServeOrder(GatewayHarness harness, string order)
    {
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, order);
    }

    /// <summary>Counts the calls that changed something at Square.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The number of PUT calls.</returns>
    private static int Puts(GatewayHarness harness)
    {
        return harness.Handler.Requests.Count(r => r.Method == HttpMethod.Put);
    }

    /// <summary>
    /// An open order with nothing paid is cancelled at the version that was read, in the location of the settings, and
    /// the cancel is keyed so a repeat returns the first answer.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_OpenOrderWithNothingPaid_IsCancelledAtItsVersion()
    {
        var harness = new GatewayHarness();
        ServeOrder(harness, SquareSamples.Order("OPEN", version: SquareSamples.OrderVersion));
        harness.Handler.Reply(
            HttpMethod.Put,
            SquareSamples.OrderPath,
            HttpStatusCode.OK,
            SquareSamples.Order("CANCELED", version: SquareSamples.OrderVersion + 1));

        var result = await harness.Gateway.CancelPaymentAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(PaymentCancelOutcome.Cancelled, result.Outcome);
        Assert.Equal(SquareSamples.OrderId, result.GatewayReference);
        var put = Assert.Single(harness.Handler.Requests, r => r.Method == HttpMethod.Put);
        Assert.Equal("Bearer " + GatewayHarness.SandboxToken, put.Headers["Authorization"]);
        var body = put.Read<SquareOrderUpdateRequestWire>();
        Assert.Equal("CANCELED", body.Order.State);
        Assert.Equal(SquareSamples.OrderVersion, body.Order.Version);
        Assert.Equal(GatewayHarness.SandboxLocation, body.Order.LocationId);
        Assert.False(string.IsNullOrEmpty(body.IdempotencyKey));
    }

    /// <summary>An order that is already cancelled is answered as such, and nothing is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_AlreadyCancelledOrder_AnswersAlreadyCancelled()
    {
        var harness = new GatewayHarness();
        ServeOrder(harness, SquareSamples.Order("CANCELED", version: SquareSamples.OrderVersion));

        var result = await harness.Gateway.CancelPaymentAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(PaymentCancelOutcome.AlreadyCancelled, result.Outcome);
        Assert.Equal(0, Puts(harness));
    }

    /// <summary>
    /// A paid order, an open order that has a tender, one without a version and one of a state the plugin does not
    /// know are not cancelled, and nothing is sent.
    /// </summary>
    /// <param name="order">The retrieve-order answer.</param>
    [Theory]
    [MemberData(nameof(OrdersThatStay))]
    public async Task CancelPaymentAsync_OrderThatCannotBeCancelled_IsNotCancellable(string order)
    {
        var harness = new GatewayHarness();
        ServeOrder(harness, order);

        var result = await harness.Gateway.CancelPaymentAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(PaymentCancelOutcome.NotCancellable, result.Outcome);
        Assert.Equal(0, Puts(harness));
    }

    /// <summary>
    /// An order of a payment link nobody opened is still a draft, and it is cancelled like an open one, at the version
    /// that was read.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_DraftOrderWithNothingPaid_IsCancelledAtItsVersion()
    {
        var harness = new GatewayHarness();
        ServeOrder(harness, SquareSamples.Order("DRAFT", version: SquareSamples.OrderVersion));
        harness.Handler.Reply(
            HttpMethod.Put,
            SquareSamples.OrderPath,
            HttpStatusCode.OK,
            SquareSamples.Order("CANCELED", version: SquareSamples.OrderVersion + 1));

        var result = await harness.Gateway.CancelPaymentAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(PaymentCancelOutcome.Cancelled, result.Outcome);
        var put = Assert.Single(harness.Handler.Requests, r => r.Method == HttpMethod.Put);
        var body = put.Read<SquareOrderUpdateRequestWire>();
        Assert.Equal("CANCELED", body.Order.State);
        Assert.Equal(SquareSamples.OrderVersion, body.Order.Version);
    }

    /// <summary>Gets the orders the plugin leaves alone.</summary>
    /// <returns>The retrieve-order answers, one per row.</returns>
    public static TheoryData<string> OrdersThatStay()
    {
        return new TheoryData<string>
        {
            SquareSamples.Order("COMPLETED", [SquareSamples.PaymentId], version: SquareSamples.OrderVersion),
            SquareSamples.Order("OPEN", [SquareSamples.PaymentId], version: SquareSamples.OrderVersion),
            SquareSamples.Order("OPEN"),
            SquareSamples.Order("DRAFT", [SquareSamples.PaymentId], version: SquareSamples.OrderVersion),
            SquareSamples.Order("OPEN", id: "SOMEOTHERORDER", version: SquareSamples.OrderVersion),
        };
    }

    /// <summary>An order Square does not know is not cancellable, after the look in the other mode.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_UnknownOrder_IsNotCancellable()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.NotFound, SquareSamples.Error("NOT_FOUND"));

        var result = await harness.Gateway.CancelPaymentAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(PaymentCancelOutcome.NotCancellable, result.Outcome);
        Assert.Null(result.GatewayReference);
        Assert.Equal(0, Puts(harness));
    }

    /// <summary>An order that exists in the other mode is a setup mistake and is raised, not cancelled.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_OrderOfTheOtherMode_IsRefusedAsAModeMismatch()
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

        var ex = await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.CancelPaymentAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(SquareRefusalKind.ModeMismatch, ex.Kind);
        Assert.Equal(0, Puts(harness));
    }

    /// <summary>An answer that does not show the order cancelled is never reported as cancelled.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_AnswerThatIsNotCancelled_IsRefused()
    {
        var harness = new GatewayHarness();
        ServeOrder(harness, SquareSamples.Order("OPEN", version: SquareSamples.OrderVersion));
        harness.Handler.Reply(
            HttpMethod.Put,
            SquareSamples.OrderPath,
            HttpStatusCode.OK,
            SquareSamples.Order("OPEN", version: SquareSamples.OrderVersion + 1));

        var ex = await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.CancelPaymentAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(SquareRefusalKind.CancelNotAccepted, ex.Kind);
    }

    /// <summary>A refusal of the cancel by Square is raised with its status and code, never read as done.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_RefusedByTheVendor_IsRaised()
    {
        var harness = new GatewayHarness();
        ServeOrder(harness, SquareSamples.Order("OPEN", version: SquareSamples.OrderVersion));
        harness.Handler.Reply(
            HttpMethod.Put, SquareSamples.OrderPath, HttpStatusCode.Conflict, SquareSamples.Error("VERSION_MISMATCH"));

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => harness.Gateway.CancelPaymentAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(SquareFailureKind.Refused, ex.Kind);
        Assert.DoesNotContain(SquareSamples.Detail, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>A missing location is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_NoLocationSetting_IsRefusedBeforeAnyCall()
    {
        var harness = GatewayHarness.With(SquareConfigKeys.SandboxLocationId, null);

        var ex = await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.CancelPaymentAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(SquareRefusalKind.SettingMissing, ex.Kind);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A blank order id is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_BlankOrderId_Throws()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CancelPaymentAsync(" ", CancellationToken.None));
        Assert.Empty(harness.Handler.Requests);
    }
}
