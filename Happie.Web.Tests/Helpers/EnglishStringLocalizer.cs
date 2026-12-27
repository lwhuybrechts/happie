using System.Globalization;
using System.Xml.Linq;
using Happie.Web.Resources;
using Microsoft.Extensions.Localization;

namespace Happie.Web.Tests.Helpers;

/// <summary>Localizer that reads the English resx file, so tests can assert on real texts and formatted values.</summary>
public sealed class EnglishStringLocalizer : IStringLocalizer<AppStrings>
{
    private static readonly Dictionary<string, string> Values = XDocument
        .Load(Path.Combine(AppContext.BaseDirectory, "Resources", "AppStrings.en.resx"))
        .Descendants("data")
        .Where(x => x.Attribute("name") != null)
        .ToDictionary(x => x.Attribute("name")!.Value, x => x.Element("value")?.Value ?? string.Empty);

    /// <inheritdoc />
    public LocalizedString this[string name] =>
        Values.TryGetValue(name, out var value)
            ? new LocalizedString(name, value)
            : new LocalizedString(name, name, true);

    /// <inheritdoc />
    public LocalizedString this[string name, params object[] arguments]
    {
        get
        {
            var localized = this[name];
            return localized.ResourceNotFound
                ? localized
                : new LocalizedString(name, string.Format(CultureInfo.InvariantCulture, localized.Value, arguments));
        }
    }

    /// <inheritdoc />
    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) =>
        Values.Select(x => new LocalizedString(x.Key, x.Value));
}
