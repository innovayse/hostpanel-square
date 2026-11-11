using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Application.Interfaces;

/// <summary>
/// The calls this plugin makes to Square. The application layer depends on this port, never on the HTTP
/// client behind it.
/// </summary>
internal interface ISquareApi
{
    /// <summary>
    /// Creates a payment link. Square answers with the order it created and the hosted checkout page to send the payer
    /// to.
    /// </summary>
    /// <param name="instruction">The payment to start.</param>
    /// <param name="currency">The currency to charge in.</param>
    /// <param name="locationId">The Square location the payment is taken at.</param>
    /// <param name="idempotencyKey">The key; the same key returns the first link instead of creating another.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The created payment link.</returns>
    Task<SquarePaymentLink> CreatePaymentLinkAsync(
        PaymentInstruction instruction,
        SquareCurrency currency,
        string locationId,
        string idempotencyKey,
        CancellationToken ct);

    /// <summary>Reads an order.</summary>
    /// <param name="orderId">The Square order id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order.</returns>
    Task<SquareOrder> GetOrderAsync(string orderId, CancellationToken ct);

    /// <summary>Reads a payment.</summary>
    /// <param name="paymentId">The Square payment id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The payment.</returns>
    Task<SquarePayment> GetPaymentAsync(string paymentId, CancellationToken ct);

    /// <summary>Reads a refund.</summary>
    /// <param name="refundId">The Square refund id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refund.</returns>
    Task<SquareRefund> GetRefundAsync(string refundId, CancellationToken ct);

    /// <summary>Refunds a completed payment, fully or partly.</summary>
    /// <param name="paymentId">The Square payment id.</param>
    /// <param name="currency">The currency of the payment.</param>
    /// <param name="amountMinor">The amount to refund, in minor units.</param>
    /// <param name="hostRefundId">The host's refund id, kept as the reason so the refund can be found again.</param>
    /// <param name="idempotencyKey">The key; the same key returns the first refund instead of making another.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refund.</returns>
    Task<SquareRefund> CreateRefundAsync(
        string paymentId,
        SquareCurrency currency,
        long amountMinor,
        string hostRefundId,
        string idempotencyKey,
        CancellationToken ct);
}
