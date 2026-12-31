// Licensed under the Apache License 2.0.
// About as an entry in a dictionary, the template every Roda Spoke shares (Spoke-Sincere docs\SPOKE-TEMPLATE.md): the word,
// where it comes from, two meanings, Send feedback, quiet lines, and "made by erlbon". Compitum adds the changelog.

using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Roda.Common;

namespace Compitum;

internal sealed class AboutWindow : Window
{
    // art\erlbon\erlbon-solid-black.svg, in its 100 x 100 units.
    private const string Mark = "M25 6.7 L75 6.7 96.5 44 91 50 96.5 56 75 93.3 63.5 93.3 63.5 79.3 67 79.3 80 57 63.5 57 63.5 43 80 43 67 20.7 56.5 20.7 56.5 93.3 43.5 93.3 43.5 20.7 33 20.7 20 43 36.5 43 36.5 57 20 57 33 79.3 36.5 79.3 36.5 93.3 25 93.3 0 50 Z";

    private static AboutWindow? _open;
    private readonly Look _look;
    private readonly IReadOnlyList<Client> _clients;
    private readonly TextBlock _note;

    public static void ShowFor(Window owner, Look look, IReadOnlyList<Client> clients)
    {
        if (_open is not null) { _open.Activate(); return; }
        _open = new AboutWindow(look, clients) { Owner = owner };
        _open.Closed += (_, _) => _open = null;
        _open.Show();
    }

    private AboutWindow(Look look, IReadOnlyList<Client> clients)
    {
        _look = look;
        _clients = clients;
        Title = "About Compitum";
        Width = 660;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        Resources = look.Controls;
        Style = (Style)FindResource("RodaWindow");
        Background = look.Brush(look.Card);
        FontFamily = RodaFonts.Text;
        WindowIcon.Follow(this);
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };

