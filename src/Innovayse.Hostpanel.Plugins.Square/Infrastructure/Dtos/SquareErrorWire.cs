using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>
/// One error of a failed call. Square also writes a category, a free-text <c>detail</c> and the field at fault; only the
/// code is read, because the detail can repeat what was sent.
/// </summary>
/// <param name="Code">The error code, for example <c>NOT_FOUND</c>.</param>
internal sealed record SquareErrorWire([property: JsonPropertyName("code")] string? Code);
