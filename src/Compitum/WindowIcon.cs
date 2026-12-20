// Licensed under the Apache License 2.0.
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Compitum;

/// <summary>
/// The program's icon, dark or light as Windows is set, as in Spoke-Sincere and Spoke-Struo. Windows has two settings:
/// one for programs (the title bar) and one for itself (the taskbar). The file, the Start menu and a pinned button have
/// one fixed icon, the dark one.
/// </summary>
internal static class WindowIcon
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private static readonly byte[] Dark = Read("Compitum.ico"), Light = Read("Compitum-light.ico");
    private static readonly Lazy<IntPtr> DarkBig = new(() => Handle(Dark)), LightBig = new(() => Handle(Light));
    private static (bool Programs, bool Taskbar)? _shown;

    private static byte[] Read(string name)
    {
        using Stream s = typeof(WindowIcon).Assembly.GetManifestResourceStream(name)!;
        using var m = new MemoryStream();
        s.CopyTo(m);
        return m.ToArray();
    }

    /// <summary>One picture of the icon, for a page that follows Compitum's own theme.</summary>
    public static ImageSource Picture(bool onLight, int size) =>
        new IconBitmapDecoder(new MemoryStream(onLight ? Light : Dark), BitmapCreateOptions.None, BitmapCacheOption.OnLoad)
            .Frames.OrderBy(f => f.PixelWidth).First(f => f.PixelWidth >= size);

    /// <summary>Puts the right icons on the window once it has a handle, and again within a second of a change.</summary>
    public static void Follow(Window window)
    {
        window.SourceInitialized += (_, _) =>
        {
            Show(window);
            var timer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => Show(window), window.Dispatcher);
            window.Closed += (_, _) => timer.Stop();
        };
    }

    private static void Show(Window window)
    {
        var now = (Programs: IsLight("AppsUseLightTheme", true), Taskbar: IsLight("SystemUsesLightTheme", false));
        if (now == _shown) return;
        _shown = now;
        window.Icon = BitmapFrame.Create(new MemoryStream(now.Programs ? Light : Dark));
        // Window.Icon sets both; the large one, which the taskbar uses, goes by Windows' other setting.
        SendMessage(new WindowInteropHelper(window).Handle, WmSetIcon, IconBig, now.Taskbar ? LightBig.Value : DarkBig.Value);
    }

    /// <summary>The icon at the taskbar's size, as a handle Windows keeps for as long as Compitum runs.</summary>
    private static IntPtr Handle(byte[] ico)
    {
        int want = GetSystemMetrics(SmCxIcon), count = BitConverter.ToUInt16(ico, 4);
        var sizes = Enumerable.Range(0, count).Select(n => (Size: ico[6 + 16 * n] == 0 ? 256 : ico[6 + 16 * n],
            Length: BitConverter.ToInt32(ico, 6 + 16 * n + 8), At: BitConverter.ToInt32(ico, 6 + 16 * n + 12))).OrderBy(e => e.Size).ToList();
        var best = sizes.FirstOrDefault(e => e.Size >= want);
        if (best.Length == 0) best = sizes[^1];
        return CreateIconFromResourceEx(ico.AsSpan(best.At, best.Length).ToArray(), best.Length, true, 0x00030000, want, want, 0);
    }

    private static bool IsLight(string name, bool otherwise)
    {
        using RegistryKey? k = Registry.CurrentUser.OpenSubKey(Key);
        return k?.GetValue(name) is int v ? v != 0 : otherwise;
    }

    private const int WmSetIcon = 0x80, SmCxIcon = 11;
    private static readonly IntPtr IconBig = 1;

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, IntPtr l);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr CreateIconFromResourceEx(byte[] bits, int length, bool icon, int version, int cx, int cy, int flags);
}
