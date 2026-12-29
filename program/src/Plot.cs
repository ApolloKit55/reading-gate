// Reading Gate: charts. Each one is a single piece that draws itself in the room's colors, as wide as it's given. The numbers
// aren't printed on it. The mouse brings them up, and a right-click copies them.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

public class Plot : FrameworkElement {
    class Spot { public Rect At; public string Say; public bool Round; }
    readonly Action<Plot> draw; readonly double high; readonly List<Spot> spots = new List<Spot>(); readonly DrawingVisual over = new DrawingVisual(); DrawingContext dc; ToolTip tip; Spot on;
    public double Wide, Left = 64, Right = 10, Above = 12, Below = 32; double lo, hi = 1;   // the room around the chart itself, and what its height stands for
    public Plot(double high, string name, Action<Plot> draw) { this.high = high; this.draw = draw; AutomationProperties.SetName(this, name); AddVisualChild(over); Unloaded += (s, e) => Off(); }
    protected override int VisualChildrenCount { get { return 1; } } protected override Visual GetVisualChild(int i) { return over; }
    protected override Size MeasureOverride(Size s) { return new Size(double.IsInfinity(s.Width) ? 600 : s.Width, high); }
    protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() { return new System.Windows.Automation.Peers.FrameworkElementAutomationPeer(this); }
    protected override void OnRender(DrawingContext d) { Off(); spots.Clear(); dc = d; Wide = ActualWidth; if (Wide < 60) return; d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, Wide, high)); draw(this); dc = null; }

    // ---- places ----
    public double X0 { get { return Left; } } public double X1 { get { return Wide - Right; } } public double Y0 { get { return high - Below; } }
    public void Range(double a, double b) { lo = a; hi = Math.Max(a + 1e-9, b); }
    public double Y(double v) { return Y0 - (v - lo) / (hi - lo) * (Y0 - Above); }
    public double Slot(int n) { return (X1 - X0) / Math.Max(1, n); } public double Mid(int i, int n) { return X0 + Slot(n) * (i + 0.5); }
    // The first of these that has room for it, or else a round number above it.
    public static double Top(double v, params double[] steps) { foreach (var s in steps) if (v <= s) return s; double k = steps[steps.Length - 1]; return Math.Ceiling(v / k) * k; }

    // ---- marks ----
    static Pen P(string color, double w, DashStyle dash = null) { return new Pen(T.B(color), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round, DashCap = PenLineCap.Round, DashStyle = dash ?? DashStyles.Solid }; }
    FormattedText Ft(string s, double size, string color, bool bold) { return new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(T.Font, FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal), size, T.B(color)); }
    // at: 0 starts there, 0.5 is centered on it, and 1 ends there. Up and down, it's always centered.
    public double Text(double x, double y, string s, double at = 0, string color = "dim", double size = 15, bool bold = false) { var f = Ft(s, size, color, bold); dc.DrawText(f, new Point(x - f.Width * at, y - f.Height / 2 + size * 0.06)); return f.Width; }
    public void Lines(Func<double, string> name, params double[] at) { foreach (var v in at) { double y = Math.Round(Y(v)) + 0.5; dc.DrawLine(new Pen(T.B("line"), 1), new Point(X0, y), new Point(X1, y)); Text(X0 - 10, y, name(v), 1); } }
    // Names under the chart. One that would run into the one before it is left out.
    public void Names(IList<double> x, IList<string> s) { double end = -1e9; for (int i = 0; i < x.Count; i++) { if (string.IsNullOrEmpty(s[i])) continue; var f = Ft(s[i], 15, "dim", false); double l = Math.Max(0, Math.Min(Wide - f.Width, x[i] - f.Width / 2)); if (l < end + 14) continue; dc.DrawText(f, new Point(l, Y0 + 9)); end = l + f.Width; } }
    // A bar from one value up to another. Only the top of a stack is rounded.
    public void Bar(double x, double w, double from, double to, string kind, bool top, double faint = 1) { double y = Y(to), h = Y(from) - y - (from > lo ? 2 : 0); if (h <= 0) return; Box(new Rect(x - w / 2, y, w, h), kind, top ? 4 : 0, faint); }
    public void Box(Rect r, string kind, double round, double faint = 1, bool side = false) {
        double k = Math.Min(round, Math.Min(r.Width, r.Height) / 2); Geometry g; if (k <= 0) g = new RectangleGeometry(r); else { var s = new StreamGeometry(); using (var c = s.Open()) { if (side) { c.BeginFigure(r.TopLeft, true, true); c.LineTo(new Point(r.Right - k, r.Top), false, false); c.ArcTo(new Point(r.Right, r.Top + k), new Size(k, k), 0, false, SweepDirection.Clockwise, false, false); c.LineTo(new Point(r.Right, r.Bottom - k), false, false); c.ArcTo(new Point(r.Right - k, r.Bottom), new Size(k, k), 0, false, SweepDirection.Clockwise, false, false); c.LineTo(r.BottomLeft, false, false); } else { c.BeginFigure(r.BottomLeft, true, true); c.LineTo(new Point(r.Left, r.Top + k), false, false); c.ArcTo(new Point(r.Left + k, r.Top), new Size(k, k), 0, false, SweepDirection.Clockwise, false, false); c.LineTo(new Point(r.Right - k, r.Top), false, false); c.ArcTo(new Point(r.Right, r.Top + k), new Size(k, k), 0, false, SweepDirection.Clockwise, false, false); c.LineTo(r.BottomRight, false, false); } } g = s; }
        if (faint < 1) dc.PushOpacity(faint); dc.DrawGeometry(Fill(kind), null, g); if (faint < 1) dc.Pop();
    }
    public void Dot(double x, double y, double r, string kind, bool hollow = false, double faint = 1) { if (faint < 1) dc.PushOpacity(faint); if (hollow) dc.DrawEllipse(T.B("card"), P(kind, 2.6), new Point(x, y), r - 1, r - 1); else dc.DrawEllipse(kind == "loose" ? T.B("gold") : Fill(kind), new Pen(T.B("card"), r >= 4 ? 1.6 : 0.8), new Point(x, y), r + 0.6, r + 0.6); if (faint < 1) dc.Pop(); }
    public void Line(IList<Point> p, string kind, double w = 2.6, DashStyle dash = null, double faint = 1) { if (p.Count < 2) return; var s = new StreamGeometry(); using (var c = s.Open()) { c.BeginFigure(p[0], false, false); for (int i = 1; i < p.Count; i++) c.LineTo(p[i], true, true); } if (faint < 1) dc.PushOpacity(faint); dc.DrawGeometry(null, P(kind == "loose" ? "gold" : kind == "unclear" || kind == "other" ? "dim" : kind, w, dash), s); if (faint < 1) dc.Pop(); }
    // Each kind of reading, by its color in this room. A loose read is striped, so it never depends on its color alone.
    public static Brush Fill(string kind) {
        if (kind == "unclear" || kind == "other") return T.B("dim"); if (kind != "loose") return T.B(kind); var g = new DrawingGroup(); g.Children.Add(new GeometryDrawing(T.B("card3"), null, new RectangleGeometry(new Rect(0, 0, 7, 7)))); g.Children.Add(new GeometryDrawing(null, new Pen(T.B("gold"), 2.6), Geometry.Parse("M-2 2 2 -2 M-1 8 8 -1 M5 9 9 5"))); return new DrawingBrush(g) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 7, 7), ViewportUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 7, 7), ViewboxUnits = BrushMappingMode.Absolute };
    }

    // ---- what the mouse brings up ----
    public void Say(Rect at, string words) { spots.Add(new Spot { At = at, Say = words }); }
    public void SayDot(double x, double y, double r, string words) { spots.Add(new Spot { At = new Rect(x - r, y - r, r * 2, r * 2), Say = words, Round = true }); }
    protected override void OnMouseMove(MouseEventArgs e) {
        base.OnMouseMove(e); var p = e.GetPosition(this); Spot hit = null; double near = 18; foreach (var s in spots) { if (s.Round) { double d = (new Point(s.At.X + s.At.Width / 2, s.At.Y + s.At.Height / 2) - p).Length - s.At.Width / 2; if (d < near) { near = d; hit = s; } } } if (hit == null) foreach (var s in spots) if (!s.Round && s.At.Contains(p)) hit = s;
        if (hit == on) return; Off(); on = hit; if (hit == null) return; using (var c = over.RenderOpen()) { if (hit.Round) c.DrawEllipse(null, new Pen(T.B("tx"), 2), new Point(hit.At.X + hit.At.Width / 2, hit.At.Y + hit.At.Height / 2), hit.At.Width / 2 + 3, hit.At.Width / 2 + 3); else c.DrawRoundedRectangle(T.B("hover"), null, hit.At, 6, 6); }
        tip = Ui.Tip(hit.Say); tip.PlacementTarget = this; tip.Placement = PlacementMode.Top; tip.PlacementRectangle = hit.Round ? hit.At : new Rect(hit.At.X, Math.Max(hit.At.Y, Above), hit.At.Width, hit.At.Height); tip.VerticalOffset = -6; tip.IsHitTestVisible = false; tip.IsOpen = true;
    }
    protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); Off(); }
    void Off() { on = null; if (tip != null) { tip.IsOpen = false; tip = null; } using (over.RenderOpen()) { } }
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { e.Handled = true; var l = new List<string>(); foreach (var s in spots) l.Add(s.Say.Replace("\n", "\t")); Ui.CopyMenu(this, "Copy the numbers", string.Join("\r\n", l.ToArray()), ""); }

    // What the colors stand for: "eyes|Eyes-only", and so on. "-acc|Longest" is a line, "=dim|Target" is a dashed one, and "@vn|..." is a ring.
    public static WrapPanel Key(params string[] k) {
        var w = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) }; foreach (var x in k) { if (x == null) continue; var y = x.Split('|'); char c = y[0][0]; FrameworkElement m; if (c == '-' || c == '=') m = new System.Windows.Shapes.Line { X1 = 1.5, X2 = 22.5, Y1 = 1.5, Y2 = 1.5, Stroke = T.B(y[0].Substring(1)), StrokeThickness = 3, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeDashArray = c == '=' ? new DoubleCollection { 1.4, 2 } : null, Height = 3 }; else if (c == '@') m = new System.Windows.Shapes.Ellipse { Width = 13, Height = 13, Stroke = T.B(y[0].Substring(1)), StrokeThickness = 2.6 }; else m = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(4), Background = Fill(y[0]) }; var t = Ui.Even(Ui.Tx(y[1], 15, "dim")); w.Children.Add(Ui.M(Ui.H(m, Ui.M(t, 8)), 0, 0, 22, 4)); } return w;
    }
}
