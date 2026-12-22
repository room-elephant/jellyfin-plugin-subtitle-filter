using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.SubtitleFilter.Configuration;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Globalization;

namespace Jellyfin.Plugin.SubtitleFilter.Filtering;

/// <summary>
/// Decides which subtitle tracks are shown, from their language.
/// </summary>
public class LanguageRule
{
    // Codes Jellyfin lists as languages, or that files use, although they do not name one.
    private static readonly HashSet<string> _notALanguage = new(StringComparer.OrdinalIgnoreCase)
    {
        "und", "unknown", "undetermined", "mul", "zxx"
    };

    private readonly ILocalizationManager _localization;
    private readonly bool _showUnknown;
    private readonly HashSet<string> _regionalTags = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _generalCodes = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Initializes a new instance of the <see cref="LanguageRule"/> class.
    /// </summary>
    /// <param name="localization">Jellyfin's languages.</param>
    /// <param name="configuration">The plugin's settings.</param>
    public LanguageRule(ILocalizationManager localization, PluginConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(configuration);

        _localization = localization;
        _showUnknown = configuration.ShowUnknownLanguage;
        foreach (string code in configuration.Languages)
        {
            CultureDto? culture = Find(code);
            if (culture is null)
            {
                continue;
            }

            if (code.Contains('-', StringComparison.Ordinal))
            {
                _regionalTags.Add(code);
            }
            else
            {
                _generalCodes.UnionWith(culture.ThreeLetterISOLanguageNames);
                _generalCodes.Add(CodeOf(culture));
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the settings name no language that Jellyfin knows, so every track is shown.
    /// </summary>
    public bool HidesNothing => _regionalTags.Count == 0 && _generalCodes.Count == 0;

    /// <summary>
    /// Gets the code that a chosen language is saved under.
    /// </summary>
    /// <param name="culture">The language.</param>
    /// <returns>Its two-letter code, with the region if it has one. Its three-letter code if it has no two-letter one.</returns>
    public static string CodeOf(CultureDto culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return culture.TwoLetterISOLanguageName.Length > 0
            ? culture.TwoLetterISOLanguageName
            : culture.ThreeLetterISOLanguageNames[0];
    }

    /// <summary>
    /// Tells whether an entry in Jellyfin's list names a language, unlike "Undetermined" or "Multiple languages".
    /// </summary>
    /// <param name="culture">The entry.</param>
    /// <returns><c>true</c> if it does.</returns>
    public static bool IsLanguage(CultureDto culture) => !_notALanguage.Contains(CodeOf(culture));

    /// <summary>
    /// Tells whether a subtitle track is shown.
    /// </summary>
    /// <param name="subtitle">The subtitle track.</param>
    /// <returns><c>true</c> if the track is shown.</returns>
    public bool IsVisible(MediaStream subtitle)
    {
        ArgumentNullException.ThrowIfNull(subtitle);
        if (HidesNothing)
        {
            return true;
        }

        CultureDto? culture = Find(subtitle.Language);
        if (culture is null)
        {
            return _showUnknown;
        }

        // A region can have its own three-letter code: Jellyfin lists fr-ca under frc, not fra.
        return _regionalTags.Contains(subtitle.Language)
            || culture.ThreeLetterISOLanguageNames.Any(_generalCodes.Contains)
            || _generalCodes.Contains(culture.TwoLetterISOLanguageName.Split('-')[0]);
    }

    private CultureDto? Find(string? code) =>
        string.IsNullOrWhiteSpace(code) || _notALanguage.Contains(code) ? null : _localization.FindLanguageInfo(code);
}
