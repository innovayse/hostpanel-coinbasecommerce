using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

/// <summary>
/// Finds and reads the files of the repository that the tests check: the manifest, the changelog, the images.
/// </summary>
internal static class RepositoryFiles
{
    /// <summary>
    /// The folder of the plugin project below the repository root.
    /// </summary>
    private const string ProjectFolder = "Innovayse.Hostpanel.Plugins.CoinbaseCommerce";

    /// <summary>
    /// The name of the manifest.
    /// </summary>
    private const string ManifestFile = "plugin.json";

    /// <summary>
    /// Finds the repository root: the nearest folder above the test output that holds a solution file.
    /// </summary>
    /// <returns>The repository root folder.</returns>
    /// <exception cref="InvalidOperationException">No solution file was found above the test output.</exception>
    public static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && folder.GetFiles("*.sln").Length == 0)
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException("The repository root was not found above the test output.");
    }

    /// <summary>
    /// Builds the path of a file below the repository root.
    /// </summary>
    /// <param name="parts">The path segments below the root.</param>
    /// <returns>The full path.</returns>
    public static string Path(params string[] parts)
    {
        return System.IO.Path.Combine([Root(), .. parts]);
    }

    /// <summary>
    /// Gets the path of the manifest as written in the repository.
    /// </summary>
    /// <returns>The full path.</returns>
    public static string ManifestPath()
    {
        return Path("src", ProjectFolder, ManifestFile);
    }

    /// <summary>
    /// Gets the path of the manifest copied beside the test assembly, the copy the host would load.
    /// </summary>
    /// <returns>The full path.</returns>
    public static string BuiltManifestPath()
    {
        return System.IO.Path.Combine(AppContext.BaseDirectory, ManifestFile);
    }

    /// <summary>
    /// Reads the manifest as written in the repository.
    /// </summary>
    /// <returns>The parsed manifest; the caller disposes it.</returns>
    public static JsonDocument ReadManifest()
    {
        return JsonDocument.Parse(File.ReadAllText(ManifestPath()));
    }
}
