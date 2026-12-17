using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace TheRichScript_WinUI.Helpers;

// A single native menu per page, created on first use. Both input paths target the
// clicked data item, even when the ItemsRepeater recycles a row.
internal sealed class RowMenu(string itemName, RoutedEventHandler edit, RoutedEventHandler delete)
{
    private MenuFlyout? _menu;

    private MenuFlyout ForItem(object item)
    {
        if (_menu == null)
        {
            _menu = new MenuFlyout();
            var change = new MenuFlyoutItem { Text = $"Edit {itemName}", Icon = new SymbolIcon(Symbol.Edit) };
            var remove = new MenuFlyoutItem { Text = $"Delete {itemName}", Icon = new SymbolIcon(Symbol.Delete) };
            change.Click += edit;
            remove.Click += delete;
            _menu.Items.Add(change);
            _menu.Items.Add(new MenuFlyoutSeparator());
            _menu.Items.Add(remove);
        }
        foreach (var action in _menu.Items.OfType<MenuFlyoutItem>()) action.Tag = item;
        return _menu;
    }

    internal void Open(FrameworkElement target, ContextRequestedEventArgs? args = null)
    {
        if (target.Tag == null) return;
        var menu = ForItem(target.Tag);
        if (args != null) args.Handled = true;
        if (args != null && args.TryGetPosition(target, out var position)) menu.ShowAt(target, position);
        else menu.ShowAt(target);
    }
}
