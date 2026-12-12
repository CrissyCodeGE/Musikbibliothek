using System.Windows;
using System.Windows.Controls;

namespace Musikorganizer.Views;

/// <summary>Kleines Eingabefenster, z. B. für den Namen einer Playlist.</summary>
public static class Prompt
{
    public static string? Ask(Window owner, string title, string label, string initial = "")
    {
        var win = new Window
        {
            Title = title,
            Owner = owner,
            SizeToContent = SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            FontFamily = owner.FontFamily,
            FontSize = 13,
            Background = (System.Windows.Media.Brush)Application.Current.FindResource("PanelBg"),
            Foreground = (System.Windows.Media.Brush)Application.Current.FindResource("TextBrush"),
        };
        DarkTitleBar.Apply(win);

        var text = new TextBlock { Text = label };
        var box = new TextBox { Text = initial, Width = 340, Margin = new Thickness(0, 6, 0, 14), Padding = new Thickness(4, 3, 4, 3) };
        var ok = new Button { Content = "OK", IsDefault = true, Width = 96, Padding = new Thickness(0, 4, 0, 4), Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "Abbrechen", IsCancel = true, Width = 96, Padding = new Thickness(0, 4, 0, 4) };
        ok.Click += (_, _) => win.DialogResult = true;

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);

        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(text);
        panel.Children.Add(box);
        panel.Children.Add(buttons);
        win.Content = panel;
        win.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };

        if (win.ShowDialog() != true) return null;
        var result = box.Text.Trim();
        return result.Length == 0 ? null : result;
    }
}
