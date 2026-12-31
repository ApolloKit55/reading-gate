// Reading Gate: the window. One frame, and a page inside it at a time.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;

public abstract class Page {
    public Win W; public Jo S { get { return W.S; } } public Engine E { get { return W.E; } }
    public abstract string Sig();                  // what the page is drawn from: when it changes, the page is drawn again
    public abstract UIElement Build();
    public virtual void Live() { } public virtual void Opened() { } public virtual void Returned() { } public virtual void Closed() { }
    public void Send(string cmd, params object[] kv) { var c = new Jo().Set("cmd", cmd); for (int i = 0; i + 1 < kv.Length; i += 2) c[(string)kv[i]] = kv[i + 1]; E.Send(c); }
    public void Again() { W.Redraw(); }
}

public class Win : Window {
    public readonly Engine E; public Jo S { get { return E.State; } }
    readonly Grid root = new Grid(), stage = new Grid(), over = new Grid(), crown; readonly Weather wx = new Weather(); readonly ScaleTransform scale = new ScaleTransform(1, 1); readonly StackPanel nav = new StackPanel { Orientation = Orientation.Horizontal }; readonly Grid topBar; readonly StackPanel buttons; readonly Border face = new Border(), lamp = new Border();
    readonly Dictionary<string, Page> pages = new Dictionary<string, Page>(); public string View = ""; string sig = "", navSig = ""; Page page; readonly DispatcherTimer tick; public bool Real; int queued; string want = "", drawn = ""; bool full, waiting; Grid strip; DateTime typedAt = DateTime.MinValue; public double Zoom { get { return scale.ScaleX; } }
    public Win(Engine e) {
        E = e; Title = "Reading Gate"; Width = 1000; Height = 640; MinWidth = 480; MinHeight = 360; Background = T.B("page"); FontFamily = T.Font; FontSize = Ui.Body; UseLayoutRounding = true; WindowStartupLocation = WindowStartupLocation.Manual; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        try { string ico = System.IO.Path.Combine(Gate.Prog, "gate.ico"); if (File.Exists(ico)) Icon = BitmapFrame.Create(new Uri(ico)); } catch { }
        DayView.Reset(); AutomationName("Reading Gate"); foreach (var p in new[] { Pg("morning", new MorningPage()), Pg("closed", new ClosedPage()), Pg("bed", new BedPage()), Pg("today", new TodayPage()), Pg("projects", new ProjectsPage()), Pg("achievements", new AchPage()), Pg("options", new OptionsPage()), Pg("reports", new ReportsPage()), Pg("checkin", new CheckinPage()), Pg("grammar", new GrammarPage()), Pg("rough", new RoughPage()), Pg("welcome", new WelcomePage()) }) pages[p.Key] = p.Value;
        // ---- the backdrop: the room's color, its light, and its weather ----
        var back = new Grid { IsHitTestVisible = false }; back.Children.Add(face); back.Children.Add(lamp); root.Children.Add(back); root.Children.Add(wx.Back);
        var name = new TextBlock { Text = "Reading Gate", FontSize = 18, Foreground = T.B("acc"), FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.NoWrap }; topBar = Ui.Cols("auto * auto", name, null, nav); topBar.Margin = new Thickness(46, 6, 46, 0); topBar.Background = Brushes.Transparent; name.VerticalAlignment = VerticalAlignment.Center;
        // The window's own buttons sit in a strip of their own along the top, always in sight.
        buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; foreach (var b in new[] { "min", "full", "close" }) { string k = b; var bt = new Btn(Glyph(k), null, k == "close" ? "red" : "hover", null, 0, new Thickness(0)) { Width = 54, Height = 34, Focusable = false }; bt.Click += () => { if (k == "min") WindowState = WindowState.Minimized; else if (k == "full") SetFull(!full); else HideAway(); }; System.Windows.Automation.AutomationProperties.SetName(bt, k == "min" ? "Minimize" : k == "full" ? "Full screen" : "Close"); bt.ToolTip = k == "min" ? "Minimize" : k == "full" ? "Full screen, or a window with the taskbar in sight (F11)" : "Close"; buttons.Children.Add(bt); }
        strip = new Grid { Height = 34, Background = Brushes.Transparent }; strip.Children.Add(buttons);
        // The tabs sit over the weather, so nothing ever drifts across them. The page leaves room for them underneath.
        crown = Ui.Rows("auto auto", strip, topBar); crown.VerticalAlignment = VerticalAlignment.Top; crown.LayoutTransform = scale; var under = new Border(); crown.SizeChanged += (s, a) => under.Height = crown.ActualHeight;
        var body = Ui.Rows("auto *", under, stage); body.LayoutTransform = scale; root.Children.Add(body); root.Children.Add(wx.Front); root.Children.Add(crown); over.LayoutTransform = scale; over.Visibility = Visibility.Collapsed; root.Children.Add(over);
        Content = root; full = Store.On("full", true); Shape(); Light(); T.Changed += Light; SizeChanged += (s, a) => Fit(); StateChanged += (s, a) => { if (WindowState == WindowState.Maximized) { WindowState = WindowState.Normal; SetFull(true); } Fit(); Weathering(); if (WindowState != WindowState.Minimized) Refresh(); };
        SourceInitialized += (s, a) => { Place(); var src = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle); if (src != null) src.AddHook(Hook); };
        topBar.MouseLeftButtonDown += Grab; back.MouseLeftButtonDown += Grab; strip.MouseLeftButtonDown += Grab;
        Activated += (s, a) => { Weathering(); E.Look(); if (page != null) page.Returned(); }; Deactivated += (s, a) => Weathering(); IsVisibleChanged += (s, a) => { E.WindowOpen = IsVisible; Weathering(); }; Closing += (s, a) => { if (!Real) { a.Cancel = true; HideAway(); } };
        PreviewKeyDown += (s, a) => { if (a.Key == Key.Escape) { a.Handled = true; if (!DateBox.Shut()) Back(); } else if (a.Key == Key.F11) { a.Handled = true; SetFull(!full); } else typedAt = DateTime.Now; }; tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; tick.Tick += (s, a) => { if (IsVisible && WindowState != WindowState.Minimized && page != null) { if (waiting) Refresh(); page.Live(); } };
        E.Changed += OnState; Nt.D = Dispatcher; Nt.Changed = () => Refresh();
    }
    void AutomationName(string n) { System.Windows.Automation.AutomationProperties.SetName(this, n); }
    KeyValuePair<string, Page> Pg(string k, Page p) { p.W = this; return new KeyValuePair<string, Page>(k, p); }
    void OnState() { if (System.Threading.Interlocked.Exchange(ref queued, 1) == 0) Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { queued = 0; if (IsVisible) Refresh(); })); }

    // ---- frame ----
    // Full screen covers everything, the taskbar included. The window fills what's left, so the taskbar stays in sight. It only
    // gets smaller when its edges are dragged, and it keeps that size (window.json's "box") until the button is pressed.
    bool sizing; bool Boxed { get { return Store.All.A("box").Count == 4; } } [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; } [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int Size; public RECT All, Work; public int Flags; }
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, int flags); [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i); [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags); [DllImport("user32.dll")] static extern IntPtr MonitorFromRect(ref RECT r, int flags); [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    static UIElement Glyph(string k) { return new System.Windows.Shapes.Path { Data = Geometry.Parse(k == "min" ? "M0 6H12" : k == "full" ? "M0 4V0H4 M8 0H12V4 M12 8V12H8 M4 12H0V8" : "M0 0 12 12 M12 0 0 12"), Stroke = T.B("tx"), StrokeThickness = 1.8, Width = 13, Height = 13, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; }
    public void Frame() { Shape(); Place(); }
    void SetFull(bool on) { if (WindowState != WindowState.Normal) WindowState = WindowState.Normal; full = on; Store.All.Remove("box"); Store.Set("full", on); Shape(); Place(); }
    void Shape() {
        if (full) { WindowChrome.SetWindowChrome(this, null); WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.CanMinimize; }
        else { WindowStyle = WindowStyle.SingleBorderWindow; ResizeMode = ResizeMode.CanResize; WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 0, GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(0), ResizeBorderThickness = new Thickness(6), UseAeroCaptionButtons = false }); }
    }
    void Place() {
        var h = new WindowInteropHelper(this).Handle; if (h == IntPtr.Zero) return; var m = new MONITORINFO { Size = Marshal.SizeOf(typeof(MONITORINFO)) }; if (!GetMonitorInfo(MonitorFromWindow(h, 2), ref m)) return;
        if (full) { Put(h, m.All); Fit(); return; } if (!Boxed) { Put(h, m.Work); Fit(); return; }
        // A dragged size comes back where it was, or as near as this screen has room for.
        var b = Store.All.A("box"); var r = new RECT { L = (int)J.Num(b[0]), T = (int)J.Num(b[1]), R = (int)J.Num(b[2]), B = (int)J.Num(b[3]) }; if (!GetMonitorInfo(MonitorFromRect(ref r, 2), ref m)) return; var k = m.Work;
        int w = Math.Min(r.R - r.L, k.R - k.L), t = Math.Min(r.B - r.T, k.B - k.T); r.L = Math.Max(k.L, Math.Min(r.L, k.R - w)); r.T = Math.Max(k.T, Math.Min(r.T, k.B - t)); r.R = r.L + w; r.B = r.T + t; Put(h, r); Fit();
    }
    static void Put(IntPtr h, RECT r) { SetWindowPos(h, IntPtr.Zero, r.L, r.T, r.R - r.L, r.B - r.T, 0x4 | 0x10 | 0x20); }
    IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool done) {
        if (msg == 0x7E || (msg == 0x1A && w.ToInt64() == 0x2F)) Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Place));   // the screen changed size, or the taskbar moved
        else if (msg == 0x214) sizing = true;
        else if (msg == 0x232 && !full) { RECT r; if ((sizing || Boxed) && GetWindowRect(h, out r)) Store.Set("box", new List<object> { r.L, r.T, r.R, r.B }); else Place(); sizing = false; } return IntPtr.Zero;   // let go of an edge, or of the window
    }
    void Grab(object s, MouseButtonEventArgs a) { if (a.ClickCount == 2) { SetFull(!full); return; } if (!full && Boxed) try { DragMove(); } catch { } }   // at full size there's nowhere to drag it to
    void Fit() {   // everything scales with the window, then by the text size picked in Look
        double w = ActualWidth, h = ActualHeight; if (w < 100) return; double f = Math.Max(0.6, Math.Min(1.75, Math.Min(w / 1260, h / 800))) * T.Size; scale.ScaleX = scale.ScaleY = Ui.Scale = f; over.Margin = new Thickness(0, 34 * f, 0, 0);   // a panel never covers the window's own buttons
    }
    void Light() {
        // Drawn once as a picture, with a grain too fine to see, so the slow shading has no rings in it.
        Color page = T.B("page").Color, deep = T.B("deep").Color, up = T.Sky(2); bool dk = T.Tone == "dark"; Color hot = T.Mix(page, T.Sky(0), dk ? 0.2 : 0.12), mid = T.Mix(page, T.Sky(1), T.HasSky ? (dk ? 0.13 : 0.08) : dk ? 0.09 : 0.05); const int w = 960, h = 600; var px = new byte[w * h * 4]; var rnd = new Random(7); int i = 0;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { double dx = (x / (double)w - 0.5) / 0.85, dy = (y / (double)h - 0.64) / 0.95, d = Math.Min(1, Math.Sqrt(dx * dx + dy * dy)), g = rnd.NextDouble() - 0.5, u; Color p, q; if (d < 0.5) { p = hot; q = mid; u = d * 2; } else { p = mid; q = deep; u = d * 2 - 1; } u = u * u * (3 - 2 * u) * 0.5 + u * 0.5; px[i++] = Bt(p.B + (q.B - p.B) * u + g); px[i++] = Bt(p.G + (q.G - p.G) * u + g); px[i++] = Bt(p.R + (q.R - p.R) * u + g); px[i++] = 255; }
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, px, w * 4); bmp.Freeze(); face.Background = new ImageBrush(bmp) { Stretch = Stretch.Fill }; 
        // The lamp: the same light again, from above, on a layer of its own, so it can breathe and flicker without anything being drawn again.
        if (T.Air != "more" || !dk) lamp.Background = null; else {
            Color core = T.Mix(up, Color.FromRgb(255, 250, 235), 0.55); i = 0; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { double dx = (x / (double)w - 0.58) * 1.7, dy = y / (double)h + 0.04, d = Math.Sqrt(dx * dx + dy * dy), a = 0.115 * Soft(d / 0.95) + 0.07 * Soft(d / 0.65), b = 0.06 * Soft(d / 0.42), g = (a + b) * 255 > 0.4 ? rnd.NextDouble() - 0.5 : 0; px[i++] = Bt(up.B * a + core.B * b + g); px[i++] = Bt(up.G * a + core.G * b + g); px[i++] = Bt(up.R * a + core.R * b + g); px[i] = Bt((a + b) * 255 + 0.5); for (int q = 1; q < 4; q++) if (px[i - q] > px[i]) px[i] = px[i - q]; i++; }
            var lit = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, w * 4); lit.Freeze(); lamp.Background = new ImageBrush(lit) { Stretch = Stretch.Fill };
        }
        wx.Room(T.Motion ? T.Room : "", T.Air); Weathering();
    }
    static double Soft(double d) { if (d >= 1) return 0; d = 1 - d; return d * d * (3 - 2 * d); }
    // A fire flickers. Any other light only breathes.
    bool lampOn; string lampFor = "";
    void Flicker(bool on) {
        on = on && lamp.Background != null; if (on == lampOn && lampFor == T.Room) return; lampOn = on; lampFor = T.Room; if (!on) { lamp.BeginAnimation(UIElement.OpacityProperty, null); lamp.Opacity = 0.85; return; } bool fire = Array.IndexOf(new[] { "teahouse", "indigo", "inari" }, T.Room) >= 0;
        var v = fire ? new[] { .74, .94, .82, 1, .78, .92, .72, .97, .84, 1, .88, .76, .95, .74 } : new[] { .78, 1, .78 }; var k = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(fire ? 5.6 : 9), RepeatBehavior = RepeatBehavior.Forever }; for (int i = 0; i < v.Length; i++) k.KeyFrames.Add(new SplineDoubleKeyFrame(v[i], KeyTime.FromPercent(i / (double)(v.Length - 1)), new KeySpline(.4, 0, .6, 1))); Timeline.SetDesiredFrameRate(k, 15); lamp.BeginAnimation(UIElement.OpacityProperty, k);
    }
    static byte Bt(double v) { return (byte)Math.Max(0, Math.Min(255, Math.Round(v))); }
    void Weathering() { if (tick == null) return; bool on = T.Motion && IsVisible && IsActive && WindowState != WindowState.Minimized; wx.Run(on); Flicker(on); if (on || (IsVisible && WindowState != WindowState.Minimized)) tick.Start(); else tick.Stop(); }
    public void Burst(FrameworkElement at, int n = 40, double speed = 420) { try { var p = at.TransformToAncestor(root).Transform(new Point(at.ActualWidth / 2, at.ActualHeight / 2)); wx.Burst(p, n, speed); } catch { } }
    public Weather Weathers { get { return wx; } }
    public void Grand() { wx.Rain(90); }
    public bool Seen { get { return IsVisible && IsActive && WindowState != WindowState.Minimized; } }

    // ---- which page ----
    string Fits(string v) { if (S != null && S.B("welcome")) return "welcome"; if (v == "welcome") v = ""; if (S != null && Press.Auto(S) && Array.IndexOf(new[] { "morning", "closed", "bed", "rough" }, v) >= 0) v = "today"; bool closed = S != null && S.B("closed"); if (closed && (v == "today" || v == "bed" || v == "closed" || v == "morning" || v == "rough" || v == "")) return S.B("wakeReady") ? "morning" : "closed"; if (!closed && (v == "closed" || v == "morning" || v == "")) return "today"; return v; }
    public void Go(string v) { want = v; if (S == null) return; v = Fits(v); if (v == "today" && S.B("trip") && !((RoughPage)pages["rough"]).Waved) v = "rough"; if (v != View) { if (View == "morning" && v == "today") DayView.Reset(); if (page != null) page.Closed(); if (Paneled) { over.Visibility = Visibility.Collapsed; over.Children.Clear(); onClose = null; } bool screens = Array.IndexOf(new[] { "morning", "closed", "bed", "rough", "welcome", "" }, View) >= 0 || Array.IndexOf(new[] { "morning", "closed", "bed", "rough", "welcome" }, v) >= 0; View = v; page = pages[v]; sig = ""; page.Opened(); Refresh(); Ui.FadeIn(stage, screens ? 0.45 : 0.16); } else Refresh(); }
    public void Options(string section) { ((OptionsPage)pages["options"]).Section = section; if (View == "options") Redraw(); else Go("options"); }
    public void Refresh() {
        if (S == null) return; string v = Fits(View == "" ? want : View); if (v != View) { Go(v); return; } if (page == null) return; Nt.S = S; Nt.Refresh();
        string s = page.Sig(); bool again = drawn == View && stage.Children.Count > 0;
        // Not while text is being selected or typed: it's drawn as soon as that stops.
        if (s != sig && sig != "" && again && (Txt.Busy || ((DateTime.Now - typedAt).TotalSeconds < 3 && Keyboard.FocusedElement is TextBox && !Paneled))) { waiting = true; return; }
        waiting = false; if (s != sig) { sig = s; var was = again ? new Place0(stage) : null; drawn = View; stage.Children.Clear(); try { stage.Children.Add(page.Build()); } catch (Exception e) { Gate.LogOnce("page " + View, "the " + View + " page couldn't be drawn: " + e.Message + " " + Words.OneLine(e.StackTrace ?? "", 400), 60); stage.Children.Add(Ui.M(Ui.Tx("This page couldn't be drawn. The details are in data\\gate-log.txt.", 17, "dim"), 46, 60)); } if (was != null) was.Back(stage, true); } Bar(); page.Live();
    }
    public void Redraw() { sig = ""; Refresh(); }
    public void Fresh() { sig = ""; drawn = ""; Refresh(); }   // drawn again from the top
    // Where a page was before it's drawn again: how far it was scrolled, what was typed, the cursor, and the button that the keyboard was on.
    class Place0 {
        readonly string on = ""; readonly int nth, spot = -1, many;
        readonly List<double> at = new List<double>(); readonly List<TextBox> boxes = new List<TextBox>(); readonly int focus = -1, caret, len;
        public Place0(DependencyObject o) { var sv = new List<ScrollViewer>(); Walk(o, sv, boxes); foreach (var s in sv) at.Add(s.VerticalOffset); for (int i = 0; i < boxes.Count; i++) if (boxes[i].IsKeyboardFocusWithin) { focus = i; caret = boxes[i].SelectionStart; len = boxes[i].SelectionLength; }
            var b = Keyboard.FocusedElement as Btn; if (b == null || !(InputManager.Current.MostRecentInputDevice is KeyboardDevice)) return; var l = new List<Btn>(); Btns(o, l); spot = l.IndexOf(b); if (spot < 0) return; many = l.Count; on = Called(b); for (int i = 0; i < spot; i++) if (Called(l[i]) == on) nth++; }
        static void Btns(DependencyObject o, List<Btn> l) { var b = o as Btn; if (b != null) l.Add(b); for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) Btns(VisualTreeHelper.GetChild(o, i), l); }
        static string Called(Btn b) { string n = System.Windows.Automation.AutomationProperties.GetName(b); return n != "" ? n : Ui.TextIn(b); }
        // The same button again: by its words, or by its place, if they changed and nothing came or went.
        public bool Keys(UIElement o) { if (spot < 0) return false; var l = new List<Btn>(); Btns(o, l); int k = 0; Btn at = l.Find(b => Called(b) == on && k++ == nth); if (at == null && l.Count == many) at = l[spot]; return at != null && at.Focus(); }
        static void Walk(DependencyObject o, List<ScrollViewer> sv, List<TextBox> tb) { if (o is TextBox) { tb.Add((TextBox)o); return; } if (o is ScrollViewer) sv.Add((ScrollViewer)o); for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) Walk(VisualTreeHelper.GetChild(o, i), sv, tb); }
        static string Name(TextBox t) { return System.Windows.Automation.AutomationProperties.GetName(t); }
        public void Back(UIElement o, bool typed) {
            o.UpdateLayout(); var sv = new List<ScrollViewer>(); var tb = new List<TextBox>(); Walk(o, sv, tb); if (sv.Count == at.Count) for (int i = 0; i < at.Count; i++) if (at[i] > 0) sv[i].ScrollToVerticalOffset(at[i]);
            if (typed) for (int i = 0; i < boxes.Count; i++) { var b = boxes[i]; var n = i < tb.Count && Name(tb[i]) == Name(b) ? tb[i] : tb.Find(x => Name(x) == Name(b)); if (n == null) continue; if (n != b && b.Text != (string)b.GetValue(Ui.First)) n.Text = b.Text; if (i == focus) { n.Focus(); n.Select(Math.Min(caret, n.Text.Length), Math.Min(len, Math.Max(0, n.Text.Length - caret))); } } Keys(o); o.UpdateLayout();
        }
    }
    void Bar() {
        bool tabs = Array.IndexOf(new[] { "morning", "closed", "bed", "rough", "welcome" }, View) < 0; int bad = tabs ? HealthPage.Bad(S) : 0, news = tabs ? ReportsPage.News() : 0; var ach = E.Achievements; int an = ach == null ? 0 : ach.I("news"); if (ach != null && !Store.On("achSeen", false)) an = 0;
        bool newer = tabs && OptionsPage.News(); string s = View + bad + "|" + news + "|" + an + S.S("check") + newer;
        if (s == navSig) return; navSig = s; var was = new Place0(nav); nav.Children.Clear(); if (!tabs) return;
        foreach (var x in new[] { "today", "projects", "achievements", "reports", "options" }) { string k = x; bool on = k == View || (k == "today" && (View == "checkin" || View == "grammar")); var c = Ui.H(Ui.Mid(char.ToUpperInvariant(k[0]) + k.Substring(1), 15.5, on ? "ink" : "tx", true)); string tag = k == "reports" && news > 0 ? news + " new" : k == "achievements" && an > 0 ? an + " new" : ""; if (tag != "") c.Children.Add(new Border { Background = T.B(on ? "ink" : "acc"), CornerRadius = new CornerRadius(6), Padding = new Thickness(6, 1, 6, 2), Margin = new Thickness(7, 0, 0, 0), Child = Ui.Mid(tag, 15, on ? "acc" : "ink", true), VerticalAlignment = VerticalAlignment.Center }); if (k == "options" && bad > 0) c.Children.Add(new Ellipse { Width = 9, Height = 9, Fill = T.B(on ? "ink" : "red"), Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }); 
            if (k == "options" && newer) c.Children.Add(new Ellipse { Width = 13, Height = 13, Fill = T.B(on ? "ink" : "acc"), Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });   // an update's ready
            var b = new Btn(c, on ? "acc" : "tab", on ? "acc" : "tabhover", on ? "acc" : "rim", 10, new Thickness(14, 6, 14, 7)) { Margin = new Thickness(8, 0, 0, 0) }; System.Windows.Automation.AutomationProperties.SetName(b, k); b.Click += () => { var r = page as ReportsPage; if (k != View || r == null || !r.Leave()) Go(k); }; nav.Children.Add(b); }
        was.Keys(nav);
    }


    // ---- panels over the page ----
    Action onClose; Place0 opener; public object Top0;   // whose panel it is, for one that draws itself again a moment later
    public void Panel(UIElement c, double width, Action closed = null, bool away = false) { Top0 = null; var was = Paneled ? new Place0(over) : null; if (was == null) opener = new Place0(stage); onClose = closed; over.Children.Clear(); var veil = new Border { Background = T.B("veil") }; veil.MouseLeftButtonDown += (s, a) => { a.Handled = true; if (away) Shut(); };   // only panels with nothing to lose close from outside
        over.Children.Add(veil); var card = new Border { Child = c, Width = width, MaxHeight = Math.Max(300, ActualHeight / scale.ScaleY - 80), Background = T.B("card"), BorderBrush = T.B("line"), BorderThickness = new Thickness(1.4), CornerRadius = new CornerRadius(18), Padding = new Thickness(30, 26, 30, 28), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; over.Children.Add(card); over.Visibility = Visibility.Visible;
        // Tab stays inside of it, and starts from its top.
        card.Focusable = true; card.FocusVisualStyle = null; KeyboardNavigation.SetTabNavigation(card, KeyboardNavigationMode.Cycle); card.Focus(); if (was != null) was.Back(over, false); else Ui.FadeIn(over, 0.14); }
    public double PageHeight { get { return stage.ActualHeight; } }   // what a page has to itself, before the text size
    public double Room { get { return Math.Max(360, ActualHeight / scale.ScaleY - 180); } }
    public bool Paneled { get { return over.Visibility == Visibility.Visible; } }
    public void Shut() { over.Visibility = Visibility.Collapsed; over.Children.Clear(); var c = onClose; onClose = null; if (c != null) c(); Redraw(); if (!Paneled && opener != null) opener.Keys(stage); }
    // Esc closes a panel, goes back to the list of reports, or goes back to Today. It never closes the window, and never starts the day.
    void Back() { if (Paneled) { Shut(); return; } if (View == "welcome") { ((WelcomePage)page).Back(); return; } if (View == "rough") { ((RoughPage)page).Leave(); return; } if (page is ReportsPage && ((ReportsPage)page).Leave()) return; if (View != "today" && View != "morning" && View != "closed") Go("today"); }
    // Out of sight, the window gives back what it was using. Without starting with Windows, it may be the end of the whole program (App.cs).
    public void HideAway() {
        Store.Flush(); Notes.Flush(); Hide();
        if (App.Closes()) return;
        stage.Children.Clear(); sig = ""; drawn = ""; ((TodayPage)pages["today"]).Fold(); GC.Collect(); try { SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, new IntPtr(-1), new IntPtr(-1)); } catch { } }
    [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr min, IntPtr max); [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    public void Up(string v) { if (v != "") Go(v); bool back = !IsVisible; if (back) Show(); if (back && page != null) page.Opened(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); Topmost = true; Topmost = false; try { SetForegroundWindow(new WindowInteropHelper(this).Handle); } catch { } Refresh(); }

    // ---- opening things ----
    static string hoshiLnk; public static bool HasHoshi { get { return HoshiLink() != ""; } }
    static string HoshiLink() { if (hoshiLnk != null) return hoshiLnk; hoshiLnk = ""; foreach (var f in new[] { Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.CommonStartMenu, Environment.SpecialFolder.DesktopDirectory }) try { string d = Environment.GetFolderPath(f); if (d == "" || !Directory.Exists(d)) continue; foreach (var l in Directory.GetFiles(d, "*Hoshi*.lnk", f == Environment.SpecialFolder.DesktopDirectory ? SearchOption.TopDirectoryOnly : SearchOption.AllDirectories)) { hoshiLnk = l; return l; } } catch { } return ""; }
    public void OpenHoshi() { string l = HoshiLink(); if (l != "") Open(l); }   // this window stays where it is
    public static void Open(string f) { try { Process.Start(new ProcessStartInfo(f) { UseShellExecute = true }).Dispose(); } catch (Exception e) { Gate.Log("couldn't open " + f + ": " + e.Message); } }
}
