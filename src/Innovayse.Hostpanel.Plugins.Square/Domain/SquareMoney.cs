namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>An amount of money as Square reports it, free of any wire format.</summary>
/// <param name="AmountMinor">
/// The amount in minor units, or <see langword="null"/> when Square sent none or one that is not a whole number.
/// </param>
/// <param name="CurrencyCode">The alphabetic currency code, or <see langword="null"/> when missing.</param>
internal sealed record SquareMoney(long? AmountMinor, string? CurrencyCode);
