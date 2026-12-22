using System.Runtime.CompilerServices;
using Xunit;

namespace Jellyfin.Plugin.SubtitleFilter.Tests;

public class PluginManifestTests
{
    // Name and Id do not depend on the constructor, which needs a running server's paths.
    private readonly Plugin _plugin = (Plugin)RuntimeHelpers.GetUninitializedObject(typeof(Plugin));

    [Fact]
    public void Guid_MatchesManifest()
    {
        Assert.Equal(ManifestValue("guid"), _plugin.Id.ToString());
    }

    [Fact]
    public void Name_MatchesManifest()
    {
        Assert.Equal(ManifestValue("name"), _plugin.Name);
    }

    [Fact]
    public void Version_MatchesManifest()
    {
        Assert.Equal(ManifestValue("version"), typeof(Plugin).Assembly.GetName().Version?.ToString());
    }

    private static string ManifestValue(string key)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "build.yaml");
        var line = File.ReadLines(path).Single(l => l.StartsWith(key + ":", StringComparison.Ordinal));
        return line[(key.Length + 1)..].Trim().Trim('"');
    }
}
