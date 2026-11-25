using System.Text.Json;
using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Square.Tests;

/// <summary>
/// What a release must carry so the marketplace can show it completely: the optional manifest members that state the
/// host range, the permissions, the licence and the documentation and support links, and a <c>CHANGELOG.md</c> section
/// for the version, because the changelog ships inside the signed package and the marketplace takes the release notes
/// of the uploaded version from it. The marketplace refuses a version without notes, so these tests fail first, in this
/// repository, instead of at publish time.
/// </summary>
public sealed class ReleaseMetadataTests
{
    /// <summary>The shortest release notes the marketplace accepts, in characters.</summary>
    private const int MinNotesLength = 10;

    /// <summary>The longest release notes the marketplace accepts, in characters.</summary>
    private const int MaxNotesLength = 10000;

    /// <summary>The permission names a manifest may declare.</summary>
    private static readonly string[] KnownPermissions =
        ["process", "rawSockets", "reflectionEmit", "nativeInterop", "fileSystem"];

    /// <summary>A strict <c>major.minor.patch</c> version, the only form the host range accepts.</summary>
    private static readonly Regex StrictVersion = new(@"^\d+\.\d+\.\d+$", RegexOptions.CultureInvariant);

    /// <summary>Reads a text member of the manifest.</summary>
    /// <param name="manifest">The parsed manifest.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The text, or <see langword="null"/> when the member is missing or is not text.</returns>
    private static string? Text(JsonDocument manifest, string name)
    {
        return manifest.RootElement.TryGetProperty(name, out var member) && member.ValueKind == JsonValueKind.String
            ? member.GetString()
            : null;
    }

    /// <summary>
    /// The repository is licensed to Innovayse as proprietary, in the LICENSE file and in the manifest.
    /// </summary>
    [Fact]
    public void License_Committed_IsInnovayseProprietaryInTheFileAndTheManifest()
    {
        using var manifest = JsonDocument.Parse(RepositoryFiles.ManifestText());
        var licence = File.ReadAllText(RepositoryFiles.FilePath("LICENSE"));

        Assert.Contains("proprietary property of Innovayse", licence, StringComparison.Ordinal);
        Assert.Equal("Proprietary", Text(manifest, "license"));
    }

    /// <summary>
    /// The host range starts at a strict version, and a bound, when there is one, is strict and not below it.
    /// </summary>
    [Fact]
    public void Manifest_HostRange_StartsAtAStrictVersion()
    {
        using var manifest = JsonDocument.Parse(RepositoryFiles.ManifestText());
        var minimum = Text(manifest, "minHostVersion");
        var maximum = Text(manifest, "maxHostVersion");

        Assert.NotNull(minimum);
        Assert.Matches(StrictVersion, minimum);
        if (maximum is not null)
        {
            Assert.Matches(StrictVersion, maximum);
            Assert.True(
                Version.Parse(maximum) >= Version.Parse(minimum), "maxHostVersion must not be below minHostVersion.");
        }
    }

    /// <summary>
    /// The plugin needs a host of 0.10.0 or later, the first release that ships the SDK 3.11.0 members it relies on: on an older
    /// host the plugin type would not load or the SDK call would be missing.
    /// </summary>
    [Fact]
    public void Manifest_RequiresTheFirstHostThatShipsTheSdk()
    {
        using var manifest = JsonDocument.Parse(RepositoryFiles.ManifestText());

        Assert.Equal("0.10.0", Text(manifest, "minHostVersion"));
    }

    /// <summary>
    /// The manifest states its permissions: the list is present and holds only names the marketplace knows.
    /// </summary>
    [Fact]
    public void Manifest_Permissions_AreStatedAndKnown()
    {
        using var manifest = JsonDocument.Parse(RepositoryFiles.ManifestText());

        Assert.True(
            manifest.RootElement.TryGetProperty("permissions", out var permissions), "Permissions are missing.");
        Assert.Equal(JsonValueKind.Array, permissions.ValueKind);
        foreach (var permission in permissions.EnumerateArray())
        {
            Assert.Contains(permission.GetString() ?? string.Empty, KnownPermissions);
        }
    }

    /// <summary>The documentation link is https and the support link is https or mailto.</summary>
    [Fact]
    public void Manifest_Links_AreHttpsOrMailto()
    {
        using var manifest = JsonDocument.Parse(RepositoryFiles.ManifestText());
        var documentation = Text(manifest, "documentationUrl");
        var support = Text(manifest, "supportUrl");

        Assert.NotNull(documentation);
        Assert.StartsWith("https://", documentation, StringComparison.Ordinal);
        Assert.NotNull(support);
        var isHttps = support.StartsWith("https://", StringComparison.Ordinal);
        var isMailto = support.StartsWith("mailto:", StringComparison.Ordinal);
        Assert.True(isHttps || isMailto, "supportUrl must be an https address or a mailto address.");
    }

    /// <summary>
    /// The changelog has a section for the version being released, long enough to be the release notes.
    /// </summary>
    [Fact]
    public void Changelog_Committed_HasReleaseNotesForTheManifestVersion()
    {
        using var manifest = JsonDocument.Parse(RepositoryFiles.ManifestText());
        var lines = File.ReadAllLines(RepositoryFiles.FilePath("CHANGELOG.md"));
        var heading = "## [" + Text(manifest, "version") + "]";

        var start = Array.FindIndex(lines, line => line.StartsWith(heading, StringComparison.Ordinal));
        Assert.True(start >= 0, "CHANGELOG.md has no section '" + heading + "'.");

        var notes = string.Join(
            '\n', lines.Skip(start + 1).TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal)));

        Assert.InRange(notes.Trim().Length, MinNotesLength, MaxNotesLength);
    }
}
