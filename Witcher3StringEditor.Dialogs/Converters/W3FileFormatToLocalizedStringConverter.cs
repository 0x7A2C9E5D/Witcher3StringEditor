using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Witcher3StringEditor.Contracts.W3Strings;
using Witcher3StringEditor.Locales;

namespace Witcher3StringEditor.Dialogs.Converters;

/// <summary>
///     A multi-value converter that converts W3StringFileFormat enum values to their corresponding localized string
///     representations
///     Used in XAML data binding to display user-friendly file format descriptions
/// </summary>
internal class W3FileFormatToLocalizedStringConverter : IMultiValueConverter
{
    /// <summary>
    ///     Converts a W3StringFileFormat enum value to its corresponding localized string representation
    /// </summary>
    /// <param name="values">
    ///     An array of values to convert, where the first element is expected to be a W3StringFileFormat enum
    ///     value
    /// </param>
    /// <param name="targetType">The type of the binding target property (not used in this implementation)</param>
    /// <param name="parameter">An optional parameter to be used in the converter logic (not used in this implementation)</param>
    /// <param name="culture">The culture to use in the converter (not used in this implementation)</param>
    /// <returns>The localized string representation of the file format, or DependencyProperty.UnsetValue if conversion fails</returns>
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        // The first bound value must be a W3StringFileFormat, otherwise the conversion is left unset
        if (values[0] is not W3StringFileFormat fileFormat) return DependencyProperty.UnsetValue;

        // Map each known file format to its localized description
        return fileFormat switch
        {
            W3StringFileFormat.Csv => Strings.FileFormatTextFile,
            W3StringFileFormat.W3Strings => Strings.FileFormatWitcher3StringsFile,
            W3StringFileFormat.Excel => Strings.FileFormatExcelWorkbook,
            _ => DependencyProperty.UnsetValue
        };
    }

    /// <summary>
    ///     Converts a localized string back to a W3StringFileFormat enum value (not implemented)
    /// </summary>
    /// <param name="value">The value to convert back</param>
    /// <param name="targetTypes">The types of the binding target properties</param>
    /// <param name="parameter">An optional parameter to be used in the converter logic</param>
    /// <param name="culture">The culture to use in the converter</param>
    /// <returns>Throws NotImplementedException as this operation is not supported</returns>
    /// <exception cref="NotImplementedException">This method is not implemented</exception>
    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        // Reverse conversion is not supported because a localized description cannot be mapped back to a format
        throw new NotImplementedException();
    }
}