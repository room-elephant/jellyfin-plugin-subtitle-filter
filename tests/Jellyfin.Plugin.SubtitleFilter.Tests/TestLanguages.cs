using MediaBrowser.Model.Globalization;
using NSubstitute;

namespace Jellyfin.Plugin.SubtitleFilter.Tests;

/// <summary>A stand-in for Jellyfin's languages, with entries copied from its own list and the same lookup.</summary>
internal static class TestLanguages
{
    private static readonly CultureDto[] _cultures =
    [
        new("English", "English", "en", ["eng"]),
        new("French", "French", "fr", ["fra", "fre"]),
        new("fr-ca", "French (Canada)", "fr-ca", ["frc"]),
        new("Portuguese", "Portuguese", "pt", ["por"]),
        new("pt-pt", "Portuguese (Portugal)", "pt-pt", ["por"]),
        new("pt-br", "Portuguese (Brazil)", "pt-br", ["por"]),
        new("Spanish; Castilian", "Spanish; Castilian", "es", ["spa"]),
        new("es-419", "Spanish; Latin", "es-419", ["spa"]),
        new("Filipino; Pilipino", "Filipino; Pilipino", string.Empty, ["fil"]),
        new("Chinese", "Chinese", "zh", ["zho", "chi"]),
        new("zh-cn", "Chinese (Simplified)", "zh-cn", ["zho", "chi"]),
        new("zh-hans", "Chinese (Simplified)", "zh-hans", ["zho", "chi"]),
        new("Multiple languages", "Multiple languages", string.Empty, ["mul"]),
        new("Undetermined", "Undetermined", string.Empty, ["und"]),
        new("No linguistic content; Not applicable", "No linguistic content; Not applicable", string.Empty, ["zxx"]),
    ];

    public static ILocalizationManager Create()
    {
        var localization = Substitute.For<ILocalizationManager>();
        localization.FindLanguageInfo(Arg.Any<string>()).Returns(call => Find(call.Arg<string>()));
        localization.GetCultures().Returns(_cultures);
        return localization;
    }

    private static CultureDto? Find(string language) => _cultures.FirstOrDefault(c =>
        language.Equals(c.DisplayName, StringComparison.OrdinalIgnoreCase)
        || language.Equals(c.Name, StringComparison.OrdinalIgnoreCase)
        || c.ThreeLetterISOLanguageNames.Contains(language, StringComparer.OrdinalIgnoreCase)
        || language.Equals(c.TwoLetterISOLanguageName, StringComparison.OrdinalIgnoreCase));
}
