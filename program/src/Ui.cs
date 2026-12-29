// Reading Gate: what the window is made of. Colors, fonts, and the few controls everything else is built from.
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

// What the window remembers for itself: the room, text size, drafts, and what's been logged. (data\window.json)
public static class Store {
    static Jo j; static string F { get { return Gate.D("window.json"); } }
    public static Jo All { get { if (j == null) j = Gate.Load(F) ?? new Jo(); return j; } }
    public static string S(string k, string d = "") { var v = All.S(k); return v == "" ? d : v; }
    public static bool On(string k, bool d) { return All.Has(k) ? All.B(k) : d; }
    public static object G(string k) { return All.G(k); }
    public static Jo O(string k) { var o = All.O(k); if (o == null) { o = new Jo(); All[k] = o; } return o; }
    public static void Set(string k, object v) { if (v == null) All.Remove(k); else All[k] = v; Save(); }
    public static void Save() { soon.Stop(); Gate.Write(F, J.Write(All)); }
    // For typing: saved about a second after the last key, and when the computer shuts down.
    static readonly Later soon = new Later(Save); public static void Soon() { soon.Start(); } public static void Flush() { soon.Now(); }
}
public class Later {
    readonly DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; readonly Action a; public Later(Action a) { this.a = a; t.Tick += (s, e) => Now(); }
    public void Start() { t.Stop(); t.Start(); } public void Stop() { t.Stop(); } public void Now() { if (!t.IsEnabled) return; t.Stop(); a(); }
}
// Your own notes on books and games, kept by title, so they follow it from Waiting to finished. (data\notes.json)
public static class Notes {
    static Jo j; static string F { get { return Gate.D("notes.json"); } } static Jo All { get { if (j == null) j = Gate.Load(F) ?? new Jo(); return j; } }
    static readonly Later soon = new Later(() => Gate.Write(F, J.Write(All))); public static void Flush() { soon.Now(); }
    public static string Of(string key) { return All.S(key); }
    public static void Set(string key, string text) { if (text.Trim() == "") All.Remove(key); else All[key] = text; soon.Start(); }
}

