using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>A Square location as the plugin understands it, free of any wire format.</summary>
/// <param name="Id">The Square location id.</param>
/// <param name="Status">The status word exactly as Square wrote it, for example <c>ACTIVE</c>.</param>
/// <param name="CurrencyCode">The alphabetic currency code, or <see langword="null"/> when missing.</param>
/// <param name="Capabilities">The capability words of the location; empty when Square lists none.</param>
internal sealed record SquareLocation(
    string? Id, string? Status, string? CurrencyCode, IReadOnlyList<string?> Capabilities)
{
    /// <summary>The capability a location needs to take card payments, which the hosted checkout page offers.</summary>
    public const string CardProcessing = "CREDIT_CARD_PROCESSING";

    /// <summary>Gets the status; any word but active reads as <see cref="SquareLocationStatus.Unknown"/>.</summary>
    public SquareLocationStatus Kind => SquareWire.LocationStatus(Status);

    /// <summary>Tells whether this answer is for the location that was asked about.</summary>
    /// <param name="requestedId">The location id the settings name.</param>
    /// <returns><see langword="true"/> when the answer carries exactly that id.</returns>
    public bool IsFor(string requestedId)
    {
        return string.Equals(Id, requestedId, StringComparison.Ordinal);
    }

    /// <summary>Tells whether the location is charged in the currency the settings name.</summary>
    /// <param name="currency">The currency of the settings.</param>
    /// <returns><see langword="true"/> when the location reports exactly that currency.</returns>
    public bool Charges(SquareCurrency currency)
    {
        return string.Equals(CurrencyCode, currency.Alpha, StringComparison.Ordinal);
    }

    /// <summary>Tells whether the location can take card payments.</summary>
    /// <returns><see langword="true"/> when the capabilities list card processing.</returns>
    public bool TakesCards()
    {
        return Capabilities.Contains(CardProcessing, StringComparer.Ordinal);
    }
}
