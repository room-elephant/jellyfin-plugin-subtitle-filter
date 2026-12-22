namespace Jellyfin.Plugin.SubtitleFilter.Filtering;

/// <summary>
/// What to do with the subtitles of one response.
/// </summary>
public enum FilterAction
{
    /// <summary>
    /// Return Jellyfin's own list.
    /// </summary>
    LeaveAlone,

    /// <summary>
    /// Relabel the hidden tracks.
    /// </summary>
    Relabel,

    /// <summary>
    /// Relabel the hidden tracks and have Jellyfin send the others as separate files.
    /// </summary>
    RelabelAndSendSeparately
}
