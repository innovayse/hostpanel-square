namespace Innovayse.Hostpanel.Plugins.Square.Tests.Support;

/// <summary>
/// Where the files of the repository are, so every test reads the same source: the files as they are committed, not a
/// copy next to the test assembly.
/// </summary>
internal static class RepositoryFiles
{
    /// <summary>
    /// Finds the repository root: the nearest folder above the test output that holds a solution file.
    /// </summary>
    /// <returns>The repository root folder.</returns>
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

    /// <summary>Builds the path of a file or folder under the repository root.</summary>
    /// <param name="parts">The path segments below the root.</param>
    /// <returns>The full path.</returns>
    public static string FilePath(params string[] parts)
    {
        return System.IO.Path.Combine([Root(), .. parts]);
    }

    /// <summary>Builds the path of a file of the plugin project, such as the manifest or the icon.</summary>
    /// <param name="parts">The path segments below the project folder.</param>
    /// <returns>The full path.</returns>
    public static string Plugin(params string[] parts)
    {
        return FilePath(["src", "Innovayse.Hostpanel.Plugins.Square", .. parts]);
    }

    /// <summary>Reads the manifest as committed.</summary>
    /// <returns>The text of <c>plugin.json</c>.</returns>
    public static string ManifestText()
    {
        return File.ReadAllText(Plugin("plugin.json"));
    }
}
