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
                // The id is ours, so a resting session can be resumed; the settings file asks for the status-line feed; a rolled-over session carries its predecessor's note.
                var a = new List<string> { l.Resume ? "--resume" : "--session-id", l.Id, "--settings", Dispatch.SettingsFile };
                if (l.Model.Length > 0) a.AddRange(["--model", l.Model]);
                if (l.Effort.Length > 0) a.AddRange(["--effort", l.Effort]);
                if (File.Exists(Dispatch.HandoverFile(l.Id))) a.AddRange(["--append-system-prompt-file", Dispatch.HandoverFile(l.Id)]);
                if (l.Prompt is not null) a.Add(l.Prompt);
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

    private static string? InClaudeDesktop()
    {
        string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Claude-Data");
        if (!Directory.Exists(data)) return null;
        return Directory.EnumerateFiles(data, "claude.exe", SearchOption.AllDirectories)
            .Where(p => p.Contains(Path.Combine("claude-code", string.Empty)))
            .OrderByDescending(p => p, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
    }
}
