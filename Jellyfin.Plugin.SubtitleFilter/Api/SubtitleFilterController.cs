using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.SubtitleFilter.Filtering;
using Jellyfin.Plugin.SubtitleFilter.Preparation;
using MediaBrowser.Common.Api;
using MediaBrowser.Model.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.SubtitleFilter.Api;

/// <summary>
/// Serves the plugin's settings page.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.RequiresElevation)]
[Route("SubtitleFilter")]
public class SubtitleFilterController : ControllerBase
{
    private readonly TitlesToPrepare _titles;
    private readonly ILocalizationManager _localization;

    /// <summary>
    /// Initializes a new instance of the <see cref="SubtitleFilterController"/> class.
    /// </summary>
    /// <param name="titles">Finds the titles to prepare.</param>
    /// <param name="localization">Jellyfin's languages.</param>
    public SubtitleFilterController(TitlesToPrepare titles, ILocalizationManager localization)
    {
        _titles = titles;
        _localization = localization;
    }

    /// <summary>
    /// Gets how many titles are waiting to be prepared.
    /// </summary>
    /// <returns>The status.</returns>
    [HttpGet("Status")]
    public PreparationStatus GetStatus() => new(_titles.Find().Count);

    /// <summary>
    /// Gets the languages that can be chosen.
    /// </summary>
    /// <returns>The languages, by name.</returns>
    [HttpGet("Languages")]
    public IReadOnlyList<LanguageOption> GetLanguages() =>
    [
        .. _localization.GetCultures()
            .Where(LanguageRule.IsLanguage)
            .Select(culture => new LanguageOption(LanguageRule.CodeOf(culture), culture.DisplayName))
            .DistinctBy(language => language.Code)
            .OrderBy(language => language.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(language => language.Code, StringComparer.Ordinal)
    ];
}
