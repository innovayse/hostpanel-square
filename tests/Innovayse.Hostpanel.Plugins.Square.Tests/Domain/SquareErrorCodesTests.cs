using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>The shape check of an error code before it enters a message.</summary>
public sealed class SquareErrorCodesTests
{
    /// <summary>A code of capitals, digits and underscores is kept as it is.</summary>
    /// <param name="code">The code.</param>
    [Theory]
    [InlineData("NOT_FOUND")]
    [InlineData("RATE_LIMITED")]
    [InlineData("CODE_2")]
    public void Normalize_WellFormedCode_KeepsIt(string code)
    {
        Assert.Equal(code, SquareErrorCodes.Normalize(code));
    }

    /// <summary>Free text, lower case, a space, a quote, an empty code and one that is too long are dropped.</summary>
    /// <param name="code">The code.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not_found")]
    [InlineData("NOT FOUND")]
    [InlineData("SECRET-DETAIL-TEXT")]
    [InlineData("QUOTE\"D")]
    public void Normalize_FreeTextOrBlank_DropsIt(string? code)
    {
        Assert.Null(SquareErrorCodes.Normalize(code));
    }

    /// <summary>A code longer than Square writes is dropped, and one of the longest allowed length is kept.</summary>
    [Fact]
    public void Normalize_CodeAtAndOverTheLengthLimit_KeepsOnlyTheShortOne()
    {
        Assert.NotNull(SquareErrorCodes.Normalize(new string('A', 64)));
        Assert.Null(SquareErrorCodes.Normalize(new string('A', 65)));
    }
}
