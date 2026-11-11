using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The <c>payment</c> member of the get-payment answer.</summary>
/// <param name="Id">The Square payment id.</param>
/// <param name="Status">The payment status word, for example <c>COMPLETED</c>.</param>
/// <param name="OrderId">The id of the order the payment settles.</param>
/// <param name="AmountMoney">The amount of the payment, tips excluded.</param>
/// <param name="RefundedMoney">The total refunded so far; absent while nothing was refunded.</param>
internal sealed record SquarePaymentWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("order_id")] string? OrderId = null,
    [property: JsonPropertyName("amount_money")] SquareMoneyWire? AmountMoney = null,
    [property: JsonPropertyName("refunded_money")] SquareMoneyWire? RefundedMoney = null)
{
    /// <summary>Converts the wire payment into the plugin's own payment.</summary>
    /// <returns>The payment.</returns>
    public SquarePayment ToDomain()
    {
        return new SquarePayment(Id, Status, OrderId, AmountMoney?.ToDomain(), RefundedMoney?.ToDomain());
    }
}
