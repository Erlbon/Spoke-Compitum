// Licensed under the Apache License 2.0.

using Quadrum.Terminal;
using Roda.TerminalCore;

namespace Compitum;

/// <summary>What a client needs to be started: a new session, or one resumed by its id.</summary>
internal sealed record Launch(string Id, string Model, string Effort, bool Resume, string? Prompt);

/// <param name="Resumes">True when the client can pick a session up again by its id; only those sessions are saved.</param>
internal sealed record Client(string Name, string Executable, string[] Models, string[] Efforts, bool Resumes, Func<Launch, string[]> Args);

/// <summary>One session. It rests with no process until it is opened, and then runs the CLI in a ConPTY.</summary>
internal sealed class LiveSession : IDisposable
{
    public LiveSession(Client client, string folder, SessionRecord? saved = null)
    {
        Client = client;
        Folder = folder;
        Id = saved?.Id ?? Guid.NewGuid().ToString();
        Model = saved?.Model ?? string.Empty;
        Effort = saved?.Effort ?? string.Empty;
        Title = saved?.Title ?? string.Empty;
        ParentId = saved?.ParentId ?? string.Empty;
        Kind = saved?.Kind ?? string.Empty;
        RolledOver = saved?.RolledOver ?? false;
        State = saved is null ? MarkState.Working : RolledOver ? MarkState.RolledOver : MarkState.Done;
    }

    public string Id { get; }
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

    /// <summary>True when closing now stops work, or a used session that cannot be picked up again.</summary>
    public bool LosesWork => Rolling || (Running && (Client.Resumes ? State is MarkState.Working or MarkState.Needs : _sent || View?.HadInput == true));

    private bool _sent;

    public event Action? Changed;

    public SessionRecord ToRecord() => new()
    {
        Id = Id, Client = Client.Name, Model = Model, Effort = Effort, Folder = Folder, Title = Title,
        ParentId = ParentId, Kind = Kind, RolledOver = RolledOver,
    };

    /// <summary>Starts the CLI: new, or (for a session that was resting) resumed by its id. A prompt is the first thing it is asked.</summary>
    public void Start(Look look, bool resume, string? prompt = null)
    {
        Engine = new TerminalEngineSession(120, 32, 10_000, Look.Argb(look.Text), Look.Argb(look.Screen));
        View = new WpfTerminalControl(Engine);
        View.ApplyLook(look.ForTerminal());

        Engine.BellRang += () => { if (State == MarkState.Working) State = MarkState.Needs; Changed?.Invoke(); };
        Engine.ScreenChanged += () => { LastOutput = DateTime.UtcNow; };
        Engine.ProcessExited += _ => { State = MarkState.Done; Changed?.Invoke(); };
        Engine.TitleChanged += t => { Title = t; Changed?.Invoke(); };

        State = MarkState.Working;
        Engine.StartPty(new TerminalLaunchSpec(Client.Name, Client.Executable, Client.Args(new Launch(Id, Model, Effort, resume, prompt)), Folder));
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

    // Output in the last three seconds is work; quiet is a finished turn. A bell is the tool asking for you.
    // This is a guess from the screen, not the tool's own word; a question or permission prompt that rings no bell is missed.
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
        if (State == MarkState.Needs) State = MarkState.Working;
        _sent = true;
        Engine.SendPaste(text);
        Engine.SendText("\r");
    }

    public void Dispose() => Rest();
}
