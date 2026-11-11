using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>The currencies the plugin charges in.</summary>
public sealed class SquareCurrenciesTests
{
    /// <summary>
    /// Every supported currency is found by its code, in any case, with the numeric code the host uses.
    /// </summary>
    /// <param name="alpha">The code as written by the caller.</param>
    /// <param name="expectedAlpha">The code of the currency found.</param>
    /// <param name="expectedNumeric">The ISO 4217 numeric code of the currency found.</param>
    [Theory]
    [InlineData("AUD", "AUD", "036")]
    [InlineData("cad", "CAD", "124")]
    [InlineData("EUR", "EUR", "978")]
    [InlineData("Gbp", "GBP", "826")]
    [InlineData("JPY", "JPY", "392")]
    [InlineData("usd", "USD", "840")]
    public void FromAlpha_SupportedCurrencyInAnyCase_FindsItWithItsNumericCode(
        string alpha, string expectedAlpha, string expectedNumeric)
    {
        var currency = SquareCurrencies.FromAlpha(alpha);

        Assert.NotNull(currency);
        Assert.Equal(expectedAlpha, currency.Alpha);
        Assert.Equal(expectedNumeric, currency.Numeric);
    }

    /// <summary>A currency the plugin does not charge in, a blank code and no code at all are not found.</summary>
    /// <param name="alpha">The code.</param>
    [Theory]
    [InlineData("AMD")]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void FromAlpha_UnsupportedOrBlankCode_FindsNothing(string? alpha)
    {
        Assert.Null(SquareCurrencies.FromAlpha(alpha));
    }
}
