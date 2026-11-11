using System.Net;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Support;

/// <summary>A fake Square that answers every request with a success status and a body that never arrives.</summary>
internal sealed class StalledBodyHttpMessageHandler : HttpMessageHandler
{
    /// <summary>Answers the headers at once and stalls the body.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A response whose body is a <see cref="StalledContent"/>.</returns>
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StalledContent() });
    }
}
