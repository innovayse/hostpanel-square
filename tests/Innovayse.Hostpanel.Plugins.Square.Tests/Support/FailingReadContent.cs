using System.Net;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Support;

/// <summary>
/// An HTTP body whose stream breaks when it is read, to stand in for a connection that drops after the headers.
/// </summary>
internal sealed class FailingReadContent : HttpContent
{
    /// <summary>Writes nothing: the body is only ever read through its stream.</summary>
    /// <param name="stream">The stream the body would be written to.</param>
    /// <param name="context">The transport context.</param>
    /// <returns>A completed task.</returns>
    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        return Task.CompletedTask;
    }

    /// <summary>Hands out the stream at once, as a connection does.</summary>
    /// <param name="cancellationToken">Cancellation token of the call.</param>
    /// <returns>A stream whose reads fail.</returns>
    protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult<Stream>(new FailingReadStream());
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
