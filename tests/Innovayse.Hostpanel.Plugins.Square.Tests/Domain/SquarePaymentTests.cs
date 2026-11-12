using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>What the plugin reads from a payment: which order it settles and how much of it is refunded.</summary>
public sealed class SquarePaymentTests
{
    /// <summary>Builds a completed payment of the given amount, in dollars.</summary>
    /// <param name="amount">The amount of the payment, or <see langword="null"/> for none.</param>
    /// <param name="refunded">The refunded total, or <see langword="null"/> for none.</param>
    /// <returns>The payment.</returns>
    private static SquarePayment Payment(SquareMoney? amount, SquareMoney? refunded = null)
    {
        return new SquarePayment("P1", "COMPLETED", "O1", amount, refunded, []);
    }

    /// <summary>A payment settles an order only when both ids are exactly the ones asked for.</summary>
    [Fact]
    public void Settles_EitherIdDifferent_IsFalse()
    {
        var payment = Payment(new SquareMoney(1050, "USD"));

        Assert.True(payment.Settles("P1", "O1"));
        Assert.False(payment.Settles("P2", "O1"));
        Assert.False(payment.Settles("P1", "O2"));
    }

    /// <summary>No refunded amount from Square means nothing was refunded.</summary>
    [Fact]
    public void RefundedMinor_NoRefundedAmount_IsZero()
    {
        Assert.Equal(0, Payment(new SquareMoney(1050, "USD")).RefundedMinor());
    }

    /// <summary>A refunded amount in the currency of the payment is read as it is, in any case of the code.</summary>
    [Fact]
    public void RefundedMinor_AmountInThePaymentCurrency_IsReadAsItIs()
    {
        var payment = Payment(new SquareMoney(1050, "USD"), new SquareMoney(300, "usd"));

        Assert.Equal(300, payment.RefundedMinor());
    }

    /// <summary>A refunded amount that cannot be trusted reads as unknown.</summary>
    /// <param name="refundedAmount">The refunded amount; <see langword="null"/> for none.</param>
    /// <param name="refundedCurrency">The currency of the refunded amount.</param>
    /// <param name="paymentCurrency">The currency of the payment; <see langword="null"/> for none.</param>
    [Theory]
    [InlineData(null, "USD", "USD")]
    [InlineData(-1L, "USD", "USD")]
    [InlineData(300L, "CAD", "USD")]
    [InlineData(300L, null, "USD")]
    [InlineData(300L, "USD", null)]
    public void RefundedMinor_AmountThatCannotBeTrusted_IsNull(
        long? refundedAmount, string? refundedCurrency, string? paymentCurrency)
    {
        var payment = Payment(
            new SquareMoney(1050, paymentCurrency), new SquareMoney(refundedAmount, refundedCurrency));

        Assert.Null(payment.RefundedMinor());
    }

    /// <summary>A payment without any amount cannot confirm the currency of a refunded total.</summary>
    [Fact]
    public void RefundedMinor_PaymentWithoutAnAmount_IsNull()
    {
        Assert.Null(Payment(null, new SquareMoney(300, "USD")).RefundedMinor());
    }
}
