using System.Security.Claims;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.SubtitleFilter.Configuration;
using Jellyfin.Plugin.SubtitleFilter.Filtering;
using Jellyfin.Plugin.SubtitleFilter.Preparation;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dlna;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;
using static Jellyfin.Plugin.SubtitleFilter.Tests.TestSources;

namespace Jellyfin.Plugin.SubtitleFilter.Tests;

public class FilteringMediaSourceManagerTests
{
    private readonly IMediaSourceManager _inner = Substitute.For<IMediaSourceManager>();
    private readonly IPreparedTitles _prepared = Substitute.For<IPreparedTitles>();
    private readonly ILogger<MediaSourceFilter> _logger = Substitute.For<ILogger<MediaSourceFilter>>();
    private readonly PluginConfiguration _configuration = new() { Languages = ["pt"], ShowUnknownLanguage = false };
    private readonly DefaultHttpContext _request = new();
    private readonly BaseItem _film = new Movie();
    private readonly User _user = new("someone", "auth", "reset");
    private readonly IMediaSourceManager _manager;

    public FilteringMediaSourceManagerTests()
    {
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(_request);
        _prepared.IsPrepared(Arg.Any<MediaSourceInfo>()).Returns(true);
        _manager = FilteringMediaSourceManager.Wrap(
            _inner, new MediaSourceFilter(TestLanguages.Create(), accessor, _prepared, () => _configuration, _logger));
    }

    [Fact]
    public void HiddenSubtitle_BecomesAPlaceholderInTheSamePosition()
    {
        UseApp("Jellyfin Web");
        var source = Source("a", External("eng"), Text("eng"), Text("por"));

        var result = Assert.Single(Details(source));

        Assert.Equal(
            [MediaStreamType.Video, MediaStreamType.Audio, MediaStreamType.Data, MediaStreamType.Data, MediaStreamType.Subtitle],
            result.MediaStreams.Select(s => s.Type));
        Assert.Equal([0, 1, 2, 3, 4], result.MediaStreams.Select(s => s.Index));
        Assert.Equal([false, false, true, false, false], result.MediaStreams.Select(s => s.IsExternal));
        Assert.Equal(["h264", "aac", "subrip", "subrip", "subrip"], result.MediaStreams.Select(s => s.Codec));
        Assert.All(result.MediaStreams.Where(s => s.Type == MediaStreamType.Data), s => Assert.Null(s.Language));
    }

    [Fact]
    public async Task Playback_IsFilteredToo()
    {
        UseApp("Jellyfin Web");
        Assert.Equal(["por"], VisibleSubtitles(await Playback(Source("a", Text("eng"), Text("por")))));
    }

    [Fact]
    public void StartingSubtitle_IsChosenFromTheFilteredList()
    {
        UseApp("Jellyfin Web");
        var source = Source("a", Text("eng"), Text("por"));
        source.DefaultSubtitleStreamIndex = 2;
        _inner.When(m => m.SetDefaultAudioAndSubtitleStreamIndices(_film, source, _user)).Do(_ =>
            source.DefaultSubtitleStreamIndex = source.MediaStreams.First(s => s.Type == MediaStreamType.Subtitle).Index);

        Details(source);

        Assert.Equal(3, source.DefaultSubtitleStreamIndex);
    }

    [Fact]
    public void WithoutAUser_NothingIsFiltered()
    {
        UseApp("Jellyfin Web");
        _inner.GetStaticMediaSources(_film, true, null).Returns([Source("a", Text("eng"))]);
        Assert.Equal(["eng"], VisibleSubtitles(_manager.GetStaticMediaSources(_film, true)));
    }

    [Fact]
    public void OutsideARequest_NothingIsFiltered() =>
        Assert.Equal(["eng"], VisibleSubtitles(Details(Source("a", Text("eng")))));

    [Fact]
    public void LiveTv_IsNotFiltered()
    {
        UseApp("Jellyfin Web");
        var channel = Source("a", Text("eng"));
        channel.IsInfiniteStream = true;
        Assert.Equal(["eng"], VisibleSubtitles(Details(channel)));
    }

    [Fact]
    public void OtherCalls_ReachJellyfinUnchanged()
    {
        MediaStream[] streams = [Text("eng")];
        var id = Guid.NewGuid();
        _inner.GetMediaStreams(id).Returns(streams);
        Assert.Same(streams, _manager.GetMediaStreams(id));
    }

    [Fact]
    public async Task JellyfinsOwnErrors_ArriveUnchanged()
    {
        _inner.GetStaticMediaSources(_film, true, _user).Throws(new FileNotFoundException("gone"));
        _inner.GetPlaybackMediaSources(_film, _user, true, true, CancellationToken.None)
            .Returns(Task.FromException<IReadOnlyList<MediaSourceInfo>>(new FileNotFoundException("gone")));

        Assert.Throws<FileNotFoundException>(() => _manager.GetStaticMediaSources(_film, true, _user));
        await Assert.ThrowsAsync<FileNotFoundException>(() => _manager.GetPlaybackMediaSources(_film, _user, true, true, CancellationToken.None));
    }