public static class T {
    public static readonly string[][] Rooms = { new[] { "inari", "Onibi" }, new[] { "hanami", "Hanami" }, new[] { "teahouse", "Chaya" }, new[] { "onsen", "Onsen" }, new[] { "rokushou", "Rokushou" }, new[] { "ramune", "Ramune" }, new[] { "hoshizora", "Hoshizora" }, new[] { "indigo", "Tomoshibi" }, new[] { "fuji", "Tasogare" }, new[] { "naraku", "Naraku" } };
    // page, deep, card, card2, card3, line, text, dim, accent, ink (text on accent), green, red, then the reading kinds: VN, eyes-only, and with audio
    static readonly Dictionary<string, string> Pal = new Dictionary<string, string> {
        { "teahouse-dark", "#2a1d17 #1d1410 #2f221b #2a1e18 #3a2a21 #4a372c #f1dfc4 #b59c84 #d3a17c #251a15 #8dbf8b #c8553d #e19654 #f1dfc4 #b06f9f" },
        { "teahouse-light", "#f3e6d3 #e4d0b6 #fbf4e9 #f7ecdd #ecdcc4 #d5bc9c #2d1f19 #6b5040 #8f5b34 #fbf4e9 #4e6b2e #a8402a #9faa55 #8f5b34 #cc87bd" },
        { "onsen-dark", "#001b15 #000b07 #00251d #012d23 #07352b #286853 #f1f6ef #b9cbc2 #f0d67a #000b07 #acdc85 #f5917f #86b8ec #f0d67a #86d8b5" },
        { "onsen-light", "#e4fbe7 #c6ebcc #f7fff8 #ebfeee #daf5de #badbbf #0a2010 #436148 #2f7434 #ffffff #346d26 #ac3031 #3a75bf #3b8841 #8a6400" },
        { "ramune-dark", "#001c23 #001017 #00252c #012b32 #04343c #194a53 #eff5f7 #b3c9cf #f5a6c4 #001017 #a3d98f #ff9a8a #6ad6df #f5a6c4 #e6d583" },
        { "ramune-light", "#dafaff #b5eaf5 #f3ffff #e3fdff #cef5fd #aadbe5 #001f26 #326069 #9f3867 #ffffff #346d26 #ac3031 #007f86 #9f3867 #8a6400" },
        { "indigo-dark", "#091339 #03062b #101c42 #162249 #1c2a57 #2e3f72 #f0f3fc #bac1d2 #e69351 #091339 #99d079 #f08a97 #3aa7dd #d68549 #c584c3" },
        { "indigo-light", "#e9f3ff #d0dfff #f9fdff #f0f8ff #e1edff #c2d1f4 #12192e #4b5776 #b55000 #ffffff #346d26 #ac3031 #007eb5 #ad5c15 #a5538c" },
        { "fuji-dark", "#1f1e2e #11101e #272639 #2e2c42 #36344b #593551 #f3e9ee #c9b8d0 #d9ad9b #11101e #a3c98d #f18f9b #55888b #d9ad9b #c275bc" },
        { "fuji-light", "#fdf2f8 #f0dce9 #fffbfd #fdf4f9 #f5e4ee #dfc4d5 #2a2338 #5e5270 #8b5426 #ffffff #346d26 #ac3031 #38777b #8b5426 #a34f9e" },
        { "hanami-dark", "#1c1817 #121010 #452827 #4d2d2c #573432 #7d4c48 #fff0ea #e8c2b6 #ffb391 #3b2121 #a9d690 #ff8fa3 #85cfd8 #ffb391 #beb4f1" },
        { "hanami-light", "#fdeee8 #f5d6cb #fffaf7 #fdf2ee #f8e2da #e8c3b6 #3a1a14 #74453a #a84a33 #ffffff #2f6a3a #a8173e #1f7f6a #a84a33 #3f6fae" },
        { "naraku-dark", "#0f0f10 #070708 #17171a #1c1c1f #242427 #3a3a3f #f2f2f3 #b3b3b8 #d0d1d3 #0f0f10 #a9c99c #ef8f8f #86b0d5 #d0d0d4 #c59ac7" },
        { "naraku-light", "#f1f1f1 #dedede #ffffff #f8f8f8 #ebebeb #cbcbcb #111112 #545457 #1d1d20 #ffffff #346d26 #ac3031 #3f6a96 #2b2b2e #7a5698" },
        { "inari-dark", "#2a0c0e #170304 #331416 #3b1a1c #462123 #355468 #f6ece8 #d3b9b4 #87cff0 #170304 #a3c98d #f593a6 #c4a0df #87cff0 #eca667" },
        { "inari-light", "#fbeae8 #f1d3d0 #fff8f7 #fdf1ef #f6dfdc #dcc0c4 #2a0c0e #6b3f40 #1a609c #ffffff #346d26 #a1124a #7d4fa3 #1a609c #96540a" },
        { "rokushou-dark", "#0c2421 #061614 #112d29 #15332e #1b3c37 #2d5d55 #eaf6f2 #a9cbc3 #e49867 #0c2421 #a8dc96 #f595aa #80c8ee #e49867 #d9a0e0" },
        { "rokushou-light", "#e4f3ef #c9e4dd #f8fffd #eefaf6 #dcefea #b4d6cd #0c231f #3f625b #a2501f #ffffff #346d26 #ac3031 #1f74a3 #a2501f #8a4f9e" },
        { "hoshizora-dark", "#030a1c #01050e #07122a #0a1733 #0e1d3d #1b3058 #eef3ff #aab8d4 #9cc8ff #030a1c #a3d98f #ff9e9e #e0cd91 #9cc8ff #d9a5e5" },
        { "hoshizora-light", "#e6efff #cbdcfb #fafcff #f0f5ff #dee8fc #b9cdf0 #08163d #3e5280 #1550b0 #ffffff #346d26 #ac3031 #00749a #1550b0 #8a4fb0" }
    };
    static readonly string[] Names = { "page", "deep", "card", "card2", "card3", "line", "tx", "dim", "acc", "ink", "green", "red", "vn", "eyes", "audio" };
    // The boss's HP in each dark room: full, then at half, and at a quarter left. Most get lighter. Hoshizora and Naraku start bright, so theirs goes out.
    // It's the widest patch of color on the page, so it stays soft: a chroma of 0.125 at the most (OKLCH), and no lighter than 0.84.
    static readonly Dictionary<string, string> Hp = new Dictionary<string, string> {
        { "inari", "#4a8fc7 #63b3d8 #a0dae0" }, { "hanami", "#d3839b #de9eaf #e6bac3" }, { "teahouse", "#b85e49 #c8884e #ceac60" }, { "onsen", "#dfb95c #dfc679 #d7cb97" }, { "rokushou", "#b56f47 #cc8e65 #dfb491" },
        { "ramune", "#d0799c #e69494 #e6c183" }, { "hoshizora", "#c0cbe3 #97add8 #6c8cc9" }, { "indigo", "#ce8041 #dca158 #ddc085" }, { "fuji", "#b56faf #d48490 #dcac88" }, { "naraku", "#b4b4b7 #919197 #74747a" } };
    // The light behind the page is the room's accent, unless the room is here: the low glow, the sky around it, and the light from above.
    static readonly Dictionary<string, string> Skies = new Dictionary<string, string> { { "fuji", "#c29875 #c275bc #a990c6" }, { "ramune", "#e28dae #41b0bc #6ad6df" }, { "inari", "#d17652 #a8545d #64b6df" }, { "onsen", "#63b098 #54a296 #d9e9e4" } };
    public static bool HasSky { get { return Skies.ContainsKey(Room); } } public static Color Sky(int i) { string p; return Skies.TryGetValue(Room, out p) ? Hex(p.Split(' ')[i]) : Of(Room, Tone, 8); }
    static Color Blood(int part) { string p; return Tone == "dark" && Hp.TryGetValue(Room, out p) ? Hex(p.Split(' ')[part]) : Room == "teahouse" ? Hex("#c8553d") : Of(Room, Tone, 11); }
    public static string HpAt(double left) { return left <= 0.25 ? "blood3" : left <= 0.5 ? "blood2" : "blood"; }   // the color for how much of it is left
    static readonly Dictionary<string, SolidColorBrush> brushes = new Dictionary<string, SolidColorBrush>();
    public static string Room = "teahouse", Tone = "dark"; public static double Size = 1; public static bool Motion = true, Cheer = true; public static string Air = "more";   // the weather: more, less, or off, which also stops everything else that moves by itself
    // One brush per color. Changing the room changes the brushes, and everything drawn with them follows.
    public static SolidColorBrush B(string n) { SolidColorBrush b; if (!brushes.TryGetValue(n, out b)) { b = new SolidColorBrush(C(n)); brushes[n] = b; } return b; }
    static Color Hex(string h) { return (Color)ColorConverter.ConvertFromString(h); }
    public static Color Of(string room, string tone, int i) { string p; if (!Pal.TryGetValue(room + "-" + tone, out p)) p = Pal["teahouse-dark"]; return Hex(p.Split(' ')[i]); }
    public static Color Mix(Color a, Color b, double t) { return Color.FromArgb((byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t)); }
    public static Color Fade(Color c, double a) { return Color.FromArgb((byte)(255 * a), c.R, c.G, c.B); }
    static double Lum(Color c) { Func<byte, double> l = b => { double v = b / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }; return 0.2126 * l(c.R) + 0.7152 * l(c.G) + 0.0722 * l(c.B); }
    static double Ratio(Color a, Color b) { double x = Lum(a), y = Lum(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }
    // The line around a tab: only as strong as it takes to stand out from the tab and from the room at its brightest.
    static Color Rim() { bool dk = Tone == "dark"; Color page = Of(Room, Tone, 0), hot = Mix(page, Of(Room, Tone, 8), dk ? 0.38 : 0.12), inside = Of(Room, Tone, dk ? 1 : 2), line = Of(Room, Tone, 5), tx = Of(Room, Tone, 6); for (double t = 0; t < 1; t += 0.04) { var c = Mix(line, tx, t); if (Ratio(c, hot) >= 3.2 && Ratio(c, inside) >= 3.2) return c; } return tx; }
    // The line around anything that can be clicked or typed in: 3 to 1 against the card it's on, which is what it takes to be seen.
    static Color Edge() { Color on = Of(Room, Tone, 3), line = Of(Room, Tone, 5), tx = Of(Room, Tone, 6); for (double t = 0; t < 1; t += 0.02) { var c = Mix(line, tx, t); if (Ratio(c, on) >= 3.05 && Ratio(c, Of(Room, Tone, 2)) >= 3.05) return c; } return tx; }
    static Color C(string n) {
        int i = Array.IndexOf(Names, n); if (i >= 0) return Of(Room, Tone, i); bool dk = Tone == "dark"; Color card = Of(Room, Tone, 2), tx = Of(Room, Tone, 6), acc = Of(Room, Tone, 8), wash = dk && Room == "onsen" ? Of(Room, Tone, 14) : acc;   // a wash of yellow over green turns to moss, so in Onsen it's the jade
        switch (n) {
            case "glass": return Fade(card, dk ? 0.86 : 0.9); case "glassline": return Fade(Of(Room, Tone, 5), 0.75); case "hover": return Fade(wash, 0.13); case "tab": return Fade(dk ? Of(Room, Tone, 1) : card, 0.88); case "tabhover": return Mix(dk ? Of(Room, Tone, 1) : card, wash, 0.24); case "rim": return Rim(); case "edge": return Edge(); case "well": return Fade(Of(Room, Tone, 1), dk ? 0.72 : 0.55); case "accsoft": return Fade(wash, 0.55); case "glow": return Mix(acc, dk ? Colors.White : Colors.Black, 0.35); case "blood": return Blood(0); case "blood2": return Blood(1); case "blood3": return Blood(2); case "veil": return Fade(Of(Room, Tone, 1), 0.82); case "gold": return Hex(dk ? "#e6b450" : "#8a5f00"); case "goldink": return Hex(dk ? "#1b170f" : "#ffffff");
        } return tx;
    }
    // Cards. With all of the weather on, they let a little of the room through toward their lower edge.
    static LinearGradientBrush glass; public static Brush Glass { get { if (glass == null) { glass = new LinearGradientBrush { StartPoint = new Point(0.35, 0), EndPoint = new Point(0.65, 1) }; for (int i = 0; i < 3; i++) glass.GradientStops.Add(new GradientStop()); Pane(); } return glass; } }
    static void Pane() { if (glass == null) return; bool thin = Air == "more" && Tone == "dark"; Color c = Of(Room, Tone, 2); double a = Tone == "dark" ? 0.86 : 0.9; glass.GradientStops[0] = new GradientStop(T.Fade(c, thin ? 0.9 : a), 0); glass.GradientStops[1] = new GradientStop(T.Fade(c, thin ? 0.86 : a), 0.3); glass.GradientStops[2] = new GradientStop(T.Fade(c, thin ? 0.52 : a), 1); }
    public static event Action Changed;
    public static void Load() { Room = Store.S("room", "teahouse"); if (Array.Find(Rooms, r => r[0] == Room) == null) Room = "teahouse"; Tone = "dark";
        Size = Math.Max(1, Math.Min(1.6, Store.All.Has("size") ? Store.All.N("size") : 1)); Air = Store.S("weather", Store.On("motion", true) ? "more" : "off"); if (Air != "less" && Air != "off") Air = "more"; Motion = Air != "off"; Cheer = Store.On("cheer", true); Store.All.Remove("frame"); Paint(); }
    public static void Paint() { foreach (var k in new List<string>(brushes.Keys)) { var b = brushes[k]; if (b.IsFrozen) brushes[k] = new SolidColorBrush(C(k)); else b.Color = C(k); } Pane(); if (Changed != null) Changed(); }
    public static string RoomName { get { return Array.Find(Rooms, r => r[0] == Room)[1]; } }

    public static FontFamily Font;
    public static void Fonts() {
        string d = System.IO.Path.Combine(Gate.Prog, "fonts"); const string back = "Comfortaa, BIZ UDPGothic, Yu Gothic UI, Meiryo, Segoe UI, Noto Sans CJK JP";
        try { Font = Directory.Exists(d) ? new FontFamily(new Uri(d.TrimEnd('\\') + "\\"), "./#Comfortaa, ./#BIZ UDPGothic, " + back) : new FontFamily(back); } catch { Font = new FontFamily(back); }
    }
}

// Scrolls 110 a notch, and glides there. At its end, the wheel goes to whatever it's inside of.
public class Roll : ScrollViewer {
    double to, at; bool on; TimeSpan last;
    protected override void OnMouseWheel(MouseWheelEventArgs e) {
        if (e.Handled || ScrollableHeight <= 0) return; double now = on ? to : VerticalOffset, next = Math.Max(0, Math.Min(ScrollableHeight, now - e.Delta / 120.0 * 110)); if (Math.Abs(next - now) < 0.5) return;
        e.Handled = true; to = next; if (!T.Motion) { ScrollToVerticalOffset(to); return; } if (!on) { on = true; at = VerticalOffset; last = TimeSpan.Zero; CompositionTarget.Rendering += Glide; }
    }
    void Glide(object s, EventArgs e) {
        var t = ((RenderingEventArgs)e).RenderingTime; if (t == last) return; double dt = last == TimeSpan.Zero ? 0.016 : Math.Min(0.1, (t - last).TotalSeconds); last = t; to = Math.Min(to, ScrollableHeight);
        at += (to - at) * (1 - Math.Exp(-dt * 16)); bool done = Math.Abs(to - at) < 0.7 || !IsLoaded; if (done) { at = to; on = false; CompositionTarget.Rendering -= Glide; } if (IsLoaded) ScrollToVerticalOffset(at);
    }
}

// A button that's only a rounded shape with something in it. Works with the mouse, Tab, Enter, and Space.
public class Btn : Border {
    public override UIElement Child { get { return base.Child; } set { if (value != null) value.IsHitTestVisible = false; base.Child = value; } }
    public event Action Click; bool down; public bool Quiet; string bg, hover, line; bool on = true;
    public Btn(UIElement child, string bg, string hover, string line, double radius, Thickness pad) {
        this.bg = bg; this.hover = hover; this.line = line; CornerRadius = new CornerRadius(radius); Padding = pad; Child = child; Focusable = true; Cursor = Cursors.Hand; BorderThickness = new Thickness(line == null ? 0 : 1.6); FocusVisualStyle = null; SnapsToDevicePixels = true; if (child != null) child.IsHitTestVisible = false; Look(false);
        MouseEnter += (s, e) => Look(true); MouseLeave += (s, e) => { Press(false); Look(false); }; MouseLeftButtonDown += (s, e) => { if (!on) return; Press(true); Focus(); e.Handled = true; }; MouseLeftButtonUp += (s, e) => { if (!down) return; Press(false); e.Handled = true; Go(); };
        MouseRightButtonUp += (s, e) => { e.Handled = true; Ui.CopyMenu(this, "Copy this", Ui.TextIn(this), ""); };
        KeyDown += (s, e) => { if (e.Key == Key.Enter || e.Key == Key.Space) { e.Handled = true; Go(); } }; GotKeyboardFocus += (s, e) => { if (InputManager.Current.MostRecentInputDevice is KeyboardDevice) { BorderThickness = new Thickness(2.5); BorderBrush = T.B("tx"); } }; LostKeyboardFocus += (s, e) => { BorderThickness = new Thickness(this.line == null ? 0 : 1.6); Look(IsMouseOver); };
    }
    // Held down, it gives a little and dims, so it's plain that it was pressed.
    double was = 1; void Press(bool d) { if (d == down) return; down = d; if (d) { was = Opacity; Opacity = was * 0.72; RenderTransformOrigin = new Point(0.5, 0.5); RenderTransform = new ScaleTransform(0.97, 0.97); } else { Opacity = was; RenderTransform = null; } }
    void Look(bool h) { Background = h && on && hover != null ? (Brush)T.B(hover) : bg != null ? (Brush)T.B(bg) : Brushes.Transparent; if (line != null) BorderBrush = T.B(line); }
    public void Paint(string b, string h, string l) { bg = b; hover = h; line = l; BorderThickness = new Thickness(l == null ? 0 : 1.6); Look(IsMouseOver); }
    void Go() { if (on && Click != null) Click(); }
    public bool Enabled { get { return on; } set { on = value; Opacity = on ? 1 : 0.45; Cursor = on ? Cursors.Hand : Cursors.Arrow; Focusable = on; Look(IsMouseOver); } }
    protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() { return new Peer(this); }
    class Peer : System.Windows.Automation.Peers.FrameworkElementAutomationPeer, System.Windows.Automation.Provider.IInvokeProvider {
        readonly Btn b; public Peer(Btn b) : base(b) { this.b = b; } protected override System.Windows.Automation.Peers.AutomationControlType GetAutomationControlTypeCore() { return System.Windows.Automation.Peers.AutomationControlType.Button; } protected override bool IsEnabledCore() { return b.on; }
        protected override string GetNameCore() { string n = AutomationProperties.GetName(b); if (n != "") return n; var t = b.Child as TextBlock; return t != null ? t.Text : base.GetNameCore(); } public override object GetPattern(System.Windows.Automation.Peers.PatternInterface p) { return p == System.Windows.Automation.Peers.PatternInterface.Invoke ? this : base.GetPattern(p); } public void Invoke() { b.Dispatcher.BeginInvoke(new Action(b.Go)); }
    }
}

// A label whose text can be selected with the mouse and copied: Ctrl+C, or a right-click. Windows' own label has the
// machinery inside but doesn't offer it, so it's asked for by name; if a Windows update ever moves it, labels go
// back to plain ones, and right-click Copy still copies the whole label.
public class Txt : TextBlock {
    static Type editor; static System.Reflection.PropertyInfo readOnly, view, contView; static System.Reflection.ConstructorInfo make; static bool can;
    static Txt() {
        try {
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic; var asm = typeof(TextBlock).Assembly; editor = asm.GetType("System.Windows.Documents.TextEditor"); var cont = asm.GetType("System.Windows.Documents.ITextContainer");
            readOnly = editor.GetProperty("IsReadOnly", any); view = editor.GetProperty("TextView", any); contView = cont.GetProperty("TextView"); make = editor.GetConstructor(any, null, new[] { cont, typeof(FrameworkElement), typeof(bool) }, null); var reg = editor.GetMethod("RegisterCommandHandlers", any, null, new[] { typeof(Type), typeof(bool), typeof(bool), typeof(bool) }, null);
            holder = typeof(TextBlock).GetProperty("TextContainer", any); if (readOnly == null || view == null || contView == null || make == null || reg == null || holder == null) return;
            reg.Invoke(null, new object[] { typeof(Txt), true, true, true }); FocusableProperty.OverrideMetadata(typeof(Txt), new FrameworkPropertyMetadata(true)); can = true;
        } catch (Exception e) { Gate.LogOnce("txt", "text can't be selected here: " + e.Message, 1440); }
    }
    static System.Reflection.PropertyInfo holder; object ed; static WeakReference lastSel;
    public Txt() { KeyboardNavigation.SetIsTabStop(this, false); FocusVisualStyle = null; }
    // The machinery is only set up for labels the mouse goes over.
    protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); if (!can || ed != null) return; try { var c = holder.GetValue(this, null); ed = make.Invoke(new[] { c, this, false }); readOnly.SetValue(ed, true, null); view.SetValue(ed, contView.GetValue(c, null), null); Cursor = Cursors.IBeam; } catch (Exception x) { can = false; Gate.LogOnce("txt", "text can't be selected here: " + x.Message, 1440); } }
    System.Windows.Documents.TextSelection Sel { get { try { return ed == null ? null : (System.Windows.Documents.TextSelection)editor.GetProperty("Selection", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).GetValue(ed, null); } catch { return null; } } }
    public string Whole { get { return new System.Windows.Documents.TextRange(ContentStart, ContentEnd).Text; } }
    public static bool Busy { get { return Mouse.LeftButton == MouseButtonState.Pressed && Mouse.Captured is Txt; } }   // text is being selected right now
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Clear(this); lastSel = new WeakReference(this); base.OnMouseLeftButtonDown(e); }
    static void Clear(Txt but) { var o = lastSel == null ? null : lastSel.Target as Txt; if (o == null || o == but) return; var s = o.Sel; if (s != null) try { s.Select(o.ContentStart, o.ContentStart); } catch { } }
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { e.Handled = true; var s = Sel; string x = s == null ? "" : s.Text, all = Whole; Ui.CopyMenu(this, x != "" ? "Copy" : "Copy this", x != "" ? x : all, x != "" && x != all ? all : ""); }
    // Ctrl+C copies plain words, with none of the formatting Windows would add.
    protected override void OnPreviewKeyDown(KeyEventArgs e) { if ((e.Key == Key.C || e.Key == Key.Insert) && Keyboard.Modifiers == ModifierKeys.Control) { var s = Sel; e.Handled = true; if (s != null && s.Text != "") Ui.Copy(s.Text); return; } base.OnPreviewKeyDown(e); }
    protected override void OnContextMenuOpening(ContextMenuEventArgs e) { e.Handled = true; }
}

