using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Square.Tests;

/// <summary>
/// What the marketplace shows for the plugin: the tags in <c>plugin.json</c> and the cover and screenshots in the
/// <c>screenshots</c> folder that ships in the package. The marketplace refuses a package whose tags or images break
/// its rules, so these tests fail first, in this repository, instead of at publish time.
/// </summary>
public sealed partial class PluginListingTests
{
    /// <summary>The most tags a manifest may list.</summary>
    private const int MaxTags = 10;

    /// <summary>The most screenshots a listing may carry, the cover included.</summary>
    private const int MaxScreenshots = 10;

    /// <summary>The largest image the marketplace accepts, in bytes (2 MiB).</summary>
    private const int MaxImageBytes = 2 * 1024 * 1024;

    /// <summary>The width every image of the listing has, in pixels.</summary>
    private const int ImageWidth = 1600;

    /// <summary>The height every image of the listing has, in pixels.</summary>
    private const int ImageHeight = 1000;

    /// <summary>The cover file name.</summary>
    private const string CoverFile = "square-cover.webp";

    /// <summary>A tag: 2 to 30 lowercase letters, digits or hyphens.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("^[a-z0-9-]{2,30}$", RegexOptions.CultureInvariant)]
    private static partial Regex TagPattern();

    /// <summary>Reads the pixel size of a WebP image from its header.</summary>
    /// <param name="bytes">The file content.</param>
    /// <returns>
    /// The width and height, or <see langword="null"/> when the content is not a lossy or lossless WebP.
    /// </returns>
    private static (int Width, int Height)? ReadWebpSize(byte[] bytes)
    {
        if (bytes.Length < 30 || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF"
            || Encoding.ASCII.GetString(bytes, 8, 4) != "WEBP")
        {
            return null;
        }

        var chunk = Encoding.ASCII.GetString(bytes, 12, 4);
        if (chunk == "VP8 ")
        {
            return (BitConverter.ToUInt16(bytes, 26) & 0x3FFF, BitConverter.ToUInt16(bytes, 28) & 0x3FFF);
        }

        if (chunk == "VP8L")
        {
            var bits = BitConverter.ToUInt32(bytes, 21);
            return ((int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
        }

        if (chunk == "VP8X")
        {
            var width = (bytes[24] | (bytes[25] << 8) | (bytes[26] << 16)) + 1;
            var height = (bytes[27] | (bytes[28] << 8) | (bytes[29] << 16)) + 1;
            return (width, height);
        }

        return null;
    }

    /// <summary>
    /// The one assertion of the listing size: a real WebP of exactly 1600 by 1000 pixels within the size limit.
    /// </summary>
    /// <param name="path">The image file.</param>
    private static void AssertListingImage(string path)
    {
        var bytes = File.ReadAllBytes(path);

        Assert.InRange(bytes.Length, 1, MaxImageBytes);
        Assert.Equal((ImageWidth, ImageHeight), ReadWebpSize(bytes));
    }

    /// <summary>The manifest lists one to ten tags, each well formed, none twice.</summary>
    [Fact]
    public void Manifest_Tags_AreWellFormed()
    {
        using var manifest = JsonDocument.Parse(RepositoryFiles.ManifestText());
        var tags = manifest.RootElement.GetProperty("tags").EnumerateArray().Select(t => t.GetString() ?? "").ToList();

        Assert.NotEmpty(tags);
        Assert.True(tags.Count <= MaxTags, "A manifest lists at most 10 tags.");
        Assert.Equal(tags.Count, tags.Distinct().Count());
        Assert.All(tags, tag => Assert.Matches(TagPattern(), tag));
    }

    /// <summary>
    /// The screenshots folder holds the cover and every image is a WebP of 1600 by 1000 pixels within the size limit,
    /// there are at most ten, and each has its editable SVG source in the design folder.
    /// </summary>
    [Fact]
    public void Screenshots_Folder_HoldsTheCoverAndListingSizedImagesWithSources()
    {
        var files = Directory.GetFiles(RepositoryFiles.FilePath("screenshots"), "*.webp");

        Assert.InRange(files.Length, 2, MaxScreenshots);
        Assert.Contains(files, file => Path.GetFileName(file) == CoverFile);
        foreach (var file in files)
        {
            AssertListingImage(file);
            var source = RepositoryFiles.FilePath("design", Path.GetFileNameWithoutExtension(file) + ".svg");
            Assert.True(File.Exists(source), file + " needs its SVG source");
            Assert.Contains("<svg", File.ReadAllText(source), StringComparison.Ordinal);
        }
    }
}
