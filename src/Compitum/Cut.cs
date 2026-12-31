// Licensed under the Apache License 2.0.
// Roda's buttons, and the set-in screen (depth shows what can be pressed).

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Compitum;

/// <summary>One of Roda's buttons. It never takes the keyboard from the terminal.</summary>
internal sealed class CutButton : Button
{
    public CutButton(Look look, string label, string style = "RodaButton", double fontSize = 14)
    {
        Resources = look.Controls;
        SetResourceReference(StyleProperty, style);
        (Content, FontSize, Padding, Focusable) = (new TextBlock { Text = label }, fontSize, new Thickness(13, 4, 13, 4), false);
    }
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
