using System.Reflection;

namespace SharpPluginLoader.Core.Diagnostics;

/// <summary>
/// Provides information about the current build of SharpPluginLoader.
/// </summary>
public static class BuildInfo
{
    /// <summary>
    /// The version and commit of this build in the format "major.minor.patch[-commit]".
    /// </summary>
    public static string Version { get; } = GetVersion();

    private static string GetVersion()
    {
        var version = typeof(BuildInfo).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

        // Check if there's a commit hash
        var parts = version.Split('+');
        return parts.Length == 2 && parts[1].Length > 7
            ? $"{parts[0]}-{parts[1][..7]}"
            : version;
    }
}
