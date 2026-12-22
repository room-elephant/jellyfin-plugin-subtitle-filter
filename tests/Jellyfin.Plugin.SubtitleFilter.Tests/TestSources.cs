using Jellyfin.Plugin.SubtitleFilter.Configuration;
using Jellyfin.Plugin.SubtitleFilter.Filtering;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.SubtitleFilter.Tests;

/// <summary>Builds titles with a video track, an audio track and the given subtitles.</summary>
internal static class TestSources
{
    public static LanguageRule Portuguese { get; } =
        new(TestLanguages.Create(), new PluginConfiguration { Languages = ["pt"], ShowUnknownLanguage = false });

    public static MediaStream Text(string language) => Embedded(language, "subrip");

    public static MediaStream Image(string language) => Embedded(language, "PGSSUB");

    public static MediaStream External(string language) =>
        new() { Type = MediaStreamType.Subtitle, Language = language, Codec = "subrip", IsExternal = true, Path = $"/films/film.{language}.srt" };

    public static MediaSourceInfo Source(string id, params MediaStream[] subtitles)
    {
        MediaStream[] streams = [new() { Type = MediaStreamType.Video, Codec = "h264" }, new() { Type = MediaStreamType.Audio, Codec = "aac", Language = "eng" }, .. subtitles];
        for (var i = 0; i < streams.Length; i++)
        {
            streams[i].Index = i;
        }

        return new MediaSourceInfo { Id = id, MediaStreams = streams };
    }

    private static MediaStream Embedded(string language, string codec) =>
        new() { Type = MediaStreamType.Subtitle, Language = language, Codec = codec };
}
