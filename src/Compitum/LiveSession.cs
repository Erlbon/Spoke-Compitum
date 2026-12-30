// Licensed under the Apache License 2.0.

using Quadrum.Terminal;
using Roda.TerminalCore;

namespace Compitum;

/// <summary>What a client needs to be started: a new session, or one resumed by the tool's own id.</summary>
internal sealed record Launch(string Id, string ToolId, string Model, string Effort, bool Resume, string? Prompt);

/// <param name="Resumes">True when the client can pick a session up again by its id; only those sessions are saved.</param>
/// <param name="Reports">True for Claude Code: it takes our id, tells its state through hooks and a status line, and changes model while it runs.</param>
internal sealed record Client(string Name, string Executable, string[] Models, string[] Efforts, bool Resumes, Func<Launch, string[]> Args, bool Reports = false);

/// <summary>One session. It rests with no process until it is opened, and then runs the CLI in a ConPTY.</summary>
internal sealed class LiveSession : IDisposable
{
    public LiveSession(Client client, string folder, SessionRecord? saved = null)
    {
        Client = client;
        Folder = folder;
        Id = saved?.Id ?? Guid.NewGuid().ToString();
        ToolId = saved is { ToolId.Length: > 0 } ? saved.ToolId : Id;
        Model = saved?.Model ?? string.Empty;
        Effort = saved?.Effort ?? string.Empty;
        Title = saved?.Title ?? string.Empty;
        ParentId = saved?.ParentId ?? string.Empty;
        Kind = saved?.Kind ?? string.Empty;
        RolledOver = saved?.RolledOver ?? false;
        State = saved is null ? MarkState.Working : RolledOver ? MarkState.RolledOver : MarkState.Done;
    }

    public string Id { get; }

    /// <summary>The conversation that is open in the tool. It becomes another one after /clear or /resume there.</summary>
    public string ToolId { get; private set; }

    /// <summary>True after /clear, until the first message: the tool has a new conversation with nothing in it.</summary>
    public bool Cleared { get; private set; }

    /// <summary>True once the tool's status line has come since it started. Claude Code shows none before the user trusts the folder.</summary>
    public bool Reported { get; private set; }

    /// <summary>True when text typed in the conversation can still wait there for Enter.</summary>
    public bool HalfTyped { get; private set; }

    public Client Client { get; }
    public string Folder { get; }
    public string Model { get; set; }
    public string Effort { get; set; }
    public string Title { get; private set; }
    public string ParentId { get; }
    public string Kind { get; }
    public bool RolledOver { get; set; }
    public double? ContextPercent { get; set; }

    /// <summary>What the dispatcher is doing with the session now, such as writing its hand-over note; empty when nothing.</summary>
    public string Busy { get; set; } = string.Empty;

    /// <summary>True while the hand-over note is being written; the session must not be opened until it is done.</summary>
    public bool Rolling { get; set; }

    public MarkState State { get; set; }
    public DateTime LastOutput { get; private set; } = DateTime.UtcNow;
    public TerminalEngineSession? Engine { get; private set; }
    public WpfTerminalControl? View { get; private set; }
    public bool Running => Engine is { HasExited: false };

    /// <summary>True when the session can be picked up again, so it stays in the list. Antigravity's can once its conversation is known.</summary>
    public bool Saved => Client.Resumes && (Client.Reports || ToolId != Id);

    /// <summary>True when closing now stops work, or a used session that cannot be picked up again.</summary>
    public bool LosesWork => Rolling || (Running && (Saved ? State is MarkState.Working or MarkState.Needs : _sent || View?.HadInput == true));

    private bool _sent;
    private DateTime _started;
    private DateTime _lastTyped;
    private DateTime _lastEvent;

    public event Action? Changed;

    public SessionRecord ToRecord() => new()
    {
        Id = Id, ToolId = ToolId, Client = Client.Name, Model = Model, Effort = Effort, Folder = Folder, Title = Title,
        ParentId = ParentId, Kind = Kind, RolledOver = RolledOver,
    };

