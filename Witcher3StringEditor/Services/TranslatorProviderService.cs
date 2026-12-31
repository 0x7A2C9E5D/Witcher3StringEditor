using GTranslate.Translators;
using Microsoft.Extensions.DependencyInjection;

namespace Witcher3StringEditor.Services;

/// <summary>
///     Provides access to the registered translators
///     are registered as transient: each instance returned by
///     <see cref="ITranslatorProviderService.GetTranslator" />
///     is a fresh instance that the caller must dispose after use
/// </summary>
internal interface ITranslatorProviderService
{
    /// <summary>
    ///     Gets the display names of all registered translators
    ///     Used by the settings dialog to present the available translator options
    /// </summary>
    /// <returns>The display names of the registered translators</returns>
    IReadOnlyList<string> GetTranslatorNames();

    /// <summary>
    ///     Resolves the translator instance matching the specified settings name
    /// </summary>
    /// <param name="name">The translator name stored in settings (e.g. "MicrosoftTranslator")</param>
    /// <returns>
    ///     A transient translator instance matching the name
    ///     The caller is responsible for disposing the returned instance
    /// </returns>
    ITranslator GetTranslator(string name);
}

/// <summary>
///     Resolves translator instances from the dependency injection container on demand
///     Translators are registered as transient: every call to <see cref="GetTranslator" /> returns
///     a fresh instance that the caller must dispose after use
/// </summary>
/// <param name="serviceProvider">The service provider used to resolve translators</param>
internal sealed class TranslatorProviderService(IServiceProvider serviceProvider) : ITranslatorProviderService
{
    /// <summary>
    ///     Gets the display names of all registered translators
    /// </summary>
    /// <returns>The display names of the registered translators.</returns>
    public IReadOnlyList<string> GetTranslatorNames()
    {
        var translators = serviceProvider.GetServices<ITranslator>().ToArray(); // Resolve all translators
        try
        {
            // Return the display names with the version suffix stripped (e.g. "GoogleTranslator2" -> "GoogleTranslator")
            return [.. translators.Select(x => x.Name.Replace("2", string.Empty))];
        }
        finally
        {
            // Dispose the transient instances after extracting their names
            foreach (var translator in translators.OfType<IDisposable>())
                translator.Dispose();
        }
    }

    /// <summary>
    ///     Resolves the translator instance matching the specified settings name
    /// </summary>
    /// <param name="name">The translator name stored in settings (e.g. "MicrosoftTranslator").</param>
    /// <returns>The first registered translator whose name contains the specified name.</returns>
    public ITranslator GetTranslator(string name)
    {
        return serviceProvider.GetServices<ITranslator>() // Resolve all translators
            .First(x => x.Name.Contains(name)); // Return the one matching the settings name
    }
}