using System.Net;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Support;

/// <summary>
/// An HTTP body that never delivers a byte, to stand in for an answer that stalls after its headers. The wait ends only
/// with the cancellation of the read, as the read of a real connection does.
/// </summary>
internal sealed class StalledContent : HttpContent
{
    /// <summary>Gets a value saying the response that holds this body was disposed.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>Waits for the cancellation of the read and writes nothing.</summary>
    /// <param name="stream">The stream the body would be written to.</param>
    /// <param name="context">The transport context.</param>
    /// <returns>A task that never completes.</returns>
    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        return SerializeToStreamAsync(stream, context, CancellationToken.None);
    }

    /// <summary>Waits for the cancellation of the read and writes nothing.</summary>
    /// <param name="stream">The stream the body would be written to.</param>
    /// <param name="context">The transport context.</param>
    /// <param name="cancellationToken">Cancellation token of the read.</param>
    /// <returns>A task that ends with the cancellation of the read.</returns>
    protected override Task SerializeToStreamAsync(
        Stream stream, TransportContext? context, CancellationToken cancellationToken)
    {
        return Task.Delay(Timeout.Infinite, cancellationToken);
    }

    /// <summary>Says the length is not known, so nothing is read ahead.</summary>
    /// <param name="length">Always zero.</param>
    /// <returns>Always <see langword="false"/>.</returns>
    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }

    /// <summary>Records that the response was disposed.</summary>
    /// <param name="disposing">Whether the call comes from <c>Dispose</c>.</param>
    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        base.Dispose(disposing);
    }
}
