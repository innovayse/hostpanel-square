namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>One line of the order a payment link is made for.</summary>
/// <param name="Name">What the line is for, as the payer reads it on the checkout page.</param>
/// <param name="Quantity">The quantity as the decimal text Square takes, at most five decimals, for example <c>1</c> or <c>2.5</c>.</param>
/// <param name="UnitAmountMinor">The price of one unit in minor units of the order currency.</param>
internal sealed record SquareOrderLine(string Name, string Quantity, long UnitAmountMinor);
