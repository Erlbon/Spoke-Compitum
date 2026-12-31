// Licensed under the Apache License 2.0.
// Compitum's window: the session list (a tree), the themed conversation (a real CLI in a ConPTY) and the side pane.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Roda.Common;

namespace Compitum;

internal sealed class MainWindow : Window
{
    private static readonly string[] SideTabs = ["Changes", "Files", "Session", "Web"];

    // From this share of its context window a session is shown as almost full. The user rolls it over: a quiet screen can
    // also be an open question or a long command, and a roll-over would stop both.
    private const double FullPercent = 80;

    private readonly IReadOnlyList<Client> _clients = Clients.Find();
    private readonly List<LiveSession> _sessions = [];
    private readonly List<SessionRecord> _orphans = [];
    private readonly HashSet<string> _unfolded = [];
    private readonly Dictionary<LiveSession, (MarkView Mark, TextBlock Title)> _rows = [];
    private readonly List<MarkView> _marks = [];
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private string _folder;
    private bool _closed;
    private volatile bool _unsaved;
    private readonly CancellationTokenSource _closing = new();

    /// <summary>False when Windows shuts down.</summary>
    public bool AskBeforeClosing { get; set; } = true;

    private Look _look;
    private LiveSession? _current;
    private LiveSession? _shown;
    private Quota? _quota;
    private SetIn? _screenHost;
    private Border? _quotaHost;
    private TextBox? _prompt;
    private TextBlock? _stripTitle;
    private TextBlock? _stripContext;
    private MarkView? _stripMark;
    private TextBlock? _sideBody;
    private string _promptText = string.Empty;
    private string _sideTab = "Session";
    private int _ticks;

    public MainWindow(bool dark, StartRequest start)
    {
        _look = dark ? Look.Dark : Look.Light;
        _folder = StartFolder(start.Folder);
        Title = "Compitum";
        Width = Math.Min(1480, SystemParameters.WorkArea.Width);
        Height = Math.Min(900, SystemParameters.WorkArea.Height);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        MinWidth = 1000;
        MinHeight = 600;
        UseLayoutRounding = true;
        WindowIcon.Follow(this);

        Dispatch.ClearStatus();
        IReadOnlyList<SessionRecord> saved = Dispatch.Load(out string? damaged);
        foreach (SessionRecord record in saved)
        {
            Client? client = _clients.FirstOrDefault(c => c.Name == record.Client);
            if (client is null) _orphans.Add(record);
            else Add(new LiveSession(client, record.Folder, record));
        }

        Build();
        // --open "<client name>" starts that client at launch, for Roda's Code room to open a session directly.
        OpenByName(start.Open);
        if (start.Continue is not null) ContentRendered += (_, _) => { if (!_continued) { _continued = true; Continue(start); } };
        if (damaged is not null)
            ContentRendered += (_, _) => MessageBox.Show(this,
                $"Compitum cannot read its list of sessions, because the file is damaged. The list is now empty.\n\nCompitum kept the damaged file here:\n{damaged}\n\nYour conversations are not in this file. Claude Code still has them.",
                "Compitum", MessageBoxButton.OK, MessageBoxImage.Warning);

        _tick.Tick += (_, _) => OnTick();
        _tick.Start();
        Closed += (_, _) =>
        {
            _closed = true;
            _tick.Stop();
            bool saved = Save();   // a tool that ends below sets _unsaved again
            foreach (LiveSession s in _sessions) s.Dispose();
            _closing.Cancel();
            if (!saved && AskBeforeClosing)
                MessageBox.Show("Compitum could not save the last changes to its list of sessions, because another program uses the file.\n\nYour conversations are not in this file. Claude Code still has them.",
                    "Compitum", MessageBoxButton.OK, MessageBoxImage.Warning);
        };
    }

    private bool _continued;

