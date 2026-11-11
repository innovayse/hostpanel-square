using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>A refund as the plugin understands it, free of any wire format.</summary>
/// <param name="Id">The refund id; the reference this plugin hands back to the host.</param>
/// <param name="Status">The refund status word exactly as Square wrote it, for example <c>PENDING</c>.</param>
internal sealed record SquareRefund(string? Id, string? Status)
{
    /// <summary>Gets the parsed status; every word the plugin does not know reads as <see cref="SquareRefundStatus.Unknown"/>.</summary>
    public SquareRefundStatus Kind => SquareWire.Parse(Status, SquareRefundStatus.Unknown);

    /// <summary>Tells whether the refund moves, or has moved, money back.</summary>
    /// <returns><see langword="false"/> for a rejected, failed or unknown refund, which must never be reported as done.</returns>
    public bool IsAccepted()
    {
        return Kind is SquareRefundStatus.Pending or SquareRefundStatus.Completed;
    }
}
