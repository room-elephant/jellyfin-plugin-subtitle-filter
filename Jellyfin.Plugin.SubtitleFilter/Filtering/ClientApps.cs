using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.SubtitleFilter.Filtering;

/// <summary>
/// The official Jellyfin apps that passed the acceptance checks.
/// </summary>
public static class ClientApps
{
    private static readonly Dictionary<string, AppKind> _tested = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Jellyfin Web"] = AppKind.FindsByPosition,
        ["Jellyfin for WebOS"] = AppKind.FindsByPosition,
        ["Jellyfin for Tizen"] = AppKind.FindsByPosition,
        ["Jellyfin for Android"] = AppKind.FindsByPosition,
        ["Jellyfin Android"] = AppKind.FindsByPosition,
        ["Jellyfin for Android TV"] = AppKind.CountsTracks,
        ["Jellyfin Android TV"] = AppKind.CountsTracks,
        ["Android TV"] = AppKind.CountsTracks,
        ["Jellyfin Desktop"] = AppKind.CountsTracks,
        ["Jellyfin Media Player"] = AppKind.CountsTracks
    };

    /// <summary>
    /// Recognises an app by the client name it sends.
    /// </summary>
    /// <param name="client">The client name, if the request has one.</param>
    /// <returns>How the app finds a chosen track.</returns>
    public static AppKind KindOf(string? client) =>
        client is null ? AppKind.Unsupported : _tested.GetValueOrDefault(client, AppKind.Unsupported);
}
