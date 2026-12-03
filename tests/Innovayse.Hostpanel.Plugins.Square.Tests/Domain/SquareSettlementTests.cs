using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>The proof that an order was paid: every condition of it, one at a time.</summary>
public sealed class SquareSettlementTests
{
    /// <summary>The order the tests ask about.</summary>
    private const string OrderId = "O1";

    /// <summary>The payment that settles the order in the tests.</summary>
    private const string PaymentId = "P1";

    /// <summary>Builds a payment that settles the sample order, with the given parts replaced.</summary>
    /// <param name="status">The status word.</param>
    /// <param name="amount">The amount.</param>
    /// <param name="id">The payment id.</param>
    /// <param name="orderId">The order id the payment names.</param>
    /// <returns>The payment.</returns>
    private static SquarePayment Payment(
        string status = "COMPLETED", long? amount = 1050, string id = PaymentId, string orderId = OrderId)
    {
        return new SquarePayment(id, status, orderId, new SquareMoney(amount, "USD"), null, ["R1"]);
    }

    /// <summary>
    /// A named payment that is completed, of that order, with a positive amount in a known currency is proof.
    /// </summary>
    [Fact]
    public void TryCreate_EverythingChecksOut_BuildsTheProof()
    {
        var settlement = SquareSettlement.TryCreate(PaymentId, Payment(), OrderId);

        Assert.NotNull(settlement);
        Assert.Equal(PaymentId, settlement.PaymentId);
        Assert.Equal("COMPLETED", settlement.RawStatus);
        Assert.Equal("USD", settlement.Currency.Alpha);
        Assert.Equal(1050, settlement.AmountMinor);
        Assert.Equal(0, settlement.RefundedMinor);
        Assert.Equal<string?>(["R1"], settlement.RefundIds);
    }

    /// <summary>A payment that is not completed is no proof.</summary>
    /// <param name="status">The status word.</param>
    [Theory]
    [InlineData("APPROVED")]
    [InlineData("PENDING")]
    [InlineData("CANCELED")]
    [InlineData("FAILED")]
    [InlineData("SOMETHING_NEW")]
    public void TryCreate_PaymentNotCompleted_IsNull(string status)
    {
        Assert.Null(SquareSettlement.TryCreate(PaymentId, Payment(status), OrderId));
    }

    /// <summary>A missing amount, a zero amount and a negative amount are no proof.</summary>
    /// <param name="amount">The amount.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    [InlineData(-1050L)]
    public void TryCreate_NoPositiveAmount_IsNull(long? amount)
    {
        Assert.Null(SquareSettlement.TryCreate(PaymentId, Payment(amount: amount), OrderId));
    }

    /// <summary>A currency the plugin does not know is no proof.</summary>
    [Fact]
    public void TryCreate_UnknownCurrency_IsNull()
    {
        var payment = new SquarePayment(PaymentId, "COMPLETED", OrderId, new SquareMoney(1050, "AMD"), null, []);

        Assert.Null(SquareSettlement.TryCreate(PaymentId, payment, OrderId));
    }

    /// <summary>A payment that is another payment, or settles another order, is no proof.</summary>
    [Fact]
    public void TryCreate_PaymentOfAnotherIdOrOrder_IsNull()
    {
        Assert.Null(SquareSettlement.TryCreate(PaymentId, Payment(id: "P2"), OrderId));
        Assert.Null(SquareSettlement.TryCreate(PaymentId, Payment(orderId: "O2"), OrderId));
    }

    /// <summary>An order that named no payment, or a payment that was not read, is no proof.</summary>
    [Fact]
    public void TryCreate_NoNamedPaymentOrNoPaymentRead_IsNull()
    {
        Assert.Null(SquareSettlement.TryCreate(null, Payment(), OrderId));
        Assert.Null(SquareSettlement.TryCreate(PaymentId, null, OrderId));
    }

    /// <summary>The refunded total is carried into the proof, and stays unknown when it cannot be read.</summary>
    [Fact]
    public void TryCreate_RefundedTotal_IsCarriedAndStaysUnknownWhenUnreadable()
    {
        var amount = new SquareMoney(1050, "USD");
        var refunded = new SquarePayment(PaymentId, "COMPLETED", OrderId, amount, new SquareMoney(300, "USD"), []);
        var unreadable = new SquarePayment(PaymentId, "COMPLETED", OrderId, amount, new SquareMoney(300, "CAD"), []);

        Assert.Equal(300, SquareSettlement.TryCreate(PaymentId, refunded, OrderId)?.RefundedMinor);
        Assert.NotNull(SquareSettlement.TryCreate(PaymentId, unreadable, OrderId));
        Assert.Null(SquareSettlement.TryCreate(PaymentId, unreadable, OrderId)?.RefundedMinor);
    }

