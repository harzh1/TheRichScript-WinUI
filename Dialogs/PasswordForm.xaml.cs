using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TheRichScript_WinUI.Models;
using TheRichScript_WinUI.ViewModels;

namespace TheRichScript_WinUI.Dialogs;

public sealed partial class PasswordForm : UserControl, IEntryForm
{
    public string Title => "Security & password";
    public string PrimaryButtonText => "Change password";
    private readonly SettingsViewModel _viewModel;

    public PasswordForm(SettingsViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        Unloaded += (_, _) => CurrentPasswordBox.Password = NewPasswordBox.Password = ConfirmPasswordBox.Password = "";
    }

    public ValueTask<bool> SubmitAsync() => _viewModel.ChangePasswordAsync(
        CurrentPasswordBox.Password, NewPasswordBox.Password, ConfirmPasswordBox.Password);
}
