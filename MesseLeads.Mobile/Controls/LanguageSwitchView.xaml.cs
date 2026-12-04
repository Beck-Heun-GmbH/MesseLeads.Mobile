using MesseLeads.Mobile.Localization;

namespace MesseLeads.Mobile.Controls;

/// <summary>
/// Umschalter zwischen Deutsch und Englisch, aufgebaut wie der Schalter im
/// Self-Service-Portal: eine Flagge, die die Zielsprache zeigt.
/// </summary>
public partial class LanguageSwitchView : ContentView
{
    public LanguageSwitchView()
    {
        InitializeComponent();
    }

    private void OnSwitchTapped(object? sender, TappedEventArgs e)
    {
        LocalizationService.Current.Toggle();
    }
}
