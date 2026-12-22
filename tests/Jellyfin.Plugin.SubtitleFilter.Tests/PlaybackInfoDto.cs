using MediaBrowser.Model.Dlna;

namespace Jellyfin.Plugin.SubtitleFilter.Tests;

/// <summary>Has the name and the property of Jellyfin's own type, which it does not publish in a package.</summary>
public class PlaybackInfoDto
{
    public DeviceProfile? DeviceProfile { get; set; }
}