        _note = Text("", 12, look.Subtext);
        Content = Page();
    }

    private TextBlock Text(string text, double size, Color color, bool georgia = false, bool bold = false) => new()
    {
        Text = text, FontSize = size, Foreground = _look.Brush(color), TextWrapping = TextWrapping.Wrap,
        FontFamily = georgia ? new FontFamily("Georgia") : size <= RodaFonts.SmallSize ? RodaFonts.Small : RodaFonts.Text,
        FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
    };

    private UIElement Page()
    {
        bool light = _look == Look.Light;
        var page = new StackPanel { Margin = new Thickness(28, 22, 28, 18) };

        // 1 and 2: the word, with the icon on the right, and where it comes from.
        var head = new DockPanel();
        var icon = new Image { Source = WindowIcon.Picture(light, 48), Width = 48, Height = 48, VerticalAlignment = VerticalAlignment.Top };
        DockPanel.SetDock(icon, Dock.Right);
        head.Children.Add(icon);
        var words = new StackPanel();
        words.Children.Add(Text("com·pi·tum", 37, _look.Text, georgia: true, bold: true));
        TextBlock origin = Text("noun, Latin: a crossroads", 15, _look.Subtext, georgia: true);
        origin.FontStyle = FontStyles.Italic;
        origin.Margin = new Thickness(0, 2, 0, 0);
        words.Children.Add(origin);
        head.Children.Add(words);
        page.Children.Add(head);

        // 3: two meanings.
        var meanings = new Grid { Margin = new Thickness(0, 22, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        meanings.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
        meanings.ColumnDefinitions.Add(new ColumnDefinition());
        string[] said =
        {
            "a crossroads: the place where several roads meet. In ancient Rome a small shrine stood at each one.",
            "a program that brings your AI tools into one window, with a list of sessions, the conversation and a side pane. It starts the tools' own command-line programs, Claude Code and others you have installed, in the folder you started Compitum from. Take care: these programs can change files and run commands on your PC. Compitum itself has no account and never goes online. It saves only its own list of sessions and notes.",
        };
        for (int i = 0; i < said.Length; i++)
        {
            meanings.RowDefinitions.Add(new RowDefinition());
            TextBlock n = Text((i + 1).ToString(), 16.5, _look.Text, georgia: true, bold: true);
            TextBlock t = Text(said[i], 16.5, _look.Text, georgia: true);
            t.Margin = new Thickness(0, 0, 0, 10);
            Grid.SetRow(n, i); Grid.SetRow(t, i); Grid.SetColumn(t, 1);
            meanings.Children.Add(n);
            meanings.Children.Add(t);
        }
        page.Children.Add(meanings);

        // 4: the one button of the template, and the changelog beside it.
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 12) };
        var send = new CutButton(_look, "Send feedback...");
        send.ToolTip = "Opens a public page on GitHub, with Compitum's version and Windows' build filled in.\nNothing is sent until you send it there.";
        send.Click += (_, _) => Open(Feedback.Link(_clients.Select(c => c.Name)));
        var changes = new CutButton(_look, "Changelog") { Margin = new Thickness(8, 0, 0, 0) };
        buttons.Children.Add(send);
        buttons.Children.Add(changes);
        page.Children.Add(buttons);

        var log = new ScrollViewer
        {
            MaxHeight = 240, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed,
            Margin = new Thickness(0, 0, 0, 12), Content = Changelog(),
        };
        page.Children.Add(log);
        changes.Click += (_, _) => log.Visibility = log.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        page.Children.Add(_note);

        // 5: quiet lines, with links. "the Roda Works" is the credit; it opens Roda's page.
        page.Children.Add(Quiet(($"Version {Feedback.Version}, built {Feedback.BuildDate}   ·   Apache License 2.0   ·   ", null),
            ("Compitum on GitHub", Feedback.Project), ("   ·   ", null), ("the Roda Works", Feedback.Roda)));
        TextBlock built = Quiet(("Built with ", null), (".NET 10", "https://dotnet.microsoft.com/"), (" and ", null), ("WPF", "https://github.com/dotnet/wpf"),
            (", and the terminal engine of ", null), ("RoyalTerminal", "https://github.com/royalapplications/RoyalTerminal"),
            (". The ", null), (".NET 10 Desktop Runtime", "https://dotnet.microsoft.com/download/dotnet/10.0"), (" is an extra download.", null));
        built.Margin = new Thickness(0, 8, 0, 0);
        page.Children.Add(built);

        // 6: the bottom row, under a thin line.
        var made = new DockPanel { Margin = new Thickness(24, 10, 24, 10) };
        var mark = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(Mark), Fill = light ? Brushes.Black : Brushes.White, Stretch = Stretch.Uniform,
            Width = 28, Height = 28, Cursor = Cursors.Hand, ToolTip = Feedback.Erlbon,
        };
        mark.MouseLeftButtonUp += (_, _) => Open(Feedback.Erlbon);
        DockPanel.SetDock(mark, Dock.Right);
        made.Children.Add(mark);
        TextBlock by = Text("made by erlbon", 13, _look.Accent);
        by.Cursor = Cursors.Hand;
        by.VerticalAlignment = VerticalAlignment.Center;
        by.MouseLeftButtonUp += (_, _) => Open(Feedback.Erlbon);
        made.Children.Add(by);

        var all = new DockPanel();
        var line = new Border { BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = _look.Brush(_look.Edge), Child = made };
        DockPanel.SetDock(line, Dock.Bottom);
        all.Children.Add(line);
        all.Children.Add(page);
        return all;
    }

    /// <summary>CHANGELOG.md as plain lines; the bold marks in it are left out.</summary>
    private UIElement Changelog()
    {
        using var reader = new StreamReader(typeof(AboutWindow).Assembly.GetManifestResourceStream("CHANGELOG.md")!);
        TextBlock t = Text(reader.ReadToEnd().Replace("**", string.Empty).Replace("`", string.Empty).Trim(), 13, _look.Text);
        t.Margin = new Thickness(0, 0, 8, 0);
        return t;
    }

    /// <summary>Dim text; the parts with a page are links to it.</summary>
    private TextBlock Quiet(params (string Text, string? Page)[] parts)
    {
        TextBlock t = Text("", 13, _look.Subtext);
        foreach ((string text, string? page) in parts)
        {
            if (page is null) { t.Inlines.Add(new Run(text) { Foreground = _look.Brush(_look.Subtext) }); continue; }
            var link = new Hyperlink(new Run(text)) { Foreground = _look.Brush(_look.Accent), TextDecorations = null, ToolTip = page };
            link.Click += (_, _) => Open(page);
            t.Inlines.Add(link);
        }
        return t;
    }

    private void Open(string page)
    {
        try { Process.Start(new ProcessStartInfo(page) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception ex) { _note.Text = "Could not open the page: " + ex.Message; }
    }
}
