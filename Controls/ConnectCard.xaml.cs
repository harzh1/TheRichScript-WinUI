using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml;

namespace TheRichScript_WinUI.Controls;

public sealed partial class ConnectCard : UserControl
{
    public ConnectCard()
    {
        InitializeComponent();
    }

    internal ConnectCard(string name, string detail) : this()
    {
        Avatar.DisplayName = name;
        NameLabel.Text = name;
        Subtitle.Text = detail;
    }

    internal StackPanel Rows => Body;
    internal StackPanel Actions => Commands;

    private void ArrangeCommands(object sender, SizeChangedEventArgs e)
    {
        var compact = e.NewSize.Width < 560;
        if ((Grid.GetRow(Commands) == 1) == compact) return;
        Grid.SetColumn(Commands, compact ? 0 : 1);
        Grid.SetRow(Commands, compact ? 1 : 0);
        Commands.Margin = new Thickness(0, compact ? 12 : 0, 0, 0);
    }
}
