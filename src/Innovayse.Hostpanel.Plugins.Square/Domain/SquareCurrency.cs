namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>
/// One currency the plugin charges in. Square amounts are whole minor units of the currency, the same unit the host uses,
/// so no conversion exists between the two.
/// </summary>
/// <param name="Alpha">The alphabetic ISO 4217 code Square uses, for example <c>USD</c>.</param>
/// <param name="Numeric">The ISO 4217 numeric code the host uses, for example <c>840</c>.</param>
internal sealed record SquareCurrency(string Alpha, string Numeric);
