namespace Witcher3StringEditor.Contracts.Glossaries;

/// <summary>
///     A service that reads and manages local glossary files.
/// </summary>
/// <remarks>
///     Dynamic replacement is a separate translation concern and is not part of this service.
/// </remarks>
public interface IGlossaryService : IGlossaryProvider, IGlossaryManager;