    /// <summary>--continue "id": opens a Claude Code session that ran somewhere else, such as a background job of Spoke-Struo.
    /// Claude Code finds a session only from the folder that it ran in.</summary>
    private void Continue(StartRequest start)
    {
        if (_sessions.FirstOrDefault(s => s.ToolId == start.Continue) is { } known) { Open(known); return; }
        Client? client = _clients.FirstOrDefault(c => c.Reports);
        if (client is null)
        {
            MessageBox.Show(this, "Compitum cannot find Claude Code on this PC, so it cannot continue the session.", "Compitum", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var session = new LiveSession(client, start.Folder, new SessionRecord { Id = Guid.NewGuid().ToString(), ToolId = start.Continue! });
        Add(session);
        Open(session);
        Save();
    }

    /// <summary>Asks before it stops work: a Claude Code session that works or needs the user, a roll-over, or a used session of
    /// a tool that cannot be continued later.</summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel) return;
        ReadFeeds();
        if (!AskBeforeClosing) return;
        List<LiveSession> lost = [.. _sessions.Where(s => s.LosesWork)];
        if (lost.Count == 0) return;
        string names = string.Join("\n", lost.Take(8).Select(s => RowTitle(s) == s.Client.Name ? s.Client.Name : $"{s.Client.Name}: {RowTitle(s)}"))
            + (lost.Count > 8 ? $"\nand {lost.Count - 8} more" : string.Empty);
        e.Cancel = MessageBox.Show(this,
            $"These sessions are working, or you cannot continue them later:\n\n{names}\n\nIf you close Compitum, they stop, and you can lose unsaved work.",
            "Close Compitum", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) != MessageBoxResult.OK;
    }

    private void OpenByName(string? name)
    {
        Client? client = name is null ? null : _clients.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (client is not null) StartSession(client, client.Models.FirstOrDefault() ?? string.Empty);
    }

    /// <summary>Compitum was started again: this window comes to the front and does what a new window would have done, with new
    /// sessions in the folder of that start. False when this window has closed, so that the new start opens its own.</summary>
    public bool StartedAgain(StartRequest request)
    {
        if (_closed) return false;
        _folder = StartFolder(request.Folder);
        if (WindowState == WindowState.Minimized) SystemCommands.RestoreWindow(this);
        Activate();
        Dispatcher.BeginInvoke(() =>
        {
            OpenByName(request.Open);
            if (request.Continue is not null) Continue(request);
        });
        return true;
    }

    private void Add(LiveSession s)
    {
        _sessions.Add(s);
        s.Changed += () => _unsaved = true;   // the clock saves it: a tool can change its title many times a second
    }

    // Only a client that can resume has sessions worth keeping; the records of a client not found today are kept as they were.
    // When another program blocks the file, the old list stays and the clock tries again.
    private bool Save()
    {
        _unsaved = false;
        try { Dispatch.Save(_orphans.Concat(_sessions.Where(s => s.Saved).Select(s => s.ToRecord()))); return true; }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { _unsaved = true; return false; }
    }

    private void Build()
    {
        // The window can be built again while the user types, such as when a roll-over ends. The keys must not go to the tool then.
        int? caret = _prompt is { IsKeyboardFocused: true } && _shown == _current ? _prompt.CaretIndex : null;
        _shown = _current;
        if (_screenHost is not null) _screenHost.Child = null;
        _rows.Clear();
        _marks.Clear();

        Background = _look.Brush(_look.Room);
        FontFamily = RodaFonts.Text;

        var root = new Grid { Margin = new Thickness(8) };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });

        UIElement left = BuildList();
        UIElement middle = BuildConversation();
        UIElement right = BuildSidePane();
        Grid.SetColumn(left, 0);
        Grid.SetColumn(middle, 1);
        Grid.SetColumn(right, 2);
        middle.SetValue(MarginProperty, new Thickness(8, 0, 8, 0));
        root.Children.Add(left);
        root.Children.Add(middle);
        root.Children.Add(right);
        Content = root;

