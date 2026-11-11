using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Square.Application;

/// <summary>Turns a Square order, and the proof of its payment, into the status the host understands.</summary>
internal static class SquarePaymentStatusMapper
{
    /// <summary>
    /// Maps an order. An order is paid only when it is the order that was asked for and the proof of its payment exists:
    /// a completed order paid by one completed payment of that order, with a known currency and a positive whole amount.
    /// Otherwise it is pending, which credits nothing, so a half-readable answer never pays an invoice. A cancelled order
    /// is declined, and everything Square has not finished or a state this plugin does not know is pending.
    /// </summary>
    /// <param name="order">The order as Square reports it.</param>
    /// <param name="settlement">The proof that the order was paid, or <see langword="null"/> when there is none.</param>
    /// <param name="requestedId">The order id the host asked about.</param>
    /// <param name="logger">Logger for the warning written when an answer does not check out.</param>
    /// <returns>The mapped status, with the payment id as transaction id and the amount when paid.</returns>
    public static GatewayPaymentStatus Map(SquareOrder order, SquareSettlement? settlement, string requestedId, ILogger logger)
    {
        if (!order.IsFor(requestedId))
        {
            logger.LogWarning("Square order {OrderId} was asked for but the answer is for another order, so it is reported as pending", requestedId);
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, order.State);
        }

        switch (order.Kind)
        {
            case SquareOrderState.Completed:
                return MapCompleted(order, settlement, requestedId, logger);
            case SquareOrderState.Canceled:
                return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, order.State);
            default:
                return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, order.State);
        }
    }

    /// <summary>Maps an order Square calls completed, failing closed when the proof of its payment is missing.</summary>
    /// <param name="order">The order as Square reports it.</param>
    /// <param name="settlement">The proof that the order was paid, or <see langword="null"/> when there is none.</param>
    /// <param name="requestedId">The order id the host asked about, for the log.</param>
    /// <param name="logger">Logger for the warning.</param>
    /// <returns>Paid when the proof exists, otherwise pending.</returns>
    private static GatewayPaymentStatus MapCompleted(SquareOrder order, SquareSettlement? settlement, string requestedId, ILogger logger)
    {
        if (settlement is null)
        {
            logger.LogWarning(
                "Square order {OrderId} reads completed but its payment does not check out, so it is reported as pending",
                requestedId);
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, order.State);
        }

        return new GatewayPaymentStatus(
            GatewayPaymentState.Paid,
            settlement.PaymentId,
            settlement.RawStatus,
            settlement.AmountMinor,
            settlement.Currency.Numeric);
    }
}
