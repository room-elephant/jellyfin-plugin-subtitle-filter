using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.SubtitleFilter.Api;

/// <summary>
/// A language that can be chosen.
/// </summary>
/// <param name="Code">The code to save.</param>
/// <param name="Name">The name to show. Some languages share one.</param>
public record LanguageOption([property: JsonPropertyName("code")] string Code, [property: JsonPropertyName("name")] string Name);
