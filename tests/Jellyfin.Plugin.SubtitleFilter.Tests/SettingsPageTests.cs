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
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using static Jellyfin.Plugin.SubtitleFilter.Tests.TestSources;

namespace Jellyfin.Plugin.SubtitleFilter.Tests;

public sealed class SettingsPageTests : IDisposable
{
    private readonly string _film = Path.GetTempFileName();
    private readonly SubtitleFilterController _controller;
    private readonly PreparedTitles _prepared;
    private readonly MediaSourceInfo _waiting = Source("a", Text("eng"), Text("por"));
    private readonly ITaskManager _tasks = Substitute.For<ITaskManager>();

    public SettingsPageTests()
    {
        _waiting.Path = _film;
        var item = new Movie();
        var library = Substitute.For<ILibraryManager>();
        library.GetItemList(Arg.Any<InternalItemsQuery>()).Returns([item]);
        var mediaSources = Substitute.For<IMediaSourceManager>();
        mediaSources.GetStaticMediaSources(item, false).Returns([_waiting]);
        _prepared = new PreparedTitles(Substitute.For<IPathManager>(), () => _film + ".json", NullLogger<PreparedTitles>.Instance);
        var languages = TestLanguages.Create();
        var titles = new TitlesToPrepare(library, mediaSources, languages, _prepared, () => new PluginConfiguration { Languages = ["pt"] });
        _controller = new SubtitleFilterController(titles, _prepared, _tasks, languages);
    }

    public void Dispose()
    {
        File.Delete(_film);
        File.Delete(_film + ".json");
    }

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
    public void Status_CountsTheTitlesWaiting() => Assert.Equal(new PreparationStatus(1, 0), _controller.GetStatus());

    [Fact]
    public void Status_CountsTheTitlesThatFailed()
    {
        _prepared.MarkFailed(_waiting, FileState.Of(_film)!.Value);
        Assert.Equal(new PreparationStatus(0, 1), _controller.GetStatus());
    }

    [Fact]
    public void Retry_QueuesFailedTitlesAgain()
    {
        _prepared.MarkFailed(_waiting, FileState.Of(_film)!.Value);
        Assert.IsType<NoContentResult>(_controller.Retry());
        Assert.Equal(new PreparationStatus(1, 0), _controller.GetStatus());
        _tasks.Received(1).CancelIfRunningAndQueue<PrepareSubtitlesTask>();
    }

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
