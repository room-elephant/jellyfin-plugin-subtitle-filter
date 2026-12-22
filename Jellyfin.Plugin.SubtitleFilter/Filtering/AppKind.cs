namespace Jellyfin.Plugin.SubtitleFilter.Filtering;

/// <summary>
/// How an app finds the subtitle track that was chosen.
/// </summary>
public enum AppKind
{
    /// <summary>
    /// Not a tested official app, so it always gets the full list.
    /// </summary>
    Unsupported,

    /// <summary>
    /// Looks tracks up by their position in the full list, which relabelling keeps.
    /// </summary>
    FindsByPosition,

    /// <summary>
    /// Counts only the embedded subtitle tracks, so hiding one shifts those after it.
    /// </summary>
    CountsTracks
}
