using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Application.Interfaces;

/// <summary>
/// Reads the body of a Square webhook notification. The application layer depends on this port, never on the wire
/// format.
/// </summary>
internal interface ISquareWebhookReader
{
    /// <summary>Reads the event of a notification.</summary>
    /// <param name="body">The raw request body.</param>
    /// <returns>The event, or <see langword="null"/> when the body is not a notification.</returns>
    SquareWebhookEvent? Read(ReadOnlySpan<byte> body);
}
