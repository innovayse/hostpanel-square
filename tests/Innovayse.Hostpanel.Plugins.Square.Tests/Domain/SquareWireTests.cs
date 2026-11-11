using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>Reading Square's upper-case status words.</summary>
public sealed class SquareWireTests
{
    /// <summary>The exact upper case word of a member reads as that member.</summary>
    [Fact]
    public void Parse_ExactUpperCaseWord_ReadsAsTheMember()
    {
        Assert.Equal(SquareOrderState.Completed, SquareWire.Parse("COMPLETED", SquareOrderState.Unknown));
    }

    /// <summary>A word in any other case is refused, because Square writes its words in upper case.</summary>
    /// <param name="raw">The word.</param>
    [Theory]
    [InlineData("completed")]
    [InlineData("Completed")]
    [InlineData("cOMPLETED")]
    public void Parse_WordInAnotherCase_ReadsAsUnknown(string raw)
    {
        Assert.Equal(SquareOrderState.Unknown, SquareWire.Parse(raw, SquareOrderState.Unknown));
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
