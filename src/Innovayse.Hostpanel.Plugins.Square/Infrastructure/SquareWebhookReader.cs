using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Square.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure;

/// <summary>Reads the JSON body of a Square webhook notification into the plugin's own event.</summary>
internal sealed class SquareWebhookReader : ISquareWebhookReader
{
    /// <summary>The options a body is read with; the wire records name every member.</summary>
    private static readonly JsonSerializerOptions JsonOptions = new();

    /// <inheritdoc/>
    public SquareWebhookEvent? Read(ReadOnlySpan<byte> body)
    {
        try
        {
            return JsonSerializer.Deserialize<SquareWebhookWire>(body, JsonOptions)?.ToDomain();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
