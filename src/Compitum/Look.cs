// Licensed under the Apache License 2.0.
// Roda's Metal Light and Dark theme tokens (Roda docs/design.md) and the look a terminal gets in them: every colour a tool
// asks for with the standard ANSI numbers is swapped for the theme's own.

using System.IO;
using System.Windows;
using System.Windows.Media;
using Quadrum.Terminal;

namespace Compitum;

internal sealed record Look(
    Color BarTop, Color BarBottom, Color Edge, Color Text, Color Subtext, Color Accent, Color OnAccent,
    Color Card, Color Room, Color ButtonTop, Color ButtonBottom, Color LitTop, Color LitBottom, Color PressedTop, Color PressedBottom, Color Screen, Color Shadow, byte ShadowAlpha,
    Color[] Ansi)
{
    // The terminal takes its font by name, and WPF finds a font named in code only as a file, in the Fonts folder beside the program.
    private static readonly string MonoFont = new Uri(Path.Combine(AppContext.BaseDirectory, "Fonts") + Path.DirectorySeparatorChar).AbsoluteUri + "#Atkinson Hyperlegible Mono, Cascadia Mono, Consolas";

    private static Color C(uint rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    public static readonly Look Light = new(
        BarTop: C(0xE4E6EA), BarBottom: C(0xC3C7CD), Edge: C(0x8E949C), Text: C(0x1D2330), Subtext: C(0x5A616C),
        Accent: C(0x3C5F86), OnAccent: C(0xFFFFFF), Card: C(0xF7F8F9), Room: C(0xD7DADE),
        ButtonTop: C(0xF2F3F5), ButtonBottom: C(0xD3D6DB), LitTop: C(0xF8F9FA), LitBottom: C(0xF2F3F5), PressedTop: C(0x9FAFC2), PressedBottom: C(0xC6D1DD), Screen: C(0xECEEF1), Shadow: C(0x000000), ShadowAlpha: 0x22,
        Ansi: new[]
        {
            C(0x1D2330), C(0x9B3D33), C(0x2F6B4A), C(0x8A6410), C(0x3C5F86), C(0x7A4A86), C(0x2F6F7A), C(0x5A616C),
            C(0x5A616C), C(0xB5483C), C(0x3A8059), C(0xA07814), C(0x4F78A8), C(0x8F5C9C), C(0x3C8590), C(0x1D2330),
        });

    public static readonly Look Dark = new(
        BarTop: C(0x1E2535), BarBottom: C(0x171C27), Edge: C(0x313B4F), Text: C(0xE6E9EF), Subtext: C(0x9AA4B5),
        Accent: C(0xE8A33D), OnAccent: C(0x12171F), Card: C(0x1E2535), Room: C(0x12171F),
        ButtonTop: C(0x2A3349), ButtonBottom: C(0x1E2535), LitTop: C(0x36415C), LitBottom: C(0x1F2739), PressedTop: C(0x12171F), PressedBottom: C(0x2E3850), Screen: C(0x0F131B), Shadow: C(0x000000), ShadowAlpha: 0x59,
        Ansi: new[]
        {
            C(0x2A3349), C(0xE08072), C(0x7FB58E), C(0xE8A33D), C(0x8AA9D6), C(0xB58AD0), C(0x7CC0CC), C(0xE6E9EF),
            C(0x9AA4B5), C(0xF09A8D), C(0x98C9A5), C(0xF2B65A), C(0xA6C0E4), C(0xC9A4DE), C(0x98D2DB), C(0xF4F6FA),
        });

    // The sixteen colours a terminal has by default (the engine's xterm values), in ANSI order.
    private static readonly uint[] StandardAnsi =
    {
        0xFF000000, 0xFFCD0000, 0xFF00CD00, 0xFFCDCD00, 0xFF0000EE, 0xFFCD00CD, 0xFF00CDCD, 0xFFE5E5E5,
        0xFF7F7F7F, 0xFFFF0000, 0xFF00FF00, 0xFFFFFF00, 0xFF5C5CFF, 0xFFFF00FF, 0xFF00FFFF, 0xFFFFFFFF,
    };

    public static uint Argb(Color c, byte alpha = 0xFF) => ((uint)alpha << 24) | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;

    public SolidColorBrush Brush(Color c, byte alpha = 0xFF)
    {
        var b = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
        b.Freeze();
        return b;
    }

    public LinearGradientBrush Gradient(Color top, Color bottom)
    {
        var b = new LinearGradientBrush(top, bottom, 90);
        b.Freeze();
        return b;
    }

    /// <summary>Roda-Look in these colours.</summary>
    public ResourceDictionary Controls => _controls ??= new ResourceDictionary
    {
        MergedDictionaries = { From("Buttons"), From("Inputs") },
        ["RodaBarText"] = Brush(Text), ["RodaBarLine"] = Brush(Edge), ["RodaBarAmber"] = Brush(Accent), ["RodaAccent"] = Brush(Accent),
        ["RodaBarRise"] = Gradient(ButtonTop, ButtonBottom), ["MenuHeaderButtonRaised"] = Gradient(LitTop, LitBottom), ["MenuHeaderButtonSunken"] = Gradient(PressedTop, PressedBottom),
    };

    private ResourceDictionary? _controls;

    private static ResourceDictionary From(string file) => new() { Source = new Uri($"/Compitum;component/Roda-Look/{file}.xaml", UriKind.Relative) };

    public TerminalLook ForTerminal()
    {
        var replace = new Dictionary<uint, uint>();
        for (int i = 0; i < StandardAnsi.Length; i++) replace[StandardAnsi[i]] = Argb(Ansi[i]);
        return new TerminalLook(MonoFont, Argb(Accent, 0x38), Argb(Accent), replace);
    }
}
