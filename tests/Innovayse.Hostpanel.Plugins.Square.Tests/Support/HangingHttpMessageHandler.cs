namespace Innovayse.Hostpanel.Plugins.Square.Tests.Support;

/// <summary>A fake Square that never answers, to stand in for a connection that gives no headers.</summary>
internal sealed class HangingHttpMessageHandler : HttpMessageHandler
{
    /// <summary>Waits until the call is cancelled, as a real connection does.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Never returns normally; ends with the cancellation of the call.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);
        throw new InvalidOperationException("An infinite wait ended without a cancellation.");
    }
}
