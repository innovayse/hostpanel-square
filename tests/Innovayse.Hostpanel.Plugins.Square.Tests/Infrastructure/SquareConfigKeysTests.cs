using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Infrastructure;

/// <summary>
/// What each mode owns: its own token setting and its own location setting, shared with no other mode.
/// </summary>
public sealed class SquareConfigKeysTests
{
    /// <summary>The two modes use two different token settings and two different location settings.</summary>
    [Fact]
    public void AccessTokenAndLocationId_DefinedModes_AreSeparatePerMode()
    {
        Assert.Equal(SquareConfigKeys.SandboxAccessToken, SquareConfigKeys.AccessToken(SquareMode.Sandbox));
        Assert.Equal(SquareConfigKeys.ProductionAccessToken, SquareConfigKeys.AccessToken(SquareMode.Production));
        Assert.Equal(SquareConfigKeys.SandboxLocationId, SquareConfigKeys.LocationId(SquareMode.Sandbox));
        Assert.Equal(SquareConfigKeys.ProductionLocationId, SquareConfigKeys.LocationId(SquareMode.Production));
        Assert.Equal(
            SquareConfigKeys.SandboxWebhookSignatureKey, SquareConfigKeys.WebhookSignatureKey(SquareMode.Sandbox));
        Assert.Equal(
            SquareConfigKeys.ProductionWebhookSignatureKey, SquareConfigKeys.WebhookSignatureKey(SquareMode.Production));
        Assert.Equal(
            SquareConfigKeys.SandboxWebhookNotificationUrl, SquareConfigKeys.WebhookNotificationUrl(SquareMode.Sandbox));
        Assert.Equal(
            SquareConfigKeys.ProductionWebhookNotificationUrl,
            SquareConfigKeys.WebhookNotificationUrl(SquareMode.Production));
    }

    /// <summary>A mode that is not defined gets no setting.</summary>
    [Fact]
    public void AccessTokenAndLocationId_UndefinedMode_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SquareConfigKeys.AccessToken((SquareMode)0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SquareConfigKeys.LocationId((SquareMode)0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SquareConfigKeys.WebhookSignatureKey((SquareMode)0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SquareConfigKeys.WebhookNotificationUrl((SquareMode)0));
    }
}
