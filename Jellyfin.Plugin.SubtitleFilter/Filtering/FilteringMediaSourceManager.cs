using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dto;

namespace Jellyfin.Plugin.SubtitleFilter.Filtering;

/// <summary>
/// Wraps Jellyfin's media source service. A proxy keeps working when Jellyfin adds a method to the interface.
/// </summary>
public class FilteringMediaSourceManager : DispatchProxy
{
    private IMediaSourceManager _inner = null!;
    private MediaSourceFilter _filter = null!;

    /// <summary>
    /// Wraps the service.
    /// </summary>
    /// <param name="inner">Jellyfin's own service.</param>
    /// <param name="filter">The filter.</param>
    /// <returns>The wrapped service.</returns>
    public static IMediaSourceManager Wrap(IMediaSourceManager inner, MediaSourceFilter filter)
    {
        IMediaSourceManager wrapped = Create<IMediaSourceManager, FilteringMediaSourceManager>();
        FilteringMediaSourceManager proxy = (FilteringMediaSourceManager)(object)wrapped;
        proxy._inner = inner;
        proxy._filter = filter;
        return wrapped;
    }

    /// <inheritdoc />
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        // Without this flag, Jellyfin's own exceptions would arrive wrapped in a TargetInvocationException.
        object? result = targetMethod!.Invoke(_inner, BindingFlags.DoNotWrapExceptions, null, args, null);
        BaseItem? item = args?.OfType<BaseItem>().FirstOrDefault();
        User? user = args?.OfType<User>().FirstOrDefault();
        if (item is null || user is null)
        {
            return result;
        }

        switch (targetMethod.Name)
        {
            case nameof(IMediaSourceManager.GetStaticMediaSources):
                _filter.Apply(_inner, item, (IReadOnlyList<MediaSourceInfo>)result!, user, false);
                return result;
            case nameof(IMediaSourceManager.GetPlaybackMediaSources):
                return FilterPlayback(item, (Task<IReadOnlyList<MediaSourceInfo>>)result!, user);
            default:
                return result;
        }
    }

    private async Task<IReadOnlyList<MediaSourceInfo>> FilterPlayback(BaseItem item, Task<IReadOnlyList<MediaSourceInfo>> pending, User user)
    {
        IReadOnlyList<MediaSourceInfo> sources = await pending.ConfigureAwait(false);
        _filter.Apply(_inner, item, sources, user, true);
        return sources;
    }
}
