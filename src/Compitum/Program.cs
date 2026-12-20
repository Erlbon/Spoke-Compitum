// Licensed under the Apache License 2.0.

using System.Windows;

namespace Compitum;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--statusline")) return Dispatch.RunStatusLine();

        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        int open = Array.IndexOf(args, "--open");
        return app.Run(new MainWindow(args.Contains("--dark"), open >= 0 && open + 1 < args.Length ? args[open + 1] : null));
    }
}
