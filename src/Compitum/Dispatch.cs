// Licensed under the Apache License 2.0.
// The dispatcher's state: the sessions saved between runs, the status-line feed Claude Code writes while a session runs
// (its context size and the account's 5-hour and weekly quota), and the settings file that asks for that feed.

using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Compitum;

/// <summary>What is saved about a session, so that it can rest without a process and be resumed.</summary>
internal sealed class SessionRecord
{
    public string Id { get; set; } = string.Empty;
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

internal static class Dispatch
{
    private static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Compitum");
    private static readonly string SessionsFile = Path.Combine(Folder, "sessions.json");
    public static readonly string LockFile = Path.Combine(Folder, "compitum.lock");
    private static readonly string FoldersFile = Path.Combine(Folder, "folders.txt");
    public const int FolderCount = 6;

    /// <summary>The folders that sessions were started in, the latest first. The session list cannot say: it keeps only the
    /// sessions that can be continued.</summary>
    public static IEnumerable<string> Folders() =>
        File.Exists(FoldersFile) ? File.ReadAllLines(FoldersFile).Where(Directory.Exists) : [];

    public static void UsedFolder(string folder)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllLines(FoldersFile, Folders().Where(f => !f.Equals(folder, StringComparison.OrdinalIgnoreCase)).Prepend(folder).Take(FolderCount).ToArray());
    }
    private static readonly string StatusFolder = Path.Combine(Folder, "status");
    public static readonly string HandoverFolder = Path.Combine(Folder, "handover");
    public static readonly string SettingsFile = Path.Combine(Folder, "claude-settings.json");

    /// <param name="damaged">Where a list that cannot be read is kept, or null. The caller tells the user.</param>
    public static IReadOnlyList<SessionRecord> Load(out string? damaged)
    {
        damaged = null;
        if (!File.Exists(SessionsFile)) return [];
        string json = File.ReadAllText(SessionsFile);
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
        for (int attempt = 1; ; attempt++)
        {
            try { File.Move(next, SessionsFile, overwrite: true); return; }
            // A virus scanner or a backup that reads the list blocks the swap for a moment.
            catch (Exception e) when (attempt < 5 && (e is IOException or UnauthorizedAccessException)) { Thread.Sleep(50); }
        }
    }

    /// <summary>Claude Code runs this program as its status line, and it writes what it is given to the session's own file.
    /// The file is read by <see cref="ReadStatus"/>. Nothing is printed: the terminal shows no status line of its own.</summary>
    public static int RunStatusLine()
    {
        string json = Console.In.ReadToEnd();
        using JsonDocument doc = JsonDocument.Parse(json);
        string id = doc.RootElement.GetProperty("session_id").GetString()!;
        Directory.CreateDirectory(StatusFolder);
        File.WriteAllText(Path.Combine(StatusFolder, id + ".json"), json);
        // The quota file is a favour to another program: whatever goes wrong there, the status line must not fail.
        try { TellStruo(doc.RootElement, DateTimeOffset.Now); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or FormatException or ArgumentException) { }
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
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string next = $"{file}.{Environment.ProcessId}.tmp";   // several sessions can write at the same moment
        try
        {
            File.WriteAllText(next, quota.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            File.Move(next, file, overwrite: true);
        }
        finally { File.Delete(next); }
    }

    /// <summary>The settings file passed to Claude Code with --settings: only the status line, so the user's own settings stay as they are.</summary>
    public static void WriteSettings()
    {
        Directory.CreateDirectory(Folder);
        string command = $"\"{Environment.ProcessPath}\" --statusline";
        File.WriteAllText(SettingsFile, JsonSerializer.Serialize(new { statusLine = new { type = "command", command } }));
    }

    /// <summary>The newest status-line feed of a session: its context size, and the account's quota as that session last saw it.</summary>
    public static (double? ContextPercent, Quota? Quota)? ReadStatus(string id)
    {
        string path = Path.Combine(StatusFolder, id + ".json");
        if (!File.Exists(path)) return null;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
            JsonElement root = doc.RootElement;
            double? context = root.TryGetProperty("context_window", out JsonElement c) && c.TryGetProperty("used_percentage", out JsonElement u) && u.ValueKind == JsonValueKind.Number
                ? u.GetDouble() : null;
            Quota? quota = null;
            if (root.TryGetProperty("rate_limits", out JsonElement r))
            {
                quota = new Quota(Window(r, "five_hour"), Window(r, "seven_day"), new DateTimeOffset(File.GetLastWriteTimeUtc(path), TimeSpan.Zero));
            }
            return (context, quota);
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            // The status line is writing it at this moment; the next look finds it whole.
            return null;
        }
    }

    private static QuotaWindow? Window(JsonElement limits, string name) =>
        limits.ValueKind == JsonValueKind.Object && limits.TryGetProperty(name, out JsonElement w) && w.ValueKind == JsonValueKind.Object
        && w.TryGetProperty("used_percentage", out JsonElement p) && p.ValueKind == JsonValueKind.Number
        && w.TryGetProperty("resets_at", out JsonElement t) && t.ValueKind == JsonValueKind.Number
            ? new QuotaWindow(p.GetDouble(), DateTimeOffset.FromUnixTimeSeconds(t.GetInt64()))
            : null;

    private const string SummaryPrompt =
        "Write a hand-over note so that a fresh session can carry on this work without this conversation. Say: the goal; what was decided and why; "
        + "the state of the work now (files and branches touched, what runs, what does not); what is done; what is next; open questions; and any "
        + "paths, commands or names the next session needs. Be concrete and short. Reply with the note only, no preamble.";

    /// <summary>Asks a resting session for its hand-over note: the same session, resumed without a screen, answering once.
    /// It reads the whole conversation, so it costs a turn of quota; that is what a roll-over costs.</summary>
    public static async Task<string> Summarise(Client client, string id, string folder)
    {
        var start = new ProcessStartInfo(client.Executable)
        {
            WorkingDirectory = folder, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
            CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (string a in new[] { "-p", "--resume", id, "--output-format", "text", SummaryPrompt }) start.ArgumentList.Add(a);

        using Process process = Process.Start(start)!;
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        try { await process.WaitForExitAsync(limit.Token); }
        catch (OperationCanceledException)
        {
            process.Kill(true);
            throw new TimeoutException("The hand-over note took more than ten minutes.");
        }
        string note = (await output).Trim();
        if (process.ExitCode != 0 || note.Length == 0) throw new InvalidOperationException((await error).Trim() is { Length: > 0 } e ? e : "The session gave no hand-over note.");
        return note;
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