    [Fact]
    public async Task SendingSeparately_RemovesOnlyTheEmbeddedMethods()
    {
        UseApp("Jellyfin Android TV");
        var profile = SendProfile();

        Assert.Equal(["por"], VisibleSubtitles(await Playback(Source("a", Text("eng"), Text("por")))));

        Assert.Equal([SubtitleDeliveryMethod.External, SubtitleDeliveryMethod.Encode], profile.SubtitleProfiles.Select(p => p.Method));
    }

    [Fact]
    public async Task WhenPositionsStillMatch_TheProfileIsKept()
    {
        UseApp("Jellyfin Android TV");
        var profile = SendProfile();

        Assert.Equal(["por"], VisibleSubtitles(await Playback(Source("a", Text("por"), Text("eng")))));

        Assert.Equal(3, profile.SubtitleProfiles.Length);
    }

    [Fact]
    public void DetailsPage_ShowsTheListPlaybackWillUse()
    {
        UseApp("Jellyfin Android TV");
        var profile = SendProfile();
        Assert.Equal(["por"], VisibleSubtitles(Details(Source("a", Text("eng"), Text("por")))));
        Assert.Equal(3, profile.SubtitleProfiles.Length);

        _prepared.IsPrepared(Arg.Any<MediaSourceInfo>()).Returns(false);
        Assert.Equal(["eng", "por"], VisibleSubtitles(Details(Source("b", Text("eng"), Text("por")))));
    }

    [Fact]
    public async Task OneUnpreparedVersion_LeavesTheResponseAlone()
    {
        UseApp("Jellyfin Android TV");
        var profile = SendProfile();
        _prepared.IsPrepared(Arg.Is<MediaSourceInfo>(s => s.Id == "b")).Returns(false);

        var result = await Playback(Source("a", Text("eng"), Text("por")), Source("b", Text("eng"), Text("por")));

        Assert.Equal(["eng", "por", "eng", "por"], VisibleSubtitles(result));
        Assert.Equal(3, profile.SubtitleProfiles.Length);
    }

    [Fact]
    public async Task WithoutADeviceProfile_SeparateFilesCannotBeRequested()
    {
        UseApp("Jellyfin Android TV");
        Assert.Equal(["eng", "por"], VisibleSubtitles(await Playback(Source("a", Text("eng"), Text("por")))));
    }

    [Fact]
    public async Task AnErrorWhileFiltering_RestoresEverythingAndIsLogged()
    {
        UseApp("Jellyfin Android TV");
        var profile = SendProfile();
        var profiles = profile.SubtitleProfiles;
        var first = Source("a", Text("eng"), Text("por"));
        var second = Source("b", Text("eng"), Text("por"));
        first.DefaultAudioStreamIndex = 1;
        first.DefaultSubtitleStreamIndex = 2;
        _inner.When(m => m.SetDefaultAudioAndSubtitleStreamIndices(_film, first, _user)).Do(_ =>
        {
            first.DefaultAudioStreamIndex = null;
            first.DefaultSubtitleStreamIndex = 3;
        });
        _inner.When(m => m.SetDefaultAudioAndSubtitleStreamIndices(_film, second, _user)).Throw(new InvalidOperationException("broken"));

        Assert.Equal(["eng", "por", "eng", "por"], VisibleSubtitles(await Playback(first, second)));

        Assert.Equal(1, first.DefaultAudioStreamIndex);
        Assert.Equal(2, first.DefaultSubtitleStreamIndex);
        Assert.Same(profiles, profile.SubtitleProfiles);
        Assert.Contains(_logger.ReceivedCalls(), c => LogLevel.Error.Equals(c.GetArguments()[0]));
    }

    private void UseApp(string client) =>
        _request.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("Jellyfin-Client", client)]));

    private DeviceProfile SendProfile()
    {
        var profile = new DeviceProfile
        {
            SubtitleProfiles =
            [
                new() { Format = "subrip", Method = SubtitleDeliveryMethod.Embed },
                new() { Format = "subrip", Method = SubtitleDeliveryMethod.External },
                new() { Format = "ass", Method = SubtitleDeliveryMethod.Encode }
            ]
        };
        DeviceProfileCaptureTests.Capture(_request, new PlaybackInfoDto { DeviceProfile = profile });
        return profile;
    }

    private IReadOnlyList<MediaSourceInfo> Details(params MediaSourceInfo[] sources)
    {
        _inner.GetStaticMediaSources(_film, true, _user).Returns(sources);
        return _manager.GetStaticMediaSources(_film, true, _user);
    }

    private Task<IReadOnlyList<MediaSourceInfo>> Playback(params MediaSourceInfo[] sources)
    {
        _inner.GetPlaybackMediaSources(_film, _user, true, true, CancellationToken.None).Returns(sources);
        return _manager.GetPlaybackMediaSources(_film, _user, true, true, CancellationToken.None);
    }

    private static IEnumerable<string> VisibleSubtitles(IEnumerable<MediaSourceInfo> sources) =>
        sources.SelectMany(s => s.MediaStreams).Where(s => s.Type == MediaStreamType.Subtitle).Select(s => s.Language);
}
