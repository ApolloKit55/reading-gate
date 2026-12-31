// Reading Gate: what Today and the wake-up screen share. Gentle view asks for 5m of one title at a time. Full view shows them all,
// and what's left of the day.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

public static class DayView {
    // A switched view lasts until the window closes or a new day starts. Then it's back to the one picked in Options.
    public static bool Full; public static string Opens { get { return Store.S("view",
        "full"
        ); } } public static void Reset() { Full = Opens == "full"; }
    public static UIElement Switch(Action again) { var b = Ui.Pick(new[] { "Gentle", "Full" }, Full ? 1 : 0, i => { Full = i == 1; again(); }); AutomationProperties.SetName(b, "View"); return b; }

    // ---- what the 5m could be of: the titles on the go, ones with a date first, and then anything at all ----
    public const string Any = "any";
    static List<Jo> Active(Jo s) { var l = new List<Jo>(); var p = s.O("projects"); if (p != null) foreach (var x in p.Os("list")) if (!x.Has("done")) l.Add(x); return l; }
    static bool Going(Jo x) { foreach (var q in x.Os("pending")) if (q.S("what") == "drop") return true; return false; }   // waiting out its week before it's shelved, so it's offered last
    public static List<Jo> Asks(Jo s) { var all = Active(s); var l = all.FindAll(x => !Going(x) && x.S("mode") != "open"); l.AddRange(all.FindAll(x => !Going(x) && x.S("mode") == "open")); l.AddRange(all.FindAll(Going)); l.Add(new Jo().Set("key", Any).Set("name", "anything you like").Set("src", "")); return l; }
    // The one that's picked. Once a Firm title is all that's left, that's the pick, until you change it.
    public static Jo Now(Jo s) {
        var l = Asks(s); string cut = s.B("closed") ? s.S("closedAt") : Press.Auto(s) ? s.S("dayId") : ""; if (cut != "" && Store.S("askDay") != cut) { Store.All["askDay"] = cut; Store.Set("ask", null); } var only = s.A("only"); if (only.Count > 0) { string k = s.S("calDate"); foreach (var x in only) k += "|" + J.Str(x); if (Store.S("askFirm") != k) { Store.All["askFirm"] = k; Store.Set("ask", l.Find(x => only.Contains(x.S("key"))).S("key")); } }
        string a = Store.S("ask"); return l.Find(x => x.S("key") == a) ?? First(l);
    }
    // Where each day starts: a title with a date, or else the one that was read last.
    static Jo First(List<Jo> l) { if (l[0].S("mode") != "open") return l[0]; var o = l[0]; foreach (var x in l) if (x.S("mode") == "open" && !Going(x) && string.CompareOrdinal(x.S("last"), o.S("last")) > 0) o = x; return o; }
    public static void Next(Jo s) { var l = Asks(s); string a = Now(s).S("key"); Store.Set("ask", l[(l.FindIndex(x => x.S("key") == a) + 1) % l.Count].S("key")); }
    // How much there is to read, for the title that's asked for: "left", "all", and "round". Each book's day can be a little longer or
    // shorter than the amount, because it ends at a stop. Once only a Firm share is left, it's the same whichever title that is.
    public static Jo Ask(Jo s) { var o = s.O("asks"); return o == null || s.A("only").Count > 0 ? s : o.O(Now(s).S("key")) ?? o.O(Any) ?? s; }
    // The Firm titles that are all that's left, by name.
    public static List<string> Only(Jo s) { var o = new List<string>(); foreach (var k in s.A("only")) foreach (var x in Active(s)) if (x.S("key") == J.Str(k)) o.Add(x.S("name")); return o; }

