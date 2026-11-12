using System.Net;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Support;

/// <summary>
/// An HTTP body that never delivers a byte, to stand in for an answer that stalls after its headers. Like the body of a
/// real connection it hands out its stream at once; the stall is in reading that stream, which ends only with the
/// cancellation of the read.
/// </summary>
internal sealed class StalledContent : HttpContent
{
    /// <summary>Gets a value saying the response that holds this body was disposed.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>Never completes: nothing is written.</summary>
    /// <param name="stream">The stream the body would be written to.</param>
    /// <param name="context">The transport context.</param>
    /// <returns>A task that never completes.</returns>
    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        return Task.Delay(Timeout.Infinite);
    }

    /// <summary>Hands out the stream at once, without buffering the body, as a connection does.</summary>
    /// <param name="cancellationToken">Cancellation token of the call.</param>
    /// <returns>A stream whose reads stall.</returns>
    protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult<Stream>(new StalledStream());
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
