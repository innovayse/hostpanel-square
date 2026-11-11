using System.Net;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Infrastructure;

/// <summary>
/// The exception of a failed call: what it says, and when it means that Square does not know an object.
/// </summary>
public sealed class SquareApiExceptionTests
{
    /// <summary>Only a 404 that carries the code NOT_FOUND means the object is unknown.</summary>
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
        Assert.Equal(expected, new SquareApiException("get order", status, code).IsNotFound);
    }

    /// <summary>The message names the operation, the status and the code, and nothing else.</summary>
    [Fact]
    public void Message_StatusAndCode_NamesTheOperationTheStatusAndTheCode()
    {
        var ex = new SquareApiException("get order", HttpStatusCode.TooManyRequests, "RATE_LIMITED");

        Assert.Equal("Square get order failed: HTTP 429 RATE_LIMITED.", ex.Message);
    }

    /// <summary>A failure with no response says so, and a missing code adds nothing.</summary>
    [Fact]
    public void Message_NoResponseAndNoCode_SaysThereWasNoUsableResponse()
    {
        var ex = new SquareApiException("create refund", null, null);

        Assert.Equal("Square create refund failed: no usable response.", ex.Message);
    }

    /// <summary>The inner exception of the cause is kept.</summary>
    [Fact]
    public void Constructor_InnerException_IsKept()
    {
        var inner = new HttpRequestException("reset");

        Assert.Same(inner, new SquareApiException("get order", null, null, inner).InnerException);
    }
}