    // ---- pieces ----
    static Path Line(string d, string color, double thick) { return new Path { Data = Geometry.Parse(d), Stroke = T.B(color), StrokeThickness = thick, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round }; }
    static Viewbox Box(double size, params UIElement[] c) { var g = new Canvas { Width = 24, Height = 24 }; foreach (var x in c) if (x != null) g.Children.Add(x); return new Viewbox { Width = size, Height = size, Child = g, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; }
    public static string CoverOf(Jo s, Engine e, string key) { var o = s.O("covers"); if (o != null && o.S(key) != "") return o.S(key); var c = e.Choices.Find(x => x.S("key") == key); return c == null ? "" : c.S("cover"); }
    // A title's cover, or a dashed frame for "anything you like".
    public static FrameworkElement Cover(Jo s, Engine e, Jo a, double w, double h) {
        if (a.S("key") != Any) return Ui.Cover(CoverOf(s, e, a.S("key")), a.S("name"), w, h);
        var g = new Grid { Width = w, Height = h, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left }; g.Children.Add(new Rectangle { Stroke = T.B("accsoft"), StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 4, 3 }, RadiusX = 8, RadiusY = 8 }); g.Children.Add(Box(w / 2, Line("M5 4V20M8 4V20M4 4H9V20H4ZM9 6H13V20H9ZM14.2 6.5L18 5.5 21.7 19.3 17.9 20.3Z", "acc", 1.4))); return g;
    }
    public static Btn Swap(Action a, double size) { var b = new Btn(Ui.H(Box(size + 1, Line("M4 9A8 8 0 0 1 18 6L20 8M20 3V8H15M20 15A8 8 0 0 1 6 18L4 16M4 21V16H9", "acc", 2.4)), Ui.M(Side("Something else", size), 10)), "card2", "hover", "accsoft", 12, new Thickness(18, 9, 20, 10)); AutomationProperties.SetName(b, "Something else"); b.Click += a; return b; }
    static TextBlock Side(string s, double size) { var t = Ui.Even(Ui.Tx(s, size, "tx", true)); t.TextWrapping = TextWrapping.NoWrap; return t; }

