// Licensed under the Apache License 2.0.

using System.Security.Principal;
using System.Windows;

namespace Compitum;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--statusline")) return Dispatch.RunStatusLine();

        // An id that is not one is left out: it becomes part of a command line and a file name.
        var start = new StartRequest(Environment.CurrentDirectory, After(args, "--open"), Guid.TryParse(After(args, "--continue"), out Guid id) ? id.ToString() : null);
        OneCopy? copy;
        try { copy = OneCopy.ClaimOrHandOver(Dispatch.LockFile, "Compitum." + WindowsIdentity.GetCurrent().User, start, TimeSpan.FromSeconds(10)); }
        catch (TimeoutException)
        {
            MessageBox.Show("Compitum is already running, but it does not answer.\n\nClose the other Compitum window. Then start Compitum again.",
                "Compitum", MessageBoxButton.OK, MessageBoxImage.Warning);
            return 1;
        }
        if (copy is null) return 0;

        // The lock is held until the window has saved the list and stopped its sessions.
        using (copy)
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            var window = new MainWindow(args.Contains("--dark"), start);
            _ = copy.Listen(request => window.Dispatcher.InvokeAsync(() => window.StartedAgain(request)).Task);
            app.SessionEnding += (_, _) => window.AskBeforeClosing = false;   // Windows shuts down: a question would only hold it up
            return app.Run(window);
        }
    }

    private static string? After(string[] args, string option)
    {
        int i = Array.IndexOf(args, option);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
