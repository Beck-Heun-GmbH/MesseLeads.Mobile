using System.Globalization;

namespace MesseLeads.Mobile.Converters;

/// <summary>
/// Rahmen eines Eingabefelds: rot, solange die Eingabe fehlt.
/// </summary>
/// <remarks>
/// Liefert die Pinsel aus den App-Ressourcen statt fester Farben, damit der
/// helle und der dunkle Modus weiter umschalten - eine im Konverter erzeugte
/// Farbe bliebe beim Wechsel stehen.
/// </remarks>
public sealed class FieldStrokeConverter : IValueConverter
{
    public const string NormalKey = "FieldStrokeBrush";
    public const string ErrorKey = "FieldStrokeErrorBrush";

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Resolve(value is true);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }

    internal static object? Resolve(bool isMissing)
    {
        var key = isMissing ? ErrorKey : NormalKey;

        return Application.Current?.Resources.TryGetValue(key, out var brush) == true
            ? brush
            : null;
    }
}