    // ---- the marks: one for every 5m, in the room's own shape ----
    // Each is a shape in the room's accent, and what goes over it: lines in the same color ("acc"), or lines or a shape cut out of it.
    static readonly Dictionary<string, string[]> Shapes = new Dictionary<string, string[]> {
        { "inari", new[] { "F1 M12.6 1.6c0.9 4.2 7 6.7 7 13A7.5 7.5 0 0 1 12 22.3A7.5 7.5 0 0 1 4.4 14.8c0 -3.9 2.7 -5.4 3.3 -9c1.7 1.1 2.5 2.3 2.7 4.1c1.3 -2.3 2.5 -4.9 2.2 -8.3Z",   // ghost fire
            "M12 19.4c-2.2 0 -3.4 -1.5 -3.4 -3.2c0 -2 1.9 -2.7 2.8 -4.7c1.6 1.5 3.9 2.7 3.9 5c0 1.6 -1.3 2.9 -3.3 2.9Z", "fill", "1.7" } },
        { "hanami", new[] { "F1 M12 11.4C6.8 9.1 7 4.4 10.3 2.2L12 3.8L13.7 2.2C17 4.4 17.2 9.1 12 11.4ZM13.14 12.23C13.72 6.57 18.25 5.31 21.37 7.77L20.37 9.88L22.42 11C21.34 14.82 16.94 16.46 13.14 12.23ZM12.71 13.57C18.26 12.38 20.86 16.3 19.49 20.01L17.17 19.72L16.74 22.01C12.77 22.17 9.85 18.49 12.71 13.57ZM11.29 13.57C14.15 18.49 11.23 22.17 7.26 22.01L6.83 19.72L4.51 20.01C3.14 16.3 5.74 12.38 11.29 13.57ZM10.86 12.23C7.06 16.46 2.66 14.82 1.58 11L3.63 9.88L2.63 7.77C5.75 5.31 10.28 6.57 10.86 12.23Z",   // a cherry blossom
            "M10.7 12.6a1.3 1.3 0 1 0 2.6 0a1.3 1.3 0 1 0 -2.6 0Z", "fill", "1.7" } },
        { "teahouse", new[] { "F1 M12 .8C15 4.2 15 9 12 13C9 9 9 4.2 12 .8ZM10.8 17.2C4.8 17.4 1.2 13.4 .8 7.2C7 7.6 10.6 11 10.8 17.2ZM13.2 17.2C19.2 17.4 22.8 13.4 23.2 7.2C17 7.6 13.4 11 13.2 17.2Z",   // tea leaves
            "M12 13V22.6", "acc", "2" } },
        { "onsen", new[] { "F1 M10.2 12A1.8 1.8 0 1 1 13.8 12A1.8 1.8 0 1 1 10.2 12Z",   // ripples
            "M6.2 12A5.8 3.9 0 1 0 17.8 12A5.8 3.9 0 1 0 6.2 12ZM1.3 12A10.7 8 0 1 0 22.7 12A10.7 8 0 1 0 1.3 12Z", "acc", "1.9" } },
        { "rokushou", new[] { "F1 M1.2 12A10.8 10.8 0 1 1 22.8 12A10.8 10.8 0 1 1 1.2 12Z",   // an old coin
            "M9 9H15V15H9ZM11.1 4.2H12.9V6.8H11.1ZM11.1 17.2H12.9V19.8H11.1ZM4.2 11.1H6.8V12.9H4.2ZM17.2 11.1H19.8V12.9H17.2Z", "fill", "1" } },
        { "ramune", new[] { "F1 M0.9 14.6A7.9 7.9 0 1 1 16.7 14.6A7.9 7.9 0 1 1 0.9 14.6ZM14.3 5.8A4.5 4.5 0 1 1 23.3 5.8A4.5 4.5 0 1 1 14.3 5.8ZM17.1 18.6A2.9 2.9 0 1 1 22.9 18.6A2.9 2.9 0 1 1 17.1 18.6Z",   // bubbles
            "M4.8 13.8C5.2 12 6.2 10.9 8 10.5M16.8 5.4C17 4.5 17.6 3.9 18.5 3.7", "cut", "1.6" } },
        { "hoshizora", new[] { "F1 M15.6 1.3A11 11 0 1 0 22.9 15.6A9.3 9.3 0 0 1 15.6 1.3Z",   // a crescent moon
            "", "", "" } },
        { "indigo", new[] { "F1 M12 0.4C14.3 3.34 15.2 5.1 15.2 7A3.2 3.2 0 0 1 8.8 7C8.8 5.1 9.7 3.34 12 0.4ZM6.7 11.9H17.3C15.8 14.4 15.1 18 15 23.4H9C8.9 18 8.2 14.4 6.7 11.9Z",   // a Japanese candle
            "", "", "" } },
        { "fuji", new[] { "F1 M4.8 16.6a7.2 7.2 0 0 1 14.4 0Z",   // the sun going down
            "M1.8 20.2h20.4M12 6V2.8M4.9 8.9L2.7 6.7M19.1 8.9l2.2 -2.2", "acc", "2" } },
        { "naraku", new[] { "F1 M12 0.6C13.31 8.59 15.41 10.69 23.4 12C15.41 13.31 13.31 15.41 12 23.4C10.69 15.41 8.59 13.31 0.6 12C8.59 10.69 10.69 8.59 12 0.6Z",   // a sparkle
            "", "", "" } }
    };
    static FrameworkElement Mark(double size) { string[] m; if (!Shapes.TryGetValue(T.Room, out m)) m = Shapes["teahouse"]; Path over = m[1] == "" ? null : m[2] == "fill" ? new Path { Data = Geometry.Parse(m[1]), Fill = T.B("card") } : Line(m[1], m[2] == "acc" ? "acc" : "card", double.Parse(m[3], System.Globalization.CultureInfo.InvariantCulture)); return Box(size, new Path { Data = Geometry.Parse(m[0]), Fill = T.B("acc") }, over); }
    public static FrameworkElement Marks(int n) { var p = new WrapPanel(); for (int i = 0; i < n; i++) p.Children.Add(Ui.M(Mark(21), 0, 0, 6, 2)); var b = new Border { Child = p, Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Left, ToolTip = Ui.Tip(Words.S(n, "round", "rounds") + " of 5m") }; AutomationProperties.SetName(b, Words.S(n, "round", "rounds") + " of 5m"); return b; }
}

// The Tsundoku's HP: a rounded bar that can run down smoothly at any width.
public class HpBar : FrameworkElement {
    public static readonly DependencyProperty PartProperty = DependencyProperty.Register("Part", typeof(double), typeof(HpBar), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public double Part { get { return (double)GetValue(PartProperty); } set { SetValue(PartProperty, value); } } public Brush Back, Fill;
    protected override void OnRender(DrawingContext d) {
        double w = ActualWidth, h = ActualHeight, r = h / 2, f = w * Math.Max(0, Math.Min(1, Part)); if (w <= 0 || h <= 0) return; var all = new Rect(0, 0, w, h); d.DrawRoundedRectangle(Back, null, all, r, r); var rim = new Pen(T.B("edge"), 1); var inner = new Rect(0.5, 0.5, w - 1, h - 1); if (f < 0.5) { d.DrawRoundedRectangle(null, rim, inner, r, r); return; }
        d.PushClip(new RectangleGeometry(all, r, r)); d.DrawRoundedRectangle(Fill, null, new Rect(f - Math.Max(f, h), 0, Math.Max(f, h), h), r, r); d.Pop(); d.DrawRoundedRectangle(null, rim, inner, r, r);
    }
}
