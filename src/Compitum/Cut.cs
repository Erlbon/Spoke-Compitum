// Licensed under the Apache License 2.0.
// Raised buttons on Roda's cut-corner box, and the set-in screen (depth shows what can be pressed).

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Roda.Common;

namespace Compitum;

/// <summary>A raised button: it lifts under the pointer and sinks when pressed. The primary one is in the accent.</summary>
internal sealed class CutButton : DecoBorder
{
    private readonly Brush _rest;
    private readonly Brush _hover;
    private readonly Brush _pressed;

    public event Action? Click;

    public CutButton(Look look, string label, bool primary = false, double fontSize = 14)
    {
        CornerRadius = new CornerRadius(4);
        BorderThickness = new Thickness(1);
        Cursor = Cursors.Hand;
        _rest = primary ? look.Brush(look.Accent) : look.Gradient(look.ButtonTop, look.ButtonBottom);
        _hover = primary ? look.Brush(Blend(look.Accent, look.Text, 0.12)) : look.Gradient(Blend(look.ButtonTop, Colors.White, 0.5), look.ButtonTop);
        _pressed = look.Gradient(look.ButtonBottom, look.ButtonTop);
        Background = _rest;
        BorderBrush = look.Brush(look.Edge);
        Child = new TextBlock
        {
            Text = label, FontSize = fontSize, FontWeight = FontWeights.SemiBold,
            Foreground = look.Brush(primary ? look.OnAccent : look.Text),
            Margin = new Thickness(13, 4, 13, 4), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        MouseEnter += (_, _) => Background = _hover;
        MouseLeave += (_, _) => Background = _rest;
        MouseLeftButtonDown += (_, _) => Background = _pressed;
        MouseLeftButtonUp += (_, _) => { Background = _hover; Click?.Invoke(); };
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
