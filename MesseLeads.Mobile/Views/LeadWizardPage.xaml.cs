using System.ComponentModel;
using System.Diagnostics;
using MesseLeads.Mobile.Localization;
using MesseLeads.Mobile.Controls.Wizard;
using MesseLeads.Mobile.Models;
using MesseLeads.Mobile.Services;
using MesseLeads.Mobile.ViewModels;

namespace MesseLeads.Mobile.Views;

public partial class LeadWizardPage : ContentPage
{
    private readonly LeadWizardViewModel _viewModel;
    private readonly Dictionary<LeadWizardStepKind, View> _stepViews = [];
    private bool _routeInitialized;
    private Window? _watchedWindow;

    public LeadWizardPage(LeadWizardViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
        _viewModel = viewModel;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        WatchWindow(Window);

        // async void: Eine Ausnahme, die hier herausfiele, beendete die App -
        // etwa wenn die Datenbank beim Laden des Leads streikt.
        try
        {
            if (!_routeInitialized)
            {
                if (LeadWizardRouteState.LocalLeadId.HasValue)
                {
                    _viewModel.SetLeadId(LeadWizardRouteState.LocalLeadId.Value);
                    LeadWizardRouteState.LocalLeadId = null;
                }

                _viewModel.SetStartMode(LeadWizardRouteState.StartMode);
                _routeInitialized = true;
            }

            await _viewModel.LoadAsync();
            UpdateStepContent();
            await _viewModel.StartInitialPhotoSourceIfNeededAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Lead konnte nicht geladen werden: " + ex);
            await ShowErrorAsync(ex);
        }
    }

    protected override async void OnDisappearing()
    {
        base.OnDisappearing();
        WatchWindow(null);

        await SaveQuietlyAsync();
    }

    /// <summary>
    /// Speichert, sobald die App in den Hintergrund geht.
    /// </summary>
    /// <remarks>
    /// Gespeichert wurde sonst nur beim Blaettern und beim Verlassen der Seite.
    /// Beendet das System die App im Hintergrund, waere alles verloren, was
    /// seit dem letzten Schritt getippt wurde.
    /// </remarks>
    private void WatchWindow(Window? window)
    {
        if (ReferenceEquals(_watchedWindow, window))
        {
            return;
        }

        if (_watchedWindow is not null)
        {
            _watchedWindow.Stopped -= OnWindowStopped;
        }

        _watchedWindow = window;

        if (_watchedWindow is not null)
        {
            _watchedWindow.Stopped += OnWindowStopped;
        }
    }

    private async void OnWindowStopped(object? sender, EventArgs e)
    {
        await SaveQuietlyAsync();
    }

    private async Task SaveQuietlyAsync()
    {
        if (_viewModel.IsFinishing)
        {
            return;
        }

        try
        {
            await _viewModel.SaveAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Lead konnte nicht gespeichert werden: " + ex);
        }
    }

    private async Task ShowErrorAsync(Exception ex)
    {
        try
        {
            var texts = LocalizationService.Current;
            await DisplayAlertAsync(
                texts.Get("Common_Error"),
                texts.Format("Common_ErrorFormat", ex.Message),
                "OK");
        }
        catch (Exception alertError)
        {
            Debug.WriteLine("Fehlermeldung konnte nicht angezeigt werden: " + alertError);
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LeadWizardViewModel.CurrentStepKind))
        {
            UpdateStepContent();
        }
    }

    private void UpdateStepContent()
    {
        if (_viewModel.CurrentStepKind is not { } kind)
        {
            StepContentHost.Content = null;
            return;
        }

        StepContentHost.Content = GetOrCreateStepView(kind);
    }

    private View GetOrCreateStepView(LeadWizardStepKind kind)
    {
        if (_stepViews.TryGetValue(kind, out var view))
        {
            return view;
        }

        view = kind switch
        {
            LeadWizardStepKind.BusinessCardPhoto => new PhotoStepView(),
            LeadWizardStepKind.CropImage => new CropImageStepView(),
            LeadWizardStepKind.BusinessCardAnalysis => new BusinessCardAnalysisStepView(),
            LeadWizardStepKind.AnalyzeImage => new AnalyzeStepView(),
            LeadWizardStepKind.QrScan => new QrScanStepView(),
            LeadWizardStepKind.QrReview => new QrReviewStepView(),
            LeadWizardStepKind.Contact => new ContactStepView(),
            LeadWizardStepKind.Address => new AddressStepView(),
            LeadWizardStepKind.LookupGroup => new LookupGroupStepView(),
            LeadWizardStepKind.Summary => new SummaryStepView(),
            _ => new ContentView()
        };

        view.BindingContext = _viewModel;
        _stepViews[kind] = view;
        return view;
    }
}
