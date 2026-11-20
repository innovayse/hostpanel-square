using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>Reading Square's upper-case status words.</summary>
public sealed class SquareWireTests
{
    /// <summary>The exact upper case word of each member reads as that member.</summary>
    [Fact]
    public void Parse_ExactUpperCaseWord_ReadsAsTheMember()
    {
        Assert.Equal(SquareOrderState.Completed, SquareWire.OrderState("COMPLETED"));
        Assert.Equal(SquareOrderState.Open, SquareWire.OrderState("OPEN"));
        Assert.Equal(SquareOrderState.Canceled, SquareWire.OrderState("CANCELED"));
        Assert.Equal(SquareOrderState.Draft, SquareWire.OrderState("DRAFT"));
        Assert.Equal(SquareLocationStatus.Active, SquareWire.LocationStatus("ACTIVE"));
        Assert.Equal(SquarePaymentStatus.Completed, SquareWire.PaymentStatus("COMPLETED"));
        Assert.Equal(SquareRefundStatus.Pending, SquareWire.RefundStatus("PENDING"));
        Assert.Equal(SquareRefundStatus.Completed, SquareWire.RefundStatus("COMPLETED"));
        Assert.Equal(SquareRefundStatus.Rejected, SquareWire.RefundStatus("REJECTED"));
        Assert.Equal(SquareRefundStatus.Failed, SquareWire.RefundStatus("FAILED"));
    }

    /// <summary>A word in any other case is refused, because Square writes its words in upper case.</summary>
    /// <param name="raw">The word.</param>
    [Theory]
    [InlineData("completed")]
    [InlineData("Completed")]
    [InlineData("cOMPLETED")]
    [InlineData("pending")]
    [InlineData("Pending")]
    [InlineData("Rejected")]
    [InlineData("failed")]
    public void Parse_WordInAnotherCase_ReadsAsUnknown(string raw)
    {
        Assert.Equal(SquareOrderState.Unknown, SquareWire.OrderState(raw));
        Assert.Equal(SquarePaymentStatus.Unknown, SquareWire.PaymentStatus(raw));
        Assert.Equal(SquareRefundStatus.Unknown, SquareWire.RefundStatus(raw));
    }

    /// <summary>
    /// An empty word, a numeric one, one with a comma, a space or any other character, the word of another enum and a
    /// word added later all read as the unknown member.
    /// </summary>
    /// <param name="raw">The word.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("DRAFT")]
    [InlineData("UNKNOWN")]
    [InlineData("2")]
    [InlineData("99")]
    [InlineData("SOMETHING_NEW")]
    [InlineData("COMPLETED,PENDING")]
    [InlineData("COMPLETED, PENDING")]
    [InlineData(" COMPLETED")]
    [InlineData("COMPLETED ")]
    [InlineData("COMPLETED-1")]
    public void Parse_AnythingElse_ReadsAsUnknown(string? raw)
    {
        Assert.Equal(SquareOrderState.Unknown, SquareWire.OrderState(raw));
        Assert.Equal(SquarePaymentStatus.Unknown, SquareWire.PaymentStatus(raw));
        Assert.Equal(SquareRefundStatus.Unknown, SquareWire.RefundStatus(raw));
    }

    /// <summary>A word that is a member of another enum is not a word of an order state or a payment status.</summary>
    /// <param name="raw">The word of a refund.</param>
    [Theory]
    [InlineData("PENDING")]
    [InlineData("REJECTED")]
    [InlineData("FAILED")]
    public void Parse_WordOfARefundOnly_ReadsAsUnknownForAnOrderAndAPayment(string raw)
    {
        Assert.Equal(SquareOrderState.Unknown, SquareWire.OrderState(raw));
        Assert.Equal(SquarePaymentStatus.Unknown, SquareWire.PaymentStatus(raw));
    }

    /// <summary>Every member but the unknown one has a word, so a member added without its word fails here.</summary>
    [Fact]
    public void Words_EveryMemberButUnknown_HasAWordOfSquare()
    {
        Assert.Equal(
            Enum.GetValues<SquareOrderState>().Where(m => m != SquareOrderState.Unknown).Order(),
            SquareWire.OrderStateWords.Values.Order());
        Assert.Equal(
            Enum.GetValues<SquarePaymentStatus>().Where(m => m != SquarePaymentStatus.Unknown).Order(),
            SquareWire.PaymentStatusWords.Values.Order());
        Assert.Equal(
            Enum.GetValues<SquareRefundStatus>().Where(m => m != SquareRefundStatus.Unknown).Order(),
            SquareWire.RefundStatusWords.Values.Order());
    }

    /// <summary>Every word of Square is upper case, so no table holds a word that could never arrive.</summary>
    [Fact]
    public void Words_EveryWord_IsUpperCase()
    {
        var words = SquareWire.OrderStateWords.Keys
            .Concat(SquareWire.PaymentStatusWords.Keys)
            .Concat(SquareWire.RefundStatusWords.Keys);

        Assert.All(words, word => Assert.Equal(word.ToUpperInvariant(), word));
    }
}
