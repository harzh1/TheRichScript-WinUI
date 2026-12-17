using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace TheRichScript_WinUI.Dialogs;

public sealed partial class PasswordConfirmationDialog : UserControl, IEntryForm
{
    public string Title { get; } = "";
    public string PrimaryButtonText { get; } = "";

    public string ConfirmedPassword { get; private set; } = string.Empty;

    public PasswordConfirmationDialog(
        string title,
        string message,
        string primaryButtonText = "Confirm",
        string warningTitle = "Permanent Action Warning",
        string warningMessage = "This action is permanent and cannot be undone.")
    {
        InitializeComponent();

        Title = title;
        MessageTextBlock.Text = message;
        PrimaryButtonText = primaryButtonText;
        WarningInfoBar.Title = warningTitle;
        WarningInfoBar.Message = warningMessage;
    }

    public ValueTask<bool> SubmitAsync()
    {
        var password = PasswordInputBox.Password;
        if (string.IsNullOrWhiteSpace(password))
        {
            ValidationErrorText.Text = "Please enter your password to confirm.";
            ValidationErrorText.Visibility = Visibility.Visible;
            return new(false);
        }

        ValidationErrorText.Visibility = Visibility.Collapsed;
        ConfirmedPassword = password;
        return new(true);
    }
}
