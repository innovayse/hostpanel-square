using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>What a location says: whether it is active, its currency and whether it takes card payments.</summary>
public sealed class SquareLocationTests
{
    /// <summary>The dollar.</summary>
    private static readonly SquareCurrency Dollar = new("USD", "840");

    /// <summary>Only the exact word ACTIVE reads as an active location.</summary>
    /// <param name="status">The status word.</param>
    /// <param name="expected">The name of the status it reads as.</param>
    [Theory]
    [InlineData("ACTIVE", nameof(SquareLocationStatus.Active))]
    [InlineData("INACTIVE", nameof(SquareLocationStatus.Unknown))]
    [InlineData("active", nameof(SquareLocationStatus.Unknown))]
    [InlineData(null, nameof(SquareLocationStatus.Unknown))]
    public void Kind_StatusWord_ReadsByTheExactWord(string? status, string expected)
    {
        Assert.Equal(Enum.Parse<SquareLocationStatus>(expected), new SquareLocation("L1", status, "USD", []).Kind);
    }

    /// <summary>The answer is for the location asked about only when it carries exactly that id.</summary>
    [Fact]
    public void IsFor_TheId_MustMatchExactly()
    {
        var location = new SquareLocation("L1", "ACTIVE", "USD", []);

        Assert.True(location.IsFor("L1"));
        Assert.False(location.IsFor("l1"));
        Assert.False(new SquareLocation(null, "ACTIVE", "USD", []).IsFor("L1"));
    }

    /// <summary>The location charges in a currency only when it reports exactly that code.</summary>
    [Fact]
    public void Charges_TheCurrency_MustMatchExactly()
    {
        Assert.True(new SquareLocation("L1", "ACTIVE", "USD", []).Charges(Dollar));
        Assert.False(new SquareLocation("L1", "ACTIVE", "EUR", []).Charges(Dollar));
        Assert.False(new SquareLocation("L1", "ACTIVE", "usd", []).Charges(Dollar));
        Assert.False(new SquareLocation("L1", "ACTIVE", null, []).Charges(Dollar));
    }

    /// <summary>The location takes cards only when it lists card processing by its exact word.</summary>
    [Fact]
    public void TakesCards_Capabilities_MustListCardProcessing()
    {
        Assert.True(new SquareLocation("L1", "ACTIVE", "USD", ["CREDIT_CARD_PROCESSING"]).TakesCards());
        Assert.False(new SquareLocation("L1", "ACTIVE", "USD", ["credit_card_processing"]).TakesCards());
        Assert.False(new SquareLocation("L1", "ACTIVE", "USD", [null, "AUTOMATIC_TRANSFERS"]).TakesCards());
        Assert.False(new SquareLocation("L1", "ACTIVE", "USD", []).TakesCards());
    }
}
