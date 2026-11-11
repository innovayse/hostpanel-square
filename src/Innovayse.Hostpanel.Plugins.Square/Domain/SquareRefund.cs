using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>A refund as the plugin understands it, free of any wire format.</summary>
/// <param name="Id">The refund id; the reference this plugin hands back to the host.</param>
/// <param name="Status">The refund status word exactly as Square wrote it, for example <c>PENDING</c>.</param>
/// <param name="Reason">
/// The reason the refund was made with, which is the host's refund id; <see langword="null"/> when there is none.
/// </param>
internal sealed record SquareRefund(string? Id, string? Status, string? Reason)
{
    /// <summary>
    /// Gets the parsed status; a word the plugin does not know reads as <see cref="SquareRefundStatus.Unknown"/>.
    /// </summary>
    public SquareRefundStatus Kind => SquareWire.Parse(Status, SquareRefundStatus.Unknown);

    /// <summary>Tells whether the refund moves, or has moved, money back.</summary>
    /// <returns>
    /// <see langword="false"/> for a rejected, failed or unknown refund, which must never be reported as done.
    /// </returns>
    public bool IsAccepted()
    {
        return Kind is SquareRefundStatus.Pending or SquareRefundStatus.Completed;
    }

    /// <summary>
    /// Tells whether this answer is the refund that was asked for and was made for the host's refund id.
    /// </summary>
    /// <param name="requestedId">The refund id that was asked for.</param>
    /// <param name="hostRefundId">The host's refund id.</param>
    /// <returns><see langword="true"/> for an accepted refund with exactly that id and that reason.</returns>
    public bool IsFor(string requestedId, string hostRefundId)
    {
        return IsAccepted()
            && string.Equals(Id, requestedId, StringComparison.Ordinal)
            && string.Equals(Reason, hostRefundId, StringComparison.Ordinal);
    }
}
