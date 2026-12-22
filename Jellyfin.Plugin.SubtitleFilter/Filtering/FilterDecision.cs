using System;
using System.Collections.Generic;
using System.Linq;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.SubtitleFilter.Filtering;

/// <summary>
/// Decides how the subtitles of one title can be filtered for an app without playing the wrong track, delaying the start
/// or causing a transcode.
/// </summary>
public static class FilterDecision
{
    /// <summary>
    /// Decides what to do with a response.
    /// </summary>
    /// <param name="app">How the app finds a chosen track.</param>
    /// <param name="sources">Every version of the title in the response.</param>
    /// <param name="rule">Which tracks are shown.</param>
    /// <param name="isPrepared">Whether a version's subtitles are already extracted.</param>
    /// <returns>What to do.</returns>
    public static FilterAction For(AppKind app, IReadOnlyList<MediaSourceInfo> sources, LanguageRule rule, Func<MediaSourceInfo, bool> isPrepared)
    {
        ArgumentNullException.ThrowIfNull(rule);
        if (app == AppKind.Unsupported || rule.HidesNothing)
        {
            return FilterAction.LeaveAlone;
        }

        if (app == AppKind.FindsByPosition)
        {
            return FilterAction.Relabel;
        }

        IReadOnlyList<MediaSourceInfo> separately = SourcesToSendSeparately(sources, rule);
        if (separately.Count == 0)
        {
            return FilterAction.Relabel;
        }

        return separately.All(source => CanSendSeparately(source, rule) && isPrepared(source))
            ? FilterAction.RelabelAndSendSeparately
            : FilterAction.LeaveAlone;
    }

    /// <summary>
    /// Finds the versions whose embedded subtitles must be sent as separate files to an app that counts tracks.
    /// </summary>
    /// <param name="sources">Every version of the title.</param>
    /// <param name="rule">Which tracks are shown.</param>
    /// <returns>
    /// Nothing if no version has a visible embedded track after a hidden one. Otherwise every version with a visible
    /// embedded track, because the way subtitles are sent is chosen once for the whole response.
    /// </returns>
    public static IReadOnlyList<MediaSourceInfo> SourcesToSendSeparately(IReadOnlyList<MediaSourceInfo> sources, LanguageRule rule) =>
        sources.Any(source => TracksShift(source, rule))
            ? [.. sources.Where(source => EmbeddedSubtitles(source).Any(rule.IsVisible))]
            : [];

    /// <summary>
    /// Tells whether a version's visible embedded subtitles can be sent as separate files without a transcode.
    /// </summary>
    /// <param name="source">The version.</param>
    /// <param name="rule">Which tracks are shown.</param>
    /// <returns><c>true</c> if all of them are text.</returns>
    public static bool CanSendSeparately(MediaSourceInfo source, LanguageRule rule) =>
        EmbeddedSubtitles(source).Where(rule.IsVisible).All(subtitle => subtitle.IsTextSubtitleStream);

    private static bool TracksShift(MediaSourceInfo source, LanguageRule rule) =>
        EmbeddedSubtitles(source).SkipWhile(rule.IsVisible).Any(rule.IsVisible);

    private static IEnumerable<MediaStream> EmbeddedSubtitles(MediaSourceInfo source) =>
        source.MediaStreams.Where(stream => stream.Type == MediaStreamType.Subtitle && !stream.IsExternal);
}
