using Jellyfin.Plugin.SubtitleFilter.Configuration;
using Jellyfin.Plugin.SubtitleFilter.Filtering;
using MediaBrowser.Model.Entities;
using Xunit;

namespace Jellyfin.Plugin.SubtitleFilter.Tests;

public class LanguageRuleTests
{
    [Theory]
    [InlineData("por")]
    [InlineData("POR")]
    [InlineData("pt")]
    [InlineData("pt-PT")]
    [InlineData("pt-BR")]
    public void GeneralLanguage_ShowsItsRegions(string track) => Assert.True(IsVisible(track, "pt"));

    [Fact]
    public void GeneralLanguage_ShowsARegionWithItsOwnThreeLetterCode()
    {
        Assert.True(IsVisible("fr-ca", "fr"));
        Assert.False(IsVisible("fr-ca", "pt"));
        Assert.False(IsVisible("fre", "fr-ca"));
    }

    [Theory]
    [InlineData("eng")]
    [InlineData("spa")]
    [InlineData("es-419")]
    public void OtherLanguages_AreHidden(string track) => Assert.False(IsVisible(track, "pt"));

    [Theory]
    [InlineData("pt-BR", true)]
    [InlineData("pt-br", true)]
    [InlineData("por", false)]
    [InlineData("pt-PT", false)]
    public void RegionalLanguage_ShowsOnlyItsOwnTag(string track, bool visible) =>
        Assert.Equal(visible, IsVisible(track, "pt-br"));

    [Theory]
    [InlineData("fre")]
    [InlineData("fra")]
    public void CodesForTheSameLanguage_AreEqual(string track) => Assert.True(IsVisible(track, "fr"));

    [Fact]
    public void LanguageWithOnlyAThreeLetterCode_CanBeChosen() => Assert.True(IsVisible("fil", "fil"));

    [Fact]
    public void SeveralLanguages_AreAllShown()
    {
        Assert.True(IsVisible("eng", "pt", "en"));
        Assert.True(IsVisible("por", "pt", "en"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("und")]
    [InlineData("UND")]
    [InlineData("unknown")]
    [InlineData("undetermined")]
    [InlineData("mul")]
    [InlineData("zxx")]
    [InlineData("qqq")]
    public void UnknownLanguage_FollowsTheCheckbox(string? track)
    {
        Assert.True(Rule(true, "pt").IsVisible(Subtitle(track)));
        Assert.False(Rule(false, "pt").IsVisible(Subtitle(track)));
    }

    [Fact]
    public void ForcedTrack_FollowsItsLanguage()
    {
        var forced = Subtitle("eng");
        forced.IsForced = true;
        Assert.False(Rule(true, "pt").IsVisible(forced));
    }

    [Fact]
    public void EmptyList_HidesNothing()
    {
        Assert.True(Rule(false).HidesNothing);
        Assert.True(Rule(false).IsVisible(Subtitle("eng")));
        Assert.True(Rule(false).IsVisible(Subtitle(null)));
    }

    [Fact]
    public void OnlyCodesJellyfinDoesNotKnow_HideNothing()
    {
        Assert.True(Rule(false, "qqq", string.Empty).HidesNothing);
        Assert.True(Rule(false, "qqq", string.Empty).IsVisible(Subtitle("eng")));
    }

    [Fact]
    public void CodeJellyfinDoesNotKnow_IsIgnoredBesideOthers()
    {
        var rule = Rule(true, "qqq", "pt");
        Assert.False(rule.HidesNothing);
        Assert.True(rule.IsVisible(Subtitle("por")));
        Assert.False(rule.IsVisible(Subtitle("eng")));
    }

    private static bool IsVisible(string track, params string[] languages) =>
        Rule(true, languages).IsVisible(Subtitle(track));

    private static LanguageRule Rule(bool showUnknown, params string[] languages) =>
        new(TestLanguages.Create(), new PluginConfiguration { Languages = languages, ShowUnknownLanguage = showUnknown });

    private static MediaStream Subtitle(string? language) =>
        new() { Type = MediaStreamType.Subtitle, Language = language };
}
