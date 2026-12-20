// Licensed under the Apache License 2.0.
// The four marks (3907A): four different shapes, so they are told apart by shape and not by colour alone.

using System.Windows;
using System.Windows.Media;

namespace Compitum;

internal enum MarkState { Needs, Working, Done, RolledOver }

internal sealed class MarkView : FrameworkElement
{
    private readonly Look _look;
    private MarkState _state;
    private double _angle;

    public MarkView(Look look, MarkState state, double size = 16)
    {
        _look = look;
        _state = state;
        Width = size;
        Height = size;
    }

    public MarkState State
    {
        get => _state;
        set { if (_state == value) return; _state = value; InvalidateVisual(); }
    }

    public void Spin()
    {
        if (_state != MarkState.Working) return;
        _angle = (_angle + 30) % 360;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double s = ActualWidth, m = s / 2;
        switch (_state)
        {
            case MarkState.Needs:
                var amber = _look.Brush(Color.FromRgb(0xD9, 0x92, 0x1E));
                var diamond = new StreamGeometry();
                using (StreamGeometryContext c = diamond.Open())
                {
                    c.BeginFigure(new Point(m, 1), true, true);
                    c.PolyLineTo(new[] { new Point(s - 1, m), new Point(m, s - 1), new Point(1, m) }, true, false);
                }
                dc.DrawGeometry(amber, null, diamond);
                break;

            case MarkState.Working:
                var pen = new Pen(_look.Brush(_look.Accent), 2.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                double r = m - 2;
                double a0 = _angle * Math.PI / 180, a1 = a0 + 4.2;
                var arc = new StreamGeometry();
                using (StreamGeometryContext c = arc.Open())
                {
                    c.BeginFigure(new Point(m + r * Math.Cos(a0), m + r * Math.Sin(a0)), false, false);
                    c.ArcTo(new Point(m + r * Math.Cos(a1), m + r * Math.Sin(a1)), new Size(r, r), 0, true, SweepDirection.Clockwise, true, false);
                }
                dc.DrawGeometry(null, pen, arc);
                break;

            case MarkState.Done:
                var green = new Pen(_look.Brush(Color.FromRgb(0x2D, 0x7A, 0x4F)), 2.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                var tick = new StreamGeometry();
                using (StreamGeometryContext c = tick.Open())
                {
                    c.BeginFigure(new Point(s * 0.18, s * 0.54), false, false);
                    c.PolyLineTo(new[] { new Point(s * 0.42, s * 0.78), new Point(s * 0.84, s * 0.24) }, true, false);
                }
                dc.DrawGeometry(null, green, tick);
                break;

            case MarkState.RolledOver:
                dc.DrawRectangle(null, new Pen(_look.Brush(_look.Subtext), 1.6), new Rect(2.5, 2.5, s - 5, s - 5));
                break;
        }
    }
}
