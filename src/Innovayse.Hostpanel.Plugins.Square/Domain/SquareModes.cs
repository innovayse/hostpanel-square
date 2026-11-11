using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>
/// The one home of everything that depends on the mode: the choice between a sandbox value and a production value, the
/// name the <c>mode</c> setting writes, and its reading. Square keeps the two environments apart, so no caller decides
/// between them on its own.
/// </summary>
internal static class SquareModes
{
    /// <summary>The setting value, and the name, of the sandbox.</summary>
    private const string SandboxName = "sandbox";

    /// <summary>The setting value, and the name, of production.</summary>
    private const string ProductionName = "production";

    /// <summary>The message of the error every mode switch raises for a value that is not a mode.</summary>
    private const string UnknownModeMessage = "Unknown Square mode.";

    /// <summary>Chooses the value that belongs to a mode.</summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="mode">The mode.</param>
    /// <param name="sandbox">The value of the sandbox.</param>
    /// <param name="production">The value of production.</param>
    /// <returns>The value of the mode.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static T Select<T>(SquareMode mode, T sandbox, T production)
    {
        return mode switch
        {
            SquareMode.Sandbox => sandbox,
            SquareMode.Production => production,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, UnknownModeMessage),
        };
    }

    /// <summary>Gets the name of a mode as the <c>mode</c> setting writes it.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The name.</returns>
    public static string Name(SquareMode mode)
    {
        return Select(mode, SandboxName, ProductionName);
    }

    /// <summary>Gets the other mode: production for the sandbox and the sandbox for production.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The other mode.</returns>
    public static SquareMode Other(SquareMode mode)
    {
        return Select(mode, SquareMode.Production, SquareMode.Sandbox);
    }

    /// <summary>
    /// Reads the <c>mode</c> setting; an empty one means the sandbox, so a half-configured plugin moves no real money.
    /// </summary>
    /// <param name="setting">The setting value; may be <see langword="null"/>.</param>
    /// <returns>
    /// The mode, or <see langword="null"/> when the value is neither <c>sandbox</c> nor <c>production</c>.
    /// </returns>
    public static SquareMode? FromSetting(string? setting)
    {
        var value = setting?.Trim();
        if (string.IsNullOrEmpty(value) || string.Equals(value, SandboxName, StringComparison.OrdinalIgnoreCase))
        {
            return SquareMode.Sandbox;
        }

        return string.Equals(value, ProductionName, StringComparison.OrdinalIgnoreCase) ? SquareMode.Production : null;
    }

    /// <summary>Builds the sentence that tells which values the <c>mode</c> setting takes.</summary>
    /// <returns>The sentence.</returns>
    public static string ExpectedValues()
    {
        return $"'{SandboxName}' or '{ProductionName}'";
    }
}
