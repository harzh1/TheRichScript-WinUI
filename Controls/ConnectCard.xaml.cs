using Microsoft.UI.Xaml.Controls;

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
}
