using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>The idempotency keys: stable where a retry must be recognised, different where content differs.</summary>
public sealed class SquareRequestIdsTests
{
    /// <summary>The return address the sample request carries.</summary>
    private const string ReturnUrl = "https://panel.example/return";

    /// <summary>A key is 43 characters of URL-safe base64, under the shortest key limit known for Square.</summary>
    private static readonly Regex KeyShape = new("^[A-Za-z0-9_-]{43}$", RegexOptions.CultureInvariant);

    /// <summary>The same payment link request always gets the same key, so a retry returns the first link.</summary>
    [Fact]
    public void ForPaymentLink_SameRequestTwice_GivesTheSameKey()
    {
        var first = SquareRequestIds.ForPaymentLink("INV-1", 1050, "USD", "L1", ReturnUrl, "Hosting");
        var second = SquareRequestIds.ForPaymentLink("INV-1", 1050, "USD", "L1", ReturnUrl, "Hosting");

        Assert.Equal(first, second);
        Assert.Matches(KeyShape, first);
    }

    /// <summary>
    /// A change in any field of the request makes a new key, so Square never sees one key with two contents.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="amountMinor">The amount.</param>
    /// <param name="currency">The currency.</param>
    /// <param name="location">The location.</param>
    /// <param name="returnUrl">The return address.</param>
    /// <param name="description">The description.</param>
    [Theory]
    [InlineData("INV-2", 1050L, "USD", "L1", ReturnUrl, "Hosting")]
    [InlineData("INV-1", 1051L, "USD", "L1", ReturnUrl, "Hosting")]
    [InlineData("INV-1", 1050L, "CAD", "L1", ReturnUrl, "Hosting")]
    [InlineData("INV-1", 1050L, "USD", "L2", ReturnUrl, "Hosting")]
    [InlineData("INV-1", 1050L, "USD", "L1", "https://panel.example/other", "Hosting")]
    [InlineData("INV-1", 1050L, "USD", "L1", ReturnUrl, "Domain")]
    [InlineData("INV-1", 1050L, "USD", "L1", ReturnUrl, null)]
    public void ForPaymentLink_AnyFieldChanged_GivesAnotherKey(
        string orderNumber, long amountMinor, string currency, string location, string returnUrl, string? description)
    {
        var baseline = SquareRequestIds.ForPaymentLink("INV-1", 1050, "USD", "L1", ReturnUrl, "Hosting");

        var changed = SquareRequestIds.ForPaymentLink(
            orderNumber, amountMinor, currency, location, returnUrl, description);

        Assert.NotEqual(baseline, changed);
    }

    /// <summary>
    /// Two long order numbers that differ only at the end do not collide, because nothing is cut off.
    /// </summary>
    [Fact]
    public void ForPaymentLink_LongOrderNumbersDifferingAtTheEnd_GiveDifferentKeys()
    {
        var prefix = new string('A', 200);

        var first = SquareRequestIds.ForPaymentLink(prefix + "1", 1050, "USD", "L1", ReturnUrl, null);
        var second = SquareRequestIds.ForPaymentLink(prefix + "2", 1050, "USD", "L1", ReturnUrl, null);

        Assert.NotEqual(first, second);
    }

    /// <summary>
    /// The key of a refund made from the host's refund id is the same on every retry and differs for another id.
    /// </summary>
    [Fact]
    public void ForRefund_HostRefundId_IsStableAndDistinctPerId()
    {
        var first = SquareRequestIds.ForRefund("refund-0001");

        Assert.Equal(first, SquareRequestIds.ForRefund("refund-0001"));
        Assert.NotEqual(first, SquareRequestIds.ForRefund("refund-0002"));
        Assert.Matches(KeyShape, first);
    }

    /// <summary>Two ids that share a long beginning stay two operations, because the id is digested whole.</summary>
    [Fact]
    public void ForRefund_LongIdsSharingABeginning_GiveDifferentKeys()
    {
        var prefix = new string('r', 60);

        Assert.NotEqual(SquareRequestIds.ForRefund(prefix + "a"), SquareRequestIds.ForRefund(prefix + "b"));
    }

    /// <summary>A blank refund id would protect nothing and is refused.</summary>
    /// <param name="refundId">The refund id.</param>
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void ForRefund_BlankId_Throws(string refundId)
    {
        Assert.Throws<ArgumentException>(() => SquareRequestIds.ForRefund(refundId));
    }

