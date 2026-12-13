using System.Windows.Input;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace TheRichScript_WinUI.Controls;

public sealed partial class KpiCardControl : UserControl
{
    public KpiCardControl() => InitializeComponent();

    public string Title
    {
        get => TitleText.Text;
        set => TitleText.Text = value;
    }

    public string Value
    {
        get => ValueText.Text;
        set => ValueText.Text = value;
    }

    public string Subtitle
    {
        get => SubtitleText.Text;
        set
        {
            SubtitleText.Text = value;
            SubtitleText.Visibility = string.IsNullOrEmpty(value)
                ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;
        }
    }

    public string Glyph
    {
        get => IconGlyph.Glyph;
        set => IconGlyph.Glyph = value;
    }

    public Brush IconBrush
    {
        get => IconGlyph.Foreground;
        set => Badge.Background = IconGlyph.Foreground = value;
    }

    public ICommand? Command
    {
        get => Tile.Command;
        set
        {
            Tile.Command = value;
            Tile.IsTabStop = Tile.IsHitTestVisible = value != null;
        }
    }
}
