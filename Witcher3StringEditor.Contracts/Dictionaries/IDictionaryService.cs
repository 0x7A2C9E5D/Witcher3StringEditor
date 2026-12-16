namespace Witcher3StringEditor.Contracts.Dictionaries;

/// <summary>
///     A service that reads and manages local dictionary files.
/// </summary>
/// <remarks>
///     Dynamic replacement is a separate translation concern and is not part of this service.
/// </remarks>
public interface IDictionaryService : IDictionaryProvider, IDictionaryManager;