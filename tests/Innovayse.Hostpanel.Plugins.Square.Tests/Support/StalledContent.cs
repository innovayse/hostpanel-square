using System.Net;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Support;

/// <summary>An HTTP body that never delivers a byte, to stand in for an answer that stalls after its headers.</summary>
internal sealed class StalledContent : HttpContent
{
    /// <summary>Never completes: the stream is not written and the call that waits for it has to give up.</summary>
    /// <param name="stream">The stream the body would be written to.</param>
    /// <param name="context">The transport context.</param>
    /// <returns>A task that never completes.</returns>
    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        return new TaskCompletionSource().Task;
    }

    /// <summary>Says the length is not known, so nothing is read ahead.</summary>
    /// <param name="length">Always zero.</param>
    /// <returns>Always <see langword="false"/>.</returns>
    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }
}
