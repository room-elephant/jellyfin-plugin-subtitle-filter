using System.Runtime.CompilerServices;
using Jellyfin.Plugin.SubtitleFilter.Api;
using Jellyfin.Plugin.SubtitleFilter.Configuration;
using Jellyfin.Plugin.SubtitleFilter.Filtering;
using Jellyfin.Plugin.SubtitleFilter.Preparation;
using MediaBrowser.Common.Api;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.IO;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Plugins;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using static Jellyfin.Plugin.SubtitleFilter.Tests.TestSources;

namespace Jellyfin.Plugin.SubtitleFilter.Tests;

public sealed class SettingsPageTests : IDisposable
{
    private readonly string _film = Path.GetTempFileName();
    private readonly SubtitleFilterController _controller;

    public SettingsPageTests()
    {
        var waiting = Source("a", Text("eng"), Text("por"));
        waiting.Path = _film;
        var item = new Movie();
        var library = Substitute.For<ILibraryManager>();
        library.GetItemList(Arg.Any<InternalItemsQuery>()).Returns([item]);
        var mediaSources = Substitute.For<IMediaSourceManager>();
        mediaSources.GetStaticMediaSources(item, false).Returns([waiting]);
        var prepared = new PreparedTitles(Substitute.For<IPathManager>(), () => _film + ".json", NullLogger<PreparedTitles>.Instance);
        var languages = TestLanguages.Create();
        var titles = new TitlesToPrepare(library, mediaSources, languages, prepared, () => new PluginConfiguration { Languages = ["pt"] });
        _controller = new SubtitleFilterController(titles, languages);
    }

    public void Dispose() => File.Delete(_film);

    [Fact]
    public void Page_IsEmbedded()
    {
        var plugin = Assert.IsAssignableFrom<IHasWebPages>(RuntimeHelpers.GetUninitializedObject(typeof(Plugin)));
        var page = Assert.Single(plugin.GetPages());
        Assert.Equal("Subtitle Filter", page.Name);
        using var content = typeof(Plugin).Assembly.GetManifestResourceStream(page.EmbeddedResourcePath);
        Assert.NotNull(content);
        Assert.Contains(((Plugin)plugin).Id.ToString(), new StreamReader(content).ReadToEnd(), StringComparison.Ordinal);
    }

    [Fact]
    public void Status_CountsTheTitlesWaiting() => Assert.Equal(1, _controller.GetStatus().Waiting);

    [Fact]
    public void OnlyAdministrators_CanUseIt()
    {
        var authorize = Assert.Single(typeof(SubtitleFilterController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
        Assert.Equal(Policies.RequiresElevation, authorize.Policy);
    }

    [Fact]
    public void Languages_IncludeThoseThatShareAName()
    {
        var codes = _controller.GetLanguages().Where(l => l.Name == "Chinese (Simplified)").Select(l => l.Code);
        Assert.Equal(["zh-cn", "zh-hans"], codes);
    }

    [Fact]
    public void Languages_LeaveOutCodesThatNameNoLanguage()
    {
        var codes = _controller.GetLanguages().Select(l => l.Code).ToList();
        Assert.Contains("fil", codes);
        Assert.DoesNotContain("und", codes);
        Assert.DoesNotContain("mul", codes);
        Assert.DoesNotContain("zxx", codes);
        Assert.DoesNotContain(string.Empty, codes);
    }

    [Fact]
    public void EveryLanguageOffered_CanBeMatched()
    {
        Assert.NotEmpty(_controller.GetLanguages());
        Assert.All(_controller.GetLanguages(), language =>
        {
            var rule = new LanguageRule(TestLanguages.Create(), new PluginConfiguration { Languages = [language.Code] });
            Assert.False(rule.HidesNothing);
            Assert.True(rule.IsVisible(new MediaStream { Type = MediaStreamType.Subtitle, Language = language.Code }));
        });
    }
}
