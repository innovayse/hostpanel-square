namespace Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

/// <summary>
/// Why a call to Square failed. Each kind has its own message and its own warning in the log, so a reader never has to
/// guess a cause from a missing status. Values start at 1; 0 is not a kind.
/// </summary>
internal enum SquareFailureKind
{
    /// <summary>Square answered with a failure status other than a rate limit or a server fault.</summary>
    Refused = 1,

    /// <summary>Square did not answer in time, headers and body together.</summary>
    Timeout = 2,

    /// <summary>The connection to Square could not be made or broke before the answer was whole.</summary>
    Transport = 3,

    /// <summary>Square answered with success but the body is not the JSON the call promises.</summary>
    Unreadable = 4,

    /// <summary>The answer is longer than the bound this plugin reads; no real answer reaches it.</summary>
    TooLarge = 5,

    /// <summary>
    /// An address is not Square's own: the checkout address of a new payment link is missing or is not a Square address
    /// of the mode, or an answer came from a host other than the one that was called.
    /// </summary>
    ForeignAddress = 6,

    /// <summary>The answer to a new payment link names no order, so the payment could not be found again.</summary>
    MissingOrderId = 7,

    /// <summary>Square answered HTTP 429: too many calls.</summary>
    RateLimited = 8,

    /// <summary>Square answered with an HTTP 5xx status: a fault on its side.</summary>
    ServerError = 9,
}
