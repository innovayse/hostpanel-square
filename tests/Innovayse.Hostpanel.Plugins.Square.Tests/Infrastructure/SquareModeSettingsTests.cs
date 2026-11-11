using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Infrastructure;

/// <summary>What each mode owns: its own host, its own token setting and its own location setting, shared with no other mode.</summary>
public sealed class SquareModeSettingsTests
{
    /// <summary>The two modes use two different hosts, both https, and neither is the other's.</summary>
    [Fact]
    public void BaseAddress_IsOneHostPerMode()
    {
        Assert.Equal("https://connect.squareupsandbox.com", SquareEndpoints.BaseAddress(SquareMode.Sandbox));
        Assert.Equal("https://connect.squareup.com", SquareEndpoints.BaseAddress(SquareMode.Production));
    }

    /// <summary>The two modes use two different token settings and two different location settings.</summary>
    [Fact]
    public void Settings_AreSeparatePerMode()
    {
        Assert.Equal(SquareConfigKeys.SandboxAccessToken, SquareConfigKeys.AccessToken(SquareMode.Sandbox));
        Assert.Equal(SquareConfigKeys.ProductionAccessToken, SquareConfigKeys.AccessToken(SquareMode.Production));
        Assert.Equal(SquareConfigKeys.SandboxLocationId, SquareConfigKeys.LocationId(SquareMode.Sandbox));
        Assert.Equal(SquareConfigKeys.ProductionLocationId, SquareConfigKeys.LocationId(SquareMode.Production));
    }

    /// <summary>A mode that is not defined gets no host and no setting, so nothing is ever sent to a default.</summary>
    [Fact]
    public void AnUndefinedMode_GetsNeitherAHostNorASetting()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SquareEndpoints.BaseAddress((SquareMode)0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SquareConfigKeys.AccessToken((SquareMode)0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SquareConfigKeys.LocationId((SquareMode)0));
    }
}
