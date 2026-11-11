using System.Net;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Support;

/// <summary>
/// An HTTP body that does not announce its length and is written in pieces, like a chunked answer, so the bound on an
/// answer is met while it is read and not from a header.
/// </summary>
internal sealed class UnknownLengthContent : HttpContent
{
    /// <summary>The size of the pieces the body is written in.</summary>
    private const int PieceBytes = 4096;

    /// <summary>The bytes of the body.</summary>
    private readonly byte[] _bytes;

    /// <summary>Initializes the body.</summary>
    /// <param name="text">The text of the body, written as UTF-8.</param>
    public UnknownLengthContent(string text)
    {
        _bytes = Encoding.UTF8.GetBytes(text);
    }

    /// <summary>Writes the body piece by piece.</summary>
    /// <param name="stream">The stream the body is written to.</param>
    /// <param name="context">The transport context.</param>
    /// <returns>A task that completes when the body is written.</returns>
    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        for (var offset = 0; offset < _bytes.Length; offset += PieceBytes)
        {
            await stream.WriteAsync(_bytes.AsMemory(offset, Math.Min(PieceBytes, _bytes.Length - offset)));
        }
    }

    /// <summary>Says the length is not known.</summary>
    /// <param name="length">Always zero.</param>
    /// <returns>Always <see langword="false"/>.</returns>
    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }
}
