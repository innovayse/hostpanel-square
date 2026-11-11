using System.Net;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Exceptions;

/// <summary>
/// A call to Square failed: Square refused it, answered with something unreadable, or did not answer. The message
/// names the operation, the HTTP status and Square's error code, and nothing else: no response detail, no credential
/// and no payer data.
/// </summary>
internal sealed class SquareApiException : Exception
{
    /// <summary>The error code Square answers, with HTTP 404, for an object it does not know.</summary>
    private const string NotFoundCode = "NOT_FOUND";

    /// <summary>Initializes the exception.</summary>
    /// <param name="operation">What was being done, one of the <c>SquareOperations</c> names.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/> when there was no usable response.</param>
    /// <param name="code">
    /// Square's error code, already checked for its shape, or <see langword="null"/> when it gave none.
    /// </param>
    /// <param name="innerException">The exception that caused the failure, if any.</param>
    public SquareApiException(string operation, HttpStatusCode? status, string? code, Exception? innerException = null)
        : base(BuildMessage(operation, status, code), innerException)
    {
        Status = status;
        Code = code;
    }

    /// <summary>
    /// Gets the HTTP status, or <see langword="null"/> when there was no usable response (a timeout, a broken
    /// connection or an unreadable body).
    /// </summary>
    public HttpStatusCode? Status { get; }

    /// <summary>Gets Square's error code, or <see langword="null"/>.</summary>
    public string? Code { get; }

    /// <summary>
    /// Gets a value saying Square does not know the object that was asked for: HTTP 404 with the code
    /// <c>NOT_FOUND</c>. A 404 without that code is something else (a wrong address, a gateway in between)
    /// and is not a missing object.
    /// </summary>
    public bool IsNotFound =>
        Status == HttpStatusCode.NotFound && string.Equals(Code, NotFoundCode, StringComparison.Ordinal);

    /// <summary>Builds the message from the parts that are safe to show.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="code">Square's error code, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    private static string BuildMessage(string operation, HttpStatusCode? status, string? code)
    {
        var outcome = status is { } value ? $"HTTP {(int)value}" : "no usable response";
        var name = string.IsNullOrEmpty(code) ? string.Empty : $" {code}";
        return $"Square {operation} failed: {outcome}{name}.";
    }
}
