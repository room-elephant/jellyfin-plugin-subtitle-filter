using System;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Tasks;

namespace Jellyfin.Plugin.SubtitleFilter.Preparation;

/// <summary>
/// Prepares new titles after a library scan.
/// </summary>
public class PrepareAfterScan : ILibraryPostScanTask
{
    private readonly ITaskManager _tasks;

    /// <summary>
    /// Initializes a new instance of the <see cref="PrepareAfterScan"/> class.
    /// </summary>
    /// <param name="tasks">Jellyfin's tasks.</param>
    public PrepareAfterScan(ITaskManager tasks)
    {
        _tasks = tasks;
    }

    /// <inheritdoc />
    public Task Run(IProgress<double> progress, CancellationToken cancellationToken)
    {
        // Only queued, so that the scan does not wait for hours of extraction.
        _tasks.QueueScheduledTask<PrepareSubtitlesTask>();
        return Task.CompletedTask;
    }
}
