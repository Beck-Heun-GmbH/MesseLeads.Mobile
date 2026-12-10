using System.Globalization;
using MesseLeads.Mobile.Converters;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.ViewModels;

namespace MesseLeads.Mobile.Localization;

/// <summary>
/// Beschriftung eines Lead-Felds in der aktiven Sprache.
/// </summary>
/// <remarks>
/// Welcher Text zu welchem Feld gehoert, steht in
/// <see cref="LeadRequiredFields"/> - dieselbe Zuordnung, aus der auch die
/// Meldung ueber fehlende Pflichtfelder gebaut wird. So heisst ein Feld dort
/// nicht anders als auf dem Schritt davor.
/// </remarks>
[ContentProperty(nameof(Field))]
[AcceptEmptyServiceProvider]
public sealed class LeadFieldLabelExtension : IMarkupExtension<BindingBase>
{
    public string Field { get; set; } = "";

    public BindingBase ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{LeadRequiredFields.LabelKeyFor(Field)}]", source: LocalizationService.Current);

    object IMarkupExtension.ProvideValue(IServiceProvider serviceProvider) => ProvideValue(serviceProvider);
}

/// <summary>
/// Wahr, solange der Server dieses Feld als Pflichtfeld fuehrt. Haengt am
/// Sternchen neben der Beschriftung.
/// </summary>
[ContentProperty(nameof(Field))]
[AcceptEmptyServiceProvider]
public sealed class LeadFieldRequiredExtension : IMarkupExtension<BindingBase>
{
    public string Field { get; set; } = "";

    public BindingBase ProvideValue(IServiceProvider serviceProvider) => new Binding(
        nameof(LeadWizardViewModel.RequiredFields),
        converter: new RequiredConverter(),
        converterParameter: Field);

    object IMarkupExtension.ProvideValue(IServiceProvider serviceProvider) => ProvideValue(serviceProvider);

    private sealed class RequiredConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is LeadRequiredFields fields && parameter is string field && fields.Contains(field);

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}

/// <summary>
/// Rahmen des Eingabefelds: rot, sobald dieses Pflichtfeld beim Weiterblättern
/// leer war oder sein Inhalt nicht die erwartete Form hat.
/// </summary>
[ContentProperty(nameof(Field))]
[AcceptEmptyServiceProvider]
public sealed class LeadFieldStrokeExtension : IMarkupExtension<BindingBase>
{
    public string Field { get; set; } = "";

    public BindingBase ProvideValue(IServiceProvider serviceProvider) => new Binding(
        nameof(LeadWizardViewModel.HighlightedFields),
        converter: new MissingStrokeConverter(),
        converterParameter: Field);

    object IMarkupExtension.ProvideValue(IServiceProvider serviceProvider) => ProvideValue(serviceProvider);

    private sealed class MissingStrokeConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            FieldStrokeConverter.Resolve(
                value is IEnumerable<string> missing && parameter is string field &&
                missing.Contains(field, StringComparer.OrdinalIgnoreCase));

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
