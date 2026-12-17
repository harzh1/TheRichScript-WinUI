using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TheRichScript_WinUI.Models;
using TheRichScript_WinUI.ViewModels;

namespace TheRichScript_WinUI.Dialogs;

public sealed partial class ProfileForm : UserControl, IEntryForm
{
    public string Title => "Personal details";
    public string PrimaryButtonText => "Save changes";
    public SettingsViewModel ViewModel { get; }

    public ProfileForm(SettingsViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public ValueTask<bool> SubmitAsync() => ViewModel.SaveProfileAsync(
        FirstName.Text, LastName.Text, Country.SelectedValue as string, Currency.SelectedValue as string);
}
