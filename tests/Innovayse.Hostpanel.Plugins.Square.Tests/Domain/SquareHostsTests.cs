using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>Which addresses the plugin accepts as Square's own checkout page.</summary>
public sealed class SquareHostsTests
{
    /// <summary>An https address on a Square domain of the mode, or a subdomain of it, is accepted.</summary>
    /// <param name="mode">The name of the mode.</param>
    /// <param name="url">The address.</param>
    [Theory]
    [InlineData("Sandbox", "https://sandbox.square.link/u/abc")]
    [InlineData("Sandbox", "https://square.link/u/abc")]
    [InlineData("Sandbox", "https://connect.squareupsandbox.com/v2/checkout?c=1")]
    [InlineData("Production", "https://square.link/u/abc")]
    [InlineData("Production", "https://checkout.square.site/merchant/M1/checkout/C1")]
    [InlineData("Production", "https://connect.squareup.com/v2/checkout?c=1")]
    public void IsSquareHttpsUrl_AcceptsASquareAddressOfTheMode(string mode, string url)
    {
        Assert.True(SquareHosts.IsSquareHttpsUrl(url, Enum.Parse<SquareMode>(mode)));
    }

    /// <summary>A plain http address, a foreign host, a look-alike host, an address of the other environment and no address are refused.</summary>
    /// <param name="mode">The name of the mode.</param>
    /// <param name="url">The address, or <see langword="null"/>.</param>
    [Theory]
    [InlineData("Sandbox", "http://square.link/u/abc")]
    [InlineData("Sandbox", "https://example.com/square.link")]
    [InlineData("Sandbox", "https://square.link.example.com/u/abc")]
    [InlineData("Sandbox", "https://evilsquare.link/u/abc")]
    [InlineData("Sandbox", "https://connect.squareup.com/v2/checkout?c=1")]
    [InlineData("Production", "https://connect.squareupsandbox.com/v2/checkout?c=1")]
    [InlineData("Production", "https://squareup.com.example.com/")]
    [InlineData("Production", "/relative/path")]
    [InlineData("Production", "")]
    [InlineData("Production", null)]
    public void IsSquareHttpsUrl_RefusesAnythingElse(string mode, string? url)
    {
        Assert.False(SquareHosts.IsSquareHttpsUrl(url, Enum.Parse<SquareMode>(mode)));
    }

    /// <summary>A mode that is not defined is an error, never a default.</summary>
    [Fact]
    public void IsSquareHttpsUrl_RefusesAnUndefinedMode()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SquareHosts.IsSquareHttpsUrl("https://square.link/u/abc", (SquareMode)0));
    }
}
