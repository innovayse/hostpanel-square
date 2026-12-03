using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>When a dispute counts as a payment taken back.</summary>
public sealed class SquareDisputeTests
{
    /// <summary>A lost or accepted dispute of the payment took it back.</summary>
    /// <param name="state">The state word.</param>
    [Theory]
    [InlineData("LOST")]
    [InlineData("ACCEPTED")]
    public void TookBack_LostOrAcceptedDisputeOfThePayment_IsTrue(string state)
    {
        Assert.True(new SquareDispute("P1", state).TookBack("P1"));
    }

    /// <summary>An open or won dispute, an unknown state or another payment did not take it back.</summary>
    /// <param name="state">The state word.</param>
    /// <param name="paymentId">The payment the dispute names.</param>
    [Theory]
    [InlineData("WON", "P1")]
    [InlineData("EVIDENCE_REQUIRED", "P1")]
    [InlineData("SOMETHING_NEW", "P1")]
    [InlineData(null, "P1")]
    [InlineData("LOST", "P2")]
    [InlineData("LOST", null)]
    public void TookBack_OtherwiseIsFalse(string? state, string? paymentId)
    {
        Assert.False(new SquareDispute(paymentId, state).TookBack("P1"));
    }

    /// <summary>The state words the plugin acts on are read, every other word is the other state.</summary>
    [Fact]
    public void Kind_StateWords_AreRead()
    {
        Assert.Equal(SquareDisputeState.Lost, new SquareDispute("P1", "LOST").Kind);
        Assert.Equal(SquareDisputeState.Accepted, new SquareDispute("P1", "ACCEPTED").Kind);
        Assert.Equal(SquareDisputeState.Other, new SquareDispute("P1", "won").Kind);
    }
}
