using MesseLeads.Mobile.ViewModels;

namespace MesseLeads.Mobile.Controls.Wizard;

public partial class AddressStepView : ContentView
{
    public AddressStepView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Ein geprueftes Feld wurde verlassen: Ab jetzt darf seine Form beanstandet werden.
    /// </summary>
    private void OnCheckedFieldUnfocused(object? sender, FocusEventArgs e)
    {
        if (sender is Element { ClassId: { Length: > 0 } field } &&
            BindingContext is LeadWizardViewModel viewModel)
        {
            viewModel.MarkFieldTouched(field);
        }
    }
}
