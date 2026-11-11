using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>Which refund statuses count as money moving back.</summary>
public sealed class SquareRefundStatusTests
{
    /// <summary>A pending or completed refund is accepted.</summary>
    /// <param name="status">The status word.</param>
    [Theory]
    [InlineData("PENDING")]
    [InlineData("COMPLETED")]
    public void IsAccepted_IsTrueForARefundThatMovesMoneyBack(string status)
    {
        Assert.True(new SquareRefund("R1", status).IsAccepted());
    }

    /// <summary>A rejected, failed, unknown or missing status is never accepted.</summary>
    /// <param name="status">The status word.</param>
    [Theory]
    [InlineData("REJECTED")]
    [InlineData("FAILED")]
    [InlineData("SOMETHING_NEW")]
    [InlineData("")]
    [InlineData(null)]
    public void IsAccepted_IsFalseForEverythingElse(string? status)
    {
        Assert.False(new SquareRefund("R1", status).IsAccepted());
    }
}
