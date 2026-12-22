using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Hosting;

namespace Jellyfin.Plugin.SubtitleFilter.Preparation;

/// <summary>
/// Prepares titles again when the plugin's settings change, because other titles may need it.
/// </summary>
public class PrepareAfterSettingsChange : IHostedService
{
    private readonly ITaskManager _tasks;

    /// <summary>
    /// Initializes a new instance of the <see cref="PrepareAfterSettingsChange"/> class.
    /// </summary>
    /// <param name="tasks">Jellyfin's tasks.</param>
    public PrepareAfterSettingsChange(ITaskManager tasks)
    {
        _tasks = tasks;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        Plugin.Instance!.ConfigurationChanged += OnSettingsChanged;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        Plugin.Instance!.ConfigurationChanged -= OnSettingsChanged;
        return Task.CompletedTask;
    }

    private void OnSettingsChanged(object? sender, BasePluginConfiguration configuration) =>
        _tasks.CancelIfRunningAndQueue<PrepareSubtitlesTask>();
}
