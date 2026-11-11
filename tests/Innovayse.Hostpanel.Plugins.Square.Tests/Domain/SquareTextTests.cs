using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>Fitting free text into Square's field lengths.</summary>
public sealed class SquareTextTests
{
    /// <summary>A text that fits is returned as it is.</summary>
    [Fact]
    public void Limit_TextThatFits_IsReturnedAsItIs()
    {
        Assert.Equal("Hosting", SquareText.Limit("Hosting", 7));
    }

    /// <summary>A longer text is cut to the limit.</summary>
    [Fact]
    public void Limit_LongText_IsCutToTheLimit()
    {
        Assert.Equal("Host", SquareText.Limit("Hosting", 4));
    }

    /// <summary>A cut never splits a surrogate pair, so the text stays valid.</summary>
    [Fact]
    public void Limit_CutInsideASurrogatePair_DropsTheWholePair()
    {
        const string text = "ab\U0001F600cd";

        Assert.Equal("ab", SquareText.Limit(text, 3));
    }

    /// <summary>A limit of zero or less is an error.</summary>
    /// <param name="maxLength">The limit.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Limit_LimitBelowOne_Throws(int maxLength)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SquareText.Limit("Hosting", maxLength));
    }
}
