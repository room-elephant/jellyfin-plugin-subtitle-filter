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
    /// Reads the state of a file, or of the file that a link leads to, because Jellyfin looks at that one too.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <returns>Its state, or <c>null</c> if it cannot be found.</returns>
    public static FileState? Of(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        try
        {
            FileInfo file = new(path);
            FileInfo target = (FileInfo?)file.ResolveLinkTarget(true) ?? file;
            return target.Exists ? new FileState(target.Length, target.LastWriteTimeUtc) : null;
        }
        catch (IOException)
        {
            // The file is gone, or its links go round in a circle.
            return null;
        }
    }
}
