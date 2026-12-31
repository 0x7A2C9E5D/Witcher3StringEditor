using System.Globalization;
using System.Windows.Data;

namespace Witcher3StringEditor.Dialogs.Converters;

/// <summary>
///     A converter for handling empty strings and custom hints.
/// </summary>
public class EmptyStringHintConverter : IMultiValueConverter
{
    private static string EmptyPlaceholder => "-";

    /// <summary>
    ///     Converts an empty string to a placeholder string or a custom hint string if provided.
    /// </summary>
    /// <param name="values">
    ///     The bound values: the first element is the text to display and the optional second element is a custom hint
    /// </param>
    /// <param name="targetType">The type of the binding target property (not used in this implementation)</param>
    /// <param name="parameter">An optional converter parameter providing a fallback hint string</param>
    /// <param name="culture">The culture to use in the converter (not used in this implementation)</param>
    /// <returns>
    ///     The trimmed text when it is not empty, otherwise the custom hint, the parameter hint, or "-" as placeholder
    /// </returns>
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        // Trim the displayed text and keep it when it has content
        var inputString = values[0].ToString()?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(inputString)) return inputString;

        // No custom hint bound: fall back to the converter parameter or the default placeholder
        if (values.Length < 2) return parameter as string ?? EmptyPlaceholder;

        // A custom hint is only used when it is not blank, otherwise the default placeholder is returned
        var customHint = values[1].ToString();
        return !string.IsNullOrWhiteSpace(customHint) ? customHint : EmptyPlaceholder;
    }

    /// <summary>
    ///     Converts a custom hint string back to an empty string.
    /// </summary>
    /// <param name="value">The displayed value (not used in this implementation)</param>
    /// <param name="targetTypes">The types of the binding target properties (not used in this implementation)</param>
    /// <param name="parameter">An optional converter parameter (not used in this implementation)</param>
    /// <param name="culture">The culture to use in the converter (not used in this implementation)</param>
    /// <returns>This method never returns; it always throws</returns>
    /// <exception cref="NotImplementedException">
    ///     Reverse conversion is not supported because the converter only produces
    ///     display text
    /// </exception>
    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        // Reverse conversion is not supported because the converter only produces display text
        throw new NotImplementedException();
    }
}