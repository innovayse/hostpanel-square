using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>Reading Square's upper-case status words.</summary>
public sealed class SquareWireTests
{
    /// <summary>A word that names a member reads as that member, in any case.</summary>
    /// <param name="raw">The word.</param>
    /// <param name="expected">The name of the member it reads as.</param>
    [Theory]
    [InlineData("COMPLETED", "Completed")]
    [InlineData("completed", "Completed")]
    [InlineData("CANCELED", "Canceled")]
    public void Parse_ReadsAKnownWord(string raw, string expected)
    {
        Assert.Equal(expected, SquareWire.Parse(raw, SquareOrderState.Unknown).ToString());
    }

    /// <summary>An empty word, a numeric one, a member name that is not a word of Square and a word added later all read as the unknown member.</summary>
    /// <param name="raw">The word.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("OPEN")]
    [InlineData("DRAFT")]
    [InlineData("2")]
    [InlineData("99")]
    [InlineData("SOMETHING_NEW")]
    public void Parse_ReadsAnythingElseAsUnknown(string? raw)
    {
        Assert.Equal(SquareOrderState.Unknown, SquareWire.Parse(raw, SquareOrderState.Unknown));
    }
}
