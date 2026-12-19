using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml.Controls;

namespace TheRichScript_WinUI.Controls;

public sealed partial class AdminActivity : UserControl
{
    public AdminActivity() => InitializeComponent();

    internal void Update(JsonElement trend)
    {
        var days = trend.EnumerateArray().ToArray();
        var labels = days.Select(d => DateOnly.ParseExact(d.GetProperty("day").GetString()!,
            "yyyy-MM-dd", CultureInfo.InvariantCulture).ToString("ddd")).ToArray();
        var users = days.Select(d => d.GetProperty("users").GetDouble()).ToArray();
        var connections = days.Select(d => d.GetProperty("connections").GetDouble()).ToArray();
        Users.Text = $"Sign-ups  {users.Sum():N0}";
        Grants.Text = $"New connections  {connections.Sum():N0}";
        FinanceChart.Plot(Activity, labels, "count",
            new FinanceChart.Trace("Sign-ups", FinanceChart.Ink("FlowIncomeBrush"), users),
            new FinanceChart.Trace("New connections", FinanceChart.Ink("PortfolioBrush"), connections));
    }
}
