// Licensed under the Apache License 2.0.
// The dispatcher's state: the sessions saved between runs, the status-line feed Claude Code writes while a session runs
// (its context size and the account's 5-hour and weekly quota), its hooks, and the settings file that asks for both.

using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Roda.Common;

namespace Compitum;

/// <summary>What is saved about a session, so that it can rest without a process and be resumed.</summary>
internal sealed class SessionRecord
{
    /// <summary>Compitum's own name for the session: for its files and for the link to the session it came from.</summary>
    public string Id { get; set; } = string.Empty;
    /// <summary>The tool's id of the conversation that is open in it. Empty when it is the same as <see cref="Id"/>.</summary>
    public string ToolId { get; set; } = string.Empty;
    public string Client { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string Effort { get; set; } = string.Empty;
    public string Folder { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ParentId { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public bool RolledOver { get; set; }
}

internal sealed record QuotaWindow(double UsedPercent, DateTimeOffset ResetsAt);

internal sealed record Quota(QuotaWindow? FiveHour, QuotaWindow? SevenDay, DateTimeOffset At);

/// <summary>The figures of one status line; nothing else that Claude Code sends is kept.</summary>
internal sealed record Reading(string SessionId, double? ContextPercent, QuotaWindow? FiveHour, QuotaWindow? SevenDay);

/// <summary>The last thing Claude Code said about a session: which conversation is open, and whether it asks something.</summary>
internal sealed record HookEvent(string SessionId, string Event, string Source);

internal static class Dispatch
{
    private static readonly string Folder =
        RodaSettings.ProgramFolder("Compitum", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Compitum"));
    private static readonly string SessionsFile = Path.Combine(Folder, "sessions.json");
    public static readonly string LockFile = Path.Combine(Folder, "compitum.lock");
    private static readonly string FoldersFile = Path.Combine(Folder, "folders.txt");
    public const int FolderCount = 6;

    /// <summary>The folders that sessions were started in, the latest first. The session list cannot say: it keeps only the
    /// sessions that can be continued. Empty when another program blocks the file: it only saves the user a few clicks.</summary>
    public static IEnumerable<string> Folders()
    {
        IEnumerable<string> folders = [];
        try { Persist(() => folders = ReadFolders()); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return folders;
    }

    private static IEnumerable<string> ReadFolders() =>
        File.Exists(FoldersFile) ? File.ReadAllLines(FoldersFile).Where(Directory.Exists) : [];

    public static void UsedFolder(string folder)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            // Not Folders(): a list that cannot be read must stay, not be replaced by this one folder.
            Persist(() => File.WriteAllLines(FoldersFile, ReadFolders().Where(f => !f.Equals(folder, StringComparison.OrdinalIgnoreCase)).Prepend(folder).Take(FolderCount).ToArray()));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
    private static readonly string StatusFolder = Path.Combine(Folder, "status");
    public static readonly string HandoverFolder = Path.Combine(Folder, "handover");

    /// <summary>The id in its usual form, or null when the text is not one: an id becomes part of a command line and a file name.</summary>
    public static string? SessionId(string? text) => Guid.TryParse(text, out Guid id) ? id.ToString() : null;

    private static bool IsUnusable(Exception e) =>
        e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or FormatException or ArgumentException or KeyNotFoundException;

    // A virus scanner or a backup that reads a file blocks it for a moment.
    private static void Persist(Action act)
    {
        for (int attempt = 1; ; attempt++)
        {
            try { act(); return; }
            catch (Exception e) when (attempt < 5 && (e is IOException or UnauthorizedAccessException)) { Thread.Sleep(50); }
        }
    }

    /// <summary>Writes a file in one step, so that a reader never sees half of it and two writers do not mix.</summary>
    private static void Swap(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string next = $"{file}.{Environment.ProcessId}.tmp";
        try
        {
            File.WriteAllText(next, text);
            Persist(() => File.Move(next, file, overwrite: true));
        }
        finally { File.Delete(next); }
    }

    /// <param name="damaged">Where a list that cannot be read is kept, or null. The caller tells the user.</param>
    public static IReadOnlyList<SessionRecord> Load(out string? damaged)
    {
        damaged = null;
        if (!File.Exists(SessionsFile)) return [];
        string json = string.Empty;
        Persist(() => json = File.ReadAllText(SessionsFile));
        try
        {
            List<SessionRecord?> records = JsonSerializer.Deserialize<List<SessionRecord?>>(json) ?? [];
            if (!records.Contains(null)) return records!;
        }
        catch (JsonException) { }

        // Moved out of the way before the next save, so that nothing writes over it.
        damaged = Path.Combine(Folder, $"sessions.damaged-{DateTime.Now:yyyyMMdd-HHmmss}.json");
        File.Move(SessionsFile, damaged);
        return [];
    }

    /// <summary>Writes a new file beside the list and then swaps it in, so that a stop halfway leaves the old list whole.</summary>
    public static void Save(IEnumerable<SessionRecord> records)
    {
        Directory.CreateDirectory(Folder);
        string next = SessionsFile + ".tmp";
        using (var file = new FileStream(next, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(file, records, new JsonSerializerOptions { WriteIndented = true });
            file.Flush(flushToDisk: true);
        }
        Persist(() => File.Move(next, SessionsFile, overwrite: true));
    }

    /// <summary>Claude Code runs this program as its status line. The figures go to a file of the Compitum session that started it,
    /// for <see cref="ReadStatus"/>. Nothing is printed: the terminal shows no status line of its own.</summary>
    public static int RunStatusLine(string? session)
    {
        string json = Console.In.ReadToEnd();
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            if (session is not null)
            {
                JsonElement limits = root.TryGetProperty("rate_limits", out JsonElement r) ? r : default;
                Swap(StatusFile(session), JsonSerializer.Serialize(new Reading(root.GetProperty("session_id").GetString()!,
                    root.TryGetProperty("context_window", out JsonElement c) ? Number(c, "used_percentage") : null,
                    Window(limits, "five_hour"), Window(limits, "seven_day"))));
            }
        }
        catch (Exception e) when (IsUnusable(e)) { }
        // The quota file is a favour to another program: whatever goes wrong with one file, the other is still written.
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            TellStruo(doc.RootElement, DateTimeOffset.Now);
        }
        catch (Exception e) when (IsUnusable(e)) { }
        return 0;
    }

    /// <summary>Claude Code runs this program at the events that <see cref="WriteSettings"/> names. Only the event and the id are kept,
    /// never the message or the command that comes with them. Nothing is printed, so the event goes on as if nobody listened.</summary>
    public static int RunHook(string session)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(Console.In.ReadToEnd());
            JsonElement root = doc.RootElement;
            Swap(HookFile(session), JsonSerializer.Serialize(new HookEvent(root.GetProperty("session_id").GetString()!,
                root.GetProperty("hook_event_name").GetString()!, root.TryGetProperty("source", out JsonElement source) ? source.GetString() ?? "" : "")));
        }
        catch (Exception e) when (IsUnusable(e)) { }
        return 0;
    }

    /// <summary>Compitum's status line stands in for the user's own, which can be the one that tells Spoke-Struo and Roda the quota.
    /// So this writes the same file, in the form of Spoke-Struo's claude-statusline.ps1. A figure that is missing stays unknown.
    /// It does nothing when Spoke-Struo has no folder on this PC.</summary>
    private static void TellStruo(JsonElement status, DateTimeOffset now)
    {
        string? home = Environment.GetEnvironmentVariable("STRUO_HOME");
        if (string.IsNullOrWhiteSpace(home)) home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".spoke-struo");
        if (!Directory.Exists(home) || !status.TryGetProperty("rate_limits", out JsonElement limits) || limits.ValueKind != JsonValueKind.Object) return;
        QuotaWindow? five = Window(limits, "five_hour"), seven = Window(limits, "seven_day");
        if (five is null && seven is null) return;

        string file = Path.Combine(home, "quota", "claude-code-cli.json");
        JsonObject? old = null;
        try { old = JsonNode.Parse(File.ReadAllText(file)) as JsonObject; }
        catch (Exception e) when (e is IOException or JsonException) { }   // not there yet, or damaged: written anew

        const string Form = "yyyy-MM-ddTHH:mm:sszzz";
        static JsonObject? Part(QuotaWindow? w) => w is null ? null : new JsonObject
        {
            ["usedPercent"] = w.UsedPercent, ["resetsAt"] = w.ResetsAt.ToLocalTime().ToString(Form, CultureInfo.InvariantCulture),
        };
        var quota = new JsonObject
        {
            ["schema"] = 1,
            ["source"] = "claude-code-cli",
            ["label"] = old?["label"]?.DeepClone() ?? "Claude Code CLI",
            ["plan"] = old?["plan"]?.DeepClone(),   // Spoke-Struo's own status line looks the plan up
            ["writtenAt"] = now.ToString(Form, CultureInfo.InvariantCulture),
            ["fiveHour"] = Part(five),
            ["sevenDay"] = Part(seven),
            ["planCheckedAt"] = old?["planCheckedAt"]?.DeepClone(),
        };
        Swap(file, quota.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    public static string LogFile(string session) => Path.Combine(StatusFolder, session + ".log");

    /// <summary>Takes away the log of the last start, which names an old conversation, and makes sure that the new one has a folder.</summary>
    public static void ClearLog(string session)
    {
        Directory.CreateDirectory(StatusFolder);
        File.Delete(LogFile(session));
    }

    /// <summary>The conversation that Antigravity last got a message in, as its log says; null when the log names none.</summary>
    public static string? ReadConversation(string session)
    {
        try
        {
            using var log = new FileStream(LogFile(session), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(log);
            string? last = null;
            while (reader.ReadLine() is { } line)
                if (Regex.Match(line, "Forwarding user message to conversation ([0-9a-f-]{36})") is { Success: true } m) last = SessionId(m.Groups[1].Value) ?? last;
            return last;
        }
        catch (Exception e) when (IsUnusable(e)) { return null; }
    }

    /// <summary>The models that Antigravity offers now. Empty when it cannot say, such as before a sign-in.</summary>
    public static async Task<string[]> ListModels(string agy)
    {
        var start = new ProcessStartInfo(agy, "models") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8 };
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            using Process process = Process.Start(start)!;
            using CancellationTokenRegistration stop = limit.Token.Register(() => process.Kill(true));
            string output = await process.StandardOutput.ReadToEndAsync(limit.Token);
            return [.. output.Split('\n').Where(l => l.Contains('\t')).Select(l => l.Split('\t')[0].Trim())];
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or OperationCanceledException or InvalidOperationException) { return []; }
    }

    private static string StatusFile(string session) => Path.Combine(StatusFolder, session + ".json");

    private static string HookFile(string session) => Path.Combine(StatusFolder, session + ".event.json");

    /// <summary>Takes away what sessions of an earlier run left: no session runs yet. A file that is in use stays; it does no harm.</summary>
    public static void ClearStatus()
    {
        if (!Directory.Exists(StatusFolder)) return;
        foreach (string file in Directory.GetFiles(StatusFolder))
        {
            try { File.Delete(file); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>The settings file passed to Claude Code with --settings: only the status line and the hooks, so the user's own settings
    /// stay as they are. Each session has its own, because the session's name is in the commands.</summary>
    public static string WriteSettings(string session)
    {
        var hook = new { type = "command", command = Environment.ProcessPath, args = new[] { "--hook", session }, async = true, timeout = 30 };
        object[] always = [new { hooks = new[] { hook } }];
        object[] Only(string matcher) => [new { matcher, hooks = new[] { hook } }];
        string file = Path.Combine(StatusFolder, session + ".settings.json");
        Swap(file, JsonSerializer.Serialize(new
        {
            statusLine = new { type = "command", command = $"\"{Environment.ProcessPath}\" --statusline {session}" },
            hooks = new
            {
                SessionStart = always,
                UserPromptSubmit = always,
                Stop = always,
                PreToolUse = Only("AskUserQuestion|ExitPlanMode"),
                PermissionRequest = always,
                Notification = Only("permission_prompt|elicitation_dialog|elicitation_url_dialog|agent_needs_input"),
            },
        }));
        return file;
    }

    /// <summary>The newest figures of a session, and when they came. Null when there are none yet, or they cannot be read now.</summary>
    public static (Reading Reading, DateTime At)? ReadStatus(string session) => Read<Reading>(StatusFile(session));

    /// <summary>The newest event of a session, and when it came.</summary>
    public static (HookEvent Event, DateTime At)? ReadHook(string session) => Read<HookEvent>(HookFile(session));

    private static (T Value, DateTime At)? Read<T>(string file) where T : class
    {
        try
        {
            if (!File.Exists(file)) return null;
            DateTime at = File.GetLastWriteTimeUtc(file);
            return JsonSerializer.Deserialize<T>(File.ReadAllText(file)) is { } value ? (value, at) : null;
        }
        catch (Exception e) when (IsUnusable(e)) { return null; }
    }

    private static QuotaWindow? Window(JsonElement limits, string name) =>
        limits.ValueKind == JsonValueKind.Object && limits.TryGetProperty(name, out JsonElement w) && w.ValueKind == JsonValueKind.Object
        && Number(w, "used_percentage") is { } used && Number(w, "resets_at") is { } resets
            ? new QuotaWindow(used, DateTimeOffset.FromUnixTimeSeconds((long)resets))
            : null;

    private static double? Number(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out JsonElement n) && n.ValueKind == JsonValueKind.Number ? n.GetDouble() : null;

    private const string SummaryPrompt =
        "Write a hand-over note so that a fresh session can carry on this work without this conversation. Say: the goal; what was decided and why; "
        + "the state of the work now (files and branches touched, what runs, what does not); what is done; what is next; open questions; and any "
        + "paths, commands or names the next session needs. Be concrete and short. Reply with the note only, no preamble.";

    /// <summary>Asks a resting session for its hand-over note: the same session, resumed without a screen, answering once.
    /// It reads the whole conversation, so it costs a turn of quota; that is what a roll-over costs.</summary>
    /// <param name="closing">Stops the tool at once when Compitum closes.</param>
    public static async Task<string> Summarise(Client client, string id, string folder, CancellationToken closing)
    {
        var start = new ProcessStartInfo(client.Executable)
        {
            WorkingDirectory = folder, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
            CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (string a in new[] { "-p", "--resume", id, "--output-format", "text", SummaryPrompt }) start.ArgumentList.Add(a);

        using Process process = Process.Start(start)!;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(closing);
        limit.CancelAfter(TimeSpan.FromMinutes(10));
        using CancellationTokenRegistration stop = limit.Token.Register(() =>
        {
            try { process.Kill(true); }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception or AggregateException) { }   // Windows refused to stop a part of it
        });
        var output = new StringBuilder();
        var error = new StringBuilder();
        Task read = Task.WhenAll(Collect(process.StandardOutput, output), Collect(process.StandardError, error));
        try { await process.WaitForExitAsync(limit.Token); }
        catch (OperationCanceledException) when (!closing.IsCancellationRequested) { throw new TimeoutException("The hand-over note took more than ten minutes."); }
        // A program that the tool left running can keep the output open: all that the tool wrote is here by then.
        await Task.WhenAny(read, Task.Delay(TimeSpan.FromSeconds(2), closing));
        string note = Text(output);
        if (process.ExitCode != 0 || note.Length == 0) throw new InvalidOperationException(Text(error) is { Length: > 0 } e ? e : "The session gave no hand-over note.");
        return note;

        static async Task Collect(StreamReader from, StringBuilder into)
        {
            var buffer = new char[4096];
            for (int n; (n = await from.ReadAsync(buffer).ConfigureAwait(false)) > 0;) lock (into) into.Append(buffer, 0, n);
        }

        static string Text(StringBuilder b) { lock (b) return b.ToString().Trim(); }
    }

    public static string HandoverFile(string id) => Path.Combine(HandoverFolder, id + ".md");

    /// <summary>Keeps a hand-over note as a file for the session that carries on from it. A note can be long and hold any character,
    /// so it reaches the client as an appended system prompt file, not as text on a command line.</summary>
    public static void SaveHandover(string id, string note)
    {
        Directory.CreateDirectory(HandoverFolder);
        File.WriteAllText(HandoverFile(id), note, Encoding.UTF8);
    }
}