    /// <summary>Starts the CLI: new, or (for a session that was resting) resumed by its id. A prompt is the first thing it is asked.</summary>
    /// <exception cref="System.IO.IOException">The folder is gone, or a file of Compitum cannot be written.</exception>
    /// <exception cref="System.ComponentModel.Win32Exception">Windows cannot start the tool.</exception>
    public void Start(Look look, bool resume, string? prompt = null)
    {
        if (!System.IO.Directory.Exists(Folder)) throw new System.IO.DirectoryNotFoundException($"The folder of this session is not there any more: {Folder}");
        _started = _lastTyped = _lastEvent = DateTime.UtcNow;
        Reported = HalfTyped = Cleared = false;
        Engine = new TerminalEngineSession(120, 32, 10_000, Look.Argb(look.Text), Look.Argb(look.Screen));
        View = new WpfTerminalControl(Engine);
        View.ApplyLook(look.ForTerminal());

        Engine.BellRang += () => { if (Running) State = MarkState.Needs; };
        Engine.ScreenChanged += () => { LastOutput = DateTime.UtcNow; };
        Engine.ProcessExited += _ => { State = MarkState.Done; Changed?.Invoke(); };
        Engine.TitleChanged += t => { Title = t; Changed?.Invoke(); };

        State = MarkState.Working;
        Dispatch.ClearLog(Id);
        try { Engine.StartPty(new TerminalLaunchSpec(Client.Name, Client.Executable, Client.Args(new Launch(Id, ToolId, Model, Effort, resume, prompt)), Folder)); }
        catch { Rest(); throw; }
    }

    /// <summary>Takes in what the tool has said since the last look: its open conversation, whether it asks something, and its context size.</summary>
    /// <returns>The account's quota as this session last saw it.</returns>
    public Quota? ReadFeed()
    {
        if (!Client.Reports)
        {
            if (Client.Resumes && Dispatch.ReadConversation(Id) is { } said && said != ToolId) { ToolId = said; Changed?.Invoke(); }
            return null;
        }
        if (Dispatch.ReadHook(Id) is { } hook && hook.At > _lastEvent && Dispatch.SessionId(hook.Event.SessionId) is { } open)
        {
            _lastEvent = hook.At;
            // An empty conversation cannot be continued, so the one before it stays the one to continue until the first message.
            Cleared = hook.Event is { Event: "SessionStart", Source: "clear" } && open != ToolId;
            if (!Cleared && open != ToolId) { ToolId = open; Changed?.Invoke(); }
            if (hook.Event.Event is "PermissionRequest" or "PreToolUse" or "Notification") { if (hook.At > _lastTyped) State = MarkState.Needs; }
            else if (State == MarkState.Needs) State = MarkState.Working;
        }
        if (Dispatch.ReadStatus(Id) is not { } status) return null;
        if (status.At > _started) Reported = true;
        ContextPercent = !Cleared && status.Reading.SessionId == ToolId ? status.Reading.ContextPercent : null;
        return status.Reading is { FiveHour: null, SevenDay: null } ? null : new Quota(status.Reading.FiveHour, status.Reading.SevenDay, status.At);
    }

    /// <summary>The user typed or pasted something in the conversation, which can answer the tool's question.</summary>
    /// <param name="done">True when nothing waits for Enter after it.</param>
    public void Typed(bool done)
    {
        HalfTyped = !done;
        _lastTyped = DateTime.UtcNow;
        if (State == MarkState.Needs) State = MarkState.Working;
    }

    /// <summary>Ends the process and keeps the session: it rests until it is opened again.</summary>
    public void Rest()
    {
        View?.Dispose();
        Engine?.Dispose();
        View = null;
        Engine = null;
        if (State != MarkState.RolledOver) State = MarkState.Done;
    }

    // Output in the last three seconds is work; quiet is a finished turn. A bell is the tool asking for you, and Claude Code
    // also says so itself (ReadFeed). For the other tools it is a guess: a question that rings no bell is missed.
    public void RefreshState()
    {
        if (!Running || State == MarkState.Needs) return;
        State = DateTime.UtcNow - LastOutput < TimeSpan.FromSeconds(3) ? MarkState.Working : MarkState.Done;
    }

    public void ApplyLook(Look look)
    {
        if (Engine is null || View is null) return;
        Engine.SetDefaultColors(Look.Argb(look.Text), Look.Argb(look.Screen));
        View.ApplyLook(look.ForTerminal());
    }

    public void Send(string text)
    {
        if (Engine is null) return;
        Typed(done: true);
        _sent = true;
        Engine.SendPaste(text);
        Engine.SendText("\r");
    }

    public void Dispose() => Rest();
}
