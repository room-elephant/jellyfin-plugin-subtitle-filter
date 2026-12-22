using Jellyfin.Plugin.SubtitleFilter.Filtering;
using MediaBrowser.Controller;
using MediaBrowser.Controller.IO;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Jellyfin.Plugin.SubtitleFilter.Tests;

public class PluginServiceRegistratorTests
{
    private readonly ServiceCollection _services = new();

    [Fact]
    public void WrapsJellyfinsService()
    {
        var id = Guid.NewGuid();
        var inner = Substitute.For<IMediaSourceManager>();
        inner.GetMediaStreams(id).Returns([TestSources.Text("eng")]);
        _services.AddSingleton(_ => inner);

        using var provider = Register();

        var service = provider.GetRequiredService<IMediaSourceManager>();
        Assert.IsAssignableFrom<FilteringMediaSourceManager>(service);
        Assert.Single(service.GetMediaStreams(id));
        Assert.Single(provider.GetServices<IMediaSourceManager>());
    }

    [Fact]
    public void CapturesDeviceProfiles()
    {
        _services.AddSingleton(Substitute.For<IMediaSourceManager>());
        using var provider = Register();
        Assert.Contains(
            provider.GetRequiredService<IOptions<MvcOptions>>().Value.Filters.OfType<TypeFilterAttribute>(),
            f => f.ImplementationType == typeof(DeviceProfileCapture));
    }

    [Fact]
    public void WithoutJellyfinsService_RegistrationFailsAndAddsNothing()
    {
        Assert.Throws<InvalidOperationException>(() => Register());
        Assert.Empty(_services);
    }

    [Fact]
    public void WhenWrappingFails_JellyfinKeepsItsOwnService()
    {
        var inner = Substitute.For<IMediaSourceManager>();
        _services.AddSingleton(inner);

        using var provider = Register(withLanguages: false);

        Assert.Same(inner, provider.GetRequiredService<IMediaSourceManager>());
    }

    private ServiceProvider Register(bool withLanguages = true)
    {
        new PluginServiceRegistrator().RegisterServices(_services, Substitute.For<IServerApplicationHost>());
        _services.AddLogging();
        _services.AddHttpContextAccessor();
        _services.AddSingleton(Substitute.For<IPathManager>());
        if (withLanguages)
        {
            _services.AddSingleton(Substitute.For<ILocalizationManager>());
        }

        return _services.BuildServiceProvider();
    }
}
