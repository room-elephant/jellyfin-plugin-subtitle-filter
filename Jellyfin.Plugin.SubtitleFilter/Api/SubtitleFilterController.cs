using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.SubtitleFilter.Filtering;
using Jellyfin.Plugin.SubtitleFilter.Preparation;
using MediaBrowser.Common.Api;
using MediaBrowser.Model.Globalization;
using MediaBrowser.Model.Tasks;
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
    private readonly PreparedTitles _preparedTitles;
    private readonly ITaskManager _tasks;
    private readonly ILocalizationManager _localization;

    /// <summary>
    /// Initializes a new instance of the <see cref="SubtitleFilterController"/> class.
    /// </summary>
    /// <param name="titles">Finds the titles to prepare.</param>
    /// <param name="preparedTitles">Records which titles failed.</param>
    /// <param name="tasks">Jellyfin's tasks.</param>
    /// <param name="localization">Jellyfin's languages.</param>
    public SubtitleFilterController(TitlesToPrepare titles, PreparedTitles preparedTitles, ITaskManager tasks, ILocalizationManager localization)
    {
        _titles = titles;
        _preparedTitles = preparedTitles;
        _tasks = tasks;
        _localization = localization;
    }

    /// <summary>
    /// Gets how many titles are waiting to be prepared, and how many failed.
    /// </summary>
    /// <returns>The status.</returns>
    [HttpGet("Status")]
    public PreparationStatus GetStatus() => _titles.GetStatus();

    /// <summary>
    /// Tries again to prepare the titles that failed.
    /// </summary>
    /// <returns>Nothing.</returns>
    [HttpPost("Retry")]
    public ActionResult Retry()
    {
        _preparedTitles.ForgetFailures();
        _tasks.CancelIfRunningAndQueue<PrepareSubtitlesTask>();
        return NoContent();
    }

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
