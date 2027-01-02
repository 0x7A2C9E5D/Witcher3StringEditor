using System.Globalization;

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
