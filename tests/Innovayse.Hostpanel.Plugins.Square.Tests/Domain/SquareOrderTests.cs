using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>Which payment settles an order, and when the plugin may read one.</summary>
public sealed class SquareOrderTests
{
    /// <summary>The order that was asked for, completed and paid by one tender, names its payment.</summary>
    [Fact]
    public void SettlingPaymentId_CompletedOrderWithOneTender_NamesThePayment()
    {
        var order = new SquareOrder("O1", "COMPLETED", ["P1"]);

        Assert.Equal("P1", order.SettlingPaymentId("O1"));
    }

    /// <summary>An answer for another order names no payment, however complete it looks.</summary>
    [Fact]
    public void SettlingPaymentId_AnotherOrder_IsNull()
    {
        var order = new SquareOrder("O2", "COMPLETED", ["P1"]);

        Assert.Null(order.SettlingPaymentId("O1"));
    }

    /// <summary>An order that is not completed names no payment.</summary>
    /// <param name="state">The state word.</param>
    [Theory]
    [InlineData("OPEN")]
    [InlineData("CANCELED")]
    [InlineData("DRAFT")]
    [InlineData(null)]
    public void SettlingPaymentId_UnfinishedOrder_IsNull(string? state)
    {
        var order = new SquareOrder("O1", state, ["P1"]);

        Assert.Null(order.SettlingPaymentId("O1"));
    }

    /// <summary>
    /// An order with no tender, with two tenders, or whose tender names no payment has no single payment.
    /// </summary>
    [Fact]
    public void SettlingPaymentId_NotExactlyOneTenderWithAPayment_IsNull()
    {
        Assert.Null(new SquareOrder("O1", "COMPLETED", []).SettlingPaymentId("O1"));
        Assert.Null(new SquareOrder("O1", "COMPLETED", ["P1", "P2"]).SettlingPaymentId("O1"));
        Assert.Null(new SquareOrder("O1", "COMPLETED", [null]).SettlingPaymentId("O1"));
        Assert.Null(new SquareOrder("O1", "COMPLETED", [string.Empty]).SettlingPaymentId("O1"));
    }

    /// <summary>The id comparison is exact: a different case is another order.</summary>
    [Fact]
    public void IsFor_IdInAnotherCaseOrMissing_IsFalse()
    {
        var order = new SquareOrder("Order1", "COMPLETED", ["P1"]);

        Assert.True(order.IsFor("Order1"));
        Assert.False(order.IsFor("order1"));
        Assert.False(new SquareOrder(null, "COMPLETED", ["P1"]).IsFor("Order1"));
    }

    /// <summary>
    /// Only an open or draft order with nothing paid and a known version can be cancelled, and the version is the one
    /// to cancel at.
    /// </summary>
    /// <param name="state">The state word of an unpaid order.</param>
    [Theory]
    [InlineData("OPEN")]
    [InlineData("DRAFT")]
    public void CancellableVersion_UnpaidOrderWithNothingPaid_IsItsVersion(string state)
    {
        Assert.Equal(7, new SquareOrder("O1", state, [], 7).CancellableVersion());
    }

    /// <summary>
    /// An open order with a tender, one without a version, a completed or cancelled one, a draft with a tender and one of a state not
    /// known are left alone.
    /// </summary>
    [Fact]
    public void CancellableVersion_AnythingElse_IsNull()
    {
        Assert.Null(new SquareOrder("O1", "OPEN", ["P1"], 7).CancellableVersion());
        Assert.Null(new SquareOrder("O1", "OPEN", [], null).CancellableVersion());
        Assert.Null(new SquareOrder("O1", "COMPLETED", [], 7).CancellableVersion());
        Assert.Null(new SquareOrder("O1", "CANCELED", [], 7).CancellableVersion());
        Assert.Null(new SquareOrder("O1", "DRAFT", ["P1"], 7).CancellableVersion());
        Assert.Null(new SquareOrder("O1", "open", [], 7).CancellableVersion());
    }
}
