namespace Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

/// <summary>
/// The status of a refund as the Refunds API reports it. Read with <see cref="SquareWire.Parse{TEnum}"/>. Values
/// start at 1.
/// </summary>
internal enum SquareRefundStatus
{
    /// <summary>A status this plugin does not know; treated as a failed refund.</summary>
    Unknown = 1,

    /// <summary>The refund was accepted and is being processed; money will move back.</summary>
    Pending = 2,

    /// <summary>The refund was paid out to the payer.</summary>
    Completed = 3,

    /// <summary>Square refused the refund.</summary>
    Rejected = 4,

    /// <summary>The refund failed after it was accepted.</summary>
    Failed = 5,
}
