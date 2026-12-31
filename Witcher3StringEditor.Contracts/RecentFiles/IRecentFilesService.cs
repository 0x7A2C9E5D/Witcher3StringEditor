using System.Collections.ObjectModel;

namespace Witcher3StringEditor.Contracts.RecentFiles;

/// <summary>
///     Defines a contract for recent files service operations
/// </summary>
public interface IRecentFilesService
{
    /// <summary>
    ///     Gets the collection of recently opened items
    /// </summary>
    ObservableCollection<IRecentFileEntry> RecentItems { get; }

    /// <summary>
    ///     Adds or updates a recent file entry
    /// </summary>
    /// <param name="filePath">The path of the file to add or update in the recent files list.</param>
    void AddOrUpdateRecentFile(string filePath);

    /// <summary>
    ///     Removes a recent file entry
    /// </summary>
    /// <param name="recentFileEntry">The recent file entry to remove from the list.</param>
    void RemoveRecentFile(IRecentFileEntry recentFileEntry);
}