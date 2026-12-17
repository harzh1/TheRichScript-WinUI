using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TheRichScript_WinUI.Models;
using TheRichScript_WinUI.ViewModels;

namespace TheRichScript_WinUI.Dialogs;

public sealed partial class QuickAddForm : UserControl, IEntryForm
{
    public string Title => "Quick add";
    public string PrimaryButtonText => "Log now";
    public PlannedExpense? Entry { get; private set; }
    public bool OpenTemplates { get; private set; }

    public QuickAddForm(DashboardViewModel dashboard)
    {
        InitializeComponent();
        QuickAccount.ItemsSource = dashboard.AvailableAssets.ToList();
        TemplatePicker.ItemsSource = dashboard.QuickAddTemplates.ToList();
        if (TemplatePicker.Items.Count > 0) TemplatePicker.SelectedIndex = 0;
        else QuickHint.Text = "Create a template in Transactions to get started.";
    }

    private void TemplateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TemplatePicker.SelectedItem is not PlannedExpense template) return;
        QuickHint.Text = $"{(template.IsIncome ? "Income" : "Expense")} · {template.Category}";
        QuickAmount.Value = template.Amount;
        QuickAccount.SelectedItem = QuickAccount.Items.OfType<Asset>().FirstOrDefault(a => a.Id == template.AssetId);
    }

    private void OpenTemplates_Click(object sender, RoutedEventArgs e)
    {
        OpenTemplates = true;
        Views.ShellPage.Current?.CloseEntry();
    }

    public ValueTask<bool> SubmitAsync()
    {
        if (TemplatePicker.SelectedItem is not PlannedExpense template) return new(false);
        if (!double.IsFinite(QuickAmount.Value) || QuickAmount.Value <= 0 || QuickAccount.SelectedItem is not Asset account)
        {
            QuickHint.Text = "Enter a positive amount and choose an account.";
            return new(false);
        }
        Entry = new PlannedExpense
        {
            Name = template.Name, Category = template.Category, TxType = template.TxType,
            Amount = QuickAmount.Value, AssetId = account.Id
        };
        return new(true);
    }
}
