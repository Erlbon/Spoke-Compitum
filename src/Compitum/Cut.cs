// Licensed under the Apache License 2.0.
// Roda's cut-corner (45 degrees) panels, raised buttons and the set-in screen (depth shows what can be pressed).

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Compitum;

/// <summary>A panel with its corners cut at 45 degrees.</summary>
internal class CutPanel : Decorator
{
    private Brush? _fill;
    private Brush? _stroke;

    public double Cut { get; init; } = 6;

    public Brush? Fill { get => _fill; set { _fill = value; InvalidateVisual(); } }

    public Brush? Stroke { get => _stroke; set { _stroke = value; InvalidateVisual(); } }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight, c = Cut;
        var g = new StreamGeometry();
        using (StreamGeometryContext ctx = g.Open())
        {
            ctx.BeginFigure(new Point(c + 0.5, 0.5), true, true);
            ctx.PolyLineTo(new[]
            {
                new Point(w - c - 0.5, 0.5), new Point(w - 0.5, c + 0.5), new Point(w - 0.5, h - c - 0.5),
                new Point(w - c - 0.5, h - 0.5), new Point(c + 0.5, h - 0.5), new Point(0.5, h - c - 0.5), new Point(0.5, c + 0.5),
            }, true, false);
        }
        g.Freeze();
        dc.DrawGeometry(_fill, _stroke is null ? null : new Pen(_stroke, 1), g);
    }
}

/// <summary>A raised button: it lifts under the pointer and sinks when pressed. The primary one is in the accent.</summary>
internal sealed class CutButton : CutPanel
{
    private readonly Brush _rest;
    private readonly Brush _hover;
    private readonly Brush _pressed;

    public event Action? Click;

    public CutButton(Look look, string label, bool primary = false, double fontSize = 14)
    {
        Cut = 4;
        Cursor = Cursors.Hand;
        _rest = primary ? look.Brush(look.Accent) : look.Gradient(look.ButtonTop, look.ButtonBottom);
        _hover = primary ? look.Brush(Blend(look.Accent, look.Text, 0.12)) : look.Gradient(Blend(look.ButtonTop, Colors.White, 0.5), look.ButtonTop);
        _pressed = look.Gradient(look.ButtonBottom, look.ButtonTop);
        Fill = _rest;
        Stroke = look.Brush(look.Edge);
        Child = new TextBlock
        {
            Text = label, FontSize = fontSize, FontWeight = FontWeights.SemiBold,
            Foreground = look.Brush(primary ? look.OnAccent : look.Text),
            Margin = new Thickness(14, 5, 14, 5), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        MouseEnter += (_, _) => Fill = _hover;
        MouseLeave += (_, _) => Fill = _rest;
        MouseLeftButtonDown += (_, _) => Fill = _pressed;
        MouseLeftButtonUp += (_, _) => { Fill = _hover; Click?.Invoke(); };
    }

    private static Color Blend(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
}

/// <summary>A screen set into its panel: a shade of its own, shadowed along the top and left edge.</summary>
internal sealed class SetIn : Decorator
{
    private readonly Look _look;

    public SetIn(Look look) { _look = look; ClipToBounds = true; }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        Color s = _look.Shadow;
        dc.DrawRectangle(_look.Brush(_look.Screen), new Pen(_look.Brush(_look.Edge), 1), new Rect(0.5, 0.5, w - 1, h - 1));
        dc.DrawRectangle(_look.Brush(s, _look.ShadowAlpha), null, new Rect(1, 1, w - 2, 4));
        dc.DrawRectangle(_look.Brush(s, (byte)(_look.ShadowAlpha * 7 / 10)), null, new Rect(1, 1, 3, h - 2));
    }
}
