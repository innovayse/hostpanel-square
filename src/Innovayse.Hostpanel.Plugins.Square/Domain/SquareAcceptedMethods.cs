namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>
/// The wallet methods the checkout page offers beside cards, as the administrator set them. A method the administrator
/// left unset is <see langword="null"/> and is not sent, so Square's own choice for the account applies.
/// </summary>
/// <param name="ApplePay">Whether Apple Pay is offered, or <see langword="null"/> for Square's choice.</param>
/// <param name="GooglePay">Whether Google Pay is offered, or <see langword="null"/> for Square's choice.</param>
/// <param name="CashAppPay">Whether Cash App Pay is offered, or <see langword="null"/> for Square's choice.</param>
/// <param name="AfterpayClearpay">Whether Afterpay or Clearpay is offered, or <see langword="null"/> for Square's choice.</param>
internal sealed record SquareAcceptedMethods(bool? ApplePay, bool? GooglePay, bool? CashAppPay, bool? AfterpayClearpay)
{
    /// <summary>Gets the choice that sends nothing.</summary>
    public static SquareAcceptedMethods Unset { get; } = new(null, null, null, null);

    /// <summary>Gets a value saying whether the administrator set no method at all.</summary>
    public bool IsUnset => ApplePay is null && GooglePay is null && CashAppPay is null && AfterpayClearpay is null;

    /// <summary>Reads the text of a true or false setting.</summary>
    /// <param name="raw">The saved text.</param>
    /// <param name="value">The value when the text is understood.</param>
    /// <returns>
    /// <see langword="true"/> when the text is empty (unset, <paramref name="value"/> is <see langword="null"/>) or is
    /// <c>true</c> or <c>false</c> in any case; <see langword="false"/> for anything else.
    /// </returns>
    public static bool TryParseFlag(string? raw, out bool? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        if (bool.TryParse(raw.Trim(), out var parsed))
        {
            value = parsed;
            return true;
        }

        return false;
    }
}
