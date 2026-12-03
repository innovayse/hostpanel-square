using System.Text.Json;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Square.Application;
using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Square.Tests;

/// <summary>The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.</summary>
public sealed class PluginManifestTests
{
    /// <summary>
    /// Reads the manifest the way the SDK types describe it: camelCase names, enum names in any case.
    /// </summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Loads the manifest as committed in the repository.</summary>
    /// <returns>The manifest.</returns>
    private static PluginManifest Load()
    {
        return JsonSerializer.Deserialize<PluginManifest>(RepositoryFiles.ManifestText(), Options)
            ?? throw new InvalidOperationException("The manifest is empty.");
    }

    /// <summary>
    /// The manifest declares version 2, a payment plugin, and the id the code reads its settings under.
    /// </summary>
    [Fact]
    public void Manifest_Committed_DeclaresAV2PaymentPlugin()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Payment, manifest.Type);
        Assert.Equal(SquarePaymentGateway.PluginId, manifest.Id);
        Assert.Matches("^[a-z0-9-]{1,64}$", manifest.Id);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>
    /// The manifest declares the endpoints capability and nothing else. Its one route is the public webhook callback, a
    /// POST without permission, and it has no client or admin routes and no external origins: the webhook only asks the
    /// host to read an order, settlement stays the host's reading of the status.
    /// </summary>
    [Fact]
    public void Manifest_Committed_DeclaresOnlyTheEndpointsCapabilityAndTheWebhookCallback()
    {
        var manifest = Load();

        Assert.Equal(new[] { PluginCapabilities.Endpoints }, manifest.Capabilities.ToArray());
        var callback = Assert.Single(manifest.Api.Callbacks);
        Assert.Equal(PluginRouteMethod.Post, callback.Method);
        Assert.Equal("/webhook", callback.Path);
        Assert.Null(callback.Permission);
        Assert.Empty(manifest.Api.CallbackProblems());
        Assert.Empty(manifest.Api.Client);
        Assert.Empty(manifest.Api.Admin);
        Assert.Empty(manifest.ExternalOrigins);
        Assert.True(typeof(IPluginEndpoints).IsAssignableFrom(typeof(SquarePaymentGateway)));
    }

    /// <summary>The plugin compiles against the SDK major the host requires.</summary>
    [Fact]
    public void Plugin_Assembly_IsBuiltAgainstSdkThree()
    {
        var references = typeof(SquarePaymentGateway).Assembly.GetReferencedAssemblies();

        var sdk = references.Single(name => name.Name == "Hostpanel.Sdk");

        Assert.Equal(3, sdk.Version?.Major);
    }

    /// <summary>The entry point names the gateway class, and that class implements the payment contract.</summary>
    [Fact]
    public void Manifest_EntryPoint_IsThePaymentGateway()
    {
        var type = typeof(SquarePaymentGateway).Assembly.GetType(Load().EntryPoint);

        Assert.Equal(typeof(SquarePaymentGateway), type);
        Assert.True(typeof(IPaymentPlugin).IsAssignableFrom(type));
    }

    /// <summary>The manifest version equals the assembly version, so a release cannot ship a stale manifest.</summary>
    [Fact]
    public void Manifest_Version_MatchesTheAssembly()
    {
        var assemblyVersion = typeof(SquarePaymentGateway).Assembly.GetName().Version
            ?? throw new InvalidOperationException("The assembly has no version.");

        var expected = new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build);

        Assert.Equal(Version.Parse(Load().Version), expected);
    }

    /// <summary>
    /// The settings are typed: both tokens are secrets, both locations are text, the mode is a select.
    /// </summary>
    [Fact]
    public void Manifest_Settings_AreTyped()
    {
        var settings = Load().GetSettings().ToDictionary(s => s.Key);

        Assert.Equal(PluginSettingType.Secret, settings[SquareConfigKeys.SandboxAccessToken].Type);
        Assert.Equal(PluginSettingType.Secret, settings[SquareConfigKeys.ProductionAccessToken].Type);
        Assert.Equal(PluginSettingType.Text, settings[SquareConfigKeys.SandboxLocationId].Type);
        Assert.Equal(PluginSettingType.Text, settings[SquareConfigKeys.ProductionLocationId].Type);
        Assert.All(
            new[]
            {
                SquareConfigKeys.SandboxAccessToken,
                SquareConfigKeys.ProductionAccessToken,
                SquareConfigKeys.SandboxLocationId,
                SquareConfigKeys.ProductionLocationId,
                SquareConfigKeys.MerchantSupportEmail,
                SquareConfigKeys.SandboxWebhookSignatureKey,
                SquareConfigKeys.ProductionWebhookSignatureKey,
                SquareConfigKeys.SandboxWebhookNotificationUrl,
                SquareConfigKeys.ProductionWebhookNotificationUrl,
            },
            key => Assert.False(settings[key].Required));
        Assert.Equal(PluginSettingType.Text, settings[SquareConfigKeys.MerchantSupportEmail].Type);
        Assert.Equal(PluginSettingType.Secret, settings[SquareConfigKeys.SandboxWebhookSignatureKey].Type);
        Assert.Equal(PluginSettingType.Secret, settings[SquareConfigKeys.ProductionWebhookSignatureKey].Type);
        Assert.Equal(PluginSettingType.Text, settings[SquareConfigKeys.SandboxWebhookNotificationUrl].Type);
        Assert.Equal(PluginSettingType.Text, settings[SquareConfigKeys.ProductionWebhookNotificationUrl].Type);
        Assert.All(
            new[]
            {
                SquareConfigKeys.AcceptApplePay,
                SquareConfigKeys.AcceptGooglePay,
                SquareConfigKeys.AcceptCashAppPay,
                SquareConfigKeys.AcceptAfterpayClearpay,
            },
            key =>
            {
                Assert.Equal(PluginSettingType.Boolean, settings[key].Type);
                Assert.False(settings[key].Required);
                Assert.Null(settings[key].Default);
            });

        var mode = settings[SquareConfigKeys.Mode];
        Assert.Equal(PluginSettingType.Select, mode.Type);
        Assert.True(mode.Required);
        Assert.Equal(new[] { "sandbox", "production" }, mode.Options.Select(o => o.Value).ToArray());
        Assert.Equal("sandbox", mode.Default);
        Assert.Equal(PluginSettingType.Select, settings[SquareConfigKeys.Currency].Type);
    }

    /// <summary>Every setting key the code reads is declared, and nothing is declared that the code ignores.</summary>
    [Fact]
    public void Manifest_Settings_AreExactlyTheKeysTheCodeReads()
    {
        var declared = Load().GetSettings().Select(s => s.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        var read = new[]
        {
            SquareConfigKeys.Mode,
            SquareConfigKeys.Currency,
            SquareConfigKeys.SandboxAccessToken,
            SquareConfigKeys.ProductionAccessToken,
            SquareConfigKeys.SandboxLocationId,
            SquareConfigKeys.ProductionLocationId,
            SquareConfigKeys.MerchantSupportEmail,
            SquareConfigKeys.SandboxWebhookSignatureKey,
            SquareConfigKeys.ProductionWebhookSignatureKey,
            SquareConfigKeys.SandboxWebhookNotificationUrl,
            SquareConfigKeys.ProductionWebhookNotificationUrl,
            SquareConfigKeys.AcceptApplePay,
            SquareConfigKeys.AcceptGooglePay,
            SquareConfigKeys.AcceptCashAppPay,
            SquareConfigKeys.AcceptAfterpayClearpay,
        }.OrderBy(k => k, StringComparer.Ordinal).ToArray();

        Assert.Equal(read, declared);
    }

    /// <summary>
    /// Every currency the select offers is one the code can charge in, none twice, and the default is offered.
    /// </summary>
    [Fact]
    public void Manifest_CurrencyOptions_AreOnlyCurrenciesTheCodeChargesIn()
    {
        var currency = Load().GetSettings().Single(s => s.Key == SquareConfigKeys.Currency);
        var offered = currency.Options.Select(o => o.Value).ToList();

        Assert.Equal(offered.Count, offered.Distinct().Count());
        Assert.All(offered, alpha => Assert.NotNull(SquareCurrencies.FromAlpha(alpha)));
        Assert.Contains(currency.Default, offered);
    }

    /// <summary>The select defaults are real options.</summary>
    [Fact]
    public void Manifest_SelectDefaults_AreOptions()
    {
        foreach (var setting in Load().GetSettings().Where(s => s.Type == PluginSettingType.Select))
        {
            Assert.Contains(setting.Default, setting.Options.Select(o => o.Value));
        }
    }

    /// <summary>
    /// The mode options are the names the code reads, so the select can never offer a value it refuses.
    /// </summary>
    [Fact]
    public void Manifest_ModeOptions_AreTheNamesTheCodeReads()
    {
        var mode = Load().GetSettings().Single(s => s.Key == SquareConfigKeys.Mode);

        Assert.Equal(
            new[] { SquareModes.Name(SquareMode.Sandbox), SquareModes.Name(SquareMode.Production) },
            mode.Options.Select(o => o.Value).ToArray());
    }

    /// <summary>English, Russian and Armenian define the same keys, none of them empty.</summary>
    [Fact]
    public void Manifest_Locales_DefineTheSameTextKeysInEveryLanguage()
    {
        var locales = Load().Locales;

        Assert.Equal(new[] { "en", "hy", "ru" }, locales.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
        foreach (var (name, texts) in locales)
        {
            Assert.Equal(
                locales["en"].Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray(),
                texts.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
            Assert.All(
                texts.Values, text => Assert.False(string.IsNullOrWhiteSpace(text), $"A text of {name} is empty."));
        }
    }

    /// <summary>Every label and description of a setting is a text key that exists in the English locale.</summary>
    [Fact]
    public void Manifest_SettingTexts_AreKeysOfTheEnglishLocale()
    {
        var manifest = Load();

        foreach (var setting in manifest.GetSettings())
        {
            Assert.Contains(setting.Label, manifest.Locales["en"].Keys);
            Assert.NotNull(setting.Description);
            Assert.Contains(setting.Description, manifest.Locales["en"].Keys);
        }
    }

    /// <summary>The manifest names the icon file and a hex colour for the fallback block.</summary>
    [Fact]
    public void Manifest_Icon_NamesTheIconFileAndAHexColour()
    {
        using var manifest = JsonDocument.Parse(RepositoryFiles.ManifestText());

        Assert.Equal("assets/icon.png", manifest.RootElement.GetProperty("icon").GetString());
        Assert.Matches("^#[0-9a-fA-F]{6}$", manifest.RootElement.GetProperty("color").GetString());
        Assert.True(
            File.Exists(RepositoryFiles.Plugin("assets", "icon.png")), "The icon named by plugin.json must exist.");
    }

    /// <summary>
    /// The icon is the brand's official square app icon: a real PNG whose width equals its height and is at least 32
    /// pixels, so the listing shows it sharp at small sizes and on dark backgrounds.
    /// </summary>
    [Fact]
    public void Icon_Committed_IsASquarePng()
    {
        // A PNG starts with an 8 byte signature, then the IHDR chunk whose width and height are
        // big-endian 32 bit values.
        var header = File.ReadAllBytes(RepositoryFiles.Plugin("assets", "icon.png")).AsSpan(0, 24);
        Assert.True(
            header[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
            "The icon must be a PNG.");

        var width = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header[16..20]);
        var height = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header[20..24]);
        Assert.Equal(width, height);
        Assert.True(width >= 32, "The icon must stay readable when scaled down.");
    }

    /// <summary>The gateway can cancel an order and report its health, which the host finds by interface.</summary>
    [Fact]
    public void Gateway_OptionalInterfaces_AreImplemented()
    {
        Assert.True(typeof(IPaymentCancelPlugin).IsAssignableFrom(typeof(SquarePaymentGateway)));
        Assert.True(typeof(IPluginStatus).IsAssignableFrom(typeof(SquarePaymentGateway)));
    }

    /// <summary>
    /// The labels of the select options are keys of the locales, so a Russian or Armenian administrator reads them in
    /// their language.
    /// </summary>
    [Fact]
    public void Manifest_OptionLabels_AreLocaleKeys()
    {
        var manifest = Load();

        var mode = manifest.GetSettings().Single(s => s.Key == SquareConfigKeys.Mode);
        foreach (var option in mode.Options)
        {
            foreach (var locale in manifest.Locales.Values)
            {
                Assert.Contains(option.Label, locale.Keys);
            }
        }
    }
}
