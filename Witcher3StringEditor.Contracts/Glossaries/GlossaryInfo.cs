using System.Globalization;

namespace Witcher3StringEditor.Contracts.Glossaries;

/// <summary>
///     A class that represents a glossary info.
/// </summary>
/// <param name="Name"></param>
/// <param name="Note"></param>
/// <param name="SourceLanguage"></param>
/// <param name="TargetLanguage"></param>
/// <param name="TermCount"></param>
public record GlossaryInfo(
    string Path,
    string Name,
    string Note,
    CultureInfo SourceLanguage,
    CultureInfo TargetLanguage,
    int TermCount);