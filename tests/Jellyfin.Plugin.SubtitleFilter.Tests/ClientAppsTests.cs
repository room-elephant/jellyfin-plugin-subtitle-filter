using Jellyfin.Plugin.SubtitleFilter.Filtering;
using Xunit;

namespace Jellyfin.Plugin.SubtitleFilter.Tests;

public class ClientAppsTests
{
    [Theory]
    [InlineData("Jellyfin Web")]
    [InlineData("jellyfin web")]
    [InlineData("Jellyfin for WebOS")]
    [InlineData("Jellyfin for Tizen")]
    [InlineData("Jellyfin for Android")]
    [InlineData("Jellyfin Android")]
    public void AppsThatFindByPosition(string client) =>
        Assert.Equal(AppKind.FindsByPosition, ClientApps.KindOf(client));

    [Theory]
    [InlineData("Jellyfin for Android TV")]
    [InlineData("jellyfin for android tv")]
    [InlineData("Jellyfin Android TV")]
    [InlineData("Android TV")]
    [InlineData("Jellyfin Desktop")]
    [InlineData("Jellyfin Media Player")]
    public void AppsThatCountTracks(string client) =>
        Assert.Equal(AppKind.CountsTracks, ClientApps.KindOf(client));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Infuse")]
    [InlineData("Swiftfin")]
    [InlineData("Jellyfin iOS")]
    [InlineData("Some Web Player")]
    public void EverythingElse_IsUnsupported(string? client) =>
        Assert.Equal(AppKind.Unsupported, ClientApps.KindOf(client));
}
