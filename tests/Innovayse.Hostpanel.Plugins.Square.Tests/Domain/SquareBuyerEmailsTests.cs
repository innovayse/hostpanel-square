using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>The e-mail address that goes to Square: sent trimmed, or left out, never altered.</summary>
public sealed class SquareBuyerEmailsTests
{
    /// <summary>An address with one at sign and text on both sides is passed on, trimmed.</summary>
    [Fact]
    public void Normalize_AnAddress_IsTrimmed()
    {
        Assert.Equal("payer@example.org", SquareBuyerEmails.Normalize("  payer@example.org\t"));
    }

    /// <summary>An address that is missing, empty, misplaced or holding white space is left out.</summary>
    /// <param name="email">The address.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("payer")]
    [InlineData("@example.org")]
    [InlineData("payer@")]
    [InlineData("pa@yer@example.org")]
    [InlineData("pa yer@example.org")]
    [InlineData("payer@exa\nmple.org")]
    public void Normalize_AnAddressThatCannotBeSent_IsLeftOut(string? email)
    {
        Assert.Null(SquareBuyerEmails.Normalize(email));
    }

    /// <summary>An address of the longest length is passed on, one a character longer is left out, never cut.</summary>
    [Fact]
    public void Normalize_TheLongestAddress_IsInclusive()
    {
        var longest = new string('a', 242) + "@example.org";

        Assert.Equal(254, longest.Length);
        Assert.Equal(longest, SquareBuyerEmails.Normalize(longest));
        Assert.Null(SquareBuyerEmails.Normalize("a" + longest));
    }
}
