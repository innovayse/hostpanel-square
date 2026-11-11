using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>What the plugin reads from a payment: which order it settles and how much of it is refunded.</summary>
public sealed class SquarePaymentTests
{
    /// <summary>A payment settles an order only when both ids are exactly the ones asked for.</summary>
    [Fact]
    public void Settles_RequiresBothIds()
    {
        var payment = new SquarePayment("P1", "COMPLETED", "O1", new SquareMoney(1050, "USD"), null);

        Assert.True(payment.Settles("P1", "O1"));
        Assert.False(payment.Settles("P2", "O1"));
        Assert.False(payment.Settles("P1", "O2"));
    }

    /// <summary>No refunded amount from Square means nothing was refunded.</summary>
    [Fact]
    public void RefundedMinor_IsZeroWhenSquareSendsNoRefundedAmount()
    {
        var payment = new SquarePayment("P1", "COMPLETED", "O1", new SquareMoney(1050, "USD"), null);

        Assert.Equal(0, payment.RefundedMinor());
    }

    /// <summary>A refunded amount in the currency of the payment is read as it is, in any case of the code.</summary>
    [Fact]
    public void RefundedMinor_ReadsAnAmountInTheCurrencyOfThePayment()
    {
        var payment = new SquarePayment("P1", "COMPLETED", "O1", new SquareMoney(1050, "USD"), new SquareMoney(300, "usd"));

        Assert.Equal(300, payment.RefundedMinor());
    }

    /// <summary>A refunded amount that cannot be trusted reads as unknown: no amount, a negative one, another currency, or a payment without a currency.</summary>
    [Fact]
    public void RefundedMinor_IsNullWhenTheFigureCannotBeRead()
    {
        var amount = new SquareMoney(1050, "USD");

        Assert.Null(new SquarePayment("P1", "COMPLETED", "O1", amount, new SquareMoney(null, "USD")).RefundedMinor());
        Assert.Null(new SquarePayment("P1", "COMPLETED", "O1", amount, new SquareMoney(-1, "USD")).RefundedMinor());
        Assert.Null(new SquarePayment("P1", "COMPLETED", "O1", amount, new SquareMoney(300, "CAD")).RefundedMinor());
        Assert.Null(new SquarePayment("P1", "COMPLETED", "O1", amount, new SquareMoney(300, null)).RefundedMinor());
        Assert.Null(new SquarePayment("P1", "COMPLETED", "O1", null, new SquareMoney(300, "USD")).RefundedMinor());
        Assert.Null(new SquarePayment("P1", "COMPLETED", "O1", new SquareMoney(1050, null), new SquareMoney(300, "USD")).RefundedMinor());
    }
}
