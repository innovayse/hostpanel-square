using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>The one home of the mode switch, the mode names and the reading of the mode setting.</summary>
public sealed class SquareModesTests
{
    /// <summary>The value of the mode is chosen and the other one is not.</summary>
    [Fact]
    public void Select_DefinedModes_ChoosesTheValueOfTheMode()
    {
        Assert.Equal("sandbox-value", SquareModes.Select(SquareMode.Sandbox, "sandbox-value", "production-value"));
        Assert.Equal(
            "production-value", SquareModes.Select(SquareMode.Production, "sandbox-value", "production-value"));
    }

    /// <summary>A mode that is not defined is an error, never a default.</summary>
    [Fact]
    public void Select_UndefinedMode_Throws()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => SquareModes.Select((SquareMode)0, "a", "b"));

        Assert.Contains("Unknown Square mode.", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>The names are the values the setting takes, and the other mode is the opposite one.</summary>
    [Fact]
    public void NameAndOther_DefinedModes_GiveTheSettingNamesAndTheOppositeMode()
    {
        Assert.Equal("sandbox", SquareModes.Name(SquareMode.Sandbox));
        Assert.Equal("production", SquareModes.Name(SquareMode.Production));
        Assert.Equal(SquareMode.Production, SquareModes.Other(SquareMode.Sandbox));
        Assert.Equal(SquareMode.Sandbox, SquareModes.Other(SquareMode.Production));
        Assert.Equal("'sandbox' or 'production'", SquareModes.ExpectedValues());
    }

    /// <summary>An empty setting means the sandbox, so a half-configured plugin moves no real money.</summary>
    /// <param name="setting">The setting value.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("sandbox")]
    [InlineData("  Sandbox ")]
    public void FromSetting_EmptyOrSandbox_IsTheSandbox(string? setting)
    {
        Assert.Equal(SquareMode.Sandbox, SquareModes.FromSetting(setting));
    }

    /// <summary>The production name is read without case and spaces.</summary>
    /// <param name="setting">The setting value.</param>
    [Theory]
    [InlineData("production")]
    [InlineData("  Production ")]
    [InlineData("PRODUCTION")]
    public void FromSetting_ProductionInAnyCase_IsProduction(string setting)
    {
        Assert.Equal(SquareMode.Production, SquareModes.FromSetting(setting));
    }

    /// <summary>Anything else is not a mode, so a typo cannot reach real money.</summary>
    /// <param name="setting">The setting value.</param>
    [Theory]
    [InlineData("live")]
    [InlineData("test")]
    [InlineData("sandbox production")]
    public void FromSetting_AnythingElse_IsNotAMode(string setting)
    {
        Assert.Null(SquareModes.FromSetting(setting));
    }
}
