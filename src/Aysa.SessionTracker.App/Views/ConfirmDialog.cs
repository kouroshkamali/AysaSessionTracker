using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static Aysa.SessionTracker.App.Ui;

namespace Aysa.SessionTracker.App.Views;

/// <summary>Small modal question with up to three buttons. Returns the index of the button pressed, or -1 when closed.</summary>
public sealed class ConfirmDialog : Window
{
    private ConfirmDialog(string title, string message, string[] buttons, int primary)
    {
        Ui.StyleWindow(this, title);
        SizeToContent = SizeToContent.WidthAndHeight;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var row = Row(8);
        row.HorizontalAlignment = HorizontalAlignment.Right;
        for (var i = 0; i < buttons.Length; i++)
        {
            var idx = i;
            row.Children.Add(i == primary ? PrimaryButton(buttons[i], () => Close(idx)) : SecondaryButton(buttons[i], () => Close(idx)));
        }
        Content = new Border
        {
            Padding = new Thickness(22, 20),
            Child = Col(16,
                Row(12, LogoImage(36), T(title, 16, FontWeight.Bold)),
                new TextBlock { Text = message, FontSize = 13, Foreground = B(Text2), TextWrapping = TextWrapping.Wrap, MaxWidth = 380 },
                row),
        };
        KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Escape) Close(-1); };
    }

    public static async Task<int> Ask(Window owner, string title, string message, string[] buttons, int primary = 0)
    {
        var d = new ConfirmDialog(title, message, buttons, primary);
        var result = await d.ShowDialog<int?>(owner);
        return result ?? -1;
    }
}
