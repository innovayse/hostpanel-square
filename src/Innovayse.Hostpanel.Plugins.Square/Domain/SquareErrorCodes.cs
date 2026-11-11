namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>Checks the shape of an error code before it enters a message or a log line.</summary>
internal static class SquareErrorCodes
{
    /// <summary>The longest error code Square writes; anything longer is not one.</summary>
    private const int MaxLength = 64;

    /// <summary>
    /// Keeps an error code only when it has the shape Square gives them: capitals, digits, underscores.
    /// </summary>
    /// <param name="code">The code as the answer carried it; may be <see langword="null"/>.</param>
    /// <returns>
    /// The code, or <see langword="null"/> when it is missing or is free text that must not be repeated.
    /// </returns>
    public static string? Normalize(string? code)
    {
        var wellFormed = !string.IsNullOrEmpty(code)
            && code.Length <= MaxLength
            && code.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c == '_');
        return wellFormed ? code : null;
    }
}
