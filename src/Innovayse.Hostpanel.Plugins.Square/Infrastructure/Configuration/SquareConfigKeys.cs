using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Configuration;

/// <summary>The setting keys of this plugin, exactly as <c>plugin.json</c> declares them.</summary>
internal static class SquareConfigKeys
{
    /// <summary>The mode, <c>sandbox</c> or <c>production</c>.</summary>
    public const string Mode = "mode";

    /// <summary>The alphabetic ISO 4217 currency the plugin charges in.</summary>
    public const string Currency = "currency";

    /// <summary>The Square sandbox access token, used in sandbox mode; stored encrypted by the host.</summary>
    public const string SandboxAccessToken = "sandbox_access_token";

    /// <summary>The Square production access token, used in production mode; stored encrypted by the host.</summary>
    public const string ProductionAccessToken = "production_access_token";

    /// <summary>The id of the sandbox location payments are taken at.</summary>
    public const string SandboxLocationId = "sandbox_location_id";

    /// <summary>The id of the production location payments are taken at.</summary>
    public const string ProductionLocationId = "production_location_id";

    /// <summary>Gets the setting key that holds the access token of a mode.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The setting key.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static string AccessToken(SquareMode mode)
    {
        return mode switch
        {
            SquareMode.Sandbox => SandboxAccessToken,
            SquareMode.Production => ProductionAccessToken,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown Square mode."),
        };
    }

    /// <summary>Gets the setting key that holds the location id of a mode.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The setting key.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static string LocationId(SquareMode mode)
    {
        return mode switch
        {
            SquareMode.Sandbox => SandboxLocationId,
            SquareMode.Production => ProductionLocationId,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown Square mode."),
        };
    }
}
