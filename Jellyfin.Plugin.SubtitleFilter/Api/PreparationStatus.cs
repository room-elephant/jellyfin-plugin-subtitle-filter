using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.SubtitleFilter.Api;

/// <summary>
/// How far the preparation is.
/// </summary>
/// <param name="Waiting">How many titles still have to be prepared.</param>
/// <param name="Failed">How many titles could not be prepared.</param>
public record PreparationStatus([property: JsonPropertyName("waiting")] int Waiting, [property: JsonPropertyName("failed")] int Failed);
