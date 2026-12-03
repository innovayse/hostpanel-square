using Innovayse.Hostpanel.Plugins.Square.Application;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Support;

/// <summary>A gateway wired to the fake Square with sandbox settings, ready for one test.</summary>
internal sealed class GatewayHarness
{
    /// <summary>The sandbox access token every harness is configured with; tests assert it never leaks.</summary>
    public const string SandboxToken = "SandboxSyntheticToken123";

    /// <summary>The production access token every harness is configured with; tests assert it never leaks.</summary>
    public const string ProductionToken = "ProductionSyntheticToken456";

    /// <summary>The sandbox location every harness is configured with.</summary>
    public const string SandboxLocation = "LSANDBOXSYNTH01";

    /// <summary>The production location every harness is configured with.</summary>
    public const string ProductionLocation = "LPRODUCTSYNTH01";

    /// <summary>Initializes the harness.</summary>
    /// <param name="overrides">Settings to replace; a <see langword="null"/> value removes the setting.</param>
    public GatewayHarness(IReadOnlyDictionary<string, string?>? overrides = null)
    {
        var settings = new Dictionary<string, string?>
        {
            [Key(SquareConfigKeys.SandboxAccessToken)] = SandboxToken,
            [Key(SquareConfigKeys.ProductionAccessToken)] = ProductionToken,
            [Key(SquareConfigKeys.SandboxLocationId)] = SandboxLocation,
            [Key(SquareConfigKeys.ProductionLocationId)] = ProductionLocation,
            [Key(SquareConfigKeys.Mode)] = "sandbox",
            [Key(SquareConfigKeys.Currency)] = "USD",
        };
        foreach (var (name, value) in overrides ?? new Dictionary<string, string?>())
        {
            settings[Key(name)] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        // A paid order is also looked up among the disputes; by default the location has none.
        Handler.Reply(HttpMethod.Get, SquareSamples.DisputesPath, System.Net.HttpStatusCode.OK, SquareSamples.Disputes());
        Gateway = new SquarePaymentGateway(configuration, Logger, new HttpClient(Handler), Time);
    }

    /// <summary>Gets the fake Square the gateway talks to.</summary>
    public FakeHttpMessageHandler Handler { get; } = new();

    /// <summary>Gets the clock the gateway runs its timeouts on, so a test moves it without waiting.</summary>
    public FakeTimeProvider Time { get; } = new();

    /// <summary>Gets the logger the gateway writes to, so a test can read what was logged.</summary>
    public CapturingLogger<SquarePaymentGateway> Logger { get; } = new();

    /// <summary>Gets the gateway under test.</summary>
    public SquarePaymentGateway Gateway { get; }

    /// <summary>Builds a harness with one setting replaced.</summary>
    /// <param name="name">The setting key.</param>
    /// <param name="value">The value, or <see langword="null"/> to remove the setting.</param>
    /// <returns>The harness.</returns>
    public static GatewayHarness With(string name, string? value)
    {
        return new GatewayHarness(new Dictionary<string, string?> { [name] = value });
    }

    /// <summary>Builds the full configuration key of a setting, the way the SDK base class reads it.</summary>
    /// <param name="name">The setting key.</param>
    /// <returns>The key.</returns>
    private static string Key(string name)
    {
        return $"integration:{SquarePaymentGateway.PluginId}:{name}";
    }
}
