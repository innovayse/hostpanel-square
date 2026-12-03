namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>
/// One notification of Square, as the plugin understands it. A notification is only a hint that an order probably
/// changed: it never settles anything, the host reads the order from Square itself.
/// </summary>
/// <param name="Type">The event type, for example <c>order.updated</c>; may be <see langword="null"/>.</param>
/// <param name="OrderId">The id of the order the event is about, or <see langword="null"/> when it names none.</param>
/// <param name="DisputedPaymentId">The id of the disputed payment of a dispute event, or <see langword="null"/>.</param>
internal sealed record SquareWebhookEvent(string? Type, string? OrderId, string? DisputedPaymentId = null)
{
    /// <summary>The event types of a dispute, which name the payment that is disputed and not its order.</summary>
    private static readonly string[] DisputeTypes = ["dispute.created", "dispute.state.updated"];

    /// <summary>The event types of an order, which name the order they are about.</summary>
    private static readonly string[] OrderTypes = ["order.created", "order.updated"];

    /// <summary>The event types of a payment, which name the order the payment settles.</summary>
    private static readonly string[] PaymentTypes = ["payment.created", "payment.updated"];

    /// <summary>
    /// Gets the gateway order id the host should read because of this event: the order of an order or payment event. It
    /// is <see langword="null"/> for every other event, which is acknowledged and not acted on.
    /// </summary>
    public string? OrderToRead =>
        Type is not null
        && (OrderTypes.Contains(Type, StringComparer.Ordinal) || PaymentTypes.Contains(Type, StringComparer.Ordinal))
        && !string.IsNullOrWhiteSpace(OrderId)
            ? OrderId.Trim()
            : null;

    /// <summary>
    /// Gets the payment whose order the host should read because a dispute event names it, or <see langword="null"/>
    /// for any other event. A dispute names no order, so the plugin asks Square which order the payment settles.
    /// </summary>
    public string? PaymentToResolve =>
        Type is not null
        && DisputeTypes.Contains(Type, StringComparer.Ordinal)
        && !string.IsNullOrWhiteSpace(DisputedPaymentId)
            ? DisputedPaymentId.Trim()
            : null;
}
