using System.Globalization;

namespace Witcher3StringEditor.Contracts.Glossaries;

/// <summary>
///     A class that represents a glossary info.
/// </summary>
/// <param name="Path">The path of the glossary file.</param>
/// <param name="Name">The display name of the glossary.</param>
/// <param name="Note">The optional note stored in the glossary header.</param>
/// <param name="SourceLanguage">The language of the glossary terms.</param>
/// <param name="TargetLanguage">The language the glossary translations are written in.</param>
/// <param name="TermCount">The number of valid entries in the glossary.</param>
public record GlossaryInfo(
    string Path,
    string Name,
    string Note,
    CultureInfo SourceLanguage,
    CultureInfo TargetLanguage,
    int TermCount);