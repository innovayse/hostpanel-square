namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>The currencies a Square account can take payments in.</summary>
internal static class SquareCurrencies
{
    /// <summary>The currencies of the countries Square operates in.</summary>
    private static readonly SquareCurrency[] Supported =
    [
        new("AUD", "036"),
        new("CAD", "124"),
        new("EUR", "978"),
        new("GBP", "826"),
        new("JPY", "392"),
        new("USD", "840"),
    ];

    /// <summary>Finds a currency by its alphabetic code.</summary>
    /// <param name="alpha">The code, in any case; may be <see langword="null"/>.</param>
    /// <returns>The currency, or <see langword="null"/> when the plugin does not charge in it.</returns>
    public static SquareCurrency? FromAlpha(string? alpha)
    {
        return Supported.FirstOrDefault(c => string.Equals(c.Alpha, alpha, StringComparison.OrdinalIgnoreCase));
    }
}
