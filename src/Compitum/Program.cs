// Licensed under the Apache License 2.0.

using System.Security.Principal;
using System.Windows;
using Roda.Common;

namespace Compitum;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--statusline")) return Dispatch.RunStatusLine(Dispatch.SessionId(After(args, "--statusline")));
        if (args.Contains("--hook")) return Dispatch.SessionId(After(args, "--hook")) is { } session ? Dispatch.RunHook(session) : 0;

        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        RodaLanguage.Start(app.Resources);
        RodaErrors.Catch(app, "Compitum", RodaLanguage.Norwegian);
        var start = new StartRequest(Environment.CurrentDirectory, After(args, "--open"), Dispatch.SessionId(After(args, "--continue")));
        OneCopy? copy;
        try { copy = OneCopy.ClaimOrHandOver(Dispatch.LockFile, "Compitum." + WindowsIdentity.GetCurrent().User, start, TimeSpan.FromSeconds(10)); }
        catch (TimeoutException)
        {
            MessageBox.Show(RodaLanguage.Text("Compitum is already running, but it does not answer.\n\nClose the other Compitum window. Then start Compitum again."),
                "Compitum", MessageBoxButton.OK, MessageBoxImage.Warning);
            return 1;
        }
        if (copy is null) return 0;

        // The lock is held until the window has saved the list and stopped its sessions.
        using (copy)
        {
            MainWindow window;
            try { window = new MainWindow(args.Contains("--dark") || RodaSettings.IsDark, start); }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(RodaLanguage.Text($"Compitum cannot read its list of sessions now. Another program may be using it.\n\n{e.Message}\n\nNothing is lost. Start Compitum again."),
                    "Compitum", MessageBoxButton.OK, MessageBoxImage.Warning);
                return 1;
            }
            WindowPlace.Remember(window, "Compitum");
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
