using System.Globalization;

namespace MesseLeads.Mobile.Localization;

/// <summary>
/// XAML-Erweiterung fuer Oberflaechentexte: <c>Text="{loc:Tr Login_Title}"</c>.
/// Sie bindet an den Indexer des <see cref="LocalizationService"/>, damit ein
/// Sprachwechsel ohne Neuaufbau der Seite durchschlaegt.
/// </summary>
[ContentProperty(nameof(Key))]
[AcceptEmptyServiceProvider]
public sealed class TrExtension : IMarkupExtension<BindingBase>
{
    public string Key { get; set; } = "";

    /// <summary>Optionales Format, etwa <c>'FoxyLeads · {0}'</c>.</summary>
    public string? StringFormat { get; set; }

    public BindingBase ProvideValue(IServiceProvider serviceProvider) =>
        new Binding(
            $"[{Key}]",
            BindingMode.OneWay,
            stringFormat: StringFormat,
            source: LocalizationService.Current);

    object IMarkupExtension.ProvideValue(IServiceProvider serviceProvider) =>
        ProvideValue(serviceProvider);
}

/// <summary>
/// Dasselbe fuer Texte, die einen Wert aus dem ViewModel einsetzen:
/// <c>Text="{loc:TrFormat Key=Drafts_Count, Path=DraftCount}"</c>.
/// </summary>
public sealed class TrFormatExtension : IMarkupExtension<BindingBase>
{
    public string Key { get; set; } = "";

    /// <summary>Pfad des einzusetzenden Werts im Bindungskontext.</summary>
    public string Path { get; set; } = ".";

    public BindingBase ProvideValue(IServiceProvider serviceProvider) =>
        new MultiBinding
        {
            Bindings =
            [
                new Binding($"[{Key}]", BindingMode.OneWay, source: LocalizationService.Current),
                new Binding(Path, BindingMode.OneWay)
            ],
            Converter = new FormatConverter()
        };

    object IMarkupExtension.ProvideValue(IServiceProvider serviceProvider) =>
        ProvideValue(serviceProvider);

    private sealed class FormatConverter : IMultiValueConverter
    {
        public object Convert(object[]? values, Type targetType, object? parameter, CultureInfo culture)
        {
            if (values is not { Length: 2 } || values[0] is not string format)
            {
                return "";
            }

            return string.Format(culture, format, values[1]);
        }

        public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
