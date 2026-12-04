using System.Globalization;

namespace MesseLeads.Mobile.Converters;

/// <summary>
/// Schriftfarbe zum Hintergrund aus <see cref="SelectionBackgroundConverter"/>:
/// auf der blauen Auswahlflaeche weiss, sonst die uebliche Textfarbe.
/// </summary>
public sealed class SelectionTextColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var selected = value is bool b && b;

        if (selected)
        {
            return Colors.White;
        }

        return Application.Current?.RequestedTheme == AppTheme.Dark
            ? Colors.White
            : Color.FromArgb("#394348");
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
