namespace Innovayse.Hostpanel.Plugins.Square.Tests.Support;

/// <summary>
/// A fake Square that answers every request with an exception, to stand in for a broken connection or a timeout.
/// </summary>
internal sealed class ThrowingHttpMessageHandler : HttpMessageHandler
{
    /// <summary>Builds the exception to throw for a request.</summary>
    private readonly Func<Exception> _failure;

    /// <summary>Initializes the handler.</summary>
    /// <param name="failure">Builds the exception every request throws.</param>
    public ThrowingHttpMessageHandler(Func<Exception> failure)
    {
        _failure = failure;
    }

    /// <summary>Throws instead of answering.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Never returns normally.</returns>
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        throw _failure();
    }
}
