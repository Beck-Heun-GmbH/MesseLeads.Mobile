using System.Collections;

namespace MesseLeads.Mobile.Controls.Wizard;

/// <summary>
/// Liste der offenen Konflikte eines Formularschritts.
/// </summary>
public partial class FieldConflictsView : ContentView
{
    public static readonly BindableProperty ItemsSourceProperty = BindableProperty.Create(
        nameof(ItemsSource), typeof(IEnumerable), typeof(FieldConflictsView));

    /// <summary>
    /// Der Schritt, zu dem die Liste gehoert: "Contact" oder "Address". Die
    /// Knoepfe fuer alle Felder wirken nur auf diesen Schritt.
    /// </summary>
    public static readonly BindableProperty SectionProperty = BindableProperty.Create(
        nameof(Section), typeof(string), typeof(FieldConflictsView), "Contact");

    public FieldConflictsView()
    {
        InitializeComponent();
    }

    public IEnumerable? ItemsSource
    {
        get => (IEnumerable?)GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    public string Section
    {
        get => (string)GetValue(SectionProperty);
        set => SetValue(SectionProperty, value);
    }
}
