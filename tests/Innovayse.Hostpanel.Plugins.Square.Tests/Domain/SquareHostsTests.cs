using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>Which addresses the plugin accepts as Square's own checkout, and in which mode.</summary>
public sealed class SquareHostsTests
{
    /// <summary>A sandbox host, or a name below the sandbox domain, is accepted in the sandbox.</summary>
    /// <param name="url">The address.</param>
    [Theory]
    [InlineData("https://sandbox.square.link/u/abc")]
    [InlineData("https://connect.squareupsandbox.com/v2/checkout?c=1")]
    [InlineData("https://checkout.squareupsandbox.com/v2/checkout?c=1")]
    public void IsSquareHttpsUrl_SandboxAddressInSandboxMode_IsAccepted(string url)
    {
        Assert.True(SquareHosts.IsSquareHttpsUrl(url, SquareMode.Sandbox));
    }

    /// <summary>A production address, a foreign one, a look-alike and plain http are refused in the sandbox.</summary>
    /// <param name="url">The address.</param>
    [Theory]
    [InlineData("https://square.link/u/abc")]
    [InlineData("https://checkout.square.site/merchant/M1/checkout/C1")]
    [InlineData("https://connect.squareup.com/v2/checkout?c=1")]
    [InlineData("http://sandbox.square.link/u/abc")]
    [InlineData("https://example.com/sandbox.square.link")]
    [InlineData("https://sandbox.square.link.example.com/u/abc")]
    [InlineData("https://evilsandbox.square.link/u/abc")]
    [InlineData("https://evilsquareupsandbox.com/v2/checkout")]
    [InlineData("/relative/path")]
    [InlineData("")]
    [InlineData(null)]
    public void IsSquareHttpsUrl_AnythingButASandboxAddressInSandboxMode_IsRefused(string? url)
    {
        Assert.False(SquareHosts.IsSquareHttpsUrl(url, SquareMode.Sandbox));
    }

    /// <summary>A production host, or a name below a production domain, is accepted in production.</summary>
    /// <param name="url">The address.</param>
    [Theory]
    [InlineData("https://square.link/u/abc")]
    [InlineData("https://checkout.square.site/merchant/M1/checkout/C1")]
    [InlineData("https://connect.squareup.com/v2/checkout?c=1")]
    [InlineData("https://squareup.com/pay")]
    public void IsSquareHttpsUrl_ProductionAddressInProductionMode_IsAccepted(string url)
    {
        Assert.True(SquareHosts.IsSquareHttpsUrl(url, SquareMode.Production));
    }

    /// <summary>A sandbox address, a foreign one, a look-alike and plain http are refused in production.</summary>
    /// <param name="url">The address.</param>
    [Theory]
    [InlineData("https://sandbox.square.link/u/abc")]
    [InlineData("https://connect.squareupsandbox.com/v2/checkout?c=1")]
    [InlineData("http://square.link/u/abc")]
    [InlineData("https://example.com/square.link")]
    [InlineData("https://square.link.example.com/u/abc")]
    [InlineData("https://evilsquare.link/u/abc")]
    [InlineData("https://squareup.com.example.com/")]
    [InlineData("/relative/path")]
    [InlineData("")]
    [InlineData(null)]
    public void IsSquareHttpsUrl_AnythingButAProductionAddressInProductionMode_IsRefused(string? url)
    {
        Assert.False(SquareHosts.IsSquareHttpsUrl(url, SquareMode.Production));
    }

    /// <summary>A mode that is not defined is an error, never a default.</summary>
    [Fact]
    public void IsSquareHttpsUrl_UndefinedMode_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SquareHosts.IsSquareHttpsUrl("https://square.link/u/abc", (SquareMode)0));
    }
}
