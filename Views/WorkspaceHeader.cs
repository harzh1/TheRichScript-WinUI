using Microsoft.UI.Xaml;

namespace TheRichScript_WinUI.Views;

// A cached page owns its actions and bindings. The shell owns the fixed title.
public sealed class WorkspaceHeader : DependencyObject
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.RegisterAttached(
        "Title", typeof(string), typeof(WorkspaceHeader), new PropertyMetadata(string.Empty));

    public static string GetTitle(DependencyObject page) => (string)page.GetValue(TitleProperty);
    public static void SetTitle(DependencyObject page, string value) => page.SetValue(TitleProperty, value);

    public static readonly DependencyProperty ActionsProperty = DependencyProperty.RegisterAttached(
        "Actions", typeof(UIElement), typeof(WorkspaceHeader), new PropertyMetadata(null));

    public static UIElement? GetActions(DependencyObject page) => (UIElement?)page.GetValue(ActionsProperty);
    public static void SetActions(DependencyObject page, UIElement? value) => page.SetValue(ActionsProperty, value);

    public static readonly DependencyProperty BadgeProperty = DependencyProperty.RegisterAttached(
        "Badge", typeof(UIElement), typeof(WorkspaceHeader), new PropertyMetadata(null));

    public static UIElement? GetBadge(DependencyObject page) => (UIElement?)page.GetValue(BadgeProperty);
    public static void SetBadge(DependencyObject page, UIElement? value) => page.SetValue(BadgeProperty, value);
}
