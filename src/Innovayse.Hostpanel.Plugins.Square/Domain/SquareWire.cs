using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>
/// Reads Square's upper-case status words into this plugin's enums. Each enum has a table that names every word of
/// Square it understands, so a member with a name of several words, such as a future <c>PartiallyPaid</c>, needs its
/// own entry (<c>PARTIALLY_PAID</c>) instead of being guessed from the member name.
/// </summary>
internal static class SquareWire
{
    /// <summary>The words of Square that read as an order state; the member <c>Unknown</c> has none.</summary>
    internal static readonly IReadOnlyDictionary<string, SquareOrderState> OrderStateWords =
        new Dictionary<string, SquareOrderState>(StringComparer.Ordinal)
        {
            ["COMPLETED"] = SquareOrderState.Completed,
            ["OPEN"] = SquareOrderState.Open,
            ["CANCELED"] = SquareOrderState.Canceled,
            ["DRAFT"] = SquareOrderState.Draft,
        };

    /// <summary>The words of Square that read as a location status; the member <c>Unknown</c> has none.</summary>
    internal static readonly IReadOnlyDictionary<string, SquareLocationStatus> LocationStatusWords =
        new Dictionary<string, SquareLocationStatus>(StringComparer.Ordinal)
        {
            ["ACTIVE"] = SquareLocationStatus.Active,
        };

    /// <summary>The words of Square that read as a payment status; the member <c>Unknown</c> has none.</summary>
    internal static readonly IReadOnlyDictionary<string, SquarePaymentStatus> PaymentStatusWords =
        new Dictionary<string, SquarePaymentStatus>(StringComparer.Ordinal)
        {
            ["COMPLETED"] = SquarePaymentStatus.Completed,
        };

    /// <summary>The words of Square that read as a refund status; the member <c>Unknown</c> has none.</summary>
    internal static readonly IReadOnlyDictionary<string, SquareRefundStatus> RefundStatusWords =
        new Dictionary<string, SquareRefundStatus>(StringComparer.Ordinal)
        {
            ["PENDING"] = SquareRefundStatus.Pending,
            ["COMPLETED"] = SquareRefundStatus.Completed,
            ["REJECTED"] = SquareRefundStatus.Rejected,
            ["FAILED"] = SquareRefundStatus.Failed,
        };

    /// <summary>The dispute states the plugin acts on, as Square writes them.</summary>
    internal static readonly IReadOnlyDictionary<string, SquareDisputeState> DisputeStateWords =
        new Dictionary<string, SquareDisputeState>(StringComparer.Ordinal)
        {
            ["LOST"] = SquareDisputeState.Lost,
            ["ACCEPTED"] = SquareDisputeState.Accepted,
        };

    /// <summary>
    /// Reads the state of an order. Only the exact upper case word counts: another case, a list such as
    /// <c>COMPLETED, FAILED</c>, a number, an empty word and a word that is not in the table all read as
    /// <see cref="SquareOrderState.Unknown"/>, so a state Square adds later never throws and never counts as success.
    /// </summary>
    /// <param name="raw">The state word as Square sent it; may be <see langword="null"/>.</param>
    /// <returns>The member the word names, or <see cref="SquareOrderState.Unknown"/>.</returns>
    public static SquareOrderState OrderState(string? raw)
    {
        return Parse(raw, OrderStateWords, SquareOrderState.Unknown);
    }

    /// <summary>Reads the status of a payment with the rules of <see cref="OrderState"/>.</summary>
    /// <param name="raw">The status word as Square sent it; may be <see langword="null"/>.</param>
    /// <returns>The member the word names, or <see cref="SquarePaymentStatus.Unknown"/>.</returns>
    public static SquarePaymentStatus PaymentStatus(string? raw)
    {
        return Parse(raw, PaymentStatusWords, SquarePaymentStatus.Unknown);
    }

    /// <summary>Reads the status of a location with the rules of <see cref="OrderState"/>.</summary>
    /// <param name="raw">The status word as Square sent it; may be <see langword="null"/>.</param>
    /// <returns>The member the word names, or <see cref="SquareLocationStatus.Unknown"/>.</returns>
    public static SquareLocationStatus LocationStatus(string? raw)
    {
        return Parse(raw, LocationStatusWords, SquareLocationStatus.Unknown);
    }

    /// <summary>Reads the status of a refund with the rules of <see cref="OrderState"/>.</summary>
    /// <param name="raw">The status word as Square sent it; may be <see langword="null"/>.</param>
    /// <returns>The member the word names, or <see cref="SquareRefundStatus.Unknown"/>.</returns>
    public static SquareRefundStatus RefundStatus(string? raw)
    {
        return Parse(raw, RefundStatusWords, SquareRefundStatus.Unknown);
    }

    /// <summary>Reads the state word of a dispute.</summary>
    /// <param name="raw">The word Square sent, or <see langword="null"/>.</param>
    /// <returns>The state; <see cref="SquareDisputeState.Other"/> for any word the plugin does not act on.</returns>
    public static SquareDisputeState DisputeState(string? raw)
    {
        return Parse(raw, DisputeStateWords, SquareDisputeState.Other);
    }

    /// <summary>Looks a word up in the table of an enum.</summary>
    /// <typeparam name="TEnum">The status enum.</typeparam>
    /// <param name="raw">The word as Square sent it; may be <see langword="null"/>.</param>
    /// <param name="words">The table of the words of Square the enum understands.</param>
    /// <param name="unknown">The member to answer for a word that is not in the table.</param>
    /// <returns>The member the word names, or <paramref name="unknown"/>.</returns>
    private static TEnum Parse<TEnum>(string? raw, IReadOnlyDictionary<string, TEnum> words, TEnum unknown)
        where TEnum : struct, Enum
    {
        return raw is not null && words.TryGetValue(raw, out var member) ? member : unknown;
    }
}