        if (caret is { } at && _prompt is { IsEnabled: true } prompt)
        {
            prompt.CaretIndex = at;
            if (!prompt.Focus()) Dispatcher.BeginInvoke(DispatcherPriority.Input, () => Keyboard.Focus(prompt));
        }
        else if (_current?.View is { } view) Dispatcher.BeginInvoke(DispatcherPriority.Input, () => Keyboard.Focus(view));
    }

    private TextBlock T(string text, double size, Color color, bool semi = false) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = _look.Brush(color),
        FontFamily = size <= RodaFonts.SmallSize ? RodaFonts.Small : RodaFonts.Text,
        FontWeight = semi ? FontWeights.SemiBold : FontWeights.Normal,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    private DecoBorder Pane(UIElement child) => new()
    {
        CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Background = _look.Brush(_look.Card), BorderBrush = _look.Brush(_look.Edge), Child = child,
    };

    // ---- the list: a tree ----

    private UIElement BuildList()
    {
        var dock = new DockPanel { Margin = new Thickness(14) };

        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        var theme = new CutButton(_look, _look == Look.Light ? "Dark" : "Light", fontSize: 12);
        theme.Click += (_, _) =>
        {
            _look = _look == Look.Light ? Look.Dark : Look.Light;
            foreach (LiveSession s in _sessions) s.ApplyLook(_look);
            Build();
        };
        DockPanel.SetDock(theme, Dock.Right);
        head.Children.Add(theme);
        var names = new StackPanel();
        names.Children.Add(T("Compitum", 22, _look.Text, semi: true));
        names.Children.Add(T("where the AI clients meet", 11, _look.Subtext));
        head.Children.Add(names);
        DockPanel.SetDock(head, Dock.Top);
        dock.Children.Add(head);

        var add = new CutButton(_look, "New session", "RodaButtonHot");
        add.HorizontalAlignment = HorizontalAlignment.Stretch;
        add.Margin = new Thickness(0, 0, 0, 12);
        add.Click += (_, _) => PickNewSession(add);
        DockPanel.SetDock(add, Dock.Top);
        dock.Children.Add(add);

        var about = new CutButton(_look, "About", fontSize: 12) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
        about.Click += (_, _) => AboutWindow.ShowFor(this, _look, _clients);
        DockPanel.SetDock(about, Dock.Bottom);
        dock.Children.Add(about);

        _quotaHost = new Border { Child = QuotaBlock() };
        DockPanel.SetDock(_quotaHost, Dock.Bottom);
        dock.Children.Add(_quotaHost);

        var list = new StackPanel();
        foreach (LiveSession s in _sessions.Where(IsTop)) AddBranch(list, s, 0);
        if (_sessions.Count == 0) list.Children.Add(T("No sessions yet.", 13, _look.Subtext));
        dock.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list });

        return Pane(dock);
    }

    private LiveSession? Find(string id) => _sessions.FirstOrDefault(s => s.Id == id);

    // A session stands at the top of the list unless it is rolled over (it is history under its successor) or was started
    // from another session that is still in the list (it hangs under that one).
    private bool IsTop(LiveSession s) => !s.RolledOver && !(s.Kind == "spawned" && Find(s.ParentId) is not null);

    /// <summary>The sessions this one was rolled over from, nearest first. They are history: read-only and folded away.</summary>
    private List<LiveSession> Earlier(LiveSession s)
    {
        var chain = new List<LiveSession>();
        for (LiveSession? p = s.Kind == "rollover" ? Find(s.ParentId) : null; p is not null; p = p.Kind == "rollover" ? Find(p.ParentId) : null) chain.Add(p);
        return chain;
    }

    // Sessions started from this one, or from a session it was rolled over from. They hang under it with a dashed line.
    private IEnumerable<LiveSession> Spawned(LiveSession s)
    {
        var parents = Earlier(s).Select(e => e.Id).Append(s.Id).ToHashSet();
        return _sessions.Where(c => c.Kind == "spawned" && !c.RolledOver && parents.Contains(c.ParentId));
    }

    // A row shows the state of its own session and nothing else: a session started from another never lights the one it came
    // from, so nothing travels up the tree (the rule of 3903A).
    private void AddBranch(StackPanel list, LiveSession s, int depth)
    {
        list.Children.Add(Row(s, depth));
        List<LiveSession> earlier = Earlier(s);
        if (earlier.Count > 0)
        {
            bool open = _unfolded.Contains(s.Id);
            TextBlock fold = T($"{(open ? "\u25BE" : "\u25B8")}  {earlier.Count} earlier {(earlier.Count == 1 ? "session" : "sessions")}", 11, _look.Subtext);
            fold.Cursor = Cursors.Hand;
            fold.Margin = new Thickness(40 + depth * 18, 0, 0, 4);
            fold.MouseLeftButtonUp += (_, _) => { if (!_unfolded.Remove(s.Id)) _unfolded.Add(s.Id); Build(); };
            list.Children.Add(fold);
            if (open) foreach (LiveSession e in earlier) list.Children.Add(Row(e, depth + 1));
        }
        foreach (LiveSession child in Spawned(s)) AddBranch(list, child, depth + 1);
    }

    private UIElement Row(LiveSession s, int depth)
    {
        bool selected = s == _current;
        var mark = new MarkView(_look, s.State) { VerticalAlignment = VerticalAlignment.Center };
        _marks.Add(mark);
        TextBlock title = T(ListTitle(s), 14, s.RolledOver ? _look.Subtext : _look.Text, semi: true);

        var grid = new Grid { Margin = new Thickness(8, 6, 8, 6) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var text = new StackPanel();
        text.Children.Add(title);
        string sub = $"{s.Client.Name}{(s.Model.Length > 0 ? " · " + Label(s.Model) : string.Empty)}";
        text.Children.Add(T(s.Busy.Length > 0 ? s.Busy : s.RolledOver ? "rolled over · " + sub : sub, 11, _look.Subtext));
        Grid.SetColumn(mark, 0);
        Grid.SetColumn(text, 1);
        grid.Children.Add(mark);
        grid.Children.Add(text);

        _rows[s] = (mark, title);
        var row = new DecoBorder
        {
            CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), Cursor = Cursors.Hand, Margin = new Thickness(depth * 18, 0, 0, 4), Child = grid,
            Background = selected ? _look.Gradient(_look.ButtonTop, _look.ButtonBottom) : Brushes.Transparent,
            BorderBrush = selected ? _look.Brush(_look.Accent) : null,
        };
        row.MouseLeftButtonUp += (_, _) => Open(s);

        // A session started from another hangs from it by a dashed line.
        if (s.Kind != "spawned" || depth == 0) return row;
        var hang = new DockPanel();
        var dashed = new Line { X1 = 0, Y1 = 0, X2 = 0, Y2 = 30, Stroke = _look.Brush(_look.Edge), StrokeDashArray = [2, 2], StrokeThickness = 1, Margin = new Thickness(8, 0, 0, 0) };
        DockPanel.SetDock(dashed, Dock.Left);
        hang.Children.Add(dashed);
        row.Margin = new Thickness(0, 0, 0, 4);
        hang.Children.Add(row);
        hang.Margin = new Thickness((depth - 1) * 18, 0, 0, 0);
        return hang;
    }

    // Opening a resting session starts its process again where it left off: it is picked up by its id, and it costs memory only now.
    private void Open(LiveSession s)
    {
        _current = s;
        if (!s.Running && !s.Rolling && s.Saved && !s.RolledOver)
        {
            TryStart(s, resume: true);
        }
        Build();
    }

    /// <summary>Starts the tool. When that fails, the session says why, and nothing else stops.</summary>
    private bool TryStart(LiveSession s, bool resume)
    {
        s.Busy = string.Empty;
        try { s.Start(_look, resume); return true; }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or System.IO.IOException or UnauthorizedAccessException)
        {
            s.Busy = "Could not start: " + e.Message;
            return false;
        }
    }

    // A program names its window with its own file path until it sets a real title; that is not worth showing.
    private static string RowTitle(LiveSession s) =>
        s.Title.Length > 0 && !s.Title.Contains('\\') && !s.Title.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? s.Title : s.Client.Name;

    private static bool AlmostFull(LiveSession s) => s.Running && s.ContextPercent >= FullPercent;

    // The list says it too, because a session that fills up is often not the one on the screen.
    private static string ListTitle(LiveSession s) => AlmostFull(s) ? $"{Math.Round(s.ContextPercent!.Value)}% full · {RowTitle(s)}" : RowTitle(s);

    // Claude Code's short names are capitalised; Antigravity's ids are shown as it lists them.
    private static string Label(string model) => model.Length == 0 || model.Contains('-') ? model : char.ToUpperInvariant(model[0]) + model[1..];

    // ---- quotas ----

    private UIElement QuotaBlock()
    {
        var box = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
        box.Children.Add(T("Quota", 11, _look.Subtext));
        box.Children.Add(QuotaLine("5 h", _quota?.FiveHour, false));
        box.Children.Add(QuotaLine("Week", _quota?.SevenDay, true));
        string note = _quota is null
            ? "Claude Code: no reading yet. A running session sends it."
            : $"Claude Code, {Age(DateTimeOffset.Now - _quota.At)}. Other clients are not read yet.";
        TextBlock n = T(note, 11, _look.Subtext);
        n.TextWrapping = TextWrapping.Wrap;
        n.TextTrimming = TextTrimming.None;
        box.Children.Add(n);
        return box;
    }

    private UIElement QuotaLine(string label, QuotaWindow? w, bool week)
    {
        var line = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        TextBlock name = T(label, 12, _look.Text);
        // A window whose reset time has passed says nothing about the new one: no number, not an old one.
        bool known = w is not null && w.ResetsAt > DateTimeOffset.Now;
        double share = known ? Math.Clamp(w!.UsedPercent, 0, 100) / 100 : 0;
        var bar = new Grid { Height = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(share, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - share, GridUnitType.Star) });
        var track = new Border { Background = _look.Brush(_look.Screen), BorderBrush = _look.Brush(_look.Edge), BorderThickness = new Thickness(1) };
        Grid.SetColumnSpan(track, 2);
        var fill = new Border { Background = _look.Brush(share > 0.85 ? Color.FromRgb(0xB5, 0x48, 0x3C) : _look.Accent) };
        bar.Children.Add(track);
        bar.Children.Add(fill);
        string reset = known ? w!.ResetsAt.ToLocalTime().ToString(week ? "ddd HH:mm" : "HH:mm") : string.Empty;
        TextBlock value = T(known ? $"{Math.Round(w!.UsedPercent)}%  resets {reset}" : "unknown", 11, _look.Subtext);
        Grid.SetColumn(bar, 1);
        Grid.SetColumn(value, 2);
        line.Children.Add(name);
        line.Children.Add(bar);
        line.Children.Add(value);
        return line;
    }

    private static string Age(TimeSpan age) =>
        age < TimeSpan.FromMinutes(1) ? "read just now" : age < TimeSpan.FromHours(1) ? $"read {(int)age.TotalMinutes} min ago" : $"read {(int)age.TotalHours} h ago";

    // ---- the conversation ----

    private UIElement BuildConversation()
    {
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Title strip: mark, title, context, and the buttons that change client, model and effort (3901A).
        var strip = new Grid { Margin = new Thickness(14, 10, 14, 10) };
        strip.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        strip.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        strip.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        strip.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _stripMark = new MarkView(_look, _current?.State ?? MarkState.Done, 18) { VerticalAlignment = VerticalAlignment.Center };
        _marks.Add(_stripMark);
        _stripTitle = T(_current is null ? "Nothing open" : RowTitle(_current), 16, _look.Text, semi: true);
        _stripTitle.VerticalAlignment = VerticalAlignment.Center;
        _stripContext = T(ContextText(_current), 12, _look.Subtext);
        _stripContext.VerticalAlignment = VerticalAlignment.Center;
        _stripContext.Margin = new Thickness(0, 0, 14, 0);
        Grid.SetColumn(_stripMark, 0);
        Grid.SetColumn(_stripTitle, 1);
        Grid.SetColumn(_stripContext, 2);
        strip.Children.Add(_stripMark);
        strip.Children.Add(_stripTitle);
        strip.Children.Add(_stripContext);

        if (_current is { } cur)
        {
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            var client = new CutButton(_look, cur.Client.Name + "  \u25BE", fontSize: 13);
            client.Click += (_, _) => Pick(client, _clients.Select(c => (c.Name, (Action)(() => StartSession(c, c.Models.FirstOrDefault() ?? string.Empty, cur.Folder, cur)))));
            buttons.Children.Add(client);
            if (cur.Client.Resumes)
            {
                var model = new CutButton(_look, (cur.Model.Length == 0 ? "Model" : Label(cur.Model)) + "  \u25BE", fontSize: 13) { Margin = new Thickness(8, 0, 0, 0) };
                model.Click += (_, _) => _ = PickModel(model, cur);
                buttons.Children.Add(model);
            }
            if (cur.Client.Efforts.Length > 0)
            {
                var effort = new CutButton(_look, (cur.Effort.Length == 0 ? "Effort" : Label(cur.Effort)) + "  \u25BE", fontSize: 13) { Margin = new Thickness(8, 0, 0, 0) };
                effort.Click += (_, _) => Pick(effort, cur.Client.Efforts.Select(e => (Label(e), (Action)(() => SwitchEffort(cur, e)))));
                buttons.Children.Add(effort);
            }
            if (cur.Client.Reports && cur.Running && !cur.Rolling)
            {
                var roll = new CutButton(_look, "Roll over", fontSize: 13) { Margin = new Thickness(8, 0, 0, 0) };
                roll.ToolTip = "Stops this session and starts a new one with a hand-over note from it. Writing the note uses some of your quota.\nThis session stays in the list, folded under the new one.";
                roll.Click += (_, _) => _ = RollOver(cur);
                buttons.Children.Add(roll);
            }
            Grid.SetColumn(buttons, 3);
            strip.Children.Add(buttons);
        }
        DecoBorder stripPane = Pane(strip);
        Grid.SetRow(stripPane, 0);
        grid.Children.Add(stripPane);

        // The screen, set into the pane. It sees the user's input before the terminal does.
        _screenHost = new SetIn(_look) { Margin = new Thickness(0, 8, 0, 8) };
        _screenHost.PreviewKeyDown += OnTerminalKey;
        _screenHost.PreviewMouseDown += OnTerminalMouse;
        _screenHost.PreviewTextInput += (_, e) => { if (e.Text.Length > 0 && !char.IsControl(e.Text[0])) _current?.Typed(done: false); };
        if (_current?.View is { } view)
        {
            view.Margin = new Thickness(6, 6, 0, 0);
            _screenHost.Child = view;
        }
        else
        {
            _screenHost.Child = new TextBlock
            {
                Text = _current is null ? "Press New session to open a CLI client here."
                    : _current.Busy.Length > 0 ? _current.Busy
                    : _current.RolledOver ? "This session was rolled over. It is kept in the list as history; its thread is not shown here yet."
                    : "This session has no process. It cannot be picked up again.",
                FontSize = 15, Foreground = _look.Brush(_look.Subtext), TextWrapping = TextWrapping.Wrap, MaxWidth = 460,
                FontFamily = RodaFonts.Text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
        }
        Grid.SetRow(_screenHost, 1);
        grid.Children.Add(_screenHost);

        // The message box under the conversation.
        var box = new Grid { Margin = new Thickness(10) };
        box.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        box.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _prompt = new TextBox
        {
            Text = _promptText, BorderThickness = new Thickness(0), Background = Brushes.Transparent, FontSize = 14,
            Foreground = _look.Brush(_look.Text), CaretBrush = _look.Brush(_look.Text), VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 6, 10, 6), IsEnabled = _current?.Running == true,
            AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MaxLines = 8, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        _prompt.TextChanged += (_, _) => _promptText = _prompt.Text;
        // Preview: the box would take Enter as a new line before KeyDown. Shift+Enter is left to the box.
        _prompt.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter && Keyboard.Modifiers != ModifierKeys.Shift) { SendPrompt(); e.Handled = true; } };
        var field = new SetIn(_look) { MinHeight = 38, Child = _prompt };
        var send = new CutButton(_look, "Send", "RodaButtonHot") { Margin = new Thickness(8, 0, 0, 0), Height = 38, VerticalAlignment = VerticalAlignment.Bottom };
        send.Click += (_, _) => SendPrompt();
        Grid.SetColumn(field, 0);
        Grid.SetColumn(send, 1);
        box.Children.Add(field);
        box.Children.Add(send);
        DecoBorder boxPane = Pane(box);
        Grid.SetRow(boxPane, 2);
        grid.Children.Add(boxPane);

        return grid;
    }

    private static string ContextText(LiveSession? s) =>
        s?.ContextPercent is { } c ? $"Context {Math.Round(c)}%" + (AlmostFull(s) ? " · almost full, roll over soon" : string.Empty) : s is { Running: true, Client.Reports: true } ? "Context: waiting for a reading" : string.Empty;

    private UIElement BuildSidePane()
    {
        var dock = new DockPanel { Margin = new Thickness(14) };
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        foreach (string name in SideTabs)
        {
            var tab = new CutButton(_look, name, "RodaSegment", 12) { Tag = name == _sideTab ? "sel" : null, Margin = new Thickness(0, 0, 6, 0) };
            string picked = name;
            tab.Click += (_, _) => { _sideTab = picked; RefreshSide(); Build(); };
            tabs.Children.Add(tab);
        }
        DockPanel.SetDock(tabs, Dock.Top);
        dock.Children.Add(tabs);

        _sideBody = T(SideText(), 13, _look.Text);
        _sideBody.TextWrapping = TextWrapping.Wrap;
        _sideBody.TextTrimming = TextTrimming.None;
        dock.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _sideBody });
        return Pane(dock);
    }

    private string SideText()
    {
        if (_sideTab != "Session") return $"{_sideTab} is not built yet.";
        if (_current is null) return "No session open.";
        string kind = _current.Kind switch
        {
            "rollover" => "rolled over from " + (Find(_current.ParentId) is { } p ? RowTitle(p) : "an earlier session"),
            "spawned" => "started from " + (Find(_current.ParentId) is { } q ? RowTitle(q) : "another session"),
            _ => "started here",
        };
        return $"Client: {_current.Client.Name}\nModel: {(_current.Model.Length > 0 ? _current.Model : "the client's default")}\nEffort: {(_current.Effort.Length > 0 ? _current.Effort : "the client's default")}\nFolder: {_current.Folder}\n" +
               $"Origin: {kind}\nContext: {(_current.ContextPercent is { } c ? Math.Round(c) + "%" : "no reading")}\n" +
               $"State: {_current.State}\nProcess: {(_current.Running ? "running" : _current.Engine?.HasExited == true ? "ended, exit code " + _current.Engine.ExitCode : "none, it rests until opened")}\nId: {_current.ToolId}";
    }

    private void RefreshSide()
    {
        if (_sideBody is not null) _sideBody.Text = SideText();
    }

    // ---- actions ----

    private void StartSession(Client client, string model, string? folder = null, LiveSession? from = null)
    {
        var session = new LiveSession(client, folder ?? _folder, from is null ? null : new SessionRecord { ParentId = from.Id, Kind = "spawned", Id = Guid.NewGuid().ToString() })
        {
            Model = model,
        };
        if (!TryStart(session, resume: false))
        {
            MessageBox.Show(this, $"{client.Name}: {session.Busy}", "Compitum", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        Add(session);
        Dispatch.UsedFolder(session.Folder);
        _current = session;
        Save();
        Build();
    }

    /// <summary>The session is full: ask it for a hand-over note, end it, and open a fresh session that starts from the note.
    /// The old session stays in the list as history. Whatever goes wrong, the old session is still there to be opened again.</summary>
    private async Task RollOver(LiveSession old)
    {
        old.ReadFeed();
        if (old.Cleared)
        {
            MessageBox.Show(this, "The conversation in this session is empty, so there is nothing to roll over.", "Compitum", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        old.Busy = "Writing the hand-over note...";
        old.Rolling = true;
        old.Rest();
        old.State = MarkState.Working;
        Build();
        try
        {
            string note = await Dispatch.Summarise(old.Client, old.ToolId, old.Folder, _closing.Token);
            string id = Guid.NewGuid().ToString();
            Dispatch.SaveHandover(id, note);
            var next = new LiveSession(old.Client, old.Folder, new SessionRecord { Id = id, Model = old.Model, Effort = old.Effort, ParentId = old.Id, Kind = "rollover" });
            next.Start(_look, resume: false, "The session before you was rolled over because it ran out of room; its hand-over note is in your instructions. Tell me in two lines where we stand and what is next. Then wait for my answer.");
            old.RolledOver = true;
            old.State = MarkState.RolledOver;
            old.Busy = string.Empty;
            Add(next);
            if (_current == old) _current = next;
            Save();
        }
        catch (OperationCanceledException) { return; }   // Compitum has closed
        catch (Exception e) when (e is InvalidOperationException or TimeoutException or System.ComponentModel.Win32Exception or System.IO.IOException or UnauthorizedAccessException)
        {
            old.Busy = "Roll-over failed: " + e.Message;
            old.State = MarkState.Done;
        }
        old.Rolling = false;
        Build();
    }

    /// <summary>A command types text and presses Enter. That can answer a question, or send what already waits in the conversation.</summary>
    private bool MayCommand(LiveSession s, string command)
    {
        if (!s.Running || (s.Reported && !s.HalfTyped && s.State != MarkState.Needs)) return true;
        string why = s.State == MarkState.Needs ? $"{s.Client.Name} may be asking you something."
            : s.HalfTyped ? "Text that you typed in the conversation may still wait there."
            : $"{s.Client.Name} is still starting, or it asks if it may trust the folder.";
        return Sure($"{why}\n\nCompitum now types \"{command}\" there and presses Enter. This can answer the question or send your text.");
    }

    /// <summary>Several lines are one message only for a tool that asks for pasted text as a whole. Any other tool, such as PowerShell,
    /// takes each line as soon as it comes.</summary>
    private bool MayPaste(LiveSession s, string text) =>
        text.AsSpan().IndexOfAny('\r', '\n') < 0 || s.Engine?.BracketedPaste == true
        || Sure($"This text has more than one line, or it ends with a line break. {s.Client.Name} takes each line at once. In PowerShell, each line runs as a command.");

    private bool Sure(string text) =>
        MessageBox.Show(this, text + "\n\nDo you want to continue?", "Compitum", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) == MessageBoxResult.OK;

    private void OnTerminalKey(object sender, KeyEventArgs e)
    {
        if (_current is not { } s) return;
        if (e.Key == Key.V && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift)) e.Handled = !PasteAllowed(s);
        else if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None) s.Typed(done: true);
        else if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control) s.Typed(done: true);
        else if (e.Key == Key.Escape) s.Typed(done: !s.HalfTyped);
    }

    // A right-click without a selection pastes.
    private void OnTerminalMouse(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Right && _current is { View.HasSelection: false } s) e.Handled = !PasteAllowed(s);
    }

    private bool PasteAllowed(LiveSession s)
    {
        string text;
        try { text = Clipboard.GetText(); }
        catch (System.Runtime.InteropServices.COMException) { return false; }   // another program holds the clipboard
        if (!MayPaste(s, text)) return false;
        if (text.Length > 0) s.Typed(done: false);
        return true;
    }

    private async Task PickModel(UIElement anchor, LiveSession s)
    {
        string[] models = s.Client.Reports ? s.Client.Models : await Dispatch.ListModels(s.Client.Executable);
        if (models.Length == 0)
        {
            MessageBox.Show(this, $"{s.Client.Name} gave no list of models. Check that you are signed in to it.", "Compitum", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        Pick(anchor, models.Select(m => (Label(m), (Action)(() => SwitchModel(s, m)))));
    }

    // Antigravity takes its model when it starts, so the tool starts again, in the same conversation when there is one.
    private void Restart(LiveSession s, string model)
    {
        s.ReadFeed();
        if (s.Running && (s.State is MarkState.Working or MarkState.Needs || s.HalfTyped)
            && !Sure($"Compitum stops {s.Client.Name} and starts it again with {model}. What it is doing or asking now is lost.")) return;
        s.Model = model;
        s.Rest();
        TryStart(s, resume: s.Saved);
        Save();
        Build();
    }

    private void SwitchModel(LiveSession s, string model)
    {
        if (!s.Client.Reports) { Restart(s, model); return; }
        if (!MayCommand(s, "/model " + model)) return;
        s.Model = model;
        s.Send("/model " + model);
        Save();
        Build();
    }

    private void SwitchEffort(LiveSession s, string effort)
    {
        if (!MayCommand(s, "/effort " + effort)) return;
        s.Effort = effort;
        s.Send("/effort " + effort);
        Save();
        Build();
    }

    private void SendPrompt()
    {
        // Another session can be opened while the question is on the screen: the text still goes to this one.
        if (_current is not { Running: true } s || string.IsNullOrWhiteSpace(_promptText)) return;
        s.ReadFeed();   // it may have started to ask since the last look
        string? asks = s.State == MarkState.Needs ? $"{s.Client.Name} may be asking you something."
            : s.Client.Reports && !s.Reported ? $"{s.Client.Name} is still starting, or it asks if it may trust the folder." : null;
        if (asks is not null && !Sure($"{asks} Your text, with Enter, can answer it.")) return;
        if (!MayPaste(s, _promptText)) return;
        s.Send(_promptText);
        _promptText = string.Empty;
        if (_prompt is not null) _prompt.Text = string.Empty;
        if (_current == s) Keyboard.Focus(s.View);
    }

    private void Pick(UIElement anchor, IEnumerable<(string Label, Action Do)> items)
    {
        var stack = new StackPanel { Margin = new Thickness(6) };
        Popup popup = Menu(anchor, new ScrollViewer { MaxHeight = 560, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = stack });
        foreach ((string label, Action act) in items) stack.Children.Add(MenuRow(label, () => { popup.IsOpen = false; act(); }));
        popup.IsOpen = true;
    }

    private Popup Menu(UIElement anchor, UIElement content) => new()
    {
        PlacementTarget = anchor, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true,
        Child = new DecoBorder { CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1), MinWidth = 170, Background = _look.Brush(_look.Card), BorderBrush = _look.Brush(_look.Edge), Child = content },
    };

    private DecoBorder MenuRow(string label, Action act, bool picked = false)
    {
        TextBlock text = T(label, 14, _look.Text);
        text.Margin = new Thickness(10, 5, 10, 5);
        Brush rest = picked ? _look.Gradient(_look.ButtonTop, _look.ButtonBottom) : Brushes.Transparent;
        var row = new DecoBorder { CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1), Cursor = Cursors.Hand, Background = rest, BorderBrush = picked ? _look.Brush(_look.Accent) : null, Child = text };
        row.MouseEnter += (_, _) => row.Background = _look.Gradient(_look.ButtonTop, _look.ButtonBottom);
        row.MouseLeave += (_, _) => row.Background = rest;
        row.MouseLeftButtonUp += (_, _) => act();
        return row;
    }

    // New session (4430A): the folder and the tool in one panel. The folder used last is picked already.
    private void PickNewSession(UIElement anchor)
    {
        var stack = new StackPanel { Margin = new Thickness(10), Width = anchor.RenderSize.Width - 20 };
        Popup popup = Menu(anchor, stack);
        Fill();
        popup.IsOpen = true;

        void Fill()
        {
            stack.Children.Clear();
            stack.Children.Add(T("Folder", 11, _look.Subtext));
            foreach (string folder in Dispatch.Folders().Prepend(_folder).Distinct(StringComparer.OrdinalIgnoreCase).Take(Dispatch.FolderCount))
            {
                string name = System.IO.Path.GetFileName(folder.TrimEnd('\\'));
                DecoBorder row = MenuRow(name.Length > 0 ? name : folder, () => { _folder = folder; Fill(); },
                    folder.Equals(_folder, StringComparison.OrdinalIgnoreCase));
                row.ToolTip = folder;
                stack.Children.Add(row);
            }
            var other = new CutButton(_look, "Another folder...", fontSize: 13) { Margin = new Thickness(0, 6, 0, 10) };
            other.Click += (_, _) =>
            {
                popup.IsOpen = false;
                var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "The folder that the session works in", InitialDirectory = _folder };
                if (dialog.ShowDialog(this) == true) _folder = dialog.FolderName;
                Fill();
                popup.IsOpen = true;
            };
            stack.Children.Add(other);
            stack.Children.Add(T("Start", 11, _look.Subtext));
            foreach (Client client in _clients)
            {
                var start = new CutButton(_look, client.Name, fontSize: 13) { Margin = new Thickness(0, 4, 0, 0) };
                start.Click += (_, _) => { popup.IsOpen = false; StartSession(client, client.Models.FirstOrDefault() ?? string.Empty); };
                stack.Children.Add(start);
            }
        }
    }

    // The folder that Compitum was started in, when somebody chose it. A double-click or a button starts it in its own folder
    // or the user's, which says nothing: then the folder used last.
    private static string StartFolder(string startedIn)
    {
        string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string[] none = [AppContext.BaseDirectory.TrimEnd('\\'), user, Environment.GetFolderPath(Environment.SpecialFolder.System)];
        return none.Contains(startedIn.TrimEnd('\\'), StringComparer.OrdinalIgnoreCase)
            ? Dispatch.Folders().FirstOrDefault() ?? user
            : startedIn;
    }

    // ---- the clock ----

    private void OnTick()
    {
        foreach (MarkView m in _marks) m.Spin();
        if (++_ticks % 5 != 0) return;

        foreach (LiveSession s in _sessions) s.RefreshState();
        if (_ticks % 20 == 0)
        {
            ReadFeeds();
            if (_unsaved) Save();
        }

        foreach ((LiveSession s, (MarkView mark, TextBlock title)) in _rows)
        {
            mark.State = s.State;
            title.Text = ListTitle(s);
        }
        if (_current is not null)
        {
            if (_stripMark is not null) _stripMark.State = _current.State;
            if (_stripTitle is not null) _stripTitle.Text = RowTitle(_current);
            if (_stripContext is not null) _stripContext.Text = ContextText(_current);
        }
        if (_sideTab == "Session") RefreshSide();
    }

    // Every two seconds: the context size of each running session, and the newest quota any of them has seen.
    private void ReadFeeds()
    {
        foreach (LiveSession s in _sessions.Where(s => s.Running && s.Client.Resumes))
        {
            if (s.ReadFeed() is { } q && (_quota is null || q.At > _quota.At)) _quota = q;
        }
        if (_quotaHost is not null) _quotaHost.Child = QuotaBlock();
    }
}
