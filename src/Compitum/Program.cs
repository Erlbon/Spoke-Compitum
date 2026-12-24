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

        int open = Array.IndexOf(args, "--open");
        var start = new StartRequest(Environment.CurrentDirectory, open >= 0 && open + 1 < args.Length ? args[open + 1] : null);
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
            var window = new MainWindow(args.Contains("--dark"), start.Open);
            _ = copy.Listen(request => window.Dispatcher.InvokeAsync(() => window.StartedAgain(request)).Task);
            return app.Run(window);
        }
    }
}
