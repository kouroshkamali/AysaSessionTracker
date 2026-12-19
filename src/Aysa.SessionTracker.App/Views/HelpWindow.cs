using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;

namespace Aysa.SessionTracker.App.Views;

/// <summary>Help & about in its own window (F1, "?" button, tray menu). Independent of Settings.</summary>
public sealed class HelpWindow : Window
{
    private readonly Action _checkUpdates;

    public HelpWindow(AppHost host)
    {
        Ui.StyleWindow(this, "Help – Aysa Session Tracker");
        Width = 760; Height = 820; MinWidth = 420; MinHeight = 360;
        Content = new ScrollViewer
        {
            Content = HelpPage.Build(host, out _checkUpdates),
            Padding = new Thickness(22, 20),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }

    /// <summary>Same as pressing "Check for updates" (tray menu item).</summary>
    public void CheckUpdates() => _checkUpdates();
}
