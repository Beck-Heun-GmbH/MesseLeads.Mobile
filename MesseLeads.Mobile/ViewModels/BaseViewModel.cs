using CommunityToolkit.Mvvm.ComponentModel;
using MesseLeads.Mobile.Localization;

namespace MesseLeads.Mobile.ViewModels;

public abstract partial class BaseViewModel : ObservableObject
{
    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string title = "";

    /// <summary>Oberflaechentexte in der aktiven Sprache.</summary>
    protected static LocalizationService Texts => LocalizationService.Current;

    /// <summary>
    /// Nach einem Sprachwechsel aufgerufen, damit Texte, die das ViewModel
    /// selbst zusammensetzt, neu entstehen. Beschriftungen aus XAML haengen
    /// an <c>{loc:Tr}</c> und wechseln von allein.
    /// </summary>
    /// <remarks>
    /// Gerufen wird das von der Seite, die den Umschalter zeigt - nicht ueber
    /// ein Abo im ViewModel: die ViewModels sind kurzlebig, der
    /// Lokalisierungsdienst lebt so lange wie die App, und ein Abo auf einem
    /// Singleton haelt jedes jemals erzeugte ViewModel am Leben.
    /// </remarks>
    public virtual void ApplyLanguage()
    {
    }
}
