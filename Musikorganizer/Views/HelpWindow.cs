using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace Musikorganizer.Views;

/// <summary>
/// Hilfe zum Nachlesen: links die Themen (mit Suche), rechts der Text.
/// Der Text steht in Assets/Hilfe.txt ("# Thema", Absätze, "- Aufzählung", **fett**).
/// </summary>
public sealed partial class HelpWindow : Window
{
    private static HelpWindow? _open;

    private readonly List<(string Title, List<string> Lines)> _topics;
    private readonly ListBox _list = new();
    private readonly StackPanel _content = new() { Margin = new Thickness(28, 20, 28, 28), MaxWidth = 720, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly ScrollViewer _scroll;
    private readonly TextBox _search = new() { Margin = new Thickness(10, 10, 10, 6), Padding = new Thickness(6, 4, 6, 4) };

    /// <summary>Hilfe öffnen (oder nach vorne holen), optional gleich bei einem Thema.</summary>
    public static void Show(Window owner, string? topic = null)
    {
        if (_open == null)
        {
            _open = new HelpWindow { Owner = owner };
            _open.Closed += (_, _) => _open = null;
            _open.Show();
        }
        else
        {
            if (_open.WindowState == WindowState.Minimized) _open.WindowState = WindowState.Normal;
            _open.Activate();
        }
        if (topic != null) _open.Select(topic);
    }

    private HelpWindow()
    {
        Title = "Hilfe – Musikorganizer";
        Width = 960;
        Height = 680;
        MinWidth = 600;
        MinHeight = 400;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "WindowBg");
        SetResourceReference(ForegroundProperty, "TextBrush");
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 14;
        DarkTitleBar.Apply(this);

        _topics = LoadTopics();

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(270) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());

        // links: Suche + Themen
        var left = new DockPanel();
        left.SetResourceReference(Panel.BackgroundProperty, "SidebarBg");
        var searchHint = new TextBlock { Text = "In der Hilfe suchen …", Margin = new Thickness(18, 15, 0, 0), IsHitTestVisible = false };
        searchHint.SetResourceReference(TextBlock.ForegroundProperty, "GreyedText");
        var searchGrid = new Grid();
        searchGrid.Children.Add(_search);
        searchGrid.Children.Add(searchHint);
        DockPanel.SetDock(searchGrid, Dock.Top);
        left.Children.Add(searchGrid);
        _search.TextChanged += (_, _) =>
        {
            searchHint.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            FillList();
        };

        _list.BorderThickness = new Thickness(0);
        _list.Background = Brushes.Transparent;
        _list.SetResourceReference(ForegroundProperty, "TextBrush");
        _list.Padding = new Thickness(4);
        _list.SelectionChanged += (_, _) => ShowSelected();
        left.Children.Add(_list);
        grid.Children.Add(left);

        // rechts: Text
        _scroll = new ScrollViewer { Content = _content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Grid.SetColumn(_scroll, 1);
        grid.Children.Add(_scroll);

        Content = grid;
        FillList();
        if (_list.Items.Count > 0) _list.SelectedIndex = 0;

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
            else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { _search.Focus(); _search.SelectAll(); e.Handled = true; }
        };
    }

    private static List<(string, List<string>)> LoadTopics()
    {
        var topics = new List<(string, List<string>)>();
        string text;
        try
        {
            var res = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/Hilfe.txt"));
            using var reader = new StreamReader(res!.Stream);
            text = reader.ReadToEnd();
        }
        catch (Exception ex)
        {
            App.Log(ex);
            text = "# Hilfe\nDie Hilfe konnte nicht geladen werden. Die Anleitung steht auch in LIESMICH.md und README.md.";
        }

        foreach (var raw in text.Replace("\r", "").Split('\n'))
        {
            var line = raw.TrimEnd();
            if (line.StartsWith("# ")) topics.Add((line[2..].Trim(), new List<string>()));
            else if (line.Length > 0 && topics.Count > 0) topics[^1].Item2.Add(line);
        }
        return topics;
    }

    private void FillList()
    {
        var current = (_list.SelectedItem as ListBoxItem)?.Content as string;
        var terms = _search.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        _list.Items.Clear();
        foreach (var (title, lines) in _topics)
        {
            var all = title + "\n" + string.Join("\n", lines);
            if (terms.All(t => all.Contains(t, StringComparison.CurrentCultureIgnoreCase)))
                _list.Items.Add(new ListBoxItem { Content = title, Padding = new Thickness(10, 6, 10, 6) });
        }
        var keep = _list.Items.OfType<ListBoxItem>().FirstOrDefault(i => (string)i.Content == current);
        if (keep != null) _list.SelectedItem = keep;
        else if (_list.Items.Count > 0) _list.SelectedIndex = 0;
        else ShowNothingFound();
    }

    private void Select(string topic)
    {
        _search.Text = "";
        var item = _list.Items.OfType<ListBoxItem>().FirstOrDefault(i => ((string)i.Content).StartsWith(topic, StringComparison.CurrentCultureIgnoreCase));
        if (item != null) _list.SelectedItem = item;
    }

    private void ShowNothingFound()
    {
        _content.Children.Clear();
        var t = new TextBlock { Text = "Zu diesem Suchwort gibt es kein Thema.", TextWrapping = TextWrapping.Wrap };
        t.SetResourceReference(TextBlock.ForegroundProperty, "MutedText");
        _content.Children.Add(t);
    }

    private void ShowSelected()
    {
        if ((_list.SelectedItem as ListBoxItem)?.Content is not string title) return;
        var (_, lines) = _topics.First(t => t.Title == title);
        _content.Children.Clear();

        var head = new TextBlock { Text = title, FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 14), TextWrapping = TextWrapping.Wrap };
        _content.Children.Add(head);

        foreach (var line in lines)
        {
            bool bullet = line.StartsWith("- ");
            var tb = new TextBlock { TextWrapping = TextWrapping.Wrap, LineHeight = 22, Margin = new Thickness(bullet ? 4 : 0, 0, 0, bullet ? 5 : 10) };
            if (bullet)
            {
                var dot = new Run("•   ");
                dot.SetResourceReference(TextElement.ForegroundProperty, "AccentBrush");
                tb.Inlines.Add(dot);
            }
            AddFormatted(tb, bullet ? line[2..] : line);
            _content.Children.Add(tb);
        }
        _scroll.ScrollToTop();
    }

    /// <summary>**fett** wird fett geschrieben, alles andere normal.</summary>
    private static void AddFormatted(TextBlock tb, string text)
    {
        var parts = BoldRegex().Split(text);
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length == 0) continue;
            var run = new Run(parts[i]);
            if (i % 2 == 1) run.FontWeight = FontWeights.SemiBold;
            tb.Inlines.Add(run);
        }
    }

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex BoldRegex();
}
