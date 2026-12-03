using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>The wallet method choices and the way a true or false setting is read.</summary>
public sealed class SquareAcceptedMethodsTests
{
    /// <summary>An empty setting is unset, true and false are read in any case, anything else is refused.</summary>
    /// <param name="raw">The saved text.</param>
    /// <param name="understood">Whether the text is understood.</param>
    /// <param name="expected">The value when it is understood.</param>
    [Theory]
    [InlineData(null, true, null)]
    [InlineData("", true, null)]
    [InlineData("  ", true, null)]
    [InlineData("true", true, true)]
    [InlineData(" False ", true, false)]
    [InlineData("TRUE", true, true)]
    [InlineData("yes", false, null)]
    [InlineData("1", false, null)]
    public void TryParseFlag_SavedText_IsReadOrRefused(string? raw, bool understood, bool? expected)
    {
        var result = SquareAcceptedMethods.TryParseFlag(raw, out var value);

        Assert.Equal(understood, result);
        Assert.Equal(expected, value);
    }

    /// <summary>The choice is unset only while no method is set.</summary>
    [Fact]
    public void IsUnset_OnlyWhileNoMethodIsSet()
    {
        Assert.True(SquareAcceptedMethods.Unset.IsUnset);
        Assert.False(new SquareAcceptedMethods(null, false, null, null).IsUnset);
    }
}
