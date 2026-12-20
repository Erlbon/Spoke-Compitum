// Licensed under the Apache License 2.0.
using System.Globalization;
using System.Reflection;

namespace Compitum;

/// <summary>Feedback goes to the project's public issues. Compitum only opens the page: the user reads it and sends it.</summary>
internal static class Feedback
{
    public const string Project = "https://github.com/Erlbon/Spoke-Compitum";
    public const string Erlbon = "https://erlbon.github.io/";
    public const string Roda = "https://github.com/Erlbon/Roda";

    public static string Version => typeof(Feedback).Assembly.GetName().Version is { } v ? v.ToString(v.Revision > 0 ? 4 : 3) : "";

    /// <summary>The day this program was built, such as "21 Dec 2026".</summary>
    public static string BuildDate => DateTime.TryParseExact(
        typeof(Feedback).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "BuildDate")?.Value,
        "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime d) ? d.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : "";

    /// <summary>What helps to find a fault. Never the PC's name, serial numbers or any address: the page is public.</summary>
    public static string Link(IEnumerable<string> clients)
    {
        string body = "**What happened, or what would you like?**\n\n\n\n---\nAbout this PC (take out anything you do not want to share; this page is public):\n\n"
            + $"- Compitum: {Version}, built {BuildDate}\n- Windows: {Environment.OSVersion.Version}\n- Clients found: {string.Join(", ", clients)}\n";
        return $"{Project}/issues/new?body={Uri.EscapeDataString(body)}";
    }
}
