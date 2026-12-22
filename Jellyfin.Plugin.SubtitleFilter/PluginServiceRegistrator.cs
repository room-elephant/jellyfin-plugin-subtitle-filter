using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Jellyfin.Plugin.SubtitleFilter.Configuration;
using Jellyfin.Plugin.SubtitleFilter.Filtering;
using Jellyfin.Plugin.SubtitleFilter.Preparation;
using MediaBrowser.Controller;
using MediaBrowser.Controller.IO;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Plugins;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SubtitleFilter;

/// <summary>
/// Adds the plugin to Jellyfin's services.
/// </summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    private static readonly object _jellyfinsOwn = new();

    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        ArgumentNullException.ThrowIfNull(serviceCollection);

        // Jellyfin logs an exception thrown here, disables the plugin and starts without it.
        ServiceDescriptor original = serviceCollection.LastOrDefault(service => service.ServiceType == typeof(IMediaSourceManager))
            ?? throw new InvalidOperationException("Jellyfin has no media source service to wrap, so subtitles cannot be filtered.");

        serviceCollection.Remove(original);
        serviceCollection.Add(KeyedCopy(original));
        serviceCollection.AddSingleton<Func<PluginConfiguration>>(() => Plugin.Instance!.Configuration);
        serviceCollection.AddSingleton(provider => new PreparedTitles(
            provider.GetRequiredService<IPathManager>(),
            () => Plugin.Instance!.PreparedTitlesPath,
            provider.GetRequiredService<ILogger<PreparedTitles>>()));
        serviceCollection.AddSingleton<IPreparedTitles>(provider => provider.GetRequiredService<PreparedTitles>());
        serviceCollection.AddSingleton<TitlesToPrepare>();
        serviceCollection.AddHostedService<PrepareAfterSettingsChange>();
        serviceCollection.AddSingleton<MediaSourceFilter>();
        serviceCollection.AddSingleton(Wrap);
        serviceCollection.Configure<MvcOptions>(options => options.Filters.Add<DeviceProfileCapture>());
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Jellyfin must start without the filter rather than not start.")]
    private static IMediaSourceManager Wrap(IServiceProvider provider)
    {
        IMediaSourceManager original = provider.GetRequiredKeyedService<IMediaSourceManager>(_jellyfinsOwn);
        try
        {
            return FilteringMediaSourceManager.Wrap(original, provider.GetRequiredService<MediaSourceFilter>());
        }
        catch (Exception exception)
        {
            provider.GetRequiredService<ILogger<PluginServiceRegistrator>>()
                .LogError(exception, "Could not wrap Jellyfin's media source service, so subtitles are not filtered");
            return original;
        }
    }

    // Kept in the container, under a key, so that Jellyfin still disposes its own service.
    private static ServiceDescriptor KeyedCopy(ServiceDescriptor original)
    {
        if (original.ImplementationInstance is not null)
        {
            return new ServiceDescriptor(original.ServiceType, _jellyfinsOwn, original.ImplementationInstance);
        }

        return original.ImplementationFactory is not null
            ? new ServiceDescriptor(original.ServiceType, _jellyfinsOwn, (provider, _) => original.ImplementationFactory(provider), original.Lifetime)
            : new ServiceDescriptor(original.ServiceType, _jellyfinsOwn, original.ImplementationType!, original.Lifetime);
    }
}