public static class Ui {
    // The right-click menu, in the room's colors.
    public static void CopyMenu(FrameworkElement at, string name, string text, string whole) {
        if (text.Trim() != "") Menu(at, whole != "" ? new[] { name, "Copy all of it" } : new[] { name }, i => Copy(i == 0 ? text : whole));
    }
    public static void Menu(FrameworkElement at, string[] names, Action<int> go) {
        var p = new System.Windows.Controls.Primitives.Popup { PlacementTarget = at, Placement = PlacementMode.MousePoint, StaysOpen = false, AllowsTransparency = true }; var v = new StackPanel(); double f = 1; var w = Window.GetWindow(at) as Win; if (w != null) f = w.Zoom;
        for (int i = 0; i < names.Length; i++) { int k = i; var b = new Btn(new TextBlock { Text = names[i], FontSize = 16, Foreground = T.B("tx"), FontFamily = T.Font }, null, "hover", null, 8, new Thickness(16, 7, 26, 8)); b.Click += () => { p.IsOpen = false; go(k); }; v.Children.Add(b); }
        p.Child = new Border { Child = v, Background = T.B("card"), BorderBrush = T.B("acc"), BorderThickness = new Thickness(1.4), CornerRadius = new CornerRadius(10), Padding = new Thickness(4), LayoutTransform = new ScaleTransform(f, f) }; p.IsOpen = true;
    }
    public static void Copy(string t) { t = t.Replace('\u00a0', ' ').Trim(); for (int i = 0; i < 6; i++) try { Clipboard.SetDataObject(t, true); return; } catch { System.Threading.Thread.Sleep(40); } }   // another program can be holding the clipboard for a moment
    static void Gather(DependencyObject o, List<string> l) { var t = o as TextBlock; if (t != null) { string s = new TextRange(t.ContentStart, t.ContentEnd).Text; if (s.Trim() != "") l.Add(s); return; } for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) Gather(VisualTreeHelper.GetChild(o, i), l); }
    public static string TextIn(DependencyObject o) { var l = new List<string>(); Gather(o, l); return string.Join("\r\n", l.ToArray()); }
    public const double Small = 15, Body = 17, Big = 21;
    public static TextBlock Tx(string s, double size = Body, string color = "tx", bool bold = false) { return new Txt { Text = s, FontSize = size, Foreground = T.B(color), FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, LineHeight = size * 1.42, LineStackingStrategy = LineStackingStrategy.MaxHeight }; }
    public static TextBlock Lab(string s) { return new Txt { Text = s, FontSize = 15, Foreground = T.B("acc"), FontWeight = FontWeights.Bold }; }
    // Text with parts: "plain", "*bold*"-style pairs of (text, color, bold).
    public static TextBlock Mixed(double size, params object[] parts) { var t = Tx("", size); for (int i = 0; i + 1 < parts.Length; i += 2) { string c = (string)parts[i + 1]; bool b = c.EndsWith("!"); t.Inlines.Add(new Run((string)parts[i]) { Foreground = T.B(c.TrimEnd('!')), FontWeight = b ? FontWeights.Bold : FontWeights.Normal }); } return t; }
    public static T0 M<T0>(T0 e, double l = 0, double t = 0, double r = 0, double b = 0) where T0 : UIElement { var f = e as FrameworkElement; if (f != null) f.Margin = new Thickness(l, t, r, b); return e; }
    public static T0 At<T0>(T0 e, int col, int row = 0) where T0 : UIElement { Grid.SetColumn(e, col); Grid.SetRow(e, row); return e; }
    public static StackPanel V(params UIElement[] c) { var p = new StackPanel(); foreach (var x in c) if (x != null) p.Children.Add(x); return p; }
    public static StackPanel H(params UIElement[] c) { var p = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var x in c) if (x != null) { var f = x as FrameworkElement; if (f != null) f.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(x); } return p; }
    public static WrapPanel Wrap(params UIElement[] c) { var p = new WrapPanel(); foreach (var x in c) if (x != null) p.Children.Add(x); return p; }
    // Columns: "*" for a share, "auto", or a width. The children fill them in order.
    public static Grid Cols(string spec, params UIElement[] c) { var g = new Grid(); foreach (var s in spec.Split(' ')) g.ColumnDefinitions.Add(new ColumnDefinition { Width = Len(s) }); for (int i = 0; i < c.Length; i++) if (c[i] != null) g.Children.Add(At(c[i], i)); return g; }
    public static Grid Rows(string spec, params UIElement[] c) { var g = new Grid(); foreach (var s in spec.Split(' ')) g.RowDefinitions.Add(new RowDefinition { Height = Len(s) }); for (int i = 0; i < c.Length; i++) if (c[i] != null) g.Children.Add(At(c[i], 0, i)); return g; }
    static GridLength Len(string s) { if (s == "auto") return GridLength.Auto; if (s.EndsWith("*")) return new GridLength(s == "*" ? 1 : double.Parse(s.TrimEnd('*'), System.Globalization.CultureInfo.InvariantCulture), GridUnitType.Star); return new GridLength(double.Parse(s, System.Globalization.CultureInfo.InvariantCulture)); }
    public static Border Card(UIElement c, double pad = 24, double radius = 18) { return new Border { Child = c, Padding = new Thickness(pad), CornerRadius = new CornerRadius(radius), Background = T.Glass, BorderBrush = T.B("glassline"), BorderThickness = new Thickness(1) }; }
    public static Btn Solid(string s, Action a, double size = Body) { var b = new Btn(Mid(s, size, "ink", true), "acc", "glow", "acc", 12, new Thickness(18, 9, 18, 10)); if (a != null) b.Click += a; return b; }
    public static Btn Ghost(string s, Action a, double size = Body) { var b = new Btn(Mid(s, size, "tx", true), "well", "hover", "acc", 12, new Thickness(18, 9, 18, 10)); if (a != null) b.Click += a; return b; }
    public static Btn Chip(string s, Action a, bool strong = false) { var b = new Btn(Mid(s, Small, strong ? "tx" : "dim", true), null, "hover", strong ? "acc" : "edge", 9, new Thickness(12, 5, 12, 6)); if (a != null) b.Click += a; return b; }
    public static Btn Link(string s, Action a, double size = Small) { var t = Mid(s, size, "acc", true); t.Margin = new Thickness(0); t.TextDecorations = TextDecorations.Underline; var b = new Btn(t, null, null, null, 6, new Thickness(4, 3, 4, 4)) { HorizontalAlignment = HorizontalAlignment.Left }; if (a != null) b.Click += a; return b; }
    public static TextBlock Mid(string s, double size, string c, bool bold) { var t = Tx(s, size, c, bold); t.TextAlignment = TextAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; t.LineHeight = double.NaN; t.Margin = new Thickness(0, size * 0.11, 0, -size * 0.11); return t; }   // the font leaves more room under its letters than over them, so a button's words are moved down to its real middle
    public static T0 Even<T0>(T0 e) where T0 : FrameworkElement { e.VerticalAlignment = VerticalAlignment.Center; var t = e as TextBlock; if (t != null) t.LineHeight = double.NaN; return e; }   // on one line with what's beside it
    public static Grid Wide(FrameworkElement e, double w) { e.HorizontalAlignment = HorizontalAlignment.Center; var g = new Grid { Width = w }; g.Children.Add(e); return g; }
    static System.Windows.Shapes.Path Tick(string c, double k) { return new System.Windows.Shapes.Path { Data = Geometry.Parse("M0 6 4.5 10.5 13 0"), Stroke = T.B(c), StrokeThickness = 2.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, LayoutTransform = new ScaleTransform(k, k) }; }
    public static FrameworkElement TickMark(string c, double k) { return Tick(c, k); }
    public static double Scale = 1;   // how much the window is enlarged. What pops up over it has to be told.
    public static ToolTip Tip(string s) { return new ToolTip { Content = new TextBlock { Text = s, FontFamily = T.Font, FontSize = 17 * Scale, LineHeight = 17 * Scale * 1.42, Foreground = T.B("tx") }, Background = T.B("card"), BorderBrush = T.B("line"), Padding = new Thickness(12, 6, 12, 8) }; }
    // ゆる読み, wherever it's on, with what it means beside it.
    public static FrameworkElement Loose(double size = 15) { return Wrap(new Border { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0), Background = T.B("gold"), CornerRadius = new CornerRadius(6), Padding = new Thickness(9, 1, 9, 3), Child = Mid("ゆる読み", size, "goldink", true) }, Even(Tx("Only the time counts.", size + 0.5, "dim"))); }
    public static Btn Round(string s, Action a) { var b = new Btn(Mid(s, 19, "tx", true), null, "hover", "acc", 21, new Thickness(0)) { Width = 42, Height = 42 }; b.Click += a; AutomationProperties.SetName(b, s == "−" ? "Less" : s == "+" ? "More" : s); return b; }
    // Two or three choices side by side.
    public static Border Pick(string[] names, int on, Action<int> a) { var h = new StackPanel { Orientation = Orientation.Horizontal }; for (int i = 0; i < names.Length; i++) { int k = i; var b = new Btn(Mid(names[i], Small, i == on ? "ink" : "dim", true), i == on ? "acc" : null, i == on ? "acc" : "hover", null, 9, new Thickness(14, 7, 14, 8)); b.Click += () => a(k); h.Children.Add(b); } return new Border { Child = h, BorderBrush = T.B("accsoft"), BorderThickness = new Thickness(1.4), CornerRadius = new CornerRadius(10), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center }; }
    public static readonly DependencyProperty First = DependencyProperty.RegisterAttached("First", typeof(string), typeof(Ui));   // what a box held before anything was typed
    public static TextBox Input(string text, string hint, double width = double.NaN, int max = 0) {
        var t = new TextBox { Text = text, FontSize = Body, FontFamily = T.Font, Foreground = T.B("tx"), CaretBrush = T.B("acc"), Background = T.B("well"), BorderBrush = T.B("edge"), BorderThickness = new Thickness(1.4), Padding = new Thickness(11, 8, 11, 9), Width = width, SelectionBrush = T.B("acc"), VerticalContentAlignment = VerticalAlignment.Center }; if (max > 0) t.MaxLength = max; AutomationProperties.SetName(t, hint); t.SetValue(First, text);
        t.Template = BoxTemplate(); t.GotFocus += (s, e) => t.BorderBrush = T.B("acc"); t.LostFocus += (s, e) => t.BorderBrush = T.B("edge"); t.Tag = hint; if (!double.IsNaN(width)) t.HorizontalAlignment = HorizontalAlignment.Left; return t;
    }
    static ControlTemplate box; static ControlTemplate BoxTemplate() {
        if (box != null) return box; var b = new FrameworkElementFactory(typeof(Border)); b.SetValue(Border.CornerRadiusProperty, new CornerRadius(9)); b.SetBinding(Border.BackgroundProperty, Bind("Background")); b.SetBinding(Border.BorderBrushProperty, Bind("BorderBrush")); b.SetBinding(Border.BorderThicknessProperty, Bind("BorderThickness"));   // the box hands its padding to the part inside by itself
        var g = new FrameworkElementFactory(typeof(Grid)); var n = new FrameworkElementFactory(typeof(TextBlock)); n.Name = "hint"; n.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap); n.SetBinding(TextBlock.TextProperty, Bind("Tag")); n.SetBinding(TextBlock.ForegroundProperty, Bind("Foreground")); n.SetValue(UIElement.OpacityProperty, 0.6); n.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed); n.SetValue(UIElement.IsHitTestVisibleProperty, false); n.SetBinding(FrameworkElement.MarginProperty, Bind("Padding")); n.SetBinding(FrameworkElement.VerticalAlignmentProperty, Bind("VerticalContentAlignment")); var h = new FrameworkElementFactory(typeof(ScrollViewer)); h.Name = "PART_ContentHost"; g.AppendChild(n); g.AppendChild(h); b.AppendChild(g);
        box = new ControlTemplate(typeof(TextBox)) { VisualTree = b }; var tr = new Trigger { Property = TextBox.TextProperty, Value = "" }; tr.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "hint")); box.Triggers.Add(tr); return box;
    }
    static System.Windows.Data.Binding Bind(string p) { return new System.Windows.Data.Binding(p) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) }; }
    public static TextBox Area(string text, string hint, double height) { var t = Input(text, ""); t.AcceptsReturn = true; t.TextWrapping = TextWrapping.Wrap; t.MinHeight = height; t.VerticalContentAlignment = VerticalAlignment.Top; t.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; t.SpellCheck.IsEnabled = false; t.Tag = hint; AutomationProperties.SetName(t, hint); return t; }
    // A scroller whose bar only shows under the mouse.
    public static ScrollViewer Scroll(UIElement c) { var s = new Roll { Content = c, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, PanningMode = PanningMode.VerticalOnly }; s.Resources.Add(typeof(ScrollBar), BarStyle()); return s; }
    // The same, with a small arrow at the bottom for as long as there's more below.
    public static Grid More(ScrollViewer s) { var a = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0 0 9 9 18 0"), Stroke = T.B("acc"), StrokeThickness = 2.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; var b = new Btn(a, "card", "hover", "edge", 17, new Thickness(0)) { Width = 34, Height = 34, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 2), Focusable = false, Visibility = Visibility.Collapsed }; AutomationProperties.SetName(b, "More below"); b.Click += () => s.ScrollToVerticalOffset(s.VerticalOffset + s.ViewportHeight * 0.8); s.ScrollChanged += (o, e) => b.Visibility = s.ScrollableHeight - s.VerticalOffset > 10 ? Visibility.Visible : Visibility.Collapsed; return new Grid { Children = { s, b } }; }
    static Style bar; public static Style BarStyle() {
        if (bar != null) return bar; var track = new FrameworkElementFactory(typeof(Track)); track.Name = "PART_Track"; track.SetValue(Track.IsDirectionReversedProperty, true); var thumbF = new FrameworkElementFactory(typeof(Border)); thumbF.SetValue(Border.CornerRadiusProperty, new CornerRadius(4)); thumbF.SetBinding(Border.BackgroundProperty, Bind("Background")); thumbF.SetValue(FrameworkElement.MarginProperty, new Thickness(2, 0, 2, 0)); var thumbT = new ControlTemplate(typeof(Thumb)) { VisualTree = thumbF }; thumbT.Seal();
        var tmpl = new ControlTemplate(typeof(ScrollBar)); var root = new FrameworkElementFactory(typeof(Grid)); root.SetValue(Panel.BackgroundProperty, Brushes.Transparent); root.AppendChild(track); tmpl.VisualTree = root; var st = new Style(typeof(ScrollBar)); st.Setters.Add(new Setter(Control.TemplateProperty, tmpl)); st.Setters.Add(new Setter(FrameworkElement.WidthProperty, 12.0)); st.Setters.Add(new Setter(FrameworkElement.MinWidthProperty, 12.0)); st.Setters.Add(new Setter(UIElement.OpacityProperty, 0.0));
        var tr = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; tr.Setters.Add(new Setter(UIElement.OpacityProperty, 1.0)); st.Triggers.Add(tr); st.Setters.Add(new EventSetter(FrameworkElement.LoadedEvent, new RoutedEventHandler((s, e) => { var sb = (ScrollBar)s; var tk = sb.Template.FindName("PART_Track", sb) as Track; if (tk != null && tk.Thumb == null) { var th = new Thumb { Background = T.B("line") }; th.Template = thumbT; tk.Thumb = th; } }))); bar = st; return st;
    }
    // A bar. The parts are { share from 0 to 1, color } pairs.
    public static Border Bar(double height, string back, params object[] parts) {
        var g = new Grid { ClipToBounds = true }; double used = 0; int n = 0; for (int i = 0; i + 1 < parts.Length; i += 2) { double w = Math.Max(0, Math.Min(1 - used, Convert.ToDouble(parts[i]))); used += w; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) }); if (w > 0) g.Children.Add(At(new Border { Background = T.B((string)parts[i + 1]), CornerRadius = new CornerRadius(height / 2) }, n)); n++; }
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0, 1 - used), GridUnitType.Star) }); return new Border { Height = height, Background = T.B(back), BorderBrush = T.B("edge"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(height / 2), Child = g };
    }
    static readonly Dictionary<string, WeakReference> pics = new Dictionary<string, WeakReference>();
    public static ImageSource Pic(string file, int width) { if (file == "") return null; string p = file.Contains("\\") || file.Contains("/") ? file : System.IO.Path.Combine(Gate.D("covers"), file), k = p + width; WeakReference w; if (pics.TryGetValue(k, out w) && w.Target != null) return (ImageSource)w.Target; try { if (!File.Exists(p)) return null; var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = width; b.UriSource = new Uri(p); b.EndInit(); b.Freeze(); pics[k] = new WeakReference(b); return b; } catch { return null; } }
    // A program's own icon. It's fetched to one side, because an old drive can take its time, and a plain square holds its place until then.
    static readonly Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>();
    public static FrameworkElement Icon(string path, double size) {
        var b = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(6), Background = T.B("card3"), VerticalAlignment = VerticalAlignment.Center }; Action<ImageSource> put = i => { if (i == null) return; var im = new Image { Source = i, Width = size, Height = size }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); b.Background = null; b.Child = im; };
        ImageSource had; lock (icons) if (icons.TryGetValue(path, out had)) { put(had); return b; }
        System.Threading.ThreadPool.QueueUserWorkItem(x => {
            ImageSource s = null; try { string p = Apps.Now(path); if (p != "") using (var ic = System.Drawing.Icon.ExtractAssociatedIcon(p)) { s = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ic.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); s.Freeze(); } } catch { }
            lock (icons) icons[path] = s; b.Dispatcher.BeginInvoke(new Action(() => put(s)));
        }); return b;
    }
    // A cover, or the title on a plain one when there's no picture.
    public static Border Cover(string file, string title, double w, double h) {
        var src = Pic(file, (int)(w * 2)); var b = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(6), VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left };
        if (src != null) b.Background = new ImageBrush(src) { Stretch = Stretch.UniformToFill }; else { b.Background = T.B("card3"); b.BorderBrush = T.B("line"); b.BorderThickness = new Thickness(1); b.Child = new TextBlock { Text = title, FontSize = Math.Max(9, w / 7), Foreground = T.B("dim"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(5), TextTrimming = TextTrimming.CharacterEllipsis }; } return b;
    }
    public static System.Windows.Shapes.Path Arrow(bool up) { return new System.Windows.Shapes.Path { Data = Geometry.Parse(up ? "M0 6 5 0 10 6Z" : "M0 0 10 0 5 6Z"), Fill = T.B("dim"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 2, 0, 0) }; }
    public static Rectangle Rule(double top = 0, double bottom = 0) { return new Rectangle { Height = 1, Fill = T.B("glassline"), Margin = new Thickness(0, top, 0, bottom) }; }
    // The round marks on lists: yes (ticked), todo (with a count or nothing), bad, or plain.
    public static Border Mark(string kind, string s = "") { var b = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(2), VerticalAlignment = VerticalAlignment.Top }; string col = kind == "yes" ? "green" : kind == "bad" ? "red" : kind == "todo" ? "acc" : "edge"; b.BorderBrush = T.B(col); if (kind == "yes") { b.Background = T.B("green"); b.Child = Tick("ink", 1); return b; } b.Child = Mid(s, s.Length > 2 ? 10.5 : 13, kind == "yes" ? "ink" : col == "edge" ? "dim" : col, true); return b; }
    public static void FadeIn(UIElement e, double sec) { if (!T.Motion) { e.Opacity = 1; return; } e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromSeconds(sec)) { FillBehavior = FillBehavior.Stop }); }
    public static void Move(UIElement e, DependencyProperty p, double from, double to, double sec, Action then = null, IEasingFunction ease = null) { var a = new DoubleAnimation(from, to, TimeSpan.FromSeconds(sec)) { EasingFunction = ease ?? new CubicEase { EasingMode = EasingMode.EaseOut } }; if (then != null) a.Completed += (s, x) => then(); e.BeginAnimation(p, a); }
    public static void Move2(Animatable e, DependencyProperty p, double from, double to, double sec) { e.BeginAnimation(p, new DoubleAnimation(from, to, TimeSpan.FromSeconds(sec)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); }
    public static void Ask(string text, string yes, Action go, Panel into, Action no = null) { into.Children.Clear(); var row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) }; row.Children.Add(M(Tx(text, Small + 0.5, "tx"), 0, 4, 12, 0)); row.Children.Add(Link(yes, () => { into.Children.Clear(); go(); })); row.Children.Add(M(Link("Not now", () => { into.Children.Clear(); if (no != null) no(); }), 8)); into.Children.Add(row); }
}

