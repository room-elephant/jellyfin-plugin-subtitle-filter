using System.Diagnostics.CodeAnalysis;
using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.SubtitleFilter.Configuration;

/// <summary>
/// Plugin configuration.
/// </summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>
    /// Gets or sets the codes of the subtitle languages to show, such as <c>pt</c> or <c>pt-br</c>.
    /// An empty list hides nothing.
    /// </summary>
    [SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "Jellyfin saves settings with the XML serializer.")]
    public string[] Languages { get; set; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether tracks with no known language are shown.
    /// </summary>
    public bool ShowUnknownLanguage { get; set; } = true;
}
