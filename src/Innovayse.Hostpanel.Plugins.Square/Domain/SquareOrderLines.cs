using System.Globalization;
using Hostpanel.Sdk.Plugins.Payment;

namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>
/// Decides the lines of the order a payment link is made for: the invoice lines when they add up to the amount the
/// payer is asked for, otherwise one line for the whole amount, so the page never shows lines that do not match the
/// total.
/// </summary>
internal static class SquareOrderLines
{
    /// <summary>The longest name of a line Square takes, in UTF-16 characters.</summary>
    private const int NameMaxLength = 512;

    /// <summary>The most lines one order holds at Square.</summary>
    private const int MaxLines = 500;

    /// <summary>The most decimals Square takes in a quantity.</summary>
    private const int MaxQuantityDecimals = 5;

    /// <summary>The format that writes a quantity with no trailing zeros and no more than five decimals.</summary>
    private const string QuantityFormat = "0.#####";

    /// <summary>Builds the lines of an order.</summary>
    /// <param name="invoiceLines">The lines of the invoice the host sent, or <see langword="null"/> when it sent none.</param>
    /// <param name="fallbackName">The name of the one line used when the invoice lines cannot be used.</param>
    /// <param name="amountMinor">The amount the payer is asked for, in minor units; above zero.</param>
    /// <returns>At least one line; their total is exactly <paramref name="amountMinor"/>.</returns>
    public static IReadOnlyList<SquareOrderLine> For(
        IReadOnlyList<PaymentInvoiceLine>? invoiceLines, string fallbackName, long amountMinor)
    {
        return FromInvoice(invoiceLines, amountMinor)
            ?? [new SquareOrderLine(SquareText.Limit(fallbackName, NameMaxLength), "1", amountMinor)];
    }

    /// <summary>Turns the invoice lines into order lines when every one is usable and they add up to the amount.</summary>
    /// <param name="invoiceLines">The invoice lines, or <see langword="null"/>.</param>
    /// <param name="amountMinor">The amount the lines must add up to.</param>
    /// <returns>The lines, or <see langword="null"/> when they cannot be used as they are.</returns>
    private static List<SquareOrderLine>? FromInvoice(IReadOnlyList<PaymentInvoiceLine>? invoiceLines, long amountMinor)
    {
        if (invoiceLines is null || invoiceLines.Count is 0 or > MaxLines)
        {
            return null;
        }

        var lines = new List<SquareOrderLine>(invoiceLines.Count);
        decimal total = 0;
        foreach (var line in invoiceLines)
        {
            if (line is null
                || string.IsNullOrWhiteSpace(line.Description)
                || line.UnitAmountMinor <= 0
                || !HasSupportedQuantity(line.Quantity))
            {
                return null;
            }

            total += line.Quantity * line.UnitAmountMinor;
            lines.Add(new SquareOrderLine(
                SquareText.Limit(line.Description.Trim(), NameMaxLength),
                line.Quantity.ToString(QuantityFormat, CultureInfo.InvariantCulture),
                line.UnitAmountMinor));
        }

        // The sum is compared as a decimal, so a fractional quantity whose total is not a whole minor unit never matches.
        return total == amountMinor ? lines : null;
    }

    /// <summary>Tells whether a quantity is above zero and has no more decimals than Square takes.</summary>
    /// <param name="quantity">The quantity.</param>
    /// <returns><see langword="true"/> when Square takes it as it is.</returns>
    private static bool HasSupportedQuantity(decimal quantity)
    {
        return quantity > 0 && decimal.Round(quantity, MaxQuantityDecimals) == quantity;
    }
}
