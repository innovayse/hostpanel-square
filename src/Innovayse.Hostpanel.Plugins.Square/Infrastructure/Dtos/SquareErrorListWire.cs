using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The body of a failed call: the list of errors Square found.</summary>
/// <param name="Errors">The errors, the first being the one that decided the status.</param>
internal sealed record SquareErrorListWire(
    [property: JsonPropertyName("errors")] IReadOnlyList<SquareErrorWire>? Errors);
