using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The <c>accepted_payment_methods</c> member of the checkout options; a method left out keeps Square's choice.</summary>
/// <param name="ApplePay">Whether Apple Pay is offered.</param>
/// <param name="GooglePay">Whether Google Pay is offered.</param>
/// <param name="CashAppPay">Whether Cash App Pay is offered.</param>
/// <param name="AfterpayClearpay">Whether Afterpay or Clearpay is offered.</param>
internal sealed record SquareAcceptedMethodsWire(
    [property: JsonPropertyName("apple_pay")] [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? ApplePay,
    [property: JsonPropertyName("google_pay")] [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? GooglePay,
    [property: JsonPropertyName("cash_app_pay")] [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? CashAppPay,
    [property: JsonPropertyName("afterpay_clearpay")] [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? AfterpayClearpay);
