using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests;

/// <summary>
/// What the marketplace shows for the plugin: the tags in <c>plugin.json</c> and the cover image in the
/// <c>screenshots</c> folder that ships in the package. The marketplace refuses a package whose tags or images break
/// its rules, so these tests fail first, in this repository, instead of at publish time.
/// </summary>
public sealed partial class PluginListingTests
{
    /// <summary>
    /// The most tags a manifest may list.
    /// </summary>
    private const int MaxTags = 10;

    /// <summary>
    /// The largest screenshot the marketplace accepts, in bytes (2 MiB).
    /// </summary>
    private const int MaxImageBytes = 2 * 1024 * 1024;

    /// <summary>
    /// The width every listing image has, in pixels: the cover and each screenshot are drawn at this size.
    /// </summary>
    private const int ListingWidth = 1600;

    /// <summary>
    /// The height every listing image has, in pixels.
    /// </summary>
    private const int ListingHeight = 1000;

    /// <summary>
    /// The most screenshots the marketplace shows.
    /// </summary>
    private const int MaxScreenshots = 10;

    /// <summary>
    /// The cover file name.
    /// </summary>
    private const string CoverFile = "coinbasecommerce-cover.webp";

    /// <summary>
    /// A tag: 2 to 30 lowercase letters, digits or hyphens.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("^[a-z0-9-]{2,30}$", RegexOptions.CultureInvariant)]
    private static partial Regex TagPattern();

    /// <summary>
    /// Reads the tags of the manifest as written in the repository.
    /// </summary>
    /// <returns>The tags, or an empty list when the manifest lists none.</returns>
    private static List<string> ReadTags()
    {
        using var manifest = RepositoryFiles.ReadManifest();
        if (!manifest.RootElement.TryGetProperty("tags", out var tags))
        {
            return [];
        }

        return tags.EnumerateArray().Select(tag => tag.GetString() ?? string.Empty).ToList();
    }

    /// <summary>
    /// Asserts that an image file is a real WebP of the listing size and within the size limit.
    /// </summary>
    /// <param name="path">The path of the image.</param>
    private static void AssertListingImage(string path)
    {
        var bytes = File.ReadAllBytes(path);

        Assert.InRange(bytes.Length, 1, MaxImageBytes);
        Assert.Equal((ListingWidth, ListingHeight), WebpHeader.ReadSize(bytes));
    }

    /// <summary>
    /// The manifest lists one to ten tags, each well formed, none twice.
    /// </summary>
    [Fact]
    public void Manifest_ListsWellFormedTags()
    {
        var tags = ReadTags();

        Assert.NotEmpty(tags);
        Assert.True(tags.Count <= MaxTags, "A manifest lists at most 10 tags.");
        Assert.Equal(tags.Count, tags.Distinct().Count());
        Assert.All(tags, tag => Assert.Matches(TagPattern(), tag));
    }

    /// <summary>
    /// The cover is a real WebP image of exactly 1600 by 1000 pixels inside the marketplace size limit, in the folder
    /// that ships in the package.
    /// </summary>
    [Fact]
    public void Cover_IsARealWebpImageOfTheListingSize()
    {
        AssertListingImage(RepositoryFiles.Path("screenshots", CoverFile));
    }

    /// <summary>
    /// Every image in the screenshots folder is a real WebP of exactly 1600 by 1000 pixels inside the marketplace size
    /// limit, there are at most ten, and each has its editable SVG source in the design folder.
    /// </summary>
    [Fact]
    public void Screenshots_AreOfTheListingSizeAndHaveSources()
    {
        var files = Directory.GetFiles(RepositoryFiles.Path("screenshots"), "*.webp");

        Assert.InRange(files.Length, 2, MaxScreenshots);
        foreach (var file in files)
        {
            AssertListingImage(file);
            var source = RepositoryFiles.Path("design", Path.GetFileNameWithoutExtension(file) + ".svg");
            Assert.True(File.Exists(source), file + " needs its SVG source");
        }
    }

    /// <summary>
    /// The editable source of the cover stays in the repository, so the picture can be changed.
    /// </summary>
    [Fact]
    public void Cover_HasItsSvgSource()
    {
        var path = RepositoryFiles.Path("design", "coinbasecommerce-cover.svg");

        Assert.True(File.Exists(path));
        Assert.Contains("<svg", File.ReadAllText(path), StringComparison.Ordinal);
    }

    /// <summary>
    /// The manifest names an icon that exists in the project.
    /// </summary>
    [Fact]
    public void Manifest_NamesAnIconThatExists()
    {
        using var manifest = RepositoryFiles.ReadManifest();
        var icon = manifest.RootElement.GetProperty("icon").GetString() ?? string.Empty;

        Assert.True(File.Exists(RepositoryFiles.Path("src", "Innovayse.Hostpanel.Plugins.CoinbaseCommerce", icon)));
    }
}
