namespace EasyBuilderRelease;

internal static class ReleaseLayout
{
    public const string RootFolderName = "COMERCIO_FACIL_RELEASE";

    public static string CreateRoot(string baseDirectory)
    {
        var releaseRoot = Path.Combine(baseDirectory, RootFolderName);
        Directory.CreateDirectory(releaseRoot);
        return releaseRoot;
    }

    public static string GetRelativeOutputDirectory(ReleaseKind kind, string projectFile)
    {
        var projectName = Path.GetFileNameWithoutExtension(projectFile);
        return kind switch
        {
            ReleaseKind.MauiAndroid => Path.Combine(projectName, "Android"),
            ReleaseKind.MauiWindows => Path.Combine(projectName, "Windows"),
            _ => projectName
        };
    }

    public static string CreateRunLogsDirectory(string releaseRoot)
    {
        var logsDirectory = Path.Combine(releaseRoot, "logs", $"{DateTime.Now:yyyy-MM-dd_HHmmss_fff}_{Guid.NewGuid():N}");
        Directory.CreateDirectory(logsDirectory);
        return logsDirectory;
    }
}
