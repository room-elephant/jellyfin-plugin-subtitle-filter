using Jellyfin.Plugin.SubtitleFilter.Filtering;
using MediaBrowser.Model.Dlna;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Xunit;

namespace Jellyfin.Plugin.SubtitleFilter.Tests;

public class DeviceProfileCaptureTests
{
    [Fact]
    public void RemembersTheProfileOfAPlaybackRequest()
    {
        var profile = new DeviceProfile();
        Assert.Same(profile, Captured(new PlaybackInfoDto { DeviceProfile = profile }));
    }

    [Fact]
    public void RemembersNothingWithoutAProfile()
    {
        Assert.Null(Captured(new PlaybackInfoDto()));
        Assert.Null(Captured(null));
        Assert.Null(Captured("another request"));
        Assert.Null(DeviceProfileCapture.Of(null));
    }

    internal static DeviceProfile? Captured(object? argument)
    {
        var context = new DefaultHttpContext();
        Capture(context, argument);
        return DeviceProfileCapture.Of(context);
    }

    internal static void Capture(HttpContext context, object? argument)
    {
        var action = new ActionContext(context, new RouteData(), new ActionDescriptor());
        new DeviceProfileCapture().OnActionExecuting(
            new ActionExecutingContext(action, [], new Dictionary<string, object?> { ["playbackInfoDto"] = argument }, new object()));
    }
}
