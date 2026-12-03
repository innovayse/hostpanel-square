using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Domain.Exceptions;

/// <summary>
/// The plugin refused to act: a setting is missing or unusable, the order is not proven paid, a refund cannot be told
/// from a repeat or was not accepted. It derives from <see cref="InvalidOperationException"/> so the host reads it as a
/// failed operation, and carries the kind so that a caller and a test do not read a message. The sentence of each kind
/// is written here, once, and names at most a setting key, a mode, a payment id or a refund status, never a token.
/// </summary>
internal sealed class SquareRefusalException : InvalidOperationException
{
    /// <summary>Initializes the exception.</summary>
    /// <param name="kind">Why the plugin refused.</param>
    /// <param name="subject">
    /// What the sentence names first: a setting key, a currency code, a mode name or a payment id, as the kind needs;
    /// <see langword="null"/> for a kind whose sentence names nothing.
    /// </param>
    /// <param name="detail">
    /// What the sentence names second: the mode the plugin is set to or the status Square reported, as the kind
    /// needs; <see langword="null"/> otherwise.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined kind.</exception>
    public SquareRefusalException(SquareRefusalKind kind, string? subject = null, string? detail = null)
        : base(BuildMessage(kind, subject, detail))
    {
        Kind = kind;
    }

    /// <summary>Gets why the plugin refused.</summary>
    public SquareRefusalKind Kind { get; }

    /// <summary>Builds the sentence of a kind.</summary>
    /// <param name="kind">Why the plugin refused.</param>
    /// <param name="subject">The first thing the sentence names, or <see langword="null"/>.</param>
    /// <param name="detail">The second thing the sentence names, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined kind.</exception>
    private static string BuildMessage(SquareRefusalKind kind, string? subject, string? detail)
    {
        return kind switch
        {
            SquareRefusalKind.SettingMissing => $"Square: '{subject}' setting is required.",
            SquareRefusalKind.ModeSettingInvalid =>
                $"Square: the '{subject}' setting must be {SquareModes.ExpectedValues()}.",
            SquareRefusalKind.AccessTokenInvalid => $"Square: the '{subject}' setting is not a valid access token.",
            SquareRefusalKind.UnsupportedCurrency => $"Square: '{subject}' is not a currency this plugin charges in.",
            SquareRefusalKind.ModeMismatch =>
                $"Square: the order exists in {subject} mode, but the plugin is set to {detail} mode. "
                + "Set the 'mode' setting to match the order.",
            SquareRefusalKind.OrderNotPaid => "Square: the order is not proven paid, so it cannot be refunded.",
            SquareRefusalKind.RefundedTotalUnreadable =>
                "Square: the refunded total of the payment cannot be read, so the refund is not sent.",
            SquareRefusalKind.RefundNotFound =>
                "Square: the refund was made already but its id cannot be found, so nothing is sent.",
            SquareRefusalKind.RefundNotAccepted =>
                $"Square: the refund of payment {subject} was not made, Square reports it as {detail}.",
            SquareRefusalKind.RefundWithoutId =>
                $"Square: the refund of payment {subject} came back without a refund id, so it cannot be confirmed.",
            SquareRefusalKind.CancelNotAccepted => "Square: Square did not cancel the order.",
            SquareRefusalKind.EmailSettingInvalid => $"Square: the '{subject}' setting is not an e-mail address.",
            SquareRefusalKind.FlagSettingInvalid => $"Square: the '{subject}' setting must be true or false.",
            SquareRefusalKind.RefundNeedsOnePayment =>
                "Square: the order was paid with several payments, so it cannot be refunded here. "
                + "Refund each payment in the Square dashboard.",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a refusal kind."),
        };
    }
}
