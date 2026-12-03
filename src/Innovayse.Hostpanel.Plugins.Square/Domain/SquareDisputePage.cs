namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>One page of the disputes of a location.</summary>
/// <param name="Disputes">The disputes of the page.</param>
/// <param name="Cursor">The cursor of the next page, or <see langword="null"/> on the last page.</param>
internal sealed record SquareDisputePage(IReadOnlyList<SquareDispute> Disputes, string? Cursor);
