using System;
using System.IO;

namespace Jellyfin.Plugin.SubtitleFilter.Preparation;

/// <summary>
/// The size and date that tell whether a media file has changed.
/// </summary>
/// <param name="Size">The size in bytes.</param>
/// <param name="ModifiedUtc">When the file was last written.</param>
public readonly record struct FileState(long Size, DateTime ModifiedUtc)
{
    /// <summary>
    /// Reads the state of a file.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <returns>Its state, or <c>null</c> if there is no such file.</returns>
    public static FileState? Of(string? path)
    {
        FileInfo? file = string.IsNullOrEmpty(path) ? null : new FileInfo(path);
        return file is { Exists: true } ? new FileState(file.Length, file.LastWriteTimeUtc) : null;
    }
}
