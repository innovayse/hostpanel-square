using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>The shape check of an access token.</summary>
public sealed class SquareAccessTokensTests
{
    /// <summary>A token of letters, digits and the bearer punctuation is well formed.</summary>
    /// <param name="token">The token.</param>
    [Theory]
    [InlineData("SyntheticToken123")]
    [InlineData("abc-DEF_123.xyz~+/=")]
    public void IsWellFormed_BearerToken_IsAccepted(string token)
    {
        Assert.True(SquareAccessTokens.IsWellFormed(token));
    }

    /// <summary>An empty token, or one with a space, a line break, a quote or a non-ASCII letter, is refused.</summary>
    /// <param name="token">The token.</param>
    [Theory]
    [InlineData("")]
    [InlineData("two words")]
    [InlineData("line\nbreak")]
    [InlineData("tab\there")]
    [InlineData("quote\"d")]
    [InlineData("café")]
    public void IsWellFormed_EmptyOrUnfitForAHeader_IsRefused(string token)
    {
        Assert.False(SquareAccessTokens.IsWellFormed(token));
    }
}
