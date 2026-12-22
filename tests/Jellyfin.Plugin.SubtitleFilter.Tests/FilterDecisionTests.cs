using Jellyfin.Plugin.SubtitleFilter.Configuration;
using Jellyfin.Plugin.SubtitleFilter.Filtering;
using MediaBrowser.Model.Dto;
using Xunit;
using static Jellyfin.Plugin.SubtitleFilter.Tests.TestSources;

namespace Jellyfin.Plugin.SubtitleFilter.Tests;

public class FilterDecisionTests
{
    private static readonly MediaSourceInfo _shifting = Source("shifting", Text("eng"), Text("por"));

    [Fact]
    public void UnsupportedApp_IsLeftAlone() =>
        Assert.Equal(FilterAction.LeaveAlone, Decide(AppKind.Unsupported, true, _shifting));

    [Fact]
    public void EmptyLanguageList_IsLeftAlone()
    {
        var nothing = new LanguageRule(TestLanguages.Create(), new PluginConfiguration());
        Assert.Equal(FilterAction.LeaveAlone, FilterDecision.For(AppKind.FindsByPosition, [_shifting], nothing, _ => true));
    }

    [Fact]
    public void AppThatFindsByPosition_OnlyNeedsRelabelling() =>
        Assert.Equal(FilterAction.Relabel, Decide(AppKind.FindsByPosition, false, _shifting, Source("image", Image("eng"), Image("por"))));

    [Fact]
    public void NoVisibleTrackAfterAHiddenOne_OnlyNeedsRelabelling() =>
        Assert.Equal(FilterAction.Relabel, Decide(AppKind.CountsTracks, false, Source("a", Image("por"), Text("eng"))));

    [Fact]
    public void ExternalTracks_NeverCauseAShift()
    {
        Assert.Equal(FilterAction.Relabel, Decide(AppKind.CountsTracks, false, Source("a", External("eng"), Text("por"))));
        Assert.Equal(FilterAction.Relabel, Decide(AppKind.CountsTracks, false, Source("a", Text("eng"), External("por"))));
    }

    [Fact]
    public void VisibleImageTrackThatShifts_IsLeftAlone() =>
        Assert.Equal(FilterAction.LeaveAlone, Decide(AppKind.CountsTracks, true, Source("a", Text("eng"), Image("por"))));

    [Fact]
    public void VisibleImageTrackBesideATextTrackThatShifts_IsLeftAlone() =>
        Assert.Equal(FilterAction.LeaveAlone, Decide(AppKind.CountsTracks, true, Source("a", Image("por"), Text("eng"), Text("por"))));

    [Fact]
    public void HiddenImageTrack_DoesNotMatter() =>
        Assert.Equal(FilterAction.RelabelAndSendSeparately, Decide(AppKind.CountsTracks, true, Source("a", Image("eng"), Text("por"))));

    [Fact]
    public void UnpreparedTitleThatShifts_IsLeftAlone() =>
        Assert.Equal(FilterAction.LeaveAlone, Decide(AppKind.CountsTracks, false, _shifting));

    [Fact]
    public void PreparedTitleThatShifts_IsSentSeparately() =>
        Assert.Equal(FilterAction.RelabelAndSendSeparately, Decide(AppKind.CountsTracks, true, _shifting));

    [Fact]
    public void OneUnpreparedVersion_LeavesAllVersionsAlone()
    {
        var other = Source("other", Text("eng"), Text("por"));
        Assert.Equal(FilterAction.LeaveAlone, FilterDecision.For(AppKind.CountsTracks, [_shifting, other], Portuguese, s => s.Id == "shifting"));
    }

    [Fact]
    public void UnpreparedVersionThatDoesNotShift_StillLeavesAllVersionsAlone()
    {
        var steady = Source("steady", Text("por"));
        Assert.Equal(FilterAction.LeaveAlone, FilterDecision.For(AppKind.CountsTracks, [_shifting, steady], Portuguese, s => s.Id == "shifting"));
        Assert.Equal([_shifting, steady], FilterDecision.SourcesToSendSeparately([_shifting, steady], Portuguese));
    }

    [Fact]
    public void VersionWithoutVisibleEmbeddedTracks_NeedsNoPreparing()
    {
        var plain = Source("plain", Text("eng"), External("por"));
        Assert.Equal(FilterAction.RelabelAndSendSeparately, FilterDecision.For(AppKind.CountsTracks, [_shifting, plain], Portuguese, s => s.Id == "shifting"));
        Assert.Equal([_shifting], FilterDecision.SourcesToSendSeparately([_shifting, plain], Portuguese));
    }

    private static FilterAction Decide(AppKind app, bool prepared, params MediaSourceInfo[] sources) =>
        FilterDecision.For(app, sources, Portuguese, _ => prepared);
}
