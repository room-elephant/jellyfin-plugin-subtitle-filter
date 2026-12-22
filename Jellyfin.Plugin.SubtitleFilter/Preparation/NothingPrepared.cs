using MediaBrowser.Model.Dto;

namespace Jellyfin.Plugin.SubtitleFilter.Preparation;

/// <summary>
/// Stands in until titles can be prepared.
/// </summary>
public class NothingPrepared : IPreparedTitles
{
    /// <inheritdoc />
    public bool IsPrepared(MediaSourceInfo source) => false;
}