    /// <summary>A payer address or a support address is part of the link, so it is part of the key.</summary>
    [Fact]
    public void ForPaymentLink_EmailsChanged_GiveAnotherKey()
    {
        var baseline = SquareRequestIds.ForPaymentLink("INV-1", 1050, "USD", "L1", ReturnUrl, "Hosting");
        var withBuyer = SquareRequestIds.ForPaymentLink(
            "INV-1", 1050, "USD", "L1", ReturnUrl, "Hosting", "payer@example.org");
        var withSupport = SquareRequestIds.ForPaymentLink(
            "INV-1", 1050, "USD", "L1", ReturnUrl, "Hosting", null, "help@example.org");
        var swapped = SquareRequestIds.ForPaymentLink(
            "INV-1", 1050, "USD", "L1", ReturnUrl, "Hosting", "help@example.org", "payer@example.org");

        Assert.Equal(4, new[] { baseline, withBuyer, withSupport, swapped }.Distinct().Count());
        Assert.Equal(
            baseline, SquareRequestIds.ForPaymentLink("INV-1", 1050, "USD", "L1", ReturnUrl, "Hosting", null, null));
    }

    /// <summary>The key of a cancel is the same for the same order and version, another for another version.</summary>
    [Fact]
    public void ForCancel_OrderAndVersion_GiveOneKeyEach()
    {
        var first = SquareRequestIds.ForCancel("O1", 7);

        Assert.Equal(first, SquareRequestIds.ForCancel("O1", 7));
        Assert.NotEqual(first, SquareRequestIds.ForCancel("O1", 8));
        Assert.NotEqual(first, SquareRequestIds.ForCancel("O2", 7));
        Assert.Equal(43, first.Length);
    }

    /// <summary>A key of a cancel never equals the key of a refund made from the same text.</summary>
    [Fact]
    public void ForCancel_AndForRefund_NeverMeet()
    {
        Assert.NotEqual(SquareRequestIds.ForRefund("O1"), SquareRequestIds.ForCancel("O1", 7));
    }

    /// <summary>A blank order id is refused.</summary>
    /// <param name="orderId">The order id.</param>
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void ForCancel_BlankOrderId_Throws(string orderId)
    {
        Assert.Throws<ArgumentException>(() => SquareRequestIds.ForCancel(orderId, 7));
    }

    /// <summary>Other lines or another wallet choice are another key, and the same ones are the same key.</summary>
    [Fact]
    public void ForPaymentLink_LinesOrMethodsChanged_GiveAnotherKey()
    {
        IReadOnlyList<SquareOrderLine> one = [new SquareOrderLine("Hosting", "1", 1050)];
        IReadOnlyList<SquareOrderLine> two = [new SquareOrderLine("Hosting", "2", 525)];
        var baseline = SquareRequestIds.ForPaymentLink("INV-1", 1050, "USD", "L1", ReturnUrl, "Hosting", null, null, one);

        Assert.Equal(
            baseline,
            SquareRequestIds.ForPaymentLink("INV-1", 1050, "USD", "L1", ReturnUrl, "Hosting", null, null, one));
        Assert.NotEqual(
            baseline,
            SquareRequestIds.ForPaymentLink("INV-1", 1050, "USD", "L1", ReturnUrl, "Hosting", null, null, two));
        Assert.NotEqual(
            baseline,
            SquareRequestIds.ForPaymentLink(
                "INV-1", 1050, "USD", "L1", ReturnUrl, "Hosting", null, null, one, new SquareAcceptedMethods(true, null, null, null)));
        Assert.NotEqual(
            SquareRequestIds.ForPaymentLink(
                "INV-1", 1050, "USD", "L1", ReturnUrl, "Hosting", null, null, one, new SquareAcceptedMethods(true, null, null, null)),
            SquareRequestIds.ForPaymentLink(
                "INV-1", 1050, "USD", "L1", ReturnUrl, "Hosting", null, null, one, new SquareAcceptedMethods(false, null, null, null)));
        Assert.Equal(
            baseline,
            SquareRequestIds.ForPaymentLink(
                "INV-1", 1050, "USD", "L1", ReturnUrl, "Hosting", null, null, one, SquareAcceptedMethods.Unset));
    }
}
