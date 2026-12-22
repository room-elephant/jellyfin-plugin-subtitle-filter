using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.SubtitleFilter.Configuration;
using Jellyfin.Plugin.SubtitleFilter.Preparation;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dlna;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Globalization;
using MediaBrowser.Model.MediaInfo;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SubtitleFilter.Filtering;

/// <summary>
/// Hides unwanted subtitles in the media sources prepared for one user's request.
/// </summary>
public class MediaSourceFilter
{
    private const string ClientClaim = "Jellyfin-Client";

    private readonly ILocalizationManager _localization;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IPreparedTitles _preparedTitles;
    private readonly Func<PluginConfiguration> _configuration;
    private readonly ILogger<MediaSourceFilter> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="MediaSourceFilter"/> class.
    /// </summary>
    /// <param name="localization">Jellyfin's languages.</param>
    /// <param name="httpContextAccessor">The current request.</param>
    /// <param name="preparedTitles">Which titles are prepared.</param>
    /// <param name="configuration">Reads the plugin's current settings.</param>
    /// <param name="logger">The logger.</param>
    public MediaSourceFilter(ILocalizationManager localization, IHttpContextAccessor httpContextAccessor, IPreparedTitles preparedTitles, Func<PluginConfiguration> configuration, ILogger<MediaSourceFilter> logger)
    {
        _localization = localization;
        _httpContextAccessor = httpContextAccessor;
        _preparedTitles = preparedTitles;
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>
    /// Filters the versions of a title in place. If that fails or is not safe, they are left as Jellyfin made them.
    /// </summary>
    /// <param name="mediaSourceManager">Jellyfin's own service, which chooses the starting subtitle.</param>
    /// <param name="item">The title.</param>
    /// <param name="sources">The versions of the title.</param>
    /// <param name="user">The user.</param>
    /// <param name="isPlayback">Whether the request starts playback, rather than showing the title.</param>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "A long menu is better than a title that does not play.")]
    public void Apply(IMediaSourceManager mediaSourceManager, BaseItem item, IReadOnlyList<MediaSourceInfo> sources, User user, bool isPlayback)
    {
        ArgumentNullException.ThrowIfNull(mediaSourceManager);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(sources);

        HttpContext? request = _httpContextAccessor.HttpContext;
        AppKind app = ClientApps.KindOf(request?.User.FindFirst(ClientClaim)?.Value);
        if (app == AppKind.Unsupported || sources.Any(source => source.IsInfiniteStream))
        {
            return;
        }

        DeviceProfile? profile = DeviceProfileCapture.Of(request);
        SubtitleProfile[]? subtitleProfiles = profile?.SubtitleProfiles;
        SourceState[] before = [.. sources.Select(SourceState.Of)];
        try
        {
            LanguageRule rule = new(_localization, _configuration());
            FilterAction action = FilterDecision.For(app, sources, rule, _preparedTitles.IsPrepared);
            bool sendSeparately = isPlayback && action == FilterAction.RelabelAndSendSeparately;
            if (action == FilterAction.LeaveAlone || (sendSeparately && profile is null))
            {
                return;
            }

            foreach (MediaSourceInfo source in sources)
            {
                Relabel(source, rule);
                mediaSourceManager.SetDefaultAudioAndSubtitleStreamIndices(item, source, user);
            }

            if (sendSeparately)
            {
                profile!.SubtitleProfiles = [.. profile.SubtitleProfiles.Where(p => p.Method != SubtitleDeliveryMethod.Embed)];
            }
        }
        catch (Exception exception)
        {
            foreach (SourceState state in before)
            {
                state.Restore();
            }

            if (profile is not null)
            {
                profile.SubtitleProfiles = subtitleProfiles!;
            }

            _logger.LogError(exception, "Could not filter the subtitles of {Title}, so its full list is shown", item.Name);
        }
    }

    // Apps look tracks up by position or index, so a hidden track keeps its place under a type they do not show.
    private static void Relabel(MediaSourceInfo source, LanguageRule rule) =>
        source.MediaStreams =
        [
            .. source.MediaStreams.Select(stream => stream.Type != MediaStreamType.Subtitle || rule.IsVisible(stream)
                ? stream
                : new MediaStream { Type = MediaStreamType.Data, Index = stream.Index, Codec = stream.Codec, IsExternal = stream.IsExternal })
        ];

    private sealed record SourceState(
        MediaSourceInfo Source,
        IReadOnlyList<MediaStream> Streams,
        int? AudioIndex,
        AudioIndexSource AudioIndexSource,
        int? SubtitleIndex)
    {
        public static SourceState Of(MediaSourceInfo source) => new(
            source, source.MediaStreams, source.DefaultAudioStreamIndex, source.DefaultAudioIndexSource, source.DefaultSubtitleStreamIndex);

        public void Restore()
        {
            Source.MediaStreams = Streams;
            Source.DefaultAudioStreamIndex = AudioIndex;
            Source.DefaultAudioIndexSource = AudioIndexSource;
            Source.DefaultSubtitleStreamIndex = SubtitleIndex;
        }
    }
}
