using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>
/// Recognises addresses that belong to Square's checkout of one mode, so a plugin never redirects a payer to a foreign
/// address or to the other environment's.
/// </summary>
internal static class SquareHosts
{
    /// <summary>The sandbox: its short-link host, and the domain of its API and checkout with the subdomains.</summary>
    private static readonly (string[] Hosts, string[] Domains) Sandbox =
        (["sandbox.square.link"], ["squareupsandbox.com"]);

    /// <summary>Production: its short-link host, and the domains of its checkout sites with the subdomains.</summary>
    private static readonly (string[] Hosts, string[] Domains) Production =
        (["square.link"], ["square.site", "squareup.com"]);

    /// <summary>Tells whether an address is an <c>https</c> URL on a host or domain Square uses in the mode.</summary>
    /// <param name="url">The address to check; may be <see langword="null"/>.</param>
    /// <param name="mode">The mode the address must belong to.</param>
    /// <returns><see langword="true"/> when it is a Square https address of the mode and of no other.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static bool IsSquareHttpsUrl(string? url, SquareMode mode)
    {
        var (hosts, domains) = SquareModes.Select(mode, Sandbox, Production);
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && (hosts.Any(host => uri.Host.Equals(host, StringComparison.OrdinalIgnoreCase))
                || domains.Any(domain => IsOnDomain(uri.Host, domain)));
    }

    /// <summary>Tells whether a host is a domain or one of its subdomains.</summary>
    /// <param name="host">The host of the address.</param>
    /// <param name="domain">The domain.</param>
    /// <returns>
    /// <see langword="true"/> for the domain itself or a name below it, and for nothing that merely ends alike.
    /// </returns>
    private static bool IsOnDomain(string host, string domain)
    {
        return host.Equals(domain, StringComparison.OrdinalIgnoreCase)
            || host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);
    }
}
