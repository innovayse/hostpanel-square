using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>Which refunds count as money moving back, and which refund is the one made for a host refund id.</summary>
public sealed class SquareRefundTests
{
    /// <summary>A pending or completed refund is accepted.</summary>
    /// <param name="status">The status word.</param>
    [Theory]
    [InlineData("PENDING")]
    [InlineData("COMPLETED")]
    public void IsAccepted_PendingOrCompleted_IsTrue(string status)
    {
        Assert.True(new SquareRefund("R1", status, null).IsAccepted());
    }

    /// <summary>A rejected, failed, unknown or missing status is never accepted.</summary>
    /// <param name="status">The status word.</param>
    [Theory]
    [InlineData("REJECTED")]
    [InlineData("FAILED")]
    [InlineData("SOMETHING_NEW")]
    [InlineData("")]
    [InlineData(null)]
    public void IsAccepted_AnythingElse_IsFalse(string? status)
    {
        Assert.False(new SquareRefund("R1", status, null).IsAccepted());
    }

    /// <summary>The refund is the one made for the host refund id only when id, reason and status all match.</summary>
    [Fact]
    public void IsFor_IdReasonAndStatusMatch_IsTrue()
    {
        Assert.True(new SquareRefund("R1", "COMPLETED", "host-1").IsFor("R1", "host-1"));
    }

    /// <summary>Another id, another reason, no reason or a refund that did not happen is not the one.</summary>
    [Fact]
    public void IsFor_AnythingDiffers_IsFalse()
    {
        Assert.False(new SquareRefund("R2", "COMPLETED", "host-1").IsFor("R1", "host-1"));
        Assert.False(new SquareRefund("R1", "COMPLETED", "host-2").IsFor("R1", "host-1"));
        Assert.False(new SquareRefund("R1", "COMPLETED", null).IsFor("R1", "host-1"));
        Assert.False(new SquareRefund("R1", "FAILED", "host-1").IsFor("R1", "host-1"));
    }
}
