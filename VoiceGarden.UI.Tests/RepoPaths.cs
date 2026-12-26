namespace VoiceGarden.UI.Tests;

/// <summary>Where the repository's files are, found from wherever the tests were built.</summary>
internal static class RepoPaths
{
    public static string Root()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "VoiceGarden.UI", "VoiceGarden.UI.csproj"))) return dir.FullName;
        }
        throw new DirectoryNotFoundException("the repository root, looked for from " + AppContext.BaseDirectory);
    }

    /// <summary>The app's string tables: Strings.resx, and one more per language.</summary>
    public static string Resources() => Path.Combine(Root(), "VoiceGarden.UI", "Resources");
}
