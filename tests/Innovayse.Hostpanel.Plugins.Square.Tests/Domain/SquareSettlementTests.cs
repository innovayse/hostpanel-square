using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>The proof that an order was paid: every condition of it, one at a time.</summary>
public sealed class SquareSettlementTests
{
    /// <summary>The order the tests ask about.</summary>
    private const string OrderId = "O1";

    /// <summary>The payment that settles the order in the tests.</summary>
    private const string PaymentId = "P1";

    /// <summary>Builds a completed order paid by the sample payment.</summary>
    /// <returns>The order.</returns>
    private static SquareOrder PaidOrder()
    {
        return new SquareOrder(OrderId, "COMPLETED", [PaymentId]);
    }

    /// <summary>Builds a payment that settles the sample order, with the given parts replaced.</summary>
    /// <param name="status">The status word.</param>
    /// <param name="amount">The amount.</param>
    /// <param name="id">The payment id.</param>
    /// <param name="orderId">The order id the payment names.</param>
    /// <returns>The payment.</returns>
    private static SquarePayment Payment(
        string status = "COMPLETED", long? amount = 1050, string id = PaymentId, string orderId = OrderId)
    {
        return new SquarePayment(id, status, orderId, new SquareMoney(amount, "USD"), null);
    }

    /// <summary>A completed order, a completed payment of that order and a positive amount in a known currency are proof of payment.</summary>
    [Fact]
    public void TryCreate_BuildsTheProofWhenEverythingChecksOut()
    {
        var settlement = SquareSettlement.TryCreate(PaidOrder(), Payment(), OrderId);

        Assert.NotNull(settlement);
        Assert.Equal(PaymentId, settlement.PaymentId);
        Assert.Equal("COMPLETED", settlement.RawStatus);
        Assert.Equal("USD", settlement.Currency.Alpha);
        Assert.Equal(1050, settlement.AmountMinor);
        Assert.Equal(0, settlement.RefundedMinor);
    }

    /// <summary>A payment that is not completed is no proof.</summary>
    /// <param name="status">The status word.</param>
    [Theory]
    [InlineData("APPROVED")]
    [InlineData("PENDING")]
    [InlineData("CANCELED")]
    [InlineData("FAILED")]
    [InlineData("SOMETHING_NEW")]
    public void TryCreate_IsNullForAPaymentThatIsNotCompleted(string status)
    {
        Assert.Null(SquareSettlement.TryCreate(PaidOrder(), Payment(status), OrderId));
    }

    /// <summary>A missing amount, a zero amount and a negative amount are no proof.</summary>
    /// <param name="amount">The amount.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    [InlineData(-1050L)]
    public void TryCreate_IsNullWithoutAPositiveAmount(long? amount)
    {
        Assert.Null(SquareSettlement.TryCreate(PaidOrder(), Payment(amount: amount), OrderId));
    }

    /// <summary>A currency the plugin does not know is no proof.</summary>
    [Fact]
    public void TryCreate_IsNullForAnUnknownCurrency()
    {
        var payment = new SquarePayment(PaymentId, "COMPLETED", OrderId, new SquareMoney(1050, "AMD"), null);

        Assert.Null(SquareSettlement.TryCreate(PaidOrder(), payment, OrderId));
    }

    /// <summary>A payment that is another payment, or settles another order, is no proof.</summary>
    [Fact]
    public void TryCreate_IsNullForAPaymentOfAnotherOrderOrAnotherId()
    {
        Assert.Null(SquareSettlement.TryCreate(PaidOrder(), Payment(id: "P2"), OrderId));
        Assert.Null(SquareSettlement.TryCreate(PaidOrder(), Payment(orderId: "O2"), OrderId));
    }

    /// <summary>No payment read, an answer for another order and an order that is not completed are no proof.</summary>
    [Fact]
    public void TryCreate_IsNullWithoutAPaidOrderAndItsPayment()
    {
        Assert.Null(SquareSettlement.TryCreate(PaidOrder(), null, OrderId));
        Assert.Null(SquareSettlement.TryCreate(PaidOrder(), Payment(), "O2"));
        Assert.Null(SquareSettlement.TryCreate(new SquareOrder(OrderId, "OPEN", [PaymentId]), Payment(), OrderId));
    }

    /// <summary>The refunded total is carried into the proof, and stays unknown when it cannot be read.</summary>
    [Fact]
    public void TryCreate_CarriesTheRefundedTotal()
    {
        var refunded = new SquarePayment(PaymentId, "COMPLETED", OrderId, new SquareMoney(1050, "USD"), new SquareMoney(300, "USD"));
        var unreadable = new SquarePayment(PaymentId, "COMPLETED", OrderId, new SquareMoney(1050, "USD"), new SquareMoney(300, "CAD"));

        Assert.Equal(300, SquareSettlement.TryCreate(PaidOrder(), refunded, OrderId)?.RefundedMinor);
        Assert.Null(SquareSettlement.TryCreate(PaidOrder(), unreadable, OrderId)?.RefundedMinor);
        Assert.NotNull(SquareSettlement.TryCreate(PaidOrder(), unreadable, OrderId));
    }
}
