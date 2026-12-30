// Licensed under the Apache License 2.0.

using System.IO;

namespace Compitum;

internal static class Clients
{
    /// <summary>The CLI clients found on this PC. Claude Code falls back to the copy the Claude desktop app carries.</summary>
    public static IReadOnlyList<Client> Find()
    {
        var found = new List<Client>();

        string? claude = OnPath("claude.exe") ?? InClaudeDesktop();
        if (claude is not null)
        {
            found.Add(new Client("Claude Code", claude, ["opus", "sonnet", "haiku"], ["low", "medium", "high", "xhigh", "max"], true, l =>
            {
                // The id is ours, so a resting session can be resumed; the settings file asks for the status-line feed and the hooks; a rolled-over session carries its predecessor's note.
                var a = new List<string> { l.Resume ? "--resume" : "--session-id", l.Resume ? l.ToolId : l.Id, "--settings", Dispatch.WriteSettings(l.Id) };
                if (l.Model.Length > 0) a.AddRange(["--model", l.Model]);
                if (l.Effort.Length > 0) a.AddRange(["--effort", l.Effort]);
                if (File.Exists(Dispatch.HandoverFile(l.Id))) a.AddRange(["--append-system-prompt-file", Dispatch.HandoverFile(l.Id)]);
                // Only a roll-over starts with a prompt. The user has not seen the new session yet, so it may read but not change anything.
                if (l.Prompt is not null) a.AddRange(["--permission-mode", "plan", l.Prompt]);
                return [.. a];
            }));
        }

        foreach ((string name, string exe) in new[] { ("Antigravity", "agy.exe"), ("Codex", "codex.exe") })
        {
            string? path = OnPath(exe);
            if (path is not null) found.Add(new Client(name, path, [], [], false, _ => []));
        }

        string shell = OnPath("pwsh.exe") ?? OnPath("powershell.exe") ?? "powershell.exe";
        found.Add(new Client("PowerShell", shell, [], [], false, _ => ["-NoLogo"]));
        return found;
    }

    private static string? OnPath(string exe) =>
        (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(dir => Path.Combine(dir.Trim('"'), exe))
            .FirstOrDefault(File.Exists);

    // The app keeps each version in <profile>\claude-code\<version>\<build>\claude.exe, and puts ".verified" beside a copy that it has checked.
    private static string? InClaudeDesktop()
    {
        string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Claude-Data");
        if (!Directory.Exists(data)) return null;
        var reachable = new EnumerationOptions();
        return (from profile in Directory.EnumerateDirectories(data, "*", reachable)
                let versions = Path.Combine(profile, "claude-code")
                where Directory.Exists(versions)
                from folder in Directory.EnumerateDirectories(versions, "*", reachable)
                let version = Version.TryParse(Path.GetFileName(folder), out Version? v) ? v : null
                where version is not null
                from build in Directory.EnumerateDirectories(folder, "*", reachable).Prepend(folder)
                let exe = Path.Combine(build, "claude.exe")
                where File.Exists(exe)
                orderby File.Exists(Path.Combine(build, ".verified")) descending, version descending
                select exe).FirstOrDefault();
    }
}
