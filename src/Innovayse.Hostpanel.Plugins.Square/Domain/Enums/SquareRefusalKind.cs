namespace Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

/// <summary>
/// Why the plugin refused to act on what it was asked to do or on what Square said, without making a call that failed.
/// The caller and the tests decide by the kind, never by the text of a message. Values start at 1; a number is never
/// reused for another kind.
/// </summary>
internal enum SquareRefusalKind
{
    /// <summary>A setting the plugin cannot work without is empty.</summary>
    SettingMissing = 1,

    /// <summary>The mode setting holds something other than a mode name.</summary>
    ModeSettingInvalid = 2,

    /// <summary>An access token setting holds a token that cannot be sent as a header.</summary>
    AccessTokenInvalid = 3,

    /// <summary>The currency setting names a currency the plugin does not charge in.</summary>
    UnsupportedCurrency = 4,

    /// <summary>The order exists in the other mode than the one the plugin is set to.</summary>
    ModeMismatch = 5,

    /// <summary>The order is not proven paid, so it cannot be refunded.</summary>
    OrderNotPaid = 6,

    /// <summary>The refunded total of the payment cannot be read, so a retry looks like a new refund.</summary>
    RefundedTotalUnreadable = 7,

    /// <summary>The refunded total says the refund was made already, but no refund carries its id.</summary>
    RefundNotFound = 8,

    /// <summary>Square did not accept the refund: it rejected it, it failed, or its status is not understood.</summary>
    RefundNotAccepted = 9,

    /// <summary>Square accepted the refund but named no refund id, so it cannot be confirmed.</summary>
    RefundWithoutId = 10,

    /// <summary>Square did not cancel the order it was asked to cancel.</summary>
    CancelNotAccepted = 11,

    /// <summary>A setting that holds an e-mail address holds something that cannot be sent as one.</summary>
    EmailSettingInvalid = 12,

    /// <summary>A setting that holds a true or false choice holds something else.</summary>
    FlagSettingInvalid = 13,

    /// <summary>The order was paid with several payments, which are not refunded one by one through a single refund.</summary>
    RefundNeedsOnePayment = 14,
}
