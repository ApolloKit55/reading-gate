// Reading Gate: each room's weather, and the bursts when something gets done. "More" has everything: three depths, light that
// moves, and a rare moment every few minutes. "Less" is a thinner, slower version of the same. "Off" is nothing at all.
// It's all small pictures, drawn over and over on two layers, one behind the page and one in front. It runs only while the window
// is in front of you: hidden, minimized, or behind something else, nothing is drawn. Without a graphics card, it stands still.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// One layer of it: what never changes, what changes slowly, and what's always moving.
public class Layer : FrameworkElement {
    readonly VisualCollection v; public readonly DrawingVisual Still = new DrawingVisual(), Slow = new DrawingVisual(), Live = new DrawingVisual();
    public Layer() { v = new VisualCollection(this); v.Add(Still); v.Add(Slow); v.Add(Live); IsHitTestVisible = false; }
    protected override int VisualChildrenCount { get { return v == null ? 0 : v.Count; } } protected override Visual GetVisualChild(int i) { return v[i]; }
    public void Clear() { using (Still.RenderOpen()) { } using (Slow.RenderOpen()) { } using (Live.RenderOpen()) { } }
}

public class Weather {
    public readonly Layer Back = new Layer(), Front = new Layer(); readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background); readonly Random rnd = new Random();
    string kind = "", level = "more"; double t, W, H, rareIn; int tick; DateTime last = DateTime.MinValue; bool running; public static bool Always; static bool Soft { get { return !Always && (RenderCapability.Tier >> 16) == 0; } }
    bool Full { get { return level == "more"; } }
    class P {
        public double X, Y, Vx, Vy, R, A, Ph, Sw, Swa, Rot, Vr, Flip, Age, Life, Drag, G, Delay, Ex, Ev, S0 = 1, S1 = 1, K = 1; public int Depth, Shape, Var; public bool Once, Front, Shiny; public Spr Img, Alt; public Color Col;
        public double Ang, Sp, Cf, Ct, Ca, SpinT, SpinD, SpinM; public List<Point> Trail; public int Max;   // ghost fire, and where it has just been
    }
    class Ring { public double X, Y, S, Age, Life, R, Gl, Spin, W; public bool First, Near; public double[] A = new double[4], Ph = new double[4], Wv = new double[4]; }
    class Beam { public double A0, W0, Ph, Sp, Int, Ang, Hw, Lit; }
    class Meteor { public double X, Y, Ang, Sp, Len, Life, Age; public bool Near; }
    readonly List<P> ps = new List<P>(), bs = new List<P>(); readonly List<Ring> rings = new List<Ring>(); readonly List<Beam> beams = new List<Beam>(); readonly List<Meteor> meteors = new List<Meteor>(); readonly List<double[]> pops = new List<double[]>();
    readonly List<Func<double, DrawingContext, DrawingContext, bool>> specials = new List<Func<double, DrawingContext, DrawingContext, bool>>(); double next, flare, swell; Brush hearth;

    public Weather() { timer.Tick += (s, e) => Step(); Back.SizeChanged += (s, e) => { bool first = W < 10; W = Back.ActualWidth; H = Back.ActualHeight; if (first || Math.Abs(e.NewSize.Width - e.PreviousSize.Width) > 60 || Math.Abs(e.NewSize.Height - e.PreviousSize.Height) > 60) Fill(); else Base(); }; }

    // ================= small helpers =================
    double Rn(double a, double b) { return a + rnd.NextDouble() * (b - a); } bool Odds(double p) { return rnd.NextDouble() < p; } T0 Any<T0>(T0[] a) { return a[rnd.Next(a.Length)]; } static double Sin(double x) { return Math.Sin(x); }
    static Color K(string h) { return (Color)ColorConverter.ConvertFromString(h); } static Color Rgb(double a, int r, int g, int b) { return Color.FromArgb((byte)Math.Max(0, Math.Min(255, a * 255)), (byte)r, (byte)g, (byte)b); }

    // A small picture, kept at a few strengths. Asking for one at a strength is much cheaper than fading it while drawing.
    sealed class Spr {
        const int Steps = 26; readonly byte[] px; readonly int n; readonly ImageSource[] at = new ImageSource[Steps + 1]; public Spr(byte[] px, int n) { this.px = px; this.n = n; }
        public ImageSource At(double a) { int i = a <= 0 ? 0 : a >= 1 ? Steps : (int)Math.Round(Steps * Math.Pow(a, .6)); if (i == 0) return null; if (at[i] == null) { double k = Math.Pow(i / (double)Steps, 1 / .6); var q = new byte[px.Length]; for (int j = 0; j < q.Length; j++) q[j] = (byte)(px[j] * k + .5); var b = BitmapSource.Create(n, n, 96, 96, PixelFormats.Pbgra32, null, q, n * 4); b.Freeze(); at[i] = b; } return at[i]; }
    }
    readonly Dictionary<string, Spr> sprites = new Dictionary<string, Spr>(); readonly Dictionary<uint, SolidColorBrush> brushes = new Dictionary<uint, SolidColorBrush>();
    // A soft round light, from the middle out: a place from 0 to 1, and the color there.
    Spr Round(string key, int n, params object[] stops) {
        Spr s; if (sprites.TryGetValue(key, out s)) return s; var px = new byte[n * n * 4]; double r = n / 2.0; int m = stops.Length / 2; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) {
            double d = Math.Sqrt((x + .5 - r) * (x + .5 - r) + (y + .5 - r) * (y + .5 - r)) / r; if (d >= 1) continue; int i = 0; while (i < m - 2 && d > Convert.ToDouble(stops[i * 2 + 2])) i++; double o0 = Convert.ToDouble(stops[i * 2]), o1 = Convert.ToDouble(stops[i * 2 + 2]), u = o1 > o0 ? Math.Max(0, Math.Min(1, (d - o0) / (o1 - o0))) : 1; Color a = (Color)stops[i * 2 + 1], b = (Color)stops[i * 2 + 3];
            double al = (a.A + (b.A - a.A) * u) / 255; int q = (y * n + x) * 4; px[q] = (byte)((a.B + (b.B - a.B) * u) * al); px[q + 1] = (byte)((a.G + (b.G - a.G) * u) * al); px[q + 2] = (byte)((a.R + (b.R - a.R) * u) * al); px[q + 3] = (byte)(al * 255); }
        s = new Spr(px, n); sprites[key] = s; return s;
    }
    Spr Glow(string key, Color c, double core = .45, double mid = .45) { return Round(key, 32, 0.0, T.Fade(c, .95), core, T.Fade(c, mid), 1.0, T.Fade(c, 0)); }
    Spr Shape(string key, int n, Action<DrawingContext, double> draw) { Spr s; if (sprites.TryGetValue(key, out s)) return s; var d = new DrawingVisual(); using (var c = d.RenderOpen()) draw(c, n); var r = new RenderTargetBitmap(n, n, 96, 96, PixelFormats.Pbgra32); r.Render(d); var px = new byte[n * n * 4]; r.CopyPixels(px, n * 4, 0); s = new Spr(px, n); sprites[key] = s; return s; }
    static Geometry Poly(double n, double[] at) { var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(new Point(n / 2 + at[0] * n / 2.3, n / 2 + at[1] * n / 2.3), true, true); for (int i = 2; i < at.Length; i += 2) x.LineTo(new Point(n / 2 + at[i] * n / 2.3, n / 2 + at[i + 1] * n / 2.3), true, true); } return g; }
    // A chip with uneven sides. There are a few of each color.
    Spr Chip(string key, Color c, int sides, double flat) { return Shape(key, 24, (d, n) => { var pts = new double[sides * 2]; for (int k = 0; k < sides; k++) { double an = k / (double)sides * 6.283 + Rn(-.42, .42), m = Rn(.6, 1.08); pts[k * 2] = Math.Cos(an) * m; pts[k * 2 + 1] = Math.Sin(an) * m * flat; } d.DrawGeometry(new SolidColorBrush(c), null, Poly(n, pts)); }); }
    // The flash when a face turns to the light: two thin lights, crossed.
    Spr Cross(Color c) { return Shape("x" + c, 48, (d, n) => { var b = new RadialGradientBrush(c, T.Fade(c, 0)); d.DrawEllipse(b, null, new Point(n / 2, n / 2), n / 2, n * .055); d.DrawEllipse(b, null, new Point(n / 2, n / 2), n * .055, n / 2); d.DrawEllipse(new RadialGradientBrush(T.Fade(c, .8), T.Fade(c, 0)), null, new Point(n / 2, n / 2), n * .1, n * .1); }); }
    SolidColorBrush Ink(Color c, double a) { byte al = (byte)(Math.Max(0, Math.Min(31, Math.Round(a * 31))) * 8.2258); uint k = (uint)(al << 24 | c.R << 16 | c.G << 8 | c.B); SolidColorBrush b; if (!brushes.TryGetValue(k, out b)) { b = new SolidColorBrush(Color.FromArgb(al, c.R, c.G, c.B)); b.Freeze(); brushes[k] = b; } return b; }
    static void Put(DrawingContext c, Spr s, double a, double x, double y, double r) { var im = s.At(a); if (im != null) c.DrawImage(im, new Rect(x - r, y - r, r * 2, r * 2)); }
    static void Turn(DrawingContext c, Spr s, double a, double x, double y, double rx, double ry, double rot) { var im = s.At(a); if (im == null) return; double k = Math.Cos(rot), q = Math.Sin(rot); var m = new MatrixTransform(k, q, -q, k, x, y); m.Freeze(); c.PushTransform(m); c.DrawImage(im, new Rect(-rx, -ry, rx * 2, ry * 2)); c.Pop(); }
    void Dot(DrawingContext c, Color col, double a, double x, double y, double r) { if (a > .015) c.DrawRectangle(Ink(col, a), null, new Rect(x - r, y - r, r * 2, r * 2)); }

    // ================= what each room has =================
    static readonly Color[] Heat = { K("#fff1c8"), K("#ffd784"), K("#ffbe5a"), K("#ff9f45"), K("#ff8030"), K("#e66026"), K("#c8401a") }, Fleck = { K("#eeeef2"), K("#d2d2da"), K("#b0b0ba"), K("#868690"), K("#585860"), K("#34343a") },
        Fox = { K("#ff7434"), K("#ff5526"), K("#ff8840"), K("#f2432a") }, Cu = { K("#ef9b66"), K("#f8bc8a"), K("#d87a4a") }, Patina = { K("#62baa4"), K("#84ceba"), K("#489c88") }, Stars = { K("#ffffff"), K("#dceaff"), K("#c4daff"), K("#fff4de") }, Sakura = { K("#ffc3a6"), K("#f9a98a"), K("#ffd9c2"), K("#f0957a") }, Dusk = { K("#ffdcc4"), K("#f4c6dc"), K("#ffe8d2"), K("#dcc0f0") };
    static readonly Color Snow = K("#f0f6ff");
    // How many: far, middle, and near.
    static int[] Many(string k) { switch (k) { case "teahouse": return new[] { 60, 22, 5 }; case "indigo": return new[] { 95, 34, 25 }; case "naraku": return new[] { 54, 30, 5 }; case "rokushou": return new[] { 40, 22, 4 }; case "inari": return new[] { 5, 6, 1 }; case "ramune": return new[] { 14, 28, 4 }; case "hoshizora": return new[] { 260, 110, 16 }; case "onsen": return new[] { 0, 8, 0 }; case "hanami": return new[] { 14, 28, 5 }; case "fuji": return new[] { 170, 0, 7 }; default: return new[] { 0, 0, 0 }; } }
    static double D(int depth, double far, double mid, double near) { return depth == 0 ? far : depth == 1 ? mid : near; }
    Spr PetalOf(Color c) { return Shape("p" + c, 40, (d, n) => { var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(new Point(n * .5, n * .04), true, true); x.BezierTo(new Point(n * .92, n * .28), new Point(n * .84, n * .8), new Point(n * .58, n * .96), true, true); x.LineTo(new Point(n * .5, n * .84), true, true); x.LineTo(new Point(n * .42, n * .96), true, true); x.BezierTo(new Point(n * .16, n * .8), new Point(n * .08, n * .28), new Point(n * .5, n * .04), true, true); } d.DrawGeometry(new LinearGradientBrush(T.Mix(c, Colors.White, .4), c, 70), null, g); }); }
    Spr BubbleOf() { return Shape("bub", 56, (d, n) => { var c = K("#58e5ed"); d.DrawEllipse(new RadialGradientBrush(T.Fade(c, .03), T.Fade(c, .16)), new Pen(new SolidColorBrush(T.Fade(T.Mix(c, Colors.White, .35), .62)), 2.2), new Point(n / 2, n / 2), n / 2 - 2, n / 2 - 2); d.DrawEllipse(new RadialGradientBrush(Rgb(.9, 255, 255, 255), Rgb(0, 255, 255, 255)), null, new Point(n * .33, n * .3), n * .12, n * .09); d.DrawEllipse(new SolidColorBrush(Rgb(.3, 255, 255, 255)), null, new Point(n * .68, n * .74), n * .045, n * .035); }); }
    Spr CrystalOf(int v) { return Shape("cr" + v, 72, (d, n) => { var arms = new[] { new[] { .35, .3, .6, .26, .82, .17 }, new[] { .5, .36, .76, .2 }, new[] { .28, .2, .52, .3, .76, .22, .92, .1 } }[v]; double R = n * .47; var g = new StreamGeometry(); using (var x = g.Open()) for (int k = 0; k < 6; k++) { double a = k * Math.PI / 3, ca = Math.Cos(a), sa = Math.Sin(a); Action<double, double, double, double> ln = (x0, y0, x1, y1) => { x.BeginFigure(new Point(n / 2 + x0, n / 2 + y0), false, false); x.LineTo(new Point(n / 2 + x1, n / 2 + y1), true, true); }; ln(0, 0, ca * R, sa * R); for (int i = 0; i < arms.Length; i += 2) foreach (var sg in new[] { .9, -.9 }) ln(ca * R * arms[i], sa * R * arms[i], ca * R * arms[i] + Math.Cos(a + sg) * R * arms[i + 1], sa * R * arms[i] + Math.Sin(a + sg) * R * arms[i + 1]); } var pen = new Pen(new SolidColorBrush(Snow), n * .05) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; d.DrawEllipse(new RadialGradientBrush(T.Fade(Snow, .35), T.Fade(Snow, 0)), null, new Point(n / 2, n / 2), n * .42, n * .42); d.DrawGeometry(null, pen, g); }); }
    Spr MapleOf(int v) { string[] c = new[] { "#d4552b #8f2c14", "#c43d22 #7e2412", "#e07a2c #9a4a16", "#e8a03a #a3661c", "#b8321f #6f1d10" }[v].Split(' '); return Shape("mp" + v, 48, (d, n) => { var g = new StreamGeometry(); double k = n / 34; using (var x = g.Open()) { bool f = true; for (int i = 0; i < 7; i++) { double an = -Math.PI / 2 + (i - 3) * .48 * 1.6, r = i % 6 == 0 ? 10 : 15; var a = new Point(n / 2 + Math.Cos(an) * r * k, n / 2 + Math.Sin(an) * r * k); if (f) { x.BeginFigure(a, true, true); f = false; } else x.LineTo(a, true, true); x.LineTo(new Point(n / 2 + Math.Cos(an + .38) * 6.5 * k, n / 2 + Math.Sin(an + .38) * 6.5 * k), true, true); } x.LineTo(new Point(n / 2, n / 2 + 5 * k), true, true); } var pen = new Pen(new SolidColorBrush(K(c[1])), 1.3 * k); d.DrawGeometry(new SolidColorBrush(K(c[0])), pen, g); d.DrawLine(pen, new Point(n / 2, n / 2), new Point(n / 2, n / 2 + 15 * k)); }); }

    P Make(int depth, bool scatter) {
        var p = new P { Depth = depth, X = Rn(0, W), Y = scatter ? Rn(0, H) : -Rn(5, 30), Ph = Rn(0, 6.3), Rot = Rn(0, 6.3), Var = rnd.Next(3), Front = depth == 2 }; switch (kind) {
            case "teahouse":
                if (depth == 2) { p.Y = scatter ? Rn(H * .3, H) : H + 30; p.R = Rn(12, 26); p.Vy = -Rn(5, 13); p.A = Rn(.07, .14); break; } bool far = depth == 0;
                p.Y = scatter ? Rn(H * .15, H + 5) : H + Rn(4, 30); p.Vx = Rn(-8, 8); p.Vy = far ? -Rn(10, 26) : -Rn(22, 55); p.Drag = .2; p.G = far ? 4 : 10; p.Age = scatter ? Rn(0, 6) : 0; p.Life = far ? Rn(9, 20) : Rn(6, 12); p.A = far ? Rn(.3, .6) : Rn(.6, .95); p.Sw = Rn(.6, 1.6); p.Swa = Rn(4, 14); p.Vr = Rn(-2, 2); p.Shape = far || Odds(.25) ? 0 : 1; p.R = far ? Rn(.6, 1.5) : Rn(1.6, 4.4); break;
            case "indigo": if (depth == 2 && Odds(.72)) { p.Depth = 1; p.K = .7; } depth = p.Depth; p.R = D(depth, Rn(1.3, 2.4), Rn(3.6, 6.4), Rn(10, 18)); p.Vy = D(depth, Rn(12, 22), Rn(22, 40), Rn(45, 75)); p.A = D(depth, Rn(.45, .75), Rn(.7, 1), Rn(.2, .34)) * p.K; p.K = D(depth, .45, .8, 1.4); p.Sw = Rn(.3, 1); p.Swa = Rn(8, 26); p.Shape = depth == 1 && Odds(.2) ? 1 : 0; p.Vr = Rn(-.6, .6); break;
            case "naraku": p.R = D(depth, Rn(1.1, 2.3), Rn(2.4, 4.4), Rn(6, 10)); p.Vy = D(depth, Rn(7, 14), Rn(12, 24), Rn(24, 38)); p.A = D(depth, Rn(.45, .75), Rn(.75, 1), Rn(.25, .4)); int fc = rnd.Next(6); p.Col = Fleck[fc]; p.Shiny = fc < 3; p.Sw = Rn(.4, 1.1); p.Swa = Rn(6, 22); p.Vr = Rn(-1.2, 1.2); p.Flip = Rn(.7, 2); p.Img = Chip("f" + fc + p.Var, p.Col, 4, .72); if (depth < 2 && Odds(.34)) { p.Shape = depth == 0 || Odds(.45) ? 2 : 1; p.A = 1; if (p.Shape == 2) { p.R = Rn(.65, 1.25); p.Sw = Rn(.5, 1.3); } else { p.R = Rn(3.2, 5.4); p.Flip = Rn(.5, 1.25); p.Vr = Rn(-.7, .7); p.Var = rnd.Next(4); p.Front = Full; } } break;   // now and then, gold: leaf (1) or dust (2)
            case "rokushou": int i = rnd.Next(3); p.R = D(depth, Rn(1.8, 3.2), Rn(3.8, 6.6), Rn(10, 15)); p.Vy = D(depth, Rn(8, 15), Rn(15, 28), Rn(28, 42)); p.A = D(depth, Rn(.45, .7), Rn(.8, 1), Rn(.22, .34)); p.Col = Cu[i]; p.Shiny = true; p.Sw = Rn(.4, 1.1); p.Swa = Rn(10, 30); p.Vr = Rn(-.8, .8); p.Flip = Rn(.8, 2.2); p.Img = Chip("c" + i + p.Var, Cu[i], 5, .8); p.Alt = Chip("v" + i + p.Var, Patina[i], 5, .8); break;
            case "fuji": p.R = depth == 2 ? Rn(4, 8) : Rn(.6, 1.6); p.Vx = Rn(-5, 5); p.Vy = Rn(-5, 5); p.A = Rn(.6, 1); p.Y = Rn(0, H); p.Var = rnd.Next(4); p.Col = Dusk[p.Var]; break;
            case "hanami": p.Col = Any(Sakura); p.R = D(depth, Rn(2.6, 4.6), Rn(4.8, 8.5), Rn(11, 16)); p.Vy = H / D(depth, Rn(16, 26), Rn(10, 17), Rn(7, 11)); p.Vx = Rn(-1, 1) * 75 / 14; p.A = D(depth, Rn(.35, .55), Rn(.7, .95), Rn(.55, .75)); p.Sw = Rn(.5, 1.3); p.Swa = Rn(10, 30); p.Vr = Rn(.3, .8) * (Odds(.5) ? 1 : -1); p.Flip = Rn(.5, 1.3); p.Img = PetalOf(p.Col); break;
            case "ramune": p.R = Rn(3, 11) * D(depth, .55, 1, 1.9); p.Y = scatter ? Rn(0, H) : H + 40; p.Vy = -H / (Rn(12, 26) * D(depth, 1.6, 1, .72)); p.A = D(depth, .45, .85, .6); p.Sw = Rn(.35, .8); p.Swa = Rn(6, 22); p.Img = BubbleOf(); break;
            case "hoshizora": p.X = Rn(0, 1); p.Y = Rn(0, 1); p.R = D(depth, Rn(.4, .65), Rn(.65, 1.05), Rn(1, 1.5)); p.A = D(depth, Rn(.45, .85), Rn(.7, 1), Rn(.85, 1)); p.Col = Any(Stars); p.Sw = Rn(.4, 2.4); p.Flip = Rn(.15, .35); p.Front = false; break;
            case "onsen": p.R = Rn(22, 38); p.Y = scatter ? Rn(0, H) : H + 40; p.Vy = -H / Rn(18, 32); p.Vx = Rn(-35, 35) / 25; p.Life = Rn(18, 32); p.Age = scatter ? (H - p.Y) / -p.Vy : 0; p.A = Rn(.2, .32); break;
            case "inari": p.X = Rn(.04, .96) * W; p.Y = Rn(.05, .95) * H; p.Ang = Rn(0, 6.283); p.Sp = D(depth, Rn(12, 20), Rn(20, 34), Rn(30, 42)); p.Cf = Rn(.2, .55); p.Ct = Rn(0, 6.3); p.Ca = Rn(.7, 1.5); p.R = D(depth, Rn(2.6, 4), Rn(5, 8), Rn(10, 14)); p.A = D(depth, Rn(.4, .6), Rn(.55, .75), Rn(.24, .32)); p.Col = Any(Fox); p.Trail = new List<Point>(); p.Age = scatter ? Rn(0, 16) : 0; p.Life = Rn(18, 32); p.Max = (int)D(depth, 26, 48, 30); p.Front = Full && depth > 0; break;
        } return p;
    }

    // ================= starting, stopping, and one step =================
    void Fill() {
        ps.Clear(); rings.Clear(); beams.Clear(); meteors.Clear(); pops.Clear(); specials.Clear(); flare = 0; swell = 0; Back.Clear(); Front.Clear(); hearth = null; if (kind == "" || W < 10) return; var n = Many(kind); double k = Full ? 1 : .4; if (Soft) k *= .6;
        for (int d = 0; d < 3; d++) for (int i = (int)Math.Round(n[d] * (d == 2 && !Full && kind != "hoshizora" ? 0 : k)); i > 0; i--) ps.Add(Make(d, true));
        if (kind == "onsen") { for (int i = Full ? 6 : 3; i > 0; i--) Drop(Rn(0, W), Rn(0, H), false, Rn(0, 4), false); next = t + .3; } if (kind == "teahouse") next = t + Rn(.6, 2.5); if (kind == "hoshizora") next = t + Rn(8, 25); if (kind == "fuji") for (int i = 0; i < 5; i++) if (Full || i % 2 == 0) beams.Add(new Beam { A0 = 126 + i * 8.5 + Rn(-2, 2), W0 = Rn(2.2, 4.8), Ph = Rn(0, 6.3), Sp = Rn(.05, .12), Int = Rn(.6, 1) });
        rareIn = Rn(70, 200); Base(); Draw(0, true);
    }
    // What stands still behind the rest: the Milky Way, or the glow of the hearth.
    void Base() {
        if (W < 10) return; using (var c = Back.Still.RenderOpen()) {
            if (kind == "hoshizora") c.DrawImage(Sky(), new Rect(0, 0, W, H));
            if (kind == "teahouse") { hearth = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = new Point(W / 2, H * 1.16), GradientOrigin = new Point(W / 2, H * 1.16), RadiusX = H * 1.15, RadiusY = H * 1.1, GradientStops = { new GradientStop(Rgb(.25, 255, 186, 105), 0), new GradientStop(Rgb(.14, 255, 124, 48), .4), new GradientStop(Rgb(0, 200, 70, 20), 1) }, Opacity = .85 }; c.DrawRectangle(hearth, null, new Rect(0, 0, W, H)); }
        }
    }
    public void Room(string room, string how) { if (room == kind && how == level) return; kind = room; level = how; sprites.Clear(); brushes.Clear(); sky = null; Fill(); if (running) Run(true); }
    // On only while it can be seen. Without a graphics card, moving it would cost the processor too much, so only the bursts do.
    public void Run(bool on) { running = on; bool go = on && (bs.Count > 0 || (kind != "" && !Soft)); if (!go) { timer.Stop(); if (!on && bs.Count > 0) { bs.Clear(); Draw(0, false); } return; } timer.Interval = TimeSpan.FromMilliseconds(Full ? 33 : 50); if (!timer.IsEnabled) { last = DateTime.MinValue; timer.Start(); } }
    void Step() {
        var n = DateTime.UtcNow; double dt = last == DateTime.MinValue ? .03 : Math.Min(.1, (n - last).TotalSeconds); last = n; t += dt; tick++; bool still = Soft;
        if (Full && !still && kind != "" && (rareIn -= dt) < 0) { rareIn = Rn(200, 420); Rare(); } var w = System.Diagnostics.Stopwatch.StartNew(); Draw(still ? 0 : dt, tick % 3 == 0); spent += w.Elapsed.TotalMilliseconds; if (still && bs.Count == 0) timer.Stop();
    }
    double spent; public string Cost() { string s = kind + ", " + level + ": " + Math.Round(spent / Math.Max(1, tick), 2) + "ms a step, " + tick + " steps"; spent = 0; tick = 0; return s; }
    void Draw(double dt, bool slow) {
        using (var b = Back.Live.RenderOpen()) using (var f = Front.Live.RenderOpen()) {
            if (kind == "teahouse") Hearth(dt, b); if (kind == "onsen") Water(dt, b, f); if (kind == "hoshizora") { if (slow || dt == 0) Night(); if (t >= next && dt > 0) { meteors.Add(One()); next = t + Rn(14, 40); } } if (kind == "fuji") { Light(dt); if (slow || dt == 0) Beams(); }
            if (kind != "hoshizora") for (int i = ps.Count - 1; i >= 0; i--) { var p = ps[i]; if (p.Delay > 0) { p.Delay -= dt; continue; } if (dt > 0 && !Move(p, dt)) { if (p.Once || i >= ps.Count) ps.RemoveAt(i); else ps[i] = Make(p.Front && kind == "indigo" ? 2 : p.Depth, false); continue; } Show(p.Front ? f : b, p); }
            for (int i = meteors.Count - 1; i >= 0; i--) if (!Fall(meteors[i], dt, meteors[i].Near ? f : b)) meteors.RemoveAt(i);
            for (int i = specials.Count - 1; i >= 0; i--) if (!specials[i](dt, b, f)) specials.RemoveAt(i);
            double bd = dt > 0 ? dt : bs.Count > 0 ? .033 : 0; for (int i = bs.Count - 1; i >= 0; i--) if (!Spark(bs[i], bd, f)) bs.RemoveAt(i);
        }
    }

    // ================= how things move =================
    double Wind(double x, double y) { return 18 * Sin(t * .07 + y * .004) + 12 * Sin(t * .13 + x * .002 + 1.3) + 8 * Sin(t * .31 + 2.1); }
    bool Move(P p, double dt) {
        switch (kind) {
            case "teahouse":
                if (p.Depth == 2) { p.Y += p.Vy * dt; p.X += Sin(t * .5 + p.Ph) * 6 * dt; return p.Y > -40; } p.Age += dt; if (p.Age >= p.Life || p.Y < -40) return false; double k = Math.Exp(-p.Drag * dt); p.Vx *= k; p.Vy = p.Vy * k - p.G * dt; p.X += (p.Vx + Sin(t * p.Sw + p.Ph) * p.Swa) * dt; p.Y += p.Vy * dt; p.Rot += p.Vr * dt; return true;
            case "indigo": p.X += (Wind(p.X, p.Y) * p.K + Sin(t * p.Sw + p.Ph) * p.Swa) * dt; p.Y += (p.Vy * (.85 + .15 * Sin(t * .9 + p.Ph)) + 9 * Sin(p.X * .01 + t * .4) * p.K) * dt; p.Rot += p.Vr * dt; if (p.X < -20) p.X += W + 40; else if (p.X > W + 20) p.X -= W + 40; if (p.Y < -40) p.Y = -30; return p.Y < H + 20 + p.R;
            case "inari": return Wander(p, dt);
            case "fuji": p.Vx = Math.Max(-9, Math.Min(9, (p.Vx + Rn(-6, 6) * dt) * .995)); p.Vy = Math.Max(-7, Math.Min(7, (p.Vy + Rn(-6, 6) * dt) * .995 - .4 * dt)); p.X += p.Vx * dt; p.Y += p.Vy * dt; if (p.X < -10) p.X = W + 10; else if (p.X > W + 10) p.X = -10; if (p.Y < -10) p.Y = H + 10; else if (p.Y > H + 10) p.Y = -10; return true;
            case "onsen": p.Age += dt; p.Y += p.Vy * dt; p.X += (p.Vx + Sin(t * .4 + p.Ph) * 5) * dt; return p.Age < p.Life;
            case "ramune": p.Y += p.Vy * dt; p.X += Math.Cos(t * p.Sw + p.Ph) * p.Swa * p.Sw * dt; return p.Y > -50;
        }
        // Everything else falls, swaying as it goes. A gust or a breath pushes it for a while.
        p.X += (Sin(t * p.Sw + p.Ph) * p.Swa + p.Vx + p.Ex) * dt; p.Y += (p.Vy + p.Ev) * dt; p.Rot += p.Vr * dt * (1 + Math.Abs(p.Ex) * .006); if (p.Ex != 0 || p.Ev != 0) { double q = Math.Exp(-.5 * dt); p.Ex *= q; p.Ev *= q; if (Math.Abs(p.Ex) < 1.5) p.Ex = 0; if (Math.Abs(p.Ev) < 1.5) p.Ev = 0; }
        if (!p.Once) { if (p.X < -40) p.X += W + 80; else if (p.X > W + 40) p.X -= W + 80; } return p.Y < H + 20 + p.R || p.Ev < -20;
    }
    bool Wander(P p, double dt) {   // a slow wander, and now and then a spiral that winds tight and unwinds
        p.Age += dt; if (p.SpinT <= 0 && Odds(dt * .07)) { p.SpinD = p.SpinT = Rn(3.5, 6); p.SpinM = Rn(2, 3.4) * (Odds(.5) ? -1 : 1); } double turn = Sin(t * p.Cf + p.Ct) * p.Ca; if (p.SpinT > 0) { p.SpinT -= dt; turn += p.SpinM * Sin((1 - Math.Max(0, p.SpinT) / p.SpinD) * Math.PI); }
        double d = -Math.PI / 2 - p.Ang; d = Math.Atan2(Sin(d), Math.Cos(d)); p.Ang += (turn + d * .04) * dt; p.X += Math.Cos(p.Ang) * p.Sp * dt; p.Y += Sin(p.Ang) * p.Sp * dt - 2 * dt; var l = p.Trail; if (l.Count == 0 || Math.Abs(p.X - l[l.Count - 1].X) + Math.Abs(p.Y - l[l.Count - 1].Y) > 3.4) { l.Add(new Point(p.X, p.Y)); if (l.Count > p.Max) l.RemoveAt(0); } return p.Age < p.Life && p.Y > -80 && p.X > -80 && p.X < W + 80;
    }

    // ================= how things look =================
    void Show(DrawingContext c, P p) {
        double a = p.A; switch (kind) {
            case "teahouse": {
                if (p.Depth == 2) { Put(c, Round("bokeh", 48, 0.0, Rgb(.9, 255, 190, 110), .55, Rgb(.45, 255, 140, 60), 1.0, Rgb(0, 255, 120, 40)), a * (.8 + .2 * Sin(t * 3 + p.Ph)), p.X, p.Y, p.R); return; }
                double u = p.Age / p.Life; a *= Math.Min(1, Math.Min(p.Age * 3, (1 - u) * 2.5)) * (.72 + .28 * Sin(t * 19 + p.Ph * 7)); if (a <= .01) return; int h = Math.Min(6, (int)(Math.Min(.99, u * 1.1) * 7)); var col = Heat[h]; double g = p.R * (p.Depth == 0 ? 4 : 5.5);
                Put(c, Round("eg", 32, 0.0, Rgb(.9, 255, 170, 80), .4, Rgb(.35, 255, 120, 40), 1.0, Rgb(0, 255, 90, 30)), a * .45, p.X, p.Y, g);
                if (p.Shape == 2) { double sp = Math.Max(1, Math.Sqrt(p.Vx * p.Vx + p.Vy * p.Vy)), L = Math.Min(26, 4 + sp * .07); var pen = new Pen(Ink(col, a), p.R) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; pen.Freeze(); c.DrawLine(pen, new Point(p.X, p.Y), new Point(p.X - p.Vx / sp * L, p.Y - p.Vy / sp * L)); } else if (p.Shape == 1) Turn(c, Chip("e" + h + p.Var, col, 3 + p.Var, 1), a, p.X, p.Y, p.R * 1.15, p.R * 1.15, p.Rot); else if (p.R < 1.2) Dot(c, col, a, p.X, p.Y, p.R); else Put(c, Round("ed" + h, 16, 0.0, col, .75, col, 1.0, T.Fade(col, 0)), a, p.X, p.Y, p.R * 1.1); return;
            }
            case "indigo": if (p.Shape == 1) Turn(c, CrystalOf(p.Var), a, p.X, p.Y, p.R * 2.1, p.R * 2.1, p.Rot); else if (p.Depth == 2) Put(c, Glow("fn", Snow), a, p.X, p.Y, p.R * 1.3); else Put(c, Glow("fs", Snow, .4, .6), a, p.X, p.Y, p.R * 1.2); return;
            case "naraku": case "rokushou": {
                double s = Math.Cos(t * p.Flip + p.Ph), face = Math.Abs(s); bool cu = kind == "rokushou"; if (p.Depth == 2) { Put(c, Glow("n" + p.Col, p.Col, .5, .35), a, p.X, p.Y, p.R * 1.3); return; }
                if (p.Shape == 2) { double tw = Math.Pow(Math.Max(0, Sin(t * p.Sw * 2.6 + p.Ph)), 6); Dot(c, Gilt, .3 + .7 * tw, p.X, p.Y, p.R); if (tw > .06) Put(c, Cross(Shine), tw, p.X, p.Y, 2 + p.R * 5.5); return; }
                if (p.Shape == 1) { Turn(c, Foil(p.Var, s > 0), a * (.5 + .5 * face), p.X, p.Y, p.R * 1.5, p.R * 1.5 * Math.Max(.07, face), p.Rot); double fl = s > .8 ? Math.Pow(s, 26) : 0; if (fl > .04) { Put(c, Glow("gg", Gilt, .3, .3), fl * .5, p.X, p.Y, p.R * 3); Put(c, Cross(Shine), fl, p.X, p.Y, 4 + p.R * 2.6); } return; }
                Turn(c, s < 0 && p.Alt != null ? p.Alt : p.Img, a * (cu ? .45 + .55 * face : .35 + .65 * face), p.X, p.Y, p.R * 1.1, p.R * 1.1 * Math.Max(.08, face), p.Rot); if (p.Shiny && s > .9) Put(c, Cross(cu ? K("#ffecce") : Colors.White), Math.Pow(s, 40) * a, p.X, p.Y, 3 + p.R * 2.6); return;
            }
            case "fuji": { double lit = Lit(p.X, p.Y), v = Math.Min(1, (.22 + lit * .9 * (1 + swell * 1.3)) * a * (.75 + .25 * Sin(t * 2.3 + p.Ph * 5))); if (p.Depth == 2) Put(c, Glow("mn" + p.Var, p.Col, .5, .35), v * .45, p.X, p.Y, p.R * 1.2); else if (p.R < 1.1) Dot(c, p.Col, v, p.X, p.Y, p.R); else Put(c, Glow("md" + p.Var, p.Col, .55, .7), v, p.X, p.Y, p.R * 1.35); return; }
            case "hanami": { double face = .45 + .55 * Math.Abs(Math.Cos(t * p.Flip + p.Ph)); if (p.Y < 40) a *= Math.Max(0, Math.Min(1, (p.Y + 20) / 60)); Turn(c, p.Img, a, p.X, p.Y, p.R * face, p.R, p.Rot); return; }
            case "ramune": Put(c, p.Img, a * Math.Min(1, (H + 30 - p.Y) / (H * .1)) * Math.Min(1, (p.Y + 50) / (H * .12)), p.X, p.Y, p.R * (.85 + .2 * (1 - p.Y / H))); return;
            case "onsen": { double u = p.Age / p.Life; var s = Round("st", 48, 0.0, Rgb(1, 214, 240, 226), .45, Rgb(.4, 190, 228, 208), 1.0, Rgb(0, 180, 220, 200)); a *= Math.Min(1, u / .16) * (u < .55 ? 1 - u * .5 : Math.Max(0, 1 - (u - .55) / .45) * .72); double r = p.R * (.8 + u * 1.6); Put(c, s, a, p.X, p.Y, r); Put(c, s, a * .85, p.X + r * .6 * Sin(p.Ph), p.Y - r * .3, r * .7); Put(c, s, a * .8, p.X - r * .55 * Math.Cos(p.Ph), p.Y - r * .15, r * .62); return; }
            case "inari": {
                int n = p.Trail.Count; double fl = .85 + .15 * Sin(t * 11 + p.Ph * 3) * Sin(t * 7.3 + p.Ph); a *= Math.Max(0, Math.Min(1, Math.Min(p.Age / 2.5, (p.Life - p.Age) / 3))) * fl; if (a <= .01) return; var tail = Round("t" + p.Col, 32, 0.0, T.Fade(p.Col, .85), .45, T.Fade(p.Col, .3), 1.0, T.Fade(p.Col, 0));
                for (int i = 0; i < n - 1; i += 3) { double u = i / (double)(n - 1), w = p.R * (.7 + 2.3 * u); Put(c, tail, a * Math.Pow(u, 1.35) * .85, p.Trail[i].X, p.Trail[i].Y, w); } double g = p.R * 4.6 * fl; Turn(c, FoxOf(p.Col), Math.Min(1, a * 1.25), p.X, p.Y, g * .82, g * (1.18 + .12 * Sin(t * 13 + p.Ph)), p.Ang + Math.PI / 2); return;
            }
        }
    }
    static readonly Color Gilt = K("#f2c55c"), Shine = K("#fff3cf");
    // A wisp: a small, warm heart in a loose glow, longer than it is wide.
    Spr FoxOf(Color c) { return Round("x" + c + "h", 40, 0.0, Rgb(1, 255, 206, 160), .22, Rgb(.9, 255, 128, 72), .5, T.Fade(c, .42), 1.0, T.Fade(c, 0)); }
    // Gold leaf: a thin, torn scrap that's bright on one side and dull on the other.
    Spr Foil(int v, bool lit) { return Shape("fo" + v + lit, 44, (d, n) => {
        var q = new[] { new[] { -.8, -.3, -.2, -.62, .35, -.5, .82, -.12, .5, .28, .58, .56, -.1, .42, -.52, .6 }, new[] { -.62, -.55, .1, -.42, .7, -.6, .56, .05, .84, .4, .12, .36, -.36, .62, -.8, .1 }, new[] { -.84, .06, -.4, -.44, .08, -.3, .6, -.52, .8, .1, .3, .5, -.22, .34, -.6, .52 }, new[] { -.55, -.36, .06, -.66, .46, -.2, .84, .0, .4, .22, .2, .6, -.42, .38, -.84, .2 } }[v % 4]; var g = Poly(n, q);
        var b = new LinearGradientBrush { StartPoint = new Point(v % 2, 0), EndPoint = new Point(1 - v % 2, 1) }; string[] cs = lit ? new[] { "#b07c22", "#f0c65c", "#fff1bd", "#e9b94c", "#9c6c1c" } : new[] { "#6d4a14", "#a87a2a", "#caa04a", "#8f6620", "#5a3d10" }; double[] ps0 = { 0, .3, .46, .64, 1 }; for (int i = 0; i < 5; i++) b.GradientStops.Add(new GradientStop(K(cs[i]), ps0[i])); d.DrawGeometry(b, null, g);
        var crease = new Pen(new SolidColorBrush(T.Fade(lit ? K("#fff8dc") : K("#e2bd6c"), .55)), n * .028); d.DrawLine(crease, new Point(n * (.5 + q[2] / 2.6), n * (.5 + q[3] / 2.6)), new Point(n * (.5 + q[12] / 2.6), n * (.5 + q[13] / 2.6)));
    }); }

    // ---- Chaya: a hearth just under the frame ----
    void Hearth(double dt, DrawingContext b) {
        if (hearth != null) hearth.Opacity = Math.Min(1, (.8 + .08 * Sin(t * 1.7) + .05 * Sin(t * 4.3 + 1)) * (Full ? 1 : .7) + flare * .3); flare = Math.Max(0, flare - dt * .55); var s = Round("pop", 64, 0.0, Rgb(1, 255, 170, 80), .4, Rgb(.4, 255, 140, 55), 1.0, Rgb(0, 255, 120, 40));
        for (int i = pops.Count - 1; i >= 0; i--) { var q = pops[i]; q[3] += dt; if (q[3] >= q[2]) { pops.RemoveAt(i); continue; } Put(b, s, q[1] * (1 - q[3] / q[2]) * .5, q[0], H + 20, 260); }
        // At irregular beats: a quiet spell, and then a pop or two that throws a handful up.
        if (dt > 0 && t >= next) { Crackle(Rn(.06, .94) * W, (int)Rn(3, Full ? 13 : 6), false); next = t + (Odds(.3) ? Rn(.15, .5) : Rn(1.2, 6.5)) * (Full ? 1 : 2.2); }
    }
    void Crackle(double x, int n, bool wild) {
        for (int i = 0; i < n; i++) { var p = Make(1, false); p.Once = true; p.X = x + Rn(-30, 30); p.Y = H + Rn(2, 14); p.Vx = Rn(-110, 110) * (wild ? 1.5 : 1); p.Vy = -Rn(170, 400) * (wild ? 1.3 : 1); p.Drag = Rn(1.4, 2.2); p.G = Rn(20, 45); p.Life = Rn(1.8, 4.2); p.Age = 0; if (Odds(.3)) { p.Shape = 2; p.R = Rn(1.1, 2); } if (Full && Odds(wild ? .25 : .1)) { p.Front = true; p.R *= Rn(1.5, 2.3); } ps.Add(p); }
        pops.Add(new[] { x, wild ? .5 : .28, wild ? 1.4 : .6, 0 });
    }

    // ---- Onsen: ripples seen from straight above, never quite round, with light running along them ----
    void Drop(double x, double y, bool big, double age, bool near) {
        double s = big ? Rn(1.3, 1.9) : Rn(.45, 1.15); int n = 2 + rnd.Next(3); for (int k = 0; k < n; k++) { var r = new Ring { X = x, Y = y, S = s, First = k == 0, Near = near, Age = age - k * Rn(.3, .55), Life = Rn(4.5, 7), R = Rn(70, 190) * s, Gl = Rn(0, 360), Spin = Rn(-28, 28), W = Rn(1.1, 2) * Math.Max(.7, s) }; for (int m = 0; m < 4; m++) { r.A[m] = Rn(.008, .034) / ((m + 2) * .5); r.Ph[m] = Rn(0, 6.3); r.Wv[m] = Rn(-.9, .9); } rings.Add(r); }
    }
    void Water(double dt, DrawingContext b, DrawingContext f) {
        if (dt > 0 && t >= next) { Drop(Rn(0, W), Rn(0, H), false, 0, false); next = t + Rn(.7, 2.2) * (Full ? 1 : 2); } var col = K("#e2f8ee");
        for (int i = rings.Count - 1; i >= 0; i--) {
            var r = rings[i]; r.Age += dt; if (r.Age < 0) continue; double p = r.Age / r.Life; if (p >= 1) { rings.RemoveAt(i); continue; } double R = 3 + r.R * (1 - Math.Pow(1 - p, 2.2)), a = .5 * Math.Pow(1 - p, 1.4) * Math.Min(1, r.Age * 3); if (a < .012) continue; const int n = 40; var g = new StreamGeometry(); var pts = new Point[n];
            for (int j = 0; j < n; j++) { double th = j * 6.2832 / n, k = 1; for (int m = 0; m < 4; m++) k += r.A[m] * Sin((m + 2) * th + r.Ph[m] + r.Wv[m] * t); pts[j] = new Point(r.X + Math.Cos(th) * R * k, r.Y + Sin(th) * R * k); }
            using (var x = g.Open()) { var c0 = new Point((pts[n - 1].X + pts[0].X) / 2, (pts[n - 1].Y + pts[0].Y) / 2); x.BeginFigure(c0, false, true); for (int j = 0; j < n; j++) { var q = pts[(j + 1) % n]; x.QuadraticBezierTo(pts[j], new Point((pts[j].X + q.X) / 2, (pts[j].Y + q.Y) / 2), true, true); } } g.Freeze();
            var c = r.Near ? f : b; var soft = new Pen(Ink(col, a * .2), r.W * 3.2); soft.Freeze(); c.DrawGeometry(null, soft, g); var lb = new LinearGradientBrush(new GradientStopCollection { new GradientStop(T.Fade(col, a), 0), new GradientStop(T.Fade(col, a * .3), .35), new GradientStop(T.Fade(col, a * .75), .6), new GradientStop(T.Fade(col, a * .25), 1) }, (r.Gl + t * r.Spin) % 360); lb.Freeze(); var pen = new Pen(lb, r.W); pen.Freeze(); c.DrawGeometry(null, pen, g);
            if (r.First && r.Age < .4) Put(c, Glow("dr", col, .6, .8), .6 * (1 - r.Age / .4), r.X, r.Y, 3 * r.S + 1.5);
        }
    }

    // ---- Hoshizora: stars that each twinkle in their own time, over a faint Milky Way. Now and then, one falls ----
    BitmapSource sky;
    BitmapSource Sky() {   // worked out once, at half size, with a little noise so the glow has no rings in it
        if (sky != null) return sky; int w = Math.Max(16, (int)(W / 2)), h = Math.Max(16, (int)(H / 2)); var r = new Random(11); var acc = new float[w * h * 3]; double x0 = -.1 * w, y0 = .95 * h, dx = 1.2 * w, dy = -.9 * h, len = Math.Sqrt(dx * dx + dy * dy), nx = -dy / len, ny = dx / len;
        for (int i = 0; i < 26; i++) { double u = r.NextDouble(), off = (r.NextDouble() - .5) * .16 * h, cx = x0 + dx * u + nx * off, cy = y0 + dy * u + ny * off, R = (.14 + r.NextDouble() * .16) * h, al = .03 + r.NextDouble() * .032; bool v = r.NextDouble() < .3; double cr = v ? 170 : 140, cg = v ? 150 : 180; for (int y = Math.Max(0, (int)(cy - R)); y < Math.Min(h, cy + R); y++) for (int x = Math.Max(0, (int)(cx - R)); x < Math.Min(w, cx + R); x++) { double d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / R; if (d >= 1) continue; d = 1 - d; d = d * d * (3 - 2 * d) * al; int q = (y * w + x) * 3; acc[q] += (float)(255 * d); acc[q + 1] += (float)(cg * d); acc[q + 2] += (float)(cr * d); } }
        var px = new byte[w * h * 4]; for (int i = 0; i < w * h; i++) { double n = r.NextDouble() - .5; int m = 0; for (int c = 0; c < 3; c++) { int q = (int)Math.Max(0, Math.Min(255, Math.Round(acc[i * 3 + c] + (acc[i * 3 + c] > .3 ? n : 0)))); px[i * 4 + c] = (byte)q; m = Math.Max(m, q); } px[i * 4 + 3] = (byte)m; }
        for (int i = 0; i < 700; i++) { double u = r.NextDouble(), off = (r.NextDouble() + r.NextDouble() + r.NextDouble() - 1.5) * .11 * h; int x = (int)(x0 + dx * u + nx * off), y = (int)(y0 + dy * u + ny * off); if (x < 0 || y < 0 || x >= w || y >= h) continue; int q = (y * w + x) * 4; int al = 14 + r.Next(40); for (int c = 0; c < 4; c++) px[q + c] = (byte)Math.Min(255, px[q + c] + al); }
        sky = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, w * 4); sky.Freeze(); return sky;
    }
    void Night() {
        using (var c = Back.Slow.RenderOpen()) foreach (var p in ps) {
            double a = p.A * (.55 + .45 * Sin(t * p.Sw + p.Ph)), x = p.X * W, y = p.Y * H; if (p.Depth < 2) { Dot(c, p.Col, a, x, y, p.R); continue; }
            Put(c, Round("s" + p.Col, 32, 0.0, Colors.White, .2, T.Fade(p.Col, .7), 1.0, T.Fade(p.Col, 0)), a, x, y, p.R * 5); double g = Sin(t * p.Flip + p.Ph); if (g > .88) Put(c, Cross(K("#ebf4ff")), Math.Pow(g, 30) * p.A, x, y, 8 + p.R * 5);
        }
    }
    Meteor One() { bool right = Odds(.5); return new Meteor { X = Rn(.1, .9) * W, Y = Rn(.02, .35) * H, Ang = right ? Rn(.3, .6) : Math.PI - Rn(.3, .6), Sp = Rn(700, 1050), Len = Rn(120, 230), Life = Rn(.7, 1.1) }; }
    bool Fall(Meteor m, double dt, DrawingContext c) {
        m.Age += dt; if (m.Age < 0) return true; if (m.Age > m.Life) return false; m.X += Math.Cos(m.Ang) * m.Sp * dt; m.Y += Sin(m.Ang) * m.Sp * dt; double a = Sin(m.Age / m.Life * Math.PI), L = m.Len * Math.Min(1, m.Age * 5); var h = new Point(m.X, m.Y); var e = new Point(m.X - Math.Cos(m.Ang) * L, m.Y - Sin(m.Ang) * L);
        var b = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = h, EndPoint = e, GradientStops = { new GradientStop(Rgb(a, 255, 255, 255), 0), new GradientStop(Rgb(a * .6, 200, 225, 255), .25), new GradientStop(Rgb(0, 160, 200, 255), 1) } }; b.Freeze(); var pen = new Pen(b, 2.2) { StartLineCap = PenLineCap.Round }; pen.Freeze(); c.DrawLine(pen, h, e); Put(c, Round("me", 32, 0.0, Colors.White, .3, Rgb(.5, 210, 230, 255), 1.0, Rgb(0, 160, 200, 255)), a * .8, m.X, m.Y, 8); return true;
    }

    // ---- Tasogare: low sunbeams that shift, peach where they come in and orchid where they end, and dust that's bright where it drifts through one ----
    void Light(double dt) { foreach (var m in beams) { m.Ang = (m.A0 + 1.6 * Sin(t * m.Sp + m.Ph) + .7 * Sin(t * m.Sp * 2.7 + m.Ph * 2)) * Math.PI / 180; m.Hw = m.W0 * (.8 + .2 * Sin(t * .23 + m.Ph)) * (1 + swell * .45) * Math.PI / 180; m.Lit = .7 + .3 * Sin(t * .4 + m.Ph * 3); } }
    double Lit(double x, double y) { double a = Math.Atan2(y + 120, x - W - 80), best = 0; if (a < 0) a += 2 * Math.PI; foreach (var m in beams) { double d = Math.Abs(a - m.Ang) / (m.Hw * 1.6); if (d < 1) best = Math.Max(best, (1 - d) * m.Lit); } return best; }
    void Beams() {
        double sx = W + 80, sy = -120, L = Math.Sqrt((W + 220) * (W + 220) + (H + 260) * (H + 260)); using (var c = Back.Slow.RenderOpen()) foreach (var m in beams) {
            double inten = m.Int * m.Lit * .16 * (1 + swell * 1.1); for (int w = 0; w < 3; w++) {
                double wm = w == 0 ? 1.9 : w == 1 ? 1.25 : .7, am = w == 0 ? .35 : w == 1 ? .6 : 1; var b = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(sx, sy), EndPoint = new Point(sx + Math.Cos(m.Ang) * L, sy + Sin(m.Ang) * L) }; for (int k = 0; k <= 6; k++) { double u = k / 6.0, rip = .62 + .38 * Sin(u * 9 - t * 1.1 + m.Ph); b.GradientStops.Add(new GradientStop(Rgb(inten * am * rip * (1 - .7 * u), (int)(255 - 45 * u), (int)(208 - 52 * u), (int)(172 + 46 * u)), u)); } b.Freeze();
                var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(new Point(sx, sy), true, true); x.LineTo(new Point(sx + Math.Cos(m.Ang - m.Hw * wm) * L, sy + Sin(m.Ang - m.Hw * wm) * L), false, false); x.LineTo(new Point(sx + Math.Cos(m.Ang + m.Hw * wm) * L, sy + Sin(m.Ang + m.Hw * wm) * L), false, false); } g.Freeze(); c.DrawGeometry(b, null, g);
            }
        }
    }

    // ================= rare moments: every few minutes, something to catch if you happen to look =================
    public void Rare() {
        Func<int, P> once = d => { var p = Make(d, false); p.Once = true; return p; }; switch (kind) {
            case "teahouse": flare = 1; Crackle(W * Rn(.3, .7), 34, true); After(.42, () => Crackle(W * Rn(.2, .8), 16, true)); After(.9, () => Crackle(W * Rn(.2, .8), 12, true)); break;   // a log settles
            case "hoshizora": { double rx = Rn(.2, .8) * W, ry = Rn(.02, .2) * H; for (int i = 0; i < 11; i++) { double an = Math.Atan2(Rn(.3, 1) * H, Rn(-.6, .6) * W), d = Rn(30, 220); meteors.Add(new Meteor { X = rx + Math.Cos(an) * d, Y = ry + Sin(an) * d, Ang = an, Sp = Rn(750, 1100), Len = Rn(130, 260), Life = Rn(.7, 1.2), Age = -i * Rn(.25, .6), Near = true }); } break; }   // a meteor shower
            case "indigo": { double d = 0; for (int i = 0; i < 16; i++) { Big(d, rnd.NextDouble()); d += Rn(.25, .9); } break; }   // big crystals
            case "naraku": { double cx = Rn(.25, .75) * W; for (int i = 0; i < 90; i++) { var p = once(i < 50 ? 1 : i < 84 ? 0 : 2); p.X = cx + Rn(-.22, .22) * W; p.Y = H + Rn(5, 60); p.Ev = -Rn(260, 520); p.Ex = (p.X - cx) * Rn(.2, .5); if (i < 50) p.Front = true; ps.Add(p); } break; }   // the abyss breathes out
            case "rokushou": { int dir = Odds(.5) ? 1 : -1; for (int i = 0; i < 70; i++) { var p = once(i < 40 ? 1 : i < 66 ? 0 : 2); p.X = dir > 0 ? -Rn(10, 260) : W + Rn(10, 260); p.Y = Rn(-.05, .7) * H; p.Ex = dir * Rn(260, 520); p.Flip *= 1.8; if (i < 40) p.Front = true; ps.Add(p); } break; }   // a gust
            case "hanami": for (int i = 0; i < 80; i++) { var p = once(i % 8 == 0 ? 2 : i % 3 == 0 ? 0 : 1); p.X = -20; p.Y = Rn(-.05, .8) * H; p.Ex = Rn(300, 650); p.Flip *= 1.6; p.Vr *= 2; p.Delay = Rn(0, 1.8); p.Front = i % 2 == 0; ps.Add(p); } break;   // 花吹雪
            case "fuji": { double u = 0; specials.Add((dt, b, f) => { u += dt; if (u >= 11.4) { swell = 0; return false; } double k = u < 2.4 ? u / 2.4 : u < 6.4 ? 1 : 1 - (u - 6.4) / 5; swell = (1 - Math.Cos(k * Math.PI)) / 2; return true; }); break; }   // the clouds part
            case "ramune": for (int i = 0; i < 130; i++) { var p = once(1); bool fizz = i < 85; p.R = fizz ? Rn(1.4, 3.4) : i < 124 ? Rn(5, 15) : Rn(24, 34); p.Vy = fizz ? -Rn(250, 520) : i < 124 ? -Rn(140, 320) : -H / Rn(6, 9); p.A = fizz ? .95 : .85; p.Delay = fizz ? Math.Pow(rnd.NextDouble(), 1.6) * 3.2 : Rn(0, 3.6); p.Front = i % 2 == 0; ps.Add(p); } break;   // the marble drops
            case "onsen": { double d = 0; for (int i = 10 + rnd.Next(4); i > 0; i--) { Leaf(d, Odds(.35)); d += Rn(.3, 1.1); } break; }
            case "inari": Wedding(); break;
        }
    }
    void After(double sec, Action a) { double u = 0; specials.Add((dt, b, f) => { u += dt; if (u < sec) return true; a(); return false; }); }
    void Big(double wait, double z) {
        bool near = z > .62, mid = !near && z > .25; double R = near ? Rn(24, 38) : mid ? Rn(13, 20) : Rn(7, 11), fall = near ? Rn(40, 55) : mid ? Rn(30, 40) : Rn(22, 30), k = near ? 1.3 : mid ? .8 : .45, vr = Rn(-.35, .35), top = near ? .9 : mid ? .8 : .6, x = Rn(.04, .96) * W, y = -R * 2, u = -wait, rot = Rn(0, 1); var s = CrystalOf(rnd.Next(3));
        specials.Add((dt, b, f) => { u += dt; if (u < 0) return true; y += fall * dt; x += Wind(x, y) * k * dt; rot += vr * dt; if (y > H + R * 2) return false; Turn(near ? f : b, s, Math.Min(1, u) * top, x, y, R * 1.06, R * 1.06, rot); return true; });
    }
    void Leaf(double wait, bool far) {   // a maple leaf drifts down, lands on the water, and floats a while, leaving rings
        double x = Rn(.04, .96) * W, y = -30, land = Rn(.3, .92) * H, s = far ? Rn(.55, .8) : Rn(.95, 1.45), drift = Rn(-14, 14), stay = Rn(5, 8), fall = far ? Rn(45, 60) : Rn(68, 92), ph = Rn(0, 6.3), u = -wait, rot = Rn(0, 6), lt = 0, ring = 0; bool down = false; var im = MapleOf(rnd.Next(5));
        specials.Add((dt, b, f) => { u += dt; if (u < 0) return true; if (!down) { y += fall * dt; x += Sin(u * 1.6 + ph) * 40 * dt; rot += Sin(u * 1.3 + ph) * 1.2 * dt; if (y >= land) { down = true; Drop(x, y, !far, 0, !far); } } else { lt += dt; x += drift * dt; y += Sin(u * .8 + ph) * 2 * dt; rot += .08 * dt; ring += dt; if (ring > 2.6) { ring = 0; Drop(x, y, false, 0, !far); } } double a = down ? Math.Max(0, Math.Min(1, 1 - (lt - stay) / 2.5)) : Math.Min(1, u * 2); if (down && a <= 0) return false; Turn(far ? b : f, im, a * (far ? .75 : 1), x, y, 17 * s, 17 * s, rot); return true; });
    }
    void Wedding() {   // 狐の嫁入り: far off, a line of foxfires crosses the room, bobbing as they go
        int dir = Odds(.5) ? 1 : -1; double y0 = Rn(.3, .6) * H, u = 0; const int n = 13; var ph = new double[n]; var r = new double[n]; for (int i = 0; i < n; i++) { ph[i] = Rn(0, 6.3); r[i] = Rn(2.6, 3.6); }
        specials.Add((dt, b, f) => { u += dt; double lead = u * 55; if (lead - n * 46 > W + 80) return false; for (int i = 0; i < n; i++) { double d = lead - i * 46; if (d < 0) continue; double x = dir > 0 ? d - 30 : W + 30 - d; if (x < -40 || x > W + 40) continue; double fl = .8 + .2 * Sin(u * 9 + ph[i] * 4); Put(f, FoxOf(Fox[i % 3]), .75 * fl * Math.Min(1, u / 2), x, y0 + Sin(u * 1.6 + ph[i]) * 4 + Sin(x * .004) * 18, r[i] * 4.4 * fl); } return true; });
    }

    // ================= bursts: a tick gets its moment, in the room's own weather =================
    P Bit(string what) {
        var acc = T.Of(T.Room, T.Tone, 8); var core = T.Mix(acc, K("#fffaeb"), .55); var p = new P { Drag = 2.4, Life = Rn(.9, 1.4), S1 = .35, Ph = Rn(0, 6.3), A = 1, Rot = Rn(0, 6.3) };
        if (what == "streak") { p.Shape = 9; p.R = Rn(11, 27); p.Drag = 5.5; p.Life = Rn(.38, .62); p.S1 = .25; p.Col = core; return p; } if (what == "star") { p.R = Rn(9, 18); p.Img = Cross(core); p.Drag = 3.2; p.G = 50; p.Vr = Rn(-3, 3); p.Life = Rn(.8, 1.3); p.S1 = 1; p.Shape = 8; return p; }
        switch (T.Room) {
            case "teahouse": bool sh = Odds(.4); p.R = sh ? Rn(2, 4.5) : Rn(3, 7); p.Img = sh ? Chip("e" + rnd.Next(5) + "0", Heat[1], 3, 1) : Round("bem", 32, 0.0, Rgb(1, 255, 244, 214), .3, Rgb(.95, 255, 176, 80), 1.0, Rgb(0, 230, 110, 40)); p.G = -110; p.Life = Rn(1.2, 2.2); p.Vr = Rn(-6, 6); break;
            case "fuji": p.Var = rnd.Next(4); p.Img = Glow("dk" + p.Var, Dusk[p.Var], .4, .5); p.R = Rn(6, 14); p.G = -60; p.Life = Rn(1.4, 2.4); p.S1 = .7; break;
            case "hanami": p.Img = PetalOf(Any(Sakura)); p.R = Rn(6, 11); p.G = 150; p.Drag = 2.9; p.Vr = Rn(-7, 7); p.Flip = Rn(5, 11); p.Life = Rn(1.9, 2.9); p.S1 = .95; break;
            case "ramune": p.Img = BubbleOf(); p.R = Rn(3, 13); p.G = -320; p.Life = Rn(1.2, 2.3); p.S0 = .5; p.S1 = 1.05; break; case "indigo": p.Img = Odds(.3) ? CrystalOf(rnd.Next(3)) : Glow("fs", Snow, .4, .6); p.R = Rn(3, 8); p.G = 70; p.Vr = Rn(-2, 2); p.Life = Rn(1.6, 2.8); p.S1 = .85; break;
            case "rokushou": int i = rnd.Next(3); p.Img = Odds(.6) ? Chip("c" + i + "0", Cu[i], 5, .8) : Chip("v" + i + "0", Patina[i], 5, .8); p.R = Rn(4, 8); p.G = 300; p.Vr = Rn(-10, 10); p.Flip = Rn(7, 15); p.Life = Rn(1.6, 2.6); p.S1 = .9; break;
            case "naraku": int j = rnd.Next(4); p.Img = Odds(.2) ? Foil(rnd.Next(4), true) : Chip("f" + j + "0", Fleck[j], 4, .72); p.R = Rn(3, 6); p.G = 300; p.Vr = Rn(-10, 10); p.Flip = Rn(7, 15); p.Drag = 1.8; p.S1 = .9; break; case "inari": p.Img = FoxOf(Any(Fox)); p.R = Rn(8, 18); p.G = -140; p.Life = Rn(1.5, 2.6); p.S1 = .5; break;
            case "onsen": bool puff = Odds(.3); p.Img = puff ? Round("st", 48, 0.0, Rgb(1, 214, 240, 226), .45, Rgb(.4, 190, 228, 208), 1.0, Rgb(0, 180, 220, 200)) : Glow("wd", K("#c4eedc"), .6, .8); p.R = puff ? Rn(16, 30) : Rn(3, 6); p.G = puff ? -70 : 980; p.Drag = puff ? 3.4 : 1.4; p.A = puff ? .5 : 1; p.S0 = puff ? .4 : 1; p.S1 = puff ? 2.2 : .8; break;
            default: p.Img = Round("s" + acc, 32, 0.0, Colors.White, .3, core, 1.0, T.Fade(acc, 0)); p.R = Rn(3, 8); p.G = 260; p.Drag = 1.8; break;
        } return p;
    }
    bool Spark(P p, double dt, DrawingContext c) {
        if (p.Delay > 0) { p.Delay -= dt; return true; } p.Age += dt; double u = p.Age / p.Life; if (u >= 1) return false; double k = Math.Exp(-p.Drag * dt); p.Vx *= k; p.Vy = p.Vy * k + p.G * dt; p.X += p.Vx * dt; p.Y += p.Vy * dt; p.Rot += p.Vr * dt; double a = p.A * (u < .06 ? u / .06 : u > .6 ? 1 - (u - .6) / .4 : 1), s = p.S0 + (p.S1 - p.S0) * u; if (p.Shape == 8) s *= Sin(u * Math.PI) * 1.3;
        if (p.Shape == 9) { double sp = Math.Max(1, Math.Sqrt(p.Vx * p.Vx + p.Vy * p.Vy)), L = p.R * Math.Min(1.6, .25 + sp / 700) * 2 * s; var pen = new Pen(Ink(p.Col, a), 2.6 * s + .6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; pen.Freeze(); c.DrawLine(pen, new Point(p.X, p.Y), new Point(p.X - p.Vx / sp * L, p.Y - p.Vy / sp * L)); return true; }
        if (p.Img != null) Turn(c, p.Img, a, p.X, p.Y, p.R * s, p.R * s * (p.Flip > 0 ? Math.Max(.1, Math.Abs(Math.Cos(p.Age * p.Flip + p.Ph))) : 1), p.Rot); return true;
    }
    public void Burst(Point at, int n, double speed) {
        if (!T.Motion || !T.Cheer) return; if (Soft) n /= 2; if (!Full) n = n * 6 / 10; for (int i = 0; i < n * 3 / 2 && bs.Count < 320; i++) { string w = i % 6 == 4 ? "streak" : i % 6 == 5 ? "star" : ""; var p = Bit(w); double an = Rn(0, 6.283), sp = Rn(.4, 1) * speed * (w == "streak" ? 2.8 : 1.25); p.X = at.X + Rn(-5, 5); p.Y = at.Y + Rn(-5, 5); p.Vx = Math.Cos(an) * sp; p.Vy = Math.Sin(an) * sp; bs.Add(p); } if (running) Run(true); else bs.Clear();
    }
    // The Gate opened: the room's weather comes through the whole window, up from the floor or down from the top.
    public void Rain(int n) {
        if (!T.Motion || !T.Cheer || W < 10) return; if (Soft) n /= 2; if (!Full) n = n * 6 / 10; bool up = Array.IndexOf(new[] { "teahouse", "onsen", "ramune", "inari", "fuji" }, T.Room) >= 0;
        for (int i = 0; i < n && bs.Count < 420; i++) { var p = Bit(T.Room == "hoshizora" && i % 3 == 0 ? "star" : ""); p.X = Rn(0, W); p.Delay = Rn(0, 3); p.Drag = up ? 1 : .9; p.S0 = 1; p.S1 = .9; if (up) { p.Y = H + 20; p.Vx = Rn(-40, 40); p.Vy = -Rn(380, 760); p.G = -170; p.Life = Rn(2.4, 3.6); } else { p.Y = -20; p.Vx = Rn(-50, 50); p.Vy = Rn(60, 200); p.G = 150; p.Life = Rn(2.6, 4); } bs.Add(p); }
        if (Full && kind != "") Rare(); if (running) Run(true); else bs.Clear();
    }
}