    /// <summary>Two completed payments of the order add up, and are named together in the order of the tenders.</summary>
    [Fact]
    public void TryCreateAll_TwoCompletedPayments_AddsTheAmountsAndJoinsTheIds()
    {
        var settlement = SquareSettlement.TryCreateAll(
            ["P1", "P2"], [Payment(amount: 600), Payment(amount: 450, id: "P2")], OrderId);

        Assert.NotNull(settlement);
        Assert.Equal("P1+P2", settlement.PaymentId);
        Assert.Equal(1050, settlement.AmountMinor);
        Assert.False(settlement.IsSinglePayment);
        Assert.Equal(new[] { "P1", "P2" }, SquareSettlement.SplitPaymentIds(settlement.PaymentId));
    }

    /// <summary>One payment that does not check out leaves the whole order unproven.</summary>
    [Fact]
    public void TryCreateAll_OnePaymentNotCompleted_IsNull()
    {
        Assert.Null(SquareSettlement.TryCreateAll(
            ["P1", "P2"], [Payment(amount: 600), Payment(status: "APPROVED", id: "P2")], OrderId));
        Assert.Null(SquareSettlement.TryCreateAll(["P1", "P2"], [Payment(amount: 600), null], OrderId));
        Assert.Null(SquareSettlement.TryCreateAll([], [], OrderId));
        Assert.Null(SquareSettlement.TryCreateAll(["P1"], [], OrderId));
    }

    /// <summary>Payments in two currencies are never added together.</summary>
    [Fact]
    public void TryCreateAll_PaymentsInTwoCurrencies_IsNull()
    {
        var other = new SquarePayment("P2", "COMPLETED", OrderId, new SquareMoney(450, "CAD"), null, []);

        Assert.Null(SquareSettlement.TryCreateAll(["P1", "P2"], [Payment(amount: 600), other], OrderId));
    }

    /// <summary>A single payment is the same proof as <c>TryCreate</c> builds and is refundable on its own.</summary>
    [Fact]
    public void TryCreateAll_OnePayment_IsASinglePaymentProof()
    {
        var settlement = SquareSettlement.TryCreateAll([PaymentId], [Payment()], OrderId);

        Assert.NotNull(settlement);
        Assert.True(settlement.IsSinglePayment);
        Assert.Equal(PaymentId, settlement.PaymentId);
    }

    /// <summary>Amounts that would overflow a long are not vouched for.</summary>
    [Fact]
    public void TryCreateAll_AmountsThatOverflow_IsNull()
    {
        Assert.Null(SquareSettlement.TryCreateAll(
            ["P1", "P2"], [Payment(amount: long.MaxValue), Payment(amount: 1, id: "P2")], OrderId));
    }

    /// <summary>The refunded totals of the payments are added, and stay unknown when one cannot be read.</summary>
    [Fact]
    public void TryCreateAll_RefundedTotals_AreAddedAndStayUnknownWhenOneIsUnreadable()
    {
        var first = new SquarePayment("P1", "COMPLETED", OrderId, new SquareMoney(600, "USD"), new SquareMoney(100, "USD"), ["R1"]);
        var second = new SquarePayment("P2", "COMPLETED", OrderId, new SquareMoney(450, "USD"), new SquareMoney(50, "USD"), ["R2"]);
        var unreadable = new SquarePayment("P2", "COMPLETED", OrderId, new SquareMoney(450, "USD"), new SquareMoney(50, "CAD"), []);

        Assert.Equal(150, SquareSettlement.TryCreateAll(["P1", "P2"], [first, second], OrderId)?.RefundedMinor);
        Assert.Equal(
            new string?[] { "R1", "R2" },
            SquareSettlement.TryCreateAll(["P1", "P2"], [first, second], OrderId)?.RefundIds.ToArray());
        Assert.Null(SquareSettlement.TryCreateAll(["P1", "P2"], [first, unreadable], OrderId)?.RefundedMinor);
    }
}
