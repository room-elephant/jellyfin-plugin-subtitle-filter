using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using MediaBrowser.Controller.IO;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SubtitleFilter.Preparation;

/// <summary>
/// Records which titles had their subtitles extracted, and keeps the record across restarts.
/// </summary>
public class PreparedTitles : IPreparedTitles
{
    private readonly IPathManager _paths;
    private readonly Func<string> _recordPath;
    private readonly ILogger<PreparedTitles> _logger;
    private readonly Lock _lock = new();
    private Dictionary<string, Entry>? _entries;

    /// <summary>
    /// Initializes a new instance of the <see cref="PreparedTitles"/> class.
    /// </summary>
    /// <param name="paths">Knows where Jellyfin keeps extracted subtitles.</param>
    /// <param name="recordPath">Where the record is kept. Called on first use, because Jellyfin needs this service before it has created the plugin.</param>
    /// <param name="logger">The logger.</param>
    public PreparedTitles(IPathManager paths, Func<string> recordPath, ILogger<PreparedTitles> logger)
    {
        _paths = paths;
        _recordPath = recordPath;
        _logger = logger;
    }

    /// <inheritdoc />
    public bool IsPrepared(MediaSourceInfo source) => IsRecorded(source, false) && IsExtracted(source);

    /// <summary>
    /// Tells whether extracting a version's subtitles failed and its file has not changed since.
    /// </summary>
    /// <param name="source">The version.</param>
    /// <returns><c>true</c> if trying again would fail again.</returns>
    public bool HasFailed(MediaSourceInfo source) => IsRecorded(source, true);

    /// <summary>
    /// Tells whether every embedded subtitle that Jellyfin would extract is on disk.
    /// </summary>
    /// <param name="source">The version.</param>
    /// <returns><c>true</c> if none is missing or empty.</returns>
    public bool IsExtracted(MediaSourceInfo source)
    {
        ArgumentNullException.ThrowIfNull(source);
        string? folder = _paths.GetSubtitleFolderPath(source.Id);
        if (!Directory.Exists(folder))
        {
            return false;
        }

        // Jellyfin names each file after the track's index, with an extension that depends on its format.
        HashSet<string> extracted =
        [
            .. new DirectoryInfo(folder).EnumerateFiles().Where(file => file.Length > 0).Select(file => Path.GetFileNameWithoutExtension(file.Name))
        ];
        return source.MediaStreams
            .Where(stream => stream.Type == MediaStreamType.Subtitle && !stream.IsExternal && stream.IsExtractableSubtitleStream)
            .All(stream => extracted.Contains(stream.Index.ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>
    /// Records that a version's subtitles were extracted.
    /// </summary>
    /// <param name="source">The version.</param>
    /// <param name="before">The state of its file before the extraction.</param>
    public void MarkPrepared(MediaSourceInfo source, FileState before) => Record(source, before, false);

    /// <summary>
    /// Records that a version's subtitles could not be extracted.
    /// </summary>
    /// <param name="source">The version.</param>
    /// <param name="before">The state of its file before the extraction.</param>
    public void MarkFailed(MediaSourceInfo source, FileState before) => Record(source, before, true);

    /// <summary>
    /// Forgets every failure, so that those titles are tried again.
    /// </summary>
    public void ForgetFailures()
    {
        lock (_lock)
        {
            _entries = Entries().Where(entry => !entry.Value.Failed).ToDictionary();
            Save();
        }
    }

    private bool IsRecorded(MediaSourceInfo source, bool failed)
    {
        ArgumentNullException.ThrowIfNull(source);
        Entry? entry;
        lock (_lock)
        {
            entry = Entries().GetValueOrDefault(source.Id);
        }

        return entry is not null && entry.Failed == failed && entry.File == FileState.Of(source.Path);
    }

    private void Record(MediaSourceInfo source, FileState before, bool failed)
    {
        ArgumentNullException.ThrowIfNull(source);
        lock (_lock)
        {
            Entries()[source.Id] = new Entry(before, failed);
            Save();
        }
    }

    private Dictionary<string, Entry> Entries() => _entries ??= Load();

    private Dictionary<string, Entry> Load()
    {
        string path = _recordPath();
        if (!File.Exists(path))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(path)) ?? [];
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "Could not read {Path}, so every title will be prepared again", path);
            return [];
        }
    }

    // Written beside the record and then renamed, so that a crash cannot leave half a file.
    private void Save()
    {
        string path = _recordPath();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(_entries));
            File.Move(path + ".tmp", path, true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "Could not save {Path}, so titles will be prepared again after a restart", path);
        }
    }

    private sealed record Entry(FileState File, bool Failed);
}
