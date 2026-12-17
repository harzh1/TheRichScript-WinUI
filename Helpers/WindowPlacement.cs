using Microsoft.UI.Windowing;
using System.Text.Json;
using TheRichScript_WinUI.Services;
using Windows.Graphics;

namespace TheRichScript_WinUI.Helpers;

internal sealed record WindowPlacement(int X, int Y, int Width, int Height, bool Maximized)
{
    private static string FilePath => AppStorageHelper.GetFilePath("window.json");

    internal static void Track(Microsoft.UI.Xaml.Window owner)
    {
        var window = owner.AppWindow;
        if (window.Presenter is not OverlappedPresenter presenter) return;
        WindowPlacement Capture() => new(window.Position.X, window.Position.Y,
            window.Size.Width, window.Size.Height, false);
        var last = Capture();
        try
        {
            if (File.Exists(FilePath) && JsonSerializer.Deserialize<WindowPlacement>(File.ReadAllText(FilePath))
                is { Width: > 0, Height: > 0 } saved)
            {
                var rect = new RectInt32(saved.X, saved.Y, saved.Width, saved.Height);
                var area = DisplayArea.GetFromRect(rect, DisplayAreaFallback.Nearest);
                var work = area.WorkArea;
                var origin = area.OuterBounds;
                var w = Math.Min(saved.Width, work.Width);
                var h = Math.Min(saved.Height, work.Height);
                var x = Math.Clamp(saved.X - origin.X, work.X, work.X + work.Width - w);
                var y = Math.Clamp(saved.Y - origin.Y, work.Y, work.Y + work.Height - h);
                window.MoveAndResize(new RectInt32(x, y, w, h), area);
                last = Capture();
                if (saved.Maximized) presenter.Maximize();
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }

        window.Changed += (_, args) =>
        {
            if (!args.DidPositionChange && !args.DidSizeChange && !args.DidPresenterChange) return;
            if (presenter.State == OverlappedPresenterState.Restored) last = Capture();
            else if (presenter.State == OverlappedPresenterState.Maximized && !last.Maximized)
                last = last with { Maximized = true };
        };
        owner.Closed += (_, _) =>
        {
            try { File.WriteAllText(FilePath, JsonSerializer.Serialize(last)); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }
        };
    }
}
