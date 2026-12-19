using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace TheRichScript_WinUI.Controls;

internal static class PillSearch
{
    internal static void Apply(Control field)
    {
        // Replace the native bottom-weighted stroke only for workspace search.
        // Keep the system accent stroke on focus and the native clear button.
        var resources = Application.Current.Resources;
        field.Resources["TextControlBorderBrush"] = resources["ControlStrokeColorDefaultBrush"];
        field.Resources["TextControlBorderBrushPointerOver"] = resources["ControlStrokeColorSecondaryBrush"];
    }
}
