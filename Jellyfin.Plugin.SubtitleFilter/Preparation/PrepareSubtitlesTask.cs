using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SubtitleFilter.Preparation;

/// <summary>
/// Extracts subtitles ahead of time, so that filtered titles start at once in apps that count tracks.
/// </summary>
public class PrepareSubtitlesTask : IScheduledTask
{
    private readonly TitlesToPrepare _titles;
    private readonly PreparedTitles _preparedTitles;
    private readonly ISubtitleEncoder _encoder;
    private readonly ILogger<PrepareSubtitlesTask> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="PrepareSubtitlesTask"/> class.
    /// </summary>
    /// <param name="titles">Finds the titles to prepare.</param>
    /// <param name="preparedTitles">Records the result.</param>
    /// <param name="encoder">Jellyfin's subtitle extraction.</param>
    /// <param name="logger">The logger.</param>
    public PrepareSubtitlesTask(TitlesToPrepare titles, PreparedTitles preparedTitles, ISubtitleEncoder encoder, ILogger<PrepareSubtitlesTask> logger)
    {
        _titles = titles;
        _preparedTitles = preparedTitles;
        _encoder = encoder;
        _logger = logger;
    }

    /// <inheritdoc />
    public string Name => "Prepare subtitles";

    /// <inheritdoc />
    public string Key => "SubtitleFilterPrepare";

    /// <inheritdoc />
    public string Description => "Extracts embedded subtitles, so that titles with hidden languages start at once on Android TV and in the desktop app.";

    /// <inheritdoc />
    public string Category => "Subtitle Filter";

    /// <inheritdoc />
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() =>
    [
        new() { Type = TaskTriggerInfoType.DailyTrigger, TimeOfDayTicks = TimeSpan.FromHours(3).Ticks }
    ];

    /// <inheritdoc />
    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(progress);
        IReadOnlyList<MediaSourceInfo> sources = _titles.Find();
        for (int done = 0; done < sources.Count; done++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress.Report(100.0 * done / sources.Count);
            await Prepare(sources[done], cancellationToken).ConfigureAwait(false);
        }

        progress.Report(100);
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "One broken title must not stop the others.")]
    private async Task Prepare(MediaSourceInfo source, CancellationToken cancellationToken)
    {
        if (FileState.Of(source.Path) is not FileState before)
        {
            return;
        }

        try
        {
            await _encoder.ExtractAllExtractableSubtitles(source, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Extracting the subtitles of {Path} failed", source.Path);
        }

        // Jellyfin only logs a failed or cancelled extraction, so the files on disk are the only proof that it worked.
        cancellationToken.ThrowIfCancellationRequested();
        if (_preparedTitles.IsExtracted(source))
        {
            _preparedTitles.MarkPrepared(source, before);
        }
        else
        {
            _logger.LogWarning("Not every subtitle in {Path} could be extracted, so apps that count tracks keep its full list until the file changes or you try again from the plugin's settings", source.Path);
            _preparedTitles.MarkFailed(source, before);
        }
    }
}
