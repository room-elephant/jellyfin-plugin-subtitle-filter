using System;
using System.Collections.Generic;
using System.IO;
using Jellyfin.Plugin.SubtitleFilter.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.SubtitleFilter;

/// <summary>
/// The main plugin.
/// </summary>
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Plugin"/> class.
    /// </summary>
    /// <param name="applicationPaths">Instance of the <see cref="IApplicationPaths"/> interface.</param>
    /// <param name="xmlSerializer">Instance of the <see cref="IXmlSerializer"/> interface.</param>
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    /// <summary>
    /// Gets the running plugin, or <c>null</c> before Jellyfin has created it.
    /// </summary>
    public static Plugin? Instance { get; private set; }

    /// <summary>
    /// Gets the path of the record of prepared titles. It sits beside the settings, which survive an update of the plugin.
    /// </summary>
    public string PreparedTitlesPath =>
        Path.Combine(ApplicationPaths.PluginConfigurationsPath, "Jellyfin.Plugin.SubtitleFilter.prepared.json");

    /// <inheritdoc />
    public override string Name => "Subtitle Filter";

    /// <inheritdoc />
    public override Guid Id => Guid.Parse("47269915-41ee-4786-8ae1-c172417302bf");

    /// <inheritdoc />
    public IEnumerable<PluginPageInfo> GetPages() =>
    [
        new() { Name = Name, EmbeddedResourcePath = typeof(PluginConfiguration).Namespace + ".configPage.html" }
    ];
}
