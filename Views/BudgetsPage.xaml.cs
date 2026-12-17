using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TheRichScript_WinUI.Services;
using TheRichScript_WinUI.ViewModels;

namespace TheRichScript_WinUI.Views;

public sealed partial class BudgetsPage : Page
{
    public CategoriesViewModel ViewModel { get; } = App.GetService<CategoriesViewModel>();

    public BudgetsPage()
    {
        NavigationCacheMode = NavigationCacheMode.Enabled;
        DataContext = ViewModel;
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += (_, _) => ViewModel.Detach();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        ViewModel.Attach();
        await ViewModel.LoadCategoriesAsync();
    }

    private void ManageLimits_Click(object sender, RoutedEventArgs e) =>
        App.GetService<INavigationService>().NavigateTo(typeof(CategoriesPage));
}
