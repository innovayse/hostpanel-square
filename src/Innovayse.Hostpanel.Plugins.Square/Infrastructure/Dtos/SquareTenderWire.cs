using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>One tender of an order: a way the order was paid.</summary>
/// <param name="PaymentId">
/// The id of the payment the tender belongs to; absent for a tender that is not a Square payment.
/// </param>
internal sealed record SquareTenderWire([property: JsonPropertyName("payment_id")] string? PaymentId);
