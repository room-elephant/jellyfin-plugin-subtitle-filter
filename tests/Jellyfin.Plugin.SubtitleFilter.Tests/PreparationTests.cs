using Jellyfin.Plugin.SubtitleFilter.Configuration;
using Jellyfin.Plugin.SubtitleFilter.Preparation;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.IO;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.MediaInfo;
using MediaBrowser.Model.Serialization;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using static Jellyfin.Plugin.SubtitleFilter.Tests.TestSources;

namespace Jellyfin.Plugin.SubtitleFilter.Tests;

public sealed class PreparationTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("subtitle-filter").FullName;
    private readonly IPathManager _paths = Substitute.For<IPathManager>();
    private readonly ISubtitleEncoder _encoder = Substitute.For<ISubtitleEncoder>();
    private readonly ILibraryManager _library = Substitute.For<ILibraryManager>();
    private readonly IMediaSourceManager _mediaSources = Substitute.For<IMediaSourceManager>();
    private readonly PluginConfiguration _configuration = new() { Languages = ["pt"], ShowUnknownLanguage = false };
    private readonly List<BaseItem> _items = [];
    private readonly Dictionary<string, Action> _extractions = [];
    private readonly PreparedTitles _prepared;

    public PreparationTests()
    {
        _paths.GetSubtitleFolderPath(Arg.Any<string>()).Returns(call => Path.Combine(_folder, "cache", call.Arg<string>()));
        _library.GetItemList(Arg.Any<InternalItemsQuery>()).Returns(_ => _items);
        _encoder.ExtractAllExtractableSubtitles(Arg.Any<MediaSourceInfo>(), Arg.Any<CancellationToken>())
            .Returns(call => Run(call.Arg<MediaSourceInfo>()));
        _prepared = OpenRecord();
    }

    private string RecordPath => Path.Combine(_folder, "settings", "prepared.json");

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void PreparedTitle_StaysPreparedAfterARestart()
    {
        var film = PreparedFilm();
        Assert.True(_prepared.IsPrepared(film));
        Assert.True(OpenRecord().IsPrepared(film));
    }

    [Fact]
    public void NewTitle_IsNotPrepared()
    {
        var film = Film("a");
        Extract(film);
        Assert.False(_prepared.IsPrepared(film));
        Assert.False(_prepared.HasFailed(film));
    }

    [Fact]
    public void ChangedSize_NeedsPreparingAgain()
    {
        var film = PreparedFilm();
        var date = File.GetLastWriteTimeUtc(film.Path);
        File.AppendAllText(film.Path, "more");
        File.SetLastWriteTimeUtc(film.Path, date);
        Assert.False(_prepared.IsPrepared(film));
    }

    [Fact]
    public void ChangedDate_NeedsPreparingAgain()
    {
        var film = PreparedFilm();
        File.SetLastWriteTimeUtc(film.Path, DateTime.UtcNow.AddDays(-3));
        Assert.False(_prepared.IsPrepared(film));
    }

    [Fact]
    public void DeletedFilm_IsNotPrepared()
    {
        var film = PreparedFilm();
        File.Delete(film.Path);
        Assert.False(_prepared.IsPrepared(film));
    }

    [Fact]
    public void LinkedFilm_NeedsPreparingAgainWhenItsTargetChanges()
    {
        var film = LinkedFilm();
        Extract(film);
        _prepared.MarkPrepared(film, FileState.Of(film.Path)!.Value);
        Assert.True(_prepared.IsPrepared(film));

        File.AppendAllText(Target(film), "more");
        Assert.False(_prepared.IsPrepared(film));
    }

    [Fact]
    public void LinkThatLeadsNowhere_HasNoState()
    {
        var loop = Path.Combine(_folder, "loop.mkv");
        File.CreateSymbolicLink(loop, loop);
        Assert.Null(FileState.Of(loop));
    }

    [Fact]
    public async Task LinkedFilm_IsNotBlamedWhileItsTargetIsMissing()
    {
        var film = LinkedFilm();
        AddItem(film);
        _extractions[film.Id] = () => { };
        File.Move(Target(film), Target(film) + ".away");

        await RunTask();
        Assert.Empty(Titles().Find());

        File.Move(Target(film) + ".away", Target(film));
        Assert.Equal([film], Titles().Find());
    }

    [Fact]
    public void MissingExtractedFile_NeedsPreparingAgain()
    {
        var film = PreparedFilm();
        File.Delete(Extracted(film, 3));
        File.WriteAllText(Extracted(film, 3) + ".meta", "Jellyfin's own note beside the file");
        Assert.False(_prepared.IsPrepared(film));
    }

    [Fact]
    public void EmptyExtractedFile_NeedsPreparingAgain()
    {
        var film = PreparedFilm();
        File.WriteAllText(Extracted(film, 2), string.Empty);
        Assert.False(_prepared.IsPrepared(film));
    }

    [Fact]
    public void FailedTitle_IsForgivenWhenItsFileChanges()
    {
        var film = Film("a");
        _prepared.MarkFailed(film, FileState.Of(film.Path)!.Value);
        Assert.True(OpenRecord().HasFailed(film));
        Assert.False(_prepared.IsPrepared(film));

        File.AppendAllText(film.Path, "more");
        Assert.False(_prepared.HasFailed(film));
    }

    [Fact]
    public void ForgetFailures_KeepsPreparedTitles()
    {
        var prepared = PreparedFilm();
        var failed = Film("failed");
        _prepared.MarkFailed(failed, FileState.Of(failed.Path)!.Value);

        _prepared.ForgetFailures();

        Assert.False(_prepared.HasFailed(failed));
        Assert.False(OpenRecord().HasFailed(failed));
        Assert.True(OpenRecord().IsPrepared(prepared));
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("null")]
    [InlineData("")]
    public void DamagedRecord_StartsEmpty(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(RecordPath)!);
        File.WriteAllText(RecordPath, content);
        var film = PreparedFilm();
        Assert.True(OpenRecord().IsPrepared(film));
    }

    [Fact]
    public void Record_IsNotTouchedBeforeItIsNeeded() =>
        Assert.NotNull(new PreparedTitles(_paths, () => throw new InvalidOperationException("no plugin yet"), NullLogger<PreparedTitles>.Instance));

    [Fact]
    public void Find_ReturnsTitlesThatShift()
    {
        var film = Film("a");
        AddItem(film);
        AddItem(Source("steady", Text("por"), Text("eng")));
        Assert.Equal([film], Titles().Find());
    }

    [Fact]
    public void Find_SkipsWhatCannotOrNeedNotBePrepared()
    {
        AddItem(PreparedFilm());
        var failed = Film("failed");
        _prepared.MarkFailed(failed, FileState.Of(failed.Path)!.Value);
        AddItem(failed);
        var remote = Film("remote");
        remote.Protocol = MediaProtocol.Http;
        AddItem(remote);
        var missing = Film("missing");
        File.Delete(missing.Path);
        AddItem(missing);
        var image = Film("image");
        image.MediaStreams = Source("x", Text("eng"), Image("por")).MediaStreams;
        AddItem(image);
        Assert.Empty(Titles().Find());
    }

    [Fact]
    public void Find_IncludesEveryVersionThatWillBeSentSeparately()
    {
        var film = Film("a");
        var steady = Film("steady");
        steady.MediaStreams = Source("x", Text("por")).MediaStreams;
        AddItem(film, steady);
        AddItem(film);
        Assert.Equal([film, steady], Titles().Find());
    }

    [Fact]
    public void Find_ReturnsNothingWithoutLanguages()
    {
        AddItem(Film("a"));
        _configuration.Languages = [];
        Assert.Empty(Titles().Find());
    }

    [Fact]
    public async Task Task_PreparesEachTitleOnce()
    {
        var film = Film("a");
        AddItem(film);

        await RunTask();
        await RunTask();

        Assert.True(_prepared.IsPrepared(film));
        await _encoder.Received(1).ExtractAllExtractableSubtitles(film, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Task_ContinuesAfterATitleFailsAndDoesNotRetryIt()
    {
        var silent = Film("silent");
        var throwing = Film("throwing");
        var good = Film("good");
        AddItem(silent);
        AddItem(throwing);
        AddItem(good);
        _extractions[silent.Id] = () => { };
        _extractions[throwing.Id] = () => throw new IOException("broken");

        await RunTask();

        Assert.True(_prepared.IsPrepared(good));
        Assert.True(_prepared.HasFailed(silent));
        Assert.True(_prepared.HasFailed(throwing));
        Assert.Empty(Titles().Find());
    }

    [Fact]
    public async Task Task_WhenCancelled_BlamesNoTitle()
    {
        var film = Film("a");
        var next = Film("next");
        AddItem(film);
        AddItem(next);
        using var cancel = new CancellationTokenSource();

        // Jellyfin's extraction swallows its own cancellation and returns normally.
        _extractions[film.Id] = cancel.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunTask(cancel.Token));

        Assert.False(_prepared.HasFailed(film));
        await _encoder.DidNotReceive().ExtractAllExtractableSubtitles(next, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Task_DoesNotTrustAFileReplacedDuringExtraction()
    {
        var film = Film("a");
        AddItem(film);
        _extractions[film.Id] = () =>
        {
            Extract(film);
            File.AppendAllText(film.Path, "replaced");
        };

        await RunTask();

        Assert.False(_prepared.IsPrepared(film));
        Assert.Equal([film], Titles().Find());
    }

    [Fact]
    public void Task_RunsEveryNight()
    {
        var trigger = Assert.Single(NewTask().GetDefaultTriggers());
        Assert.Equal(TaskTriggerInfoType.DailyTrigger, trigger.Type);
        Assert.Equal(TimeSpan.FromHours(3).Ticks, trigger.TimeOfDayTicks);
    }

    [Fact]
    public async Task LibraryScan_QueuesTheTask()
    {
        var tasks = Substitute.For<ITaskManager>();
        await new PrepareAfterScan(tasks).Run(new Progress<double>(), CancellationToken.None);
        tasks.Received(1).QueueScheduledTask<PrepareSubtitlesTask>();
    }

    [Fact]
    public async Task SettingsChange_RestartsTheTask()
    {
        var applicationPaths = Substitute.For<IApplicationPaths>();
        applicationPaths.PluginsPath.Returns(_folder);
        applicationPaths.PluginConfigurationsPath.Returns(_folder);
        var plugin = new Plugin(applicationPaths, Substitute.For<IXmlSerializer>());
        var tasks = Substitute.For<ITaskManager>();
        var listener = new PrepareAfterSettingsChange(tasks);

        await listener.StartAsync(CancellationToken.None);
        plugin.UpdateConfiguration(new PluginConfiguration());
        tasks.Received(1).CancelIfRunningAndQueue<PrepareSubtitlesTask>();

        await listener.StopAsync(CancellationToken.None);
        plugin.UpdateConfiguration(new PluginConfiguration());
        tasks.Received(1).CancelIfRunningAndQueue<PrepareSubtitlesTask>();
    }

    [Fact]
    public async Task SettingsListener_StartsWithoutThePlugin()
    {
        typeof(Plugin).GetProperty(nameof(Plugin.Instance))!.SetValue(null, null);
        var listener = new PrepareAfterSettingsChange(Substitute.For<ITaskManager>());
        await listener.StartAsync(CancellationToken.None);
        await listener.StopAsync(CancellationToken.None);
    }

    private PreparedTitles OpenRecord() => new(_paths, () => RecordPath, NullLogger<PreparedTitles>.Instance);

    private TitlesToPrepare Titles() => new(_library, _mediaSources, TestLanguages.Create(), _prepared, () => _configuration);

    private PrepareSubtitlesTask NewTask() => new(Titles(), _prepared, _encoder, NullLogger<PrepareSubtitlesTask>.Instance);

    private Task RunTask(CancellationToken cancellationToken = default) => NewTask().ExecuteAsync(new Progress<double>(), cancellationToken);

    private MediaSourceInfo Film(string id)
    {
        var source = Source(id, Text("eng"), Text("por"));
        source.Protocol = MediaProtocol.File;
        source.Path = Path.Combine(_folder, id + ".mkv");
        File.WriteAllText(source.Path, "film");
        return source;
    }

    private MediaSourceInfo LinkedFilm()
    {
        var film = Film("linked");
        File.Move(film.Path, Target(film));
        File.CreateSymbolicLink(film.Path, Target(film));
        return film;
    }

    private string Target(MediaSourceInfo film) => film.Path + ".target";

    private MediaSourceInfo PreparedFilm()
    {
        var film = Film("prepared");
        Extract(film);
        _prepared.MarkPrepared(film, FileState.Of(film.Path)!.Value);
        return film;
    }

    private void AddItem(params MediaSourceInfo[] versions)
    {
        var item = new Movie { Id = Guid.NewGuid() };
        _items.Add(item);
        _mediaSources.GetStaticMediaSources(item, false).Returns(versions);
    }

    private string Extracted(MediaSourceInfo source, int index) => Path.Combine(_folder, "cache", source.Id, index + ".srt");

    private async Task Run(MediaSourceInfo source)
    {
        await Task.Yield();
        _extractions.GetValueOrDefault(source.Id, () => Extract(source))();
    }

    private void Extract(MediaSourceInfo source)
    {
        Directory.CreateDirectory(Path.Combine(_folder, "cache", source.Id));
        foreach (var subtitle in source.MediaStreams.Where(s => s.IsTextSubtitleStream))
        {
            File.WriteAllText(Extracted(source, subtitle.Index), "1");
        }
    }
}
