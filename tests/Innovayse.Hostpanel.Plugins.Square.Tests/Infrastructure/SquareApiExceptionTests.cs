using System.Net;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Infrastructure;

/// <summary>
/// The exception of a failed call: what it says for each kind, and when it means that Square does not know an object.
/// </summary>
public sealed class SquareApiExceptionTests
{
    /// <summary>Only a refusal with a 404 that carries the code NOT_FOUND means the object is unknown.</summary>
    /// <param name="status">The HTTP status, or <see langword="null"/> for no response.</param>
    /// <param name="code">The error code.</param>
    /// <param name="expected">Whether the object is unknown.</param>
    [Theory]
    [InlineData(HttpStatusCode.NotFound, "NOT_FOUND", true)]
    [InlineData(HttpStatusCode.NotFound, "not_found", false)]
    [InlineData(HttpStatusCode.NotFound, "SOMETHING_ELSE", false)]
    [InlineData(HttpStatusCode.NotFound, null, false)]
    [InlineData(HttpStatusCode.BadRequest, "NOT_FOUND", false)]
    [InlineData(null, "NOT_FOUND", false)]
    public void IsNotFound_StatusAndCode_NeedsBoth(HttpStatusCode? status, string? code, bool expected)
    {
        var ex = new SquareApiException("get order", SquareFailureKind.Refused, status, code);

        Assert.Equal(expected, ex.IsNotFound);
    }

    /// <summary>A refusal names the operation, the status and the code, and nothing else.</summary>
    [Fact]
    public void Message_Refusal_NamesTheOperationTheStatusAndTheCode()
    {
        var ex = new SquareApiException(
            "get order", SquareFailureKind.Refused, HttpStatusCode.Unauthorized, "UNAUTHORIZED");

        Assert.Equal("Square get order failed: HTTP 401 UNAUTHORIZED.", ex.Message);
    }

    /// <summary>A refusal without a code names the status alone.</summary>
    [Fact]
    public void Message_RefusalWithoutACode_NamesTheStatusAlone()
    {
        var ex = new SquareApiException("get order", SquareFailureKind.Refused, HttpStatusCode.BadRequest);

        Assert.Equal("Square get order failed: HTTP 400.", ex.Message);
    }

    /// <summary>A rate limit and a server fault name the status and the code as a refusal does.</summary>
    /// <param name="kindName">The name of the kind; the enum is internal, so a public test takes its name.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="code">Square's error code, or <see langword="null"/> when it gave none.</param>
    /// <param name="expected">The part of the message after the colon.</param>
    [Theory]
    [InlineData(
        nameof(SquareFailureKind.RateLimited), HttpStatusCode.TooManyRequests, "RATE_LIMITED", "HTTP 429 RATE_LIMITED")]
    [InlineData(
        nameof(SquareFailureKind.ServerError),
        HttpStatusCode.InternalServerError,
        "INTERNAL_SERVER_ERROR",
        "HTTP 500 INTERNAL_SERVER_ERROR")]
    [InlineData(nameof(SquareFailureKind.ServerError), HttpStatusCode.BadGateway, null, "HTTP 502")]
    public void Message_RateLimitOrServerFault_NamesTheStatusAndTheCode(
        string kindName, HttpStatusCode status, string? code, string expected)
    {
        var kind = Enum.Parse<SquareFailureKind>(kindName);

        var ex = new SquareApiException("get order", kind, status, code);

        Assert.Equal(kind, ex.Kind);
        Assert.Equal(status, ex.Status);
        Assert.Equal($"Square get order failed: {expected}.", ex.Message);
    }

    /// <summary>Every kind that is not a refusal says its own cause, and a status or code adds nothing to it.</summary>
    /// <param name="kindName">The name of the kind; the enum is internal, so a public test takes its name.</param>
    /// <param name="expected">The message.</param>
    [Theory]
    [InlineData(nameof(SquareFailureKind.Timeout), "Square create refund failed: timed out.")]
    [InlineData(nameof(SquareFailureKind.Transport), "Square create refund failed: could not reach Square.")]
    [InlineData(nameof(SquareFailureKind.Unreadable), "Square create refund failed: unreadable answer.")]
    [InlineData(nameof(SquareFailureKind.TooLarge), "Square create refund failed: answer over the size limit.")]
    [InlineData(
        nameof(SquareFailureKind.ForeignAddress),
        "Square create refund failed: the address is not Square's own.")]
    [InlineData(nameof(SquareFailureKind.MissingOrderId), "Square create refund failed: the answer names no order.")]
    public void Message_KindThatIsNotARefusal_SaysItsOwnCause(string kindName, string expected)
    {
        var kind = Enum.Parse<SquareFailureKind>(kindName);

        var ex = new SquareApiException("create refund", kind);

        Assert.Equal(kind, ex.Kind);
        Assert.Null(ex.Status);
        Assert.Null(ex.Code);
        Assert.Equal(expected, ex.Message);
    }

    /// <summary>A kind that is not defined is refused, so a new kind cannot go without a message.</summary>
    [Fact]
    public void Constructor_UndefinedKind_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SquareApiException("get order", (SquareFailureKind)0));
    }
}
