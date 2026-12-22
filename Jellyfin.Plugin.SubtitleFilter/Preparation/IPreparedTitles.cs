using MediaBrowser.Model.Dto;

namespace Jellyfin.Plugin.SubtitleFilter.Preparation;

/// <summary>
/// Knows which titles already have their subtitles extracted.
/// </summary>
public interface IPreparedTitles
{
    /// <summary>
    /// Tells whether Jellyfin can send a version's subtitles as separate files without reading the whole file first.
    /// </summary>
    /// <param name="source">The version.</param>
    /// <returns><c>true</c> if its subtitles are extracted and its file has not changed since.</returns>
    bool IsPrepared(MediaSourceInfo source);
}
