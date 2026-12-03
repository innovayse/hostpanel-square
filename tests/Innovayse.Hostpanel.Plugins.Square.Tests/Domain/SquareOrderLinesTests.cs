using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>Which lines an order is sent with: the invoice lines only when they add up to the amount.</summary>
public sealed class SquareOrderLinesTests
{
    /// <summary>Invoice lines that add up to the amount become the lines of the order.</summary>
    [Fact]
    public void For_LinesAddingUpToTheAmount_AreUsed()
    {
        var lines = SquareOrderLines.For(
            [new PaymentInvoiceLine("Hosting", 2, 500), new PaymentInvoiceLine("Domain", 1, 50)], "INV-1", 1050);

        Assert.Equal(2, lines.Count);
        Assert.Equal(new SquareOrderLine("Hosting", "2", 500), lines[0]);
        Assert.Equal(new SquareOrderLine("Domain", "1", 50), lines[1]);
    }

    /// <summary>A fractional quantity is written without trailing zeros and counts when its total is whole.</summary>
    [Fact]
    public void For_FractionalQuantityWithAWholeTotal_IsWrittenAsDecimalText()
    {
        var lines = SquareOrderLines.For([new PaymentInvoiceLine("Support hours", 2.5m, 400)], "INV-1", 1000);

        Assert.Equal(new SquareOrderLine("Support hours", "2.5", 400), Assert.Single(lines));
    }

    /// <summary>No lines, lines that do not add up and unusable lines give one line for the whole amount.</summary>
    /// <param name="case">Which unusable set of lines is tried.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void For_NoLinesOrUnusableLines_GiveOneLineForTheWholeAmount(int @case)
    {
        IReadOnlyList<PaymentInvoiceLine>? invoice = @case switch
        {
            0 => null,
            1 => [],
            2 => [new PaymentInvoiceLine("Hosting", 1, 999)],
            3 => [new PaymentInvoiceLine(" ", 1, 1050)],
            4 => [new PaymentInvoiceLine("Hosting", 0, 1050)],
            _ => [new PaymentInvoiceLine("Hosting", 1.123456m, 1000), new PaymentInvoiceLine("Rest", 1, 1050 - 1123)],
        };

        var lines = SquareOrderLines.For(invoice, "Fallback name", 1050);

        Assert.Equal(new SquareOrderLine("Fallback name", "1", 1050), Assert.Single(lines));
    }

    /// <summary>A fractional quantity whose total is not a whole minor unit never matches the amount.</summary>
    [Fact]
    public void For_FractionalTotal_FallsBackToOneLine()
    {
        var lines = SquareOrderLines.For([new PaymentInvoiceLine("Hours", 0.5m, 101)], "INV-1", 51);

        Assert.Equal(new SquareOrderLine("INV-1", "1", 51), Assert.Single(lines));
    }

    /// <summary>A name longer than Square takes is cut.</summary>
    [Fact]
    public void For_LongName_IsCutToTheLimit()
    {
        var lines = SquareOrderLines.For([new PaymentInvoiceLine(new string('A', 600), 1, 100)], "INV-1", 100);

        Assert.Equal(512, Assert.Single(lines).Name.Length);
    }
}
