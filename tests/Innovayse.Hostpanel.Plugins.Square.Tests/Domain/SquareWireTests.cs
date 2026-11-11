using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>Reading Square's upper-case status words.</summary>
public sealed class SquareWireTests
{
    /// <summary>A word that names a member reads as that member, in any case.</summary>
    /// <param name="raw">The word.</param>
    [Theory]
    [InlineData("COMPLETED")]
    [InlineData("completed")]
    [InlineData("Completed")]
    public void Parse_KnownWordInAnyCase_ReadsAsTheMember(string raw)
    {
        Assert.Equal(SquareOrderState.Completed, SquareWire.Parse(raw, SquareOrderState.Unknown));
    }

    /// <summary>
    /// An empty word, a numeric one, one with a comma, a space or any other character, a member name that is not a word
    /// of Square and a word added later all read as the unknown member.
    /// </summary>
    /// <param name="raw">The word.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("OPEN")]
    [InlineData("2")]
    [InlineData("99")]
    [InlineData("SOMETHING_NEW")]
    [InlineData("COMPLETED,UNKNOWN")]
    [InlineData("COMPLETED, UNKNOWN")]
    [InlineData(" COMPLETED")]
    [InlineData("COMPLETED ")]
    [InlineData("COMPLETED-1")]
    public void Parse_AnythingElse_ReadsAsUnknown(string? raw)
    {
        Assert.Equal(SquareOrderState.Unknown, SquareWire.Parse(raw, SquareOrderState.Unknown));
    }
}
