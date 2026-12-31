// Licensed under the Apache License 2.0.
// Roda's Metal Light and Dark (Roda-Look) and the look a terminal gets in them: every colour a tool asks for with the standard
// ANSI numbers is swapped for the theme's own.

using System.IO;
using System.Windows;
using System.Windows.Media;
using Quadrum.Terminal;
using Roda.Common;

namespace Compitum;

internal sealed record Look(ResourceDictionary Controls, Color Screen, byte ShadowAlpha, Color[] Ansi)
{
    // The terminal takes its font by name, and WPF finds a font named in code only as a file, in the Fonts folder beside the program.
    private static readonly string MonoFont = new Uri(Path.Combine(AppContext.BaseDirectory, "Fonts") + Path.DirectorySeparatorChar).AbsoluteUri + "#Atkinson Hyperlegible Mono, Cascadia Mono, Consolas";

    private static Color C(uint rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    public static readonly Look Light = new(In(dark: false), Screen: C(0xECEEF1), ShadowAlpha: 0x22,
        Ansi: new[]
        {
            C(0x1D2330), C(0x9B3D33), C(0x2F6B4A), C(0x8A6410), C(0x3C5F86), C(0x7A4A86), C(0x2F6F7A), C(0x5A616C),
            C(0x5A616C), C(0xB5483C), C(0x3A8059), C(0xA07814), C(0x4F78A8), C(0x8F5C9C), C(0x3C8590), C(0x1D2330),
        });

    public static readonly Look Dark = new(In(dark: true), Screen: C(0x0F131B), ShadowAlpha: 0x59,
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

    public Color Edge => Of("RodaBarLine");
    public Color Text => Of("RodaBarText");
    public Color Subtext => Of("RodaBarMuted");
    public Color Accent => Of("RodaAccent");
    public Color Card => Of("SettingsContentBackground");
    public Color Room => Of("SettingsWindowBackground");
    public Brush Rise => (Brush)Controls["RodaBarRise"];

    private Color Of(string key) => ((SolidColorBrush)Controls[key]).Color;

    /// <summary>Roda-Look in light or dark.</summary>
    private static ResourceDictionary In(bool dark)
    {
        var all = new ResourceDictionary { MergedDictionaries = { RodaSettings.Colours(dark), From("Window"), From("Inputs"), From("ScrollBar") } };
        if (RodaLanguage.Norwegian) WindowFrame.InNorwegian(all);
        return all;
    }

    private static ResourceDictionary From(string file) => new() { Source = new Uri($"/Compitum;component/Roda-Look/{file}.xaml", UriKind.Relative) };

    public TerminalLook ForTerminal()
    {
        var replace = new Dictionary<uint, uint>();
        for (int i = 0; i < StandardAnsi.Length; i++) replace[StandardAnsi[i]] = Argb(Ansi[i]);
        return new TerminalLook(MonoFont, Argb(Accent, 0x38), Argb(Accent), replace);
    }
}