// A date, or none: a click opens a month to pick one from. Every date in the program is picked with this.
public class DateBox : Btn {
    static readonly string[] Days = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
    readonly Win w; readonly DateTime? at; readonly DateTime min; readonly string none; readonly Action<DateTime?> pick; readonly Popup pop; DateTime month, closed; Point? spot;
    static DateBox open; public static bool Shut() { if (open == null) return false; open.pop.IsOpen = false; return true; }   // Esc closes the month before anything under it
    // none: what no date is called, or "" when there has to be one.
    public DateBox(Win w, string name, DateTime? at, DateTime min, string none, Action<DateTime?> pick) : base(Face(at, none), "well", "hover", "acc", 12, new Thickness(16, 9, 14, 10)) {
        this.w = w; this.at = at; this.min = min.Date; this.none = none; this.pick = pick; HorizontalAlignment = HorizontalAlignment.Left; AutomationProperties.SetName(this, name + ": " + Say(at, none));
        pop = new Popup { PlacementTarget = this, Placement = PlacementMode.Custom, CustomPopupPlacementCallback = Where, StaysOpen = false, AllowsTransparency = true }; pop.Closed += (s, e) => { closed = DateTime.Now; if (open == this) open = null; };
        Click += () => { if ((DateTime.Now - closed).TotalMilliseconds < 250) return; var d = at ?? DateTime.Today; if (d < this.min) d = this.min; month = new DateTime(d.Year, d.Month, 1); spot = null; Draw(); pop.IsOpen = true; open = this; };   // the click that closes it isn't one that opens it again
    }
    // Under the box when there's room in the window, and otherwise beside it, as high as it takes to fit. It stays put while it's open.
    CustomPopupPlacement[] Where(Size p, Size t, Point off) {
        if (spot != null) return new[] { new CustomPopupPlacement(spot.Value, PopupPrimaryAxis.None) };
        if (p.Height < 1) { var kid = pop.Child; kid.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); var src = PresentationSource.FromVisual(w); double k = src == null ? 1 : src.CompositionTarget.TransformToDevice.M11; p = new Size(kid.DesiredSize.Width * k, kid.DesiredSize.Height * k); }   // opened again, it doesn't know its own size yet
        var at0 = PointToScreen(new Point(0, 0)); var end = w.PointToScreen(new Point(w.ActualWidth, w.ActualHeight)); double x = 0, y = t.Height + 6; if (at0.Y + y + p.Height > end.Y - 8) { x = t.Width + 10; y = Math.Min(0, end.Y - 8 - at0.Y - p.Height); }
        var here = new Point(Math.Min(x, end.X - 8 - at0.X - p.Width), y); spot = here; return new[] { new CustomPopupPlacement(here, PopupPrimaryAxis.None) };
    }
    static string Say(DateTime? d, string none) { return d == null ? none : Dt.Fmt(d.Value, d.Value.Year == DateTime.Today.Year ? "ddd, MMM d" : "ddd, MMM d, yyyy"); }
    static UIElement Face(DateTime? at, string none) {
        var c = new System.Windows.Shapes.Path { Data = Geometry.Parse("M1 3.5H17V17H1ZM1 7.5H17M5 1V5M13 1V5"), Stroke = T.B("acc"), StrokeThickness = 1.9, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Width = 18, Height = 18 };
        return Ui.H(c, Ui.M(Ui.Mid(Say(at, none), 17, "tx", true), 12, 17 * 0.11, 4, -17 * 0.11), Ui.Arrow(false));
    }
    static Btn Turn(bool back, Action a) { var b = Ui.Round(back ? "‹" : "›", a); b.Child = new System.Windows.Shapes.Path { Data = Geometry.Parse(back ? "M7 0 0 7 7 14" : "M0 0 7 7 0 14"), Stroke = T.B("tx"), StrokeThickness = 2.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; AutomationProperties.SetName(b, back ? "The month before" : "The month after"); return b; }
    void Take(DateTime? d) { pop.IsOpen = false; if (d != at) pick(d); }
    void Draw() {
        var first = new DateTime(min.Year, min.Month, 1); var last = Turn(true, () => { month = month.AddMonths(-1); Draw(); }); last.Enabled = month > first; var head = Ui.Cols("42 * 42", last, Ui.Mid(Dt.Fmt(month, "MMMM yyyy"), 18, "tx", true), Turn(false, () => { month = month.AddMonths(1); Draw(); }));
        var g = new Grid { Margin = new Thickness(0, 10, 0, 0) }; for (int i = 0; i < 7; i++) { g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) }); g.Children.Add(Ui.At(Ui.Mid(Days[i], 15, "dim", true), i)); } g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) }); for (int i = 0; i < 6; i++) g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(40) });   // always six weeks, so nothing under the mouse moves
        int skip = (int)month.DayOfWeek, n = DateTime.DaysInMonth(month.Year, month.Month); for (int i = 0; i < n; i++) {
            var d = month.AddDays(i); bool on = at != null && d == at.Value.Date, now = d == DateTime.Today; var b = new Btn(Ui.Mid((i + 1).ToString(), 17, on ? "ink" : "tx", on || now), on ? "acc" : null, on ? "acc" : "hover", on || now ? "acc" : null, 10, new Thickness(0)) { Width = 44, Height = 36, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(b, Dt.Fmt(d, "MMMM d")); if (d < min) { b.Enabled = false; b.Opacity = 0.35; } else b.Click += () => Take(d); g.Children.Add(Ui.At(b, (skip + i) % 7, 1 + (skip + i) / 7));
        }
        var v = Ui.V(head, g); if (none != "") { var b = Ui.Ghost(none, () => Take(null), 16); b.HorizontalAlignment = HorizontalAlignment.Stretch; v.Children.Add(Ui.M(b, 0, 8)); } TextElement.SetFontFamily(v, T.Font);
        pop.Child = new Border { Child = v, Background = T.B("card"), BorderBrush = T.B("acc"), BorderThickness = new Thickness(1.6), CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 14, 16, 16), LayoutTransform = new ScaleTransform(w.Zoom, w.Zoom) }; pop.Child.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; Shut(); } };
    }
}
