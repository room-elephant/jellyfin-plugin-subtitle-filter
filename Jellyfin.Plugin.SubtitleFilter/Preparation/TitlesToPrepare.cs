using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.SubtitleFilter.Api;
using Jellyfin.Plugin.SubtitleFilter.Configuration;
using Jellyfin.Plugin.SubtitleFilter.Filtering;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Globalization;
using MediaBrowser.Model.MediaInfo;

namespace Jellyfin.Plugin.SubtitleFilter.Preparation;

/// <summary>
/// Finds the titles that need their subtitles extracted before they can be filtered in every app.
/// </summary>
public class TitlesToPrepare
{
    private readonly ILibraryManager _library;
    private readonly IMediaSourceManager _mediaSources;
    private readonly ILocalizationManager _localization;
    private readonly PreparedTitles _preparedTitles;
    private readonly Func<PluginConfiguration> _configuration;

    /// <summary>
    /// Initializes a new instance of the <see cref="TitlesToPrepare"/> class.
    /// </summary>
    /// <param name="library">The library.</param>
    /// <param name="mediaSources">Lists the versions of a title.</param>
    /// <param name="localization">Jellyfin's languages.</param>
    /// <param name="preparedTitles">The titles already dealt with.</param>
    /// <param name="configuration">Reads the plugin's current settings.</param>
    public TitlesToPrepare(ILibraryManager library, IMediaSourceManager mediaSources, ILocalizationManager localization, PreparedTitles preparedTitles, Func<PluginConfiguration> configuration)
    {
        _library = library;
        _mediaSources = mediaSources;
        _localization = localization;
        _preparedTitles = preparedTitles;
        _configuration = configuration;
    }

    /// <summary>
    /// Finds the versions still to prepare with the current settings.
    /// </summary>
    /// <returns>Each version once.</returns>
    public IReadOnlyList<MediaSourceInfo> Find() => [.. FindSentSeparately().Where(NeedsPreparing)];

    /// <summary>
    /// Counts the versions still to prepare and those that failed, with the current settings.
    /// </summary>
    /// <returns>Both counts.</returns>
    public PreparationStatus GetStatus()
    {
        IReadOnlyList<MediaSourceInfo> sources = FindSentSeparately();
        return new PreparationStatus(sources.Count(NeedsPreparing), sources.Count(_preparedTitles.HasFailed));
    }

    private IReadOnlyList<MediaSourceInfo> FindSentSeparately()
    {
        LanguageRule rule = new(_localization, _configuration());
        if (rule.HidesNothing)
        {
            return [];
        }

        InternalItemsQuery videosWithSubtitles = new()
        {
            MediaTypes = [MediaType.Video],
            HasSubtitles = true,
            IsVirtualItem = false,
            Recursive = true
        };
        return
        [
            .. _library.GetItemList(videosWithSubtitles)
                .OfType<IHasMediaSources>()
                .SelectMany(item => VersionsSentSeparately((BaseItem)item, rule))
                .DistinctBy(source => source.Id)
        ];
    }

    private IEnumerable<MediaSourceInfo> VersionsSentSeparately(BaseItem item, LanguageRule rule)
    {
        IReadOnlyList<MediaSourceInfo> sources = FilterDecision.SourcesToSendSeparately(_mediaSources.GetStaticMediaSources(item, false), rule);

        // A title that keeps its full list anyway is not worth reading from start to finish.
        return sources.All(source => FilterDecision.CanSendSeparately(source, rule))
            ? sources
            : [];
    }

    private bool NeedsPreparing(MediaSourceInfo source) =>
        source.Protocol == MediaProtocol.File
        && FileState.Of(source.Path) is not null
        && !_preparedTitles.HasFailed(source)
        && !_preparedTitles.IsPrepared(source);
}
