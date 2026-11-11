namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>Reads Square's upper-case status words into this plugin's enums.</summary>
internal static class SquareWire
{
    /// <summary>
    /// Reads a status word such as <c>COMPLETED</c> into the enum member named <c>Completed</c>. Only the exact
    /// upper case word counts: another case, a list such as <c>COMPLETED, FAILED</c>, a number, an empty word and a
    /// word that names no member all answer <paramref name="unknown"/>, so a status Square adds later never
    /// throws and never counts as success.
    /// </summary>
    /// <typeparam name="TEnum">The status enum.</typeparam>
    /// <param name="raw">The status word as Square sent it; may be <see langword="null"/>.</param>
    /// <param name="unknown">The member to answer for a word that is not understood.</param>
    /// <returns>The member that names the word, or <paramref name="unknown"/>.</returns>
    public static TEnum Parse<TEnum>(string? raw, TEnum unknown)
        where TEnum : struct, Enum
    {
        foreach (var member in Enum.GetValues<TEnum>())
        {
            if (string.Equals(raw, member.ToString().ToUpperInvariant(), StringComparison.Ordinal))
            {
                return member;
            }
        }

        return unknown;
    }
}
