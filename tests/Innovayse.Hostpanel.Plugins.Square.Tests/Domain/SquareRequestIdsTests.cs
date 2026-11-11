using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>The idempotency keys: stable where a retry must be recognised, different where content differs.</summary>
public sealed class SquareRequestIdsTests
{
    /// <summary>A key is 43 characters of URL-safe base64, short enough for the shortest key limit known for Square.</summary>
    private static readonly Regex KeyShape = new("^[A-Za-z0-9_-]{43}$", RegexOptions.CultureInvariant);

    /// <summary>The same payment link request always gets the same key, so a retry returns the first link.</summary>
    [Fact]
    public void ForPaymentLink_IsStableForTheSameRequest()
    {
        var first = SquareRequestIds.ForPaymentLink("INV-1", 1050, "USD", "L1", "https://panel.example/return", "Hosting");
        var second = SquareRequestIds.ForPaymentLink("INV-1", 1050, "USD", "L1", "https://panel.example/return", "Hosting");

        Assert.Equal(first, second);
        Assert.Matches(KeyShape, first);
    }

    /// <summary>A change in any field of the request makes a new key, so Square never sees one key with two contents.</summary>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="amountMinor">The amount.</param>
    /// <param name="currency">The currency.</param>
    /// <param name="location">The location.</param>
    /// <param name="returnUrl">The return address.</param>
    /// <param name="description">The description.</param>
    [Theory]
    [InlineData("INV-2", 1050L, "USD", "L1", "https://panel.example/return", "Hosting")]
    [InlineData("INV-1", 1051L, "USD", "L1", "https://panel.example/return", "Hosting")]
    [InlineData("INV-1", 1050L, "CAD", "L1", "https://panel.example/return", "Hosting")]
    [InlineData("INV-1", 1050L, "USD", "L2", "https://panel.example/return", "Hosting")]
    [InlineData("INV-1", 1050L, "USD", "L1", "https://panel.example/other", "Hosting")]
    [InlineData("INV-1", 1050L, "USD", "L1", "https://panel.example/return", "Domain")]
    [InlineData("INV-1", 1050L, "USD", "L1", "https://panel.example/return", null)]
    public void ForPaymentLink_ChangesWhenAnyFieldChanges(
        string orderNumber, long amountMinor, string currency, string location, string returnUrl, string? description)
    {
        var baseline = SquareRequestIds.ForPaymentLink("INV-1", 1050, "USD", "L1", "https://panel.example/return", "Hosting");

        Assert.NotEqual(baseline, SquareRequestIds.ForPaymentLink(orderNumber, amountMinor, currency, location, returnUrl, description));
    }

    /// <summary>Two long order numbers that differ only at the end do not collide, because nothing is cut off.</summary>
    [Fact]
    public void ForPaymentLink_DoesNotCutLongOrderNumbers()
    {
        var prefix = new string('A', 200);

        var first = SquareRequestIds.ForPaymentLink(prefix + "1", 1050, "USD", "L1", "https://panel.example/return", null);
        var second = SquareRequestIds.ForPaymentLink(prefix + "2", 1050, "USD", "L1", "https://panel.example/return", null);

        Assert.NotEqual(first, second);
    }

    /// <summary>The key of a refund made from the host's refund id is the same on every retry and differs for another id.</summary>
    [Fact]
    public void ForRefund_FromTheHostRefundIdIsStableAndDistinct()
    {
        var first = SquareRequestIds.ForRefund("refund-0001");

        Assert.Equal(first, SquareRequestIds.ForRefund("refund-0001"));
        Assert.NotEqual(first, SquareRequestIds.ForRefund("refund-0002"));
        Assert.Matches(KeyShape, first);
    }

    /// <summary>Two ids that share a long beginning stay two operations, because the id is digested whole.</summary>
    [Fact]
    public void ForRefund_DoesNotCutALongRefundId()
    {
        var prefix = new string('r', 60);

        Assert.NotEqual(SquareRequestIds.ForRefund(prefix + "a"), SquareRequestIds.ForRefund(prefix + "b"));
    }

    /// <summary>A refund without an id gets a new key every time.</summary>
    [Fact]
    public void ForRefund_WithoutAnIdIsNewEveryTime()
    {
        var first = SquareRequestIds.ForRefund();

        Assert.NotEqual(first, SquareRequestIds.ForRefund());
        Assert.Matches(KeyShape, first);
    }

    /// <summary>A blank refund id would protect nothing and is refused.</summary>
    /// <param name="refundId">The refund id.</param>
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void ForRefund_RefusesABlankId(string refundId)
    {
        Assert.Throws<ArgumentException>(() => SquareRequestIds.ForRefund(refundId));
    }
}
