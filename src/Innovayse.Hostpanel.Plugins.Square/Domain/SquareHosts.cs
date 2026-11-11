using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>Recognises addresses that belong to Square, so a plugin never redirects a payer to a foreign one.</summary>
internal static class SquareHosts
{
    /// <summary>The registrable domains a sandbox checkout address lives under.</summary>
    private static readonly string[] SandboxDomains = ["square.link", "squareupsandbox.com"];

    /// <summary>The registrable domains a production checkout address lives under.</summary>
    private static readonly string[] ProductionDomains = ["square.link", "square.site", "squareup.com"];

    /// <summary>Tells whether an address is an <c>https</c> URL on a Square domain of the mode, or one of its subdomains.</summary>
    /// <param name="url">The address to check; may be <see langword="null"/>.</param>
    /// <param name="mode">The mode the address must belong to.</param>
    /// <returns><see langword="true"/> when it is a Square https address of the mode.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static bool IsSquareHttpsUrl(string? url, SquareMode mode)
    {
        var domains = mode switch
        {
            SquareMode.Sandbox => SandboxDomains,
            SquareMode.Production => ProductionDomains,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown Square mode."),
        };

        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && domains.Any(domain => uri.Host.Equals(domain, StringComparison.OrdinalIgnoreCase)
                || uri.Host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase));
    }
}
