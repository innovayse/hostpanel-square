using System.Net;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Support;

/// <summary>
/// A fake Square that answers every request with a success status and the body it was given, to stand in for a body
/// that stalls or has no announced length.
/// </summary>
internal sealed class ContentHttpMessageHandler : HttpMessageHandler
{
    /// <summary>The body every response carries.</summary>
    private readonly HttpContent _content;

    /// <summary>Initializes the handler.</summary>
    /// <param name="content">The body every response carries.</param>
    public ContentHttpMessageHandler(HttpContent content)
    {
        _content = content;
    }

    /// <summary>Answers the headers at once, with the body this handler holds.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A success response whose body is the one this handler holds.</returns>
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = _content });
    }
}
