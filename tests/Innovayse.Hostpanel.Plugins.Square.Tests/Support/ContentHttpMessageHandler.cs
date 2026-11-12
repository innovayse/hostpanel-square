using System.Net;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Support;

/// <summary>
/// A fake Square that answers every request with a success status and the body it was given, to stand in for a body
/// that stalls, breaks or has no announced length, and optionally for an answer served from another address.
/// </summary>
internal sealed class ContentHttpMessageHandler : HttpMessageHandler
{
    /// <summary>The body every response carries.</summary>
    private readonly HttpContent _content;

    /// <summary>The address the answer claims to come from, or <see langword="null"/> for the one requested.</summary>
    private readonly Uri? _servedFrom;

    /// <summary>Initializes the handler.</summary>
    /// <param name="content">The body every response carries.</param>
    /// <param name="servedFrom">
    /// The address the answer claims to come from, as after a redirect; <see langword="null"/> for the address that was
    /// requested.
    /// </param>
    public ContentHttpMessageHandler(HttpContent content, Uri? servedFrom = null)
    {
        _content = content;
        _servedFrom = servedFrom;
    }

    /// <summary>Answers the headers at once, with the body this handler holds.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A success response whose body is the one this handler holds.</returns>
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var origin = _servedFrom is null ? request : new HttpRequestMessage(request.Method, _servedFrom);
        return Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = _content, RequestMessage = origin });
    }
}
