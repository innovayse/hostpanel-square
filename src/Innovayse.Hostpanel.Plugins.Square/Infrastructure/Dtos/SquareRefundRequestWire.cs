using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The body of the refund-payment call.</summary>
/// <param name="IdempotencyKey">The key that makes a repeat of the call return the first refund.</param>
/// <param name="PaymentId">The payment to refund.</param>
/// <param name="AmountMoney">The amount to refund.</param>
/// <param name="Reason">The reason of the refund, which is the host's refund id.</param>
internal sealed record SquareRefundRequestWire(
    [property: JsonPropertyName("idempotency_key")] string IdempotencyKey,
    [property: JsonPropertyName("payment_id")] string PaymentId,
    [property: JsonPropertyName("amount_money")] SquareMoneyWire AmountMoney,
    [property: JsonPropertyName("reason")] string Reason);
