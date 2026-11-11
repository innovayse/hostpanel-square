namespace Innovayse.Hostpanel.Plugins.Square.Tests.Support;

/// <summary>
/// An HTTP client factory that remembers the name it was asked for, so a test can prove the gateway asks
/// under its plugin id.
/// </summary>
internal sealed class RecordingHttpClientFactory : IHttpClientFactory
{
    /// <summary>Gets the name of the last client that was asked for, or <see langword="null"/> when none was.</summary>
    public string? RequestedName { get; private set; }

    /// <inheritdoc/>
    public HttpClient CreateClient(string name)
    {
        RequestedName = name;
        return new HttpClient();
    }
}
