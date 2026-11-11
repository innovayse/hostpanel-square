using System.Net;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Exceptions;

/// <summary>
/// A call to Square failed: Square refused it, answered with something unreadable or too long, did not answer, or named
/// a checkout page that is not its own. The message names the operation and the kind of failure, plus the HTTP status
/// and Square's error code when it refused, and nothing else: no response detail, no credential and no payer data.
/// </summary>
internal sealed class SquareApiException : Exception
{
    /// <summary>The error code Square answers, with HTTP 404, for an object it does not know.</summary>
    private const string NotFoundCode = "NOT_FOUND";

    /// <summary>Initializes the exception.</summary>
    /// <param name="operation">What was being done, one of the <c>SquareOperations</c> names.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="status">The HTTP status of a refusal, or <see langword="null"/> when there was none.</param>
    /// <param name="code">
    /// Square's error code, already checked for its shape, or <see langword="null"/> when it gave none.
    /// </param>
    /// <param name="innerException">The exception that caused the failure, if any.</param>
    public SquareApiException(
        string operation,
        SquareFailureKind kind,
        HttpStatusCode? status = null,
        string? code = null,
        Exception? innerException = null)
        : base(BuildMessage(operation, kind, status, code), innerException)
    {
        Kind = kind;
        Status = status;
        Code = code;
    }

    /// <summary>Gets why the call failed.</summary>
    public SquareFailureKind Kind { get; }

    /// <summary>
    /// Gets the HTTP status of a refusal, or <see langword="null"/> for every other kind: there was no usable response,
    /// or the response was not a refusal.
    /// </summary>
    public HttpStatusCode? Status { get; }

    /// <summary>Gets Square's error code, or <see langword="null"/>.</summary>
    public string? Code { get; }

    /// <summary>
    /// Gets a value saying Square does not know the object that was asked for: HTTP 404 with the code <c>NOT_FOUND</c>.
    /// A 404 without that code is something else (a wrong address, a gateway in between) and is not a missing object.
    /// </summary>
    public bool IsNotFound =>
        Status == HttpStatusCode.NotFound && string.Equals(Code, NotFoundCode, StringComparison.Ordinal);

    /// <summary>Builds the message from the parts that are safe to show.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="status">The HTTP status of a refusal, or <see langword="null"/>.</param>
    /// <param name="code">Square's error code, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined kind.</exception>
    private static string BuildMessage(string operation, SquareFailureKind kind, HttpStatusCode? status, string? code)
    {
        var outcome = kind switch
        {
            SquareFailureKind.Refused => RefusalOutcome(status, code),
            SquareFailureKind.Timeout => "timed out",
            SquareFailureKind.Transport => "could not reach Square",
            SquareFailureKind.Unreadable => "unreadable answer",
            SquareFailureKind.TooLarge => "answer over the size limit",
            SquareFailureKind.ForeignAddress => "the checkout address is not Square's own",
            SquareFailureKind.MissingOrderId => "the answer names no order",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a failure kind."),
        };
        return $"Square {operation} failed: {outcome}.";
    }

    /// <summary>Builds the part of a refusal message that names the status and the code.</summary>
    /// <param name="status">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="code">Square's error code, or <see langword="null"/>.</param>
    /// <returns>For example <c>HTTP 401 UNAUTHORIZED</c>; the code is left out when Square gave none.</returns>
    private static string RefusalOutcome(HttpStatusCode? status, string? code)
    {
        var http = status is { } value ? $"HTTP {(int)value}" : "no status";
        return string.IsNullOrEmpty(code) ? http : $"{http} {code}";
    }
}
