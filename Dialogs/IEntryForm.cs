using Microsoft.UI.Xaml.Controls;
using TheRichScript_WinUI.Views;

namespace TheRichScript_WinUI.Dialogs;

public interface IEntryForm
{
    string Title { get; }
    string PrimaryButtonText { get; }
    ValueTask<bool> SubmitAsync();
}

internal static class EntryFormExtensions
{
    public static Task<bool> ShowInPaneAsync<T>(this T form) where T : UserControl, IEntryForm =>
        ShellPage.Current?.ShowFormAsync(form) ?? Task.FromResult(false);
}
