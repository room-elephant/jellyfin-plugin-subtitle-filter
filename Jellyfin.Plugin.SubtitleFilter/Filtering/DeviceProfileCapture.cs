using System;
using System.Linq;
using MediaBrowser.Model.Dlna;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Jellyfin.Plugin.SubtitleFilter.Filtering;

/// <summary>
/// Remembers the device profile an app sends when it asks to play a title, for the rest of that request.
/// </summary>
public class DeviceProfileCapture : IActionFilter
{
    // Jellyfin does not publish this type in a package, so it can only be recognised by name.
    private const string PlaybackRequest = "PlaybackInfoDto";

    private static readonly object _key = new();

    /// <summary>
    /// Gets the profile sent with the current request.
    /// </summary>
    /// <param name="context">The request.</param>
    /// <returns>The profile, or <c>null</c> if the app sent none.</returns>
    public static DeviceProfile? Of(HttpContext? context) => context?.Items[_key] as DeviceProfile;

    /// <inheritdoc />
    public void OnActionExecuting(ActionExecutingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        object? request = context.ActionArguments.Values.FirstOrDefault(argument => argument?.GetType().Name == PlaybackRequest);
        if (request?.GetType().GetProperty(nameof(DeviceProfile))?.GetValue(request) is DeviceProfile profile)
        {
            context.HttpContext.Items[_key] = profile;
        }
    }

    /// <inheritdoc />
    public void OnActionExecuted(ActionExecutedContext context)
    {
    }
}
