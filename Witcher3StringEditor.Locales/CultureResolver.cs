using System.Globalization;
using System.IO;
using System.Reflection;

namespace Witcher3StringEditor.Locales;

/// <summary>
///     Resolves supported cultures and matches target cultures against available cultures.
/// </summary>
public interface ICultureResolver
{
    /// <summary>
    ///     Gets the cultures supported by the application.
    /// </summary>
    IReadOnlyList<CultureInfo> SupportedCultures { get; }

    /// <summary>
    ///     Resolves the most appropriate supported culture based on the system's UI culture.
    /// </summary>
    CultureInfo ResolveCurrentCulture();

    /// <summary>
    ///     Matches a target culture with available cultures, falling back through parent cultures.
    /// </summary>
    /// <param name="targetCulture">The culture to match.</param>
    /// <param name="availableCultures">The cultures to match against.</param>
    /// <returns>The best matching culture, or <c>null</c> when none match.</returns>
    CultureInfo? Match(CultureInfo targetCulture, IReadOnlyList<CultureInfo> availableCultures);
}

/// <summary>
///     Detects supported cultures from satellite resource directories and resolves the best culture
///     for the current user. Also provides culture matching for arbitrary culture lists.
/// </summary>
public class CultureResolver : ICultureResolver
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="CultureResolver" /> class.
    ///     Scans the application directory for culture-specific resource folders.
    /// </summary>
    public CultureResolver()
    {
        var supportedCultures = new List<CultureInfo> { new("en") };
        var resourcesAssemblyName = $"{Assembly.GetExecutingAssembly().GetName().Name}.resources.dll";

        foreach (var directory in Directory.GetDirectories(
                     Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!))
            try
            {
                if (!File.Exists(Path.Combine(directory, resourcesAssemblyName)))
                    continue;

                var directoryInfo = new DirectoryInfo(directory);
                supportedCultures.Add(new CultureInfo(directoryInfo.Name));
            }
            catch (Exception)
            {
                // Ignore directories that don't correspond to valid culture names
            }

        SupportedCultures = supportedCultures;
    }

    /// <summary>
    ///     Gets the cultures supported by the application.
    ///     Determined by the presence of culture-specific resource directories.
    /// </summary>
    public IReadOnlyList<CultureInfo> SupportedCultures { get; }

    /// <summary>
    ///     Resolves the most appropriate supported culture for the current user.
    ///     Tries the display culture first, then the installed culture, then falls back to English.
    /// </summary>
    public CultureInfo ResolveCurrentCulture()
    {
        // Prefer the user interface culture, then the installed culture, and fall back to English
        return Match(CultureInfo.CurrentUICulture, SupportedCultures)
               ?? Match(CultureInfo.InstalledUICulture, SupportedCultures)
               ?? CultureInfo.GetCultureInfo("en");
    }

    /// <summary>
    ///     Matches a target culture with available cultures, falling back through parent cultures.
    /// </summary>
    public CultureInfo? Match(CultureInfo targetCulture, IReadOnlyList<CultureInfo> availableCultures)
    {
        // Try an exact match, then the parent culture, then any culture sharing the same parent
        var parentName = targetCulture.Parent.Name;

        return FindMatch(availableCultures, x => x.Name == targetCulture.Name)
               ?? FindMatch(availableCultures, x => x.Name == parentName)
               ?? FindMatch(availableCultures, x => x.Parent.Name == parentName);
    }

    /// <summary>
    ///     Finds the first available culture that satisfies the given predicate.
    /// </summary>
    /// <param name="availableCultures">The cultures to search.</param>
    /// <param name="predicate">The condition the matching culture must satisfy.</param>
    /// <returns>The first matching culture, or <c>null</c> when none match.</returns>
    private static CultureInfo? FindMatch(IReadOnlyList<CultureInfo> availableCultures,
        Func<CultureInfo, bool> predicate)
    {
        // Return the first available culture that satisfies the predicate
        return availableCultures.FirstOrDefault(predicate);
    }
}