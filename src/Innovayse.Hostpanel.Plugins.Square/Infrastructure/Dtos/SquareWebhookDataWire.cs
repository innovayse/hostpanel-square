using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The <c>data</c> member of a webhook notification.</summary>
/// <param name="Object">The object the event is about.</param>
internal sealed record SquareWebhookDataWire(
    [property: JsonPropertyName("object")] SquareWebhookObjectWire? Object);
