// Reading Gate: the achievements screen. The boss comes first. Then everything keeps its place, and says what its next tier takes: books, audiobooks,
// visual novels, and everything else. What's been earned is at the bottom, in the same order.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

// Two things on one line, one at each end, or one under the other when there isn't room.
public class Ends : Panel {
    protected override Size MeasureOverride(Size s) { double w = 0, h = 0; foreach (UIElement e in Children) e.Measure(s); foreach (UIElement e in Children) { w += e.DesiredSize.Width; h = Math.Max(h, e.DesiredSize.Height); } if (w > s.Width) { h = 0; w = 0; foreach (UIElement e in Children) { h += e.DesiredSize.Height; w = Math.Max(w, e.DesiredSize.Width); } } return new Size(double.IsInfinity(s.Width) ? w : s.Width, h); }
    protected override Size ArrangeOverride(Size s) { double w = 0; foreach (UIElement e in Children) w += e.DesiredSize.Width; if (w <= s.Width + 0.01) { double x = 0; for (int i = 0; i < Children.Count; i++) { var d = Children[i].DesiredSize; Children[i].Arrange(new Rect(i == 0 ? x : s.Width - d.Width, s.Height - d.Height, d.Width, d.Height)); } return s; } double y = 0; foreach (UIElement e in Children) { e.Arrange(new Rect(0, y, s.Width, e.DesiredSize.Height)); y += e.DesiredSize.Height; } return s; }
    public static Ends Of(UIElement a, UIElement b) { var e = new Ends(); e.Children.Add(a); if (b != null) e.Children.Add(b); return e; }
}

public class AchPage : Page {
    bool all;
    public override void Opened() { all = false; Send("goalSettle"); Send("achieve"); Send("projectChoices"); Store.Set("achSeen", true); } public override void Closed() { Send("achieveSeen"); Send("goalSettle"); }
    public override string Sig() { var a = E.Achievements; return a == null ? "none" : J.Write(a, false) + all; }
    static string Up(string iso) { var d = Dt.Parse(iso); return d == null ? "" : Dt.Fmt(d.Value, "MMM d, yyyy"); }
    static string N(double n) { return Words.N0(n); }
    // Each kind of reading: its name, its color, and its icon.
    static readonly string[][] Kinds = { new[] { "book", "Books", "eyes", "M12 6.5C10 4.8 7 4 3 4V18C7 18 10 18.8 12 20.5C14 18.8 17 18 21 18V4C17 4 14 4.8 12 6.5ZM12 6.5V20.5" }, new[] { "audio", "Audiobooks", "audio", "M4 17V13A8 8 0 0 1 20 13V17M4 14H7V20H5A1 1 0 0 1 4 19ZM20 14H17V20H19A1 1 0 0 0 20 19Z" }, new[] { "vn", "Visual novels", "vn", "M3 5H21V16H12L7 20V16H3ZM7 9H17M7 12H13" }, new[] { "any", "Any reading", "dim", "M12 3 21 8 12 13 3 8ZM3 12.5 12 17.5 21 12.5" }, new[] { "words", "Words", "acc", "M6 4H18V20H6ZM9 9H15M9 13H15" }, new[] { "gram", "Grammar", "acc", "M3 6 9 4 15 6 21 4V18L15 20 9 18 3 20ZM9 4V18M15 6V20" } };
    static string[] Kind(string k) { return Array.Find(Kinds, x => x[0] == k) ?? Kinds[3]; }
    static FrameworkElement Icon(string k, double size) { return new Viewbox { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center, Child = new Canvas { Width = 24, Height = 24, Children = { new Path { Data = Geometry.Parse(Kind(k)[3]), Stroke = T.B(Kind(k)[2]), StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round } } } }; }
    public static UIElement Head(string s, string kind, UIElement right, double top) { var h = kind == "" ? Ui.H(Ui.Tx(s, 25, "acc", true)) : Ui.H(Icon(kind, 27), Ui.Even(Side(s, 25, Kind(kind)[2], 12))); return Ui.M(Ui.Cols("* 20 auto", h, null, right), 0, top, 0, 14); }
    static FrameworkElement When(string iso, double low = 8) { var t = Ui.TickMark("green", 1.1); AutomationProperties.SetName(t, "Earned"); return Ui.M(Ui.H(t, Ui.Even(Side(Up(iso), 15, "tx", 8))), 0, 0, 0, low); }
    static TextBlock Side(string s, double size, string color, double left) { var t = Ui.Mid(s, size, color, true); t.Margin = new Thickness(left, t.Margin.Top, 0, t.Margin.Bottom); return t; }   // words beside an icon, on its middle

    // ---- one card for everything: a name, a line for the tier it's on, and then a bar, or the covers that are set ----
    public static Border Shell(UIElement c, string line) { return new Border { Child = c, Background = T.Glass, BorderBrush = T.B(line), BorderThickness = new Thickness(line == "gold" ? 3 : 1.4), CornerRadius = new CornerRadius(16), Padding = new Thickness(22, 16, 22, 20) }; }
    static FrameworkElement Card(string name, string kana, string hint, string at, UIElement low, string line = "glassline") {
        var n = Ui.Tx(name, 27, line == "gold" ? "gold" : "tx", true); if (kana != "") n.ToolTip = Ui.Tip(kana); var top = Ui.V(Ends.Of(n, at != "" ? When(at) : null), Ui.Tx(hint, 16, "dim")); if (low != null) ((FrameworkElement)low).VerticalAlignment = VerticalAlignment.Bottom; return Shell(Ui.Rows("auto *", top, low), line);
    }
    static UIElement Low(string have, string of, string togo) { var t = Ui.Mixed(16, have, "tx!", " of " + of, "dim"); return Ends.Of(t, togo == "" ? null : Ui.Tx(togo, 16, "acc", true)); }
    static UIElement Meter(double have, double of, string color) {   // twelve or fewer are drawn one by one
        if (of > 12) return Ui.Bar(14, "deep", have / Math.Max(1, of), color); var g = new Grid(); for (int i = 0; i < of; i++) { g.ColumnDefinitions.Add(new ColumnDefinition()); g.Children.Add(Ui.At(new Border { Height = 14, CornerRadius = new CornerRadius(7), Background = T.B(i < have ? color : "deep"), Margin = new Thickness(i == 0 ? 0 : 3, 0, i == of - 1 ? 0 : 3, 0) }, i)); } return g;
    }
    static FrameworkElement Bar(Jo a, string id) {
        var f = Engine.FamOf(id); var c = a.O("fams").O(id); double have = c.N("have"), of = c.N("of"); string u = f.Unit(of); bool top = c.Has("at"); string togo = !top && have / of >= 0.85 && have < of ? f.Num(of - have) + " to go" : "";
        var low = top ? Ui.Tx(f.Num(have) + (f.Many != "" ? " " + f.Unit(have) : ""), 16, "tx", true) : Low(f.Num(have), f.Num(of) + (u != "" ? " " + u : ""), togo); return Card(f.Name, f.Kana, f.Goal(of), c.S("at"), Ui.V(Ui.M((FrameworkElement)Meter(top ? of : have, of, Kind(f.Kind)[2]), 0, 14, 0, 7), low));
    }
    // Threes, with twos at the end when they don't divide evenly.
    static UIElement Rows(params FrameworkElement[] l) { var v = new StackPanel(); int i = 0; while (i < l.Length) { int left = l.Length - i, n = left == 4 || left == 2 ? 2 : Math.Min(3, left); var g = new Grid { Margin = new Thickness(0, i == 0 ? 0 : 16, 0, 0) }; for (int k = 0; k < n; k++) { g.ColumnDefinitions.Add(new ColumnDefinition()); l[i + k].Margin = new Thickness(k == 0 ? 0 : 8, 0, k == n - 1 ? 0 : 8, 0); g.Children.Add(Ui.At(l[i + k], k)); } v.Children.Add(g); i += n; } return v; }

    public override UIElement Build() {
        var a = E.Achievements; if (a == null) return Ui.M(Ui.Tx("Adding everything up. This takes a few seconds the first time.", 18, "dim"), 46, 60); var p = new StackPanel { MaxWidth = 1180 };
        var pick = Ui.Pick(new[] { a.S("year"), "All time" }, all ? 1 : 0, i => { all = i == 1; W.Fresh(); }); pick.VerticalAlignment = VerticalAlignment.Center; if (all) AllTime(p, a.O("all"), pick); else Year(p, a, pick); return Ui.M(Ui.Scroll(Ui.M(p, 0, 0, 14, 60)), 46, 22, 34, 0);
    }
    void Year(StackPanel p, Jo a, UIElement pick) {
        p.Children.Add(Head(a.S("year"), "", pick, 4)); p.Children.Add(Boss(a.O("boss"))); p.Children.Add(Head("Books", "book", null, 40)); p.Children.Add(Rows(Bar(a, "bugs"), Bar(a, "novels"), Bar(a, "hooked"), Bar(a, "authors")));
        p.Children.Add(Ui.M(Ui.Tx("These are up to you. Set a title for any of them, and it’s earned when you finish that book.", 17, "dim"), 0, 28, 0, 16)); p.Children.Add(Rows(Many(a, "series"), Many(a, "covers"), Many(a, "genres"))); p.Children.Add(Ui.M((FrameworkElement)Rows(Once(a, "bold"), Once(a, "blind"), Once(a, "bookbook"), Once(a, "seconds"), Once(a, "welcome"), Once(a, "easy"), Once(a, "best"), Once(a, "longtitle")), 0, 16));
        p.Children.Add(Head("Audiobooks", "audio", null, 40)); p.Children.Add(Rows(Bar(a, "ears"), Bar(a, "aloud"))); p.Children.Add(Head("Visual novels", "vn", null, 40)); p.Children.Add(Rows(Bar(a, "seen"), Bar(a, "game")));
        p.Children.Add(Head("Everything else", "any", null, 40)); p.Children.Add(Rows(Bar(a, "loose"), Bar(a, "sits"), Bar(a, "onemore"), Once(a, "reunion")));
        p.Children.Add(Head("Completed Shelf", "", null, 40)); if (a.A("books").Count > 0) p.Children.Add(Shelf(a.Os("books"))); if (a.A("earned").Count > 0) Won(p, a.Os("earned"), true); else if (a.A("books").Count == 0) p.Children.Add(Ui.Tx("Nothing yet. All of " + a.S("year") + " is still ahead.", 18, "dim"));
    }
    void AllTime(StackPanel p, Jo a, UIElement pick) {
        p.Children.Add(Head("All time", "", pick, 4)); var l = a.O("life"); double of = l.N("of"), have = l.N("have"); Func<double, double, string> togo = (h, o) => h / o >= 0.85 && h < o ? N(o - h) + " to go" : ""; var c = new List<FrameworkElement>();
        c.Add(Card("積み重ね", "つみかさね", "Every character you’ve read, in any format.", "", Ui.V(Ui.M(Ui.Bar(14, "deep", l.N("eyes") / of, "eyes", l.N("vn") / of, "vn", l.N("audio") / of, "audio"), 0, 14, 0, 7), Low(N(have), N(of), togo(have, of)), Key("eyes", N(l.N("eyes")), "in books"), Key("vn", N(l.N("vn")), "in visual novels"), Key("audio", N(l.N("audio")), "in audiobooks"))));
        var w = a.O("words"); if (w != null) { var f = Engine.FamOf("words"); c.Add(Card(f.Name, f.Kana, f.Goal(w.N("of")), "", Ui.V(Ui.M(Ui.Bar(14, "deep", w.N("have") / w.N("of"), "acc"), 0, 14, 0, 7), Low(N(w.N("have")), N(w.N("of")) + " words", togo(w.N("have"), w.N("of")))))); }
        var m = a.O("map"); if (m != null) { var g = Engine.AimOf("crossed"); double tt = m.N("total"); c.Add(Card(g.Name, g.Kana, g.Hint, "", Ui.V(Ui.M(Ui.Bar(14, "deep", m.N("confirmed") / tt, "acc", m.N("solid") / tt, "line"), 0, 14, 0, 7), Low(N(m.N("confirmed")), N(tt) + " points confirmed", togo(m.N("confirmed"), tt)), Key("tx", N(m.N("solid")), "marked solid, not checked yet"), m.N("checking") > 0 ? Key("tx", N(m.N("checking")), "being checked now") : null))); }
        p.Children.Add(Rows(c.ToArray())); p.Children.Add(Head("Every finish", "", null, 40)); if (a.A("books").Count > 0) p.Children.Add(Shelf(a.Os("books"))); else p.Children.Add(Ui.Tx("The first one goes here.", 18, "dim")); foreach (var y in a.Os("past")) { p.Children.Add(Head(y.S("year"), "", null, 40)); Won(p, y.Os("earned"), false); }
    }
    static UIElement Key(string c, string n, string s) { return Ui.Mixed(15, n, c + "!", " " + s, "dim"); }

    // ---- the ones you set a title for ----
    static FrameworkElement Slot(double w, double h) { var g = new Grid { Width = w, Height = h }; g.Children.Add(new Rectangle { Stroke = T.B("dim"), Opacity = 0.7, StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 3, 2.4 }, RadiusX = 5, RadiusY = 5 }); return g; }
    static FrameworkElement Finished(FrameworkElement cover) { var g = new Grid { HorizontalAlignment = HorizontalAlignment.Center }; g.Children.Add(cover); g.Children.Add(new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = T.B("green"), Child = Ui.TickMark("ink", 0.85), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, -8, -5) }); return g; }
    void Choose(string id, string place, Jo x) { new GoalPicker(W, id, place, x).Show(); }
    void Undo(string id, string place) { Send("goalClear", "id", id, "place", place); }
    FrameworkElement Once(Jo a, string id) {
        var g = Engine.AimOf(id); var o = a.O("goals").O(id); var x = new List<Jo>(o.Os("places"))[0]; bool set = x.Has("key"), done = set && x.S("done") != ""; TextBlock t; Btn b = null; if (!set) { t = Ui.Tx("No title set.", 16, "dim"); b = Ui.Link("Choose?", () => Choose(id, "0", x), 16); }
        else if (done) { t = Ui.Tx(x.S("name"), 16, "tx", true); if (x.B("fresh")) b = Ui.Link("Undo", () => Undo(id, "0"), 16); } else { t = Ui.Mixed(16, "Set as ", "dim", x.S("name"), "tx!", ".", "dim"); b = Ui.Link("Swap?", () => Choose(id, "0", x), 16); } if (b != null) { AutomationProperties.SetName(b, g.Name + ": " + Ui.TextIn(b)); b.VerticalAlignment = VerticalAlignment.Center; }
        var w = new WrapPanel { VerticalAlignment = VerticalAlignment.Center }; w.Children.Add(Ui.M(t, 0, 3, 4)); if (b != null) w.Children.Add(b); var cv = set ? Ui.Cover(x.S("cover"), x.S("name"), 52, 74) : Slot(52, 74); return Card(g.Name, g.Kana, Engine.HintOf(g, a.I("year")), o.S("at"), Ui.M(Ui.Cols("52 14 *", cv, null, w), 0, 14));
    }
    FrameworkElement Many(Jo a, string id) {
        var g = Engine.AimOf(id); var f = Engine.FamOf(id); string name = g != null ? g.Name : f.Name, kana = g != null ? g.Kana : f.Kana, hint = g != null ? g.Hint : f.Goal(a.O("fams").O(id).N("of")); var o = a.O("goals").O(id); var w = new WrapPanel { Margin = new Thickness(-9, 9, -9, 0) }; int n = 0;
        foreach (var y in o.Os("places")) {
            var x = y; string pl = x.S("place"); bool set = x.Has("key"), done = set && x.S("done") != ""; string lab = id == "covers" ? char.ToUpperInvariant(pl[0]) + pl.Substring(1) : set ? x.S("genre") : "Choose?"; FrameworkElement pic = set ? Ui.Cover(x.S("cover"), x.S("name"), 52, 74) : Slot(52, 74); n++; string say = name + ", " + (id == "covers" ? lab.ToLowerInvariant() : "place " + n) + (done ? ": " + x.S("name") + ", finished" : set ? ": swap " + x.S("name") : ": choose"); if (!set) { ((Grid)pic).Children.Add(Ui.Mid("+", 26, "acc", true)); }
            FrameworkElement top; if (done) { top = new Border { Child = Finished(pic), Padding = new Thickness(5), ToolTip = Ui.Tip(x.S("name")), Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Center }; AutomationProperties.SetName(top, say); } else { var b = new Btn(pic, null, "hover", null, 9, new Thickness(5)) { HorizontalAlignment = HorizontalAlignment.Center, ToolTip = Ui.Tip(set ? x.S("name") + ". Swap?" : "Choose?") }; AutomationProperties.SetName(b, say); b.Click += () => Choose(id, pl, x); top = b; }
            UIElement low = null; if (done && x.B("fresh")) { var u = Ui.Link("Undo", () => Undo(id, pl), 15); u.HorizontalAlignment = HorizontalAlignment.Center; AutomationProperties.SetName(u, say + ": Undo"); low = u; } else if (lab != "") low = Ui.Mid(lab, 15, !set && id != "covers" ? "acc" : "dim", false); w.Children.Add(new StackPanel { Width = 81, Margin = new Thickness(0, 0, 2, 0), Children = { top, low ?? new Grid() } });
        }
        return Card(name, kana, hint, o.S("at"), w);
    }

    // ---- the completed shelf ----
    UIElement Shelf(IEnumerable<Jo> books) { var shelf = new WrapPanel(); foreach (var k in books) { var cv = Ui.Cover(k.S("cover"), k.S("title"), 112, 162); cv.HorizontalAlignment = HorizontalAlignment.Center; cv.VerticalAlignment = VerticalAlignment.Bottom; var tx = Ui.V(Ui.Mid(k.S("title"), 15, "tx", true), Ui.Mid(Up(k.S("at")), 15, "tx", false), Ui.Mid(N(k.N("chars")), 15, "dim", false), Ui.Mid(k.S("note"), 15, Kind(k.S("kind"))[2], true)); var one = k; var b = new Btn(new StackPanel { Children = { cv, new Border { Height = 12, Background = T.B("line"), BorderBrush = T.B("accsoft"), BorderThickness = new Thickness(0, 3, 0, 0), Margin = new Thickness(0, 0, 0, 10) }, Ui.M(tx, 8, 0, 8) } }, null, "hover", null, 8, new Thickness(0, 6, 0, 6)) { Width = 166, Margin = new Thickness(0, 0, 0, 14), VerticalAlignment = VerticalAlignment.Top, ToolTip = Ui.Tip("Its cover, the line under it, and your notes") }; AutomationProperties.SetName(b, k.S("title")); b.Click += () => new TitleMenu(W, "done", TitleMenu.FromShelf(one)).Show(); shelf.Children.Add(b); } return shelf; }
    // What's been earned, under the same headings and in the same order as the goals above it. One with tiers shows the highest, and which one that is.
    static void Won(StackPanel p, IEnumerable<Jo> l, bool now) {
        var all = new List<Jo>(l); all.Sort((x, y) => x.N("place").CompareTo(y.N("place"))); foreach (var g in new[] { "book", "audio", "vn", "any" }) {
            var er = new List<FrameworkElement>(); foreach (var e in all) { string k = e.S("kind"); if ((k == "words" || k == "gram" ? "any" : k) != g) continue; var n = Ui.Tx(e.S("name"), 27, "tx", true); if (e.S("kana") != "") n.ToolTip = Ui.Tip(e.S("kana")); var line = e.I("tier") > 0 ? Ui.Mixed(16, "Tier " + e.I("tier"), "tx!", "   " + e.S("hint"), "dim") : Ui.Tx(e.S("hint"), 16, "dim"); er.Add(Shell(Ui.V(Ends.Of(n, e.S("at") != "" ? When(e.S("at")) : null), line, e.S("with") != "" ? Ui.M(Ui.Tx(e.S("with"), 16, "acc", true), 0, 4) : null), now && e.B("new") ? "acc" : "glassline")); }
            if (er.Count == 0) continue; p.Children.Add(Ui.M(Ui.H(Icon(g, 21), Ui.Even(Side(g == "any" ? "Everything else" : Kind(g)[1], 19, Kind(g)[2], 10))), 0, 22, 0, 12)); p.Children.Add(Rows(er.ToArray()));
        }
    }

    // ---- the boss. It's the only thing here that drains, and it keeps its wounds from one year to the next ----
    UIElement Boss(Jo b) {
        double left = b.N("left"), hp = b.N("hp"), part = left / hp; var name = Ui.Tx("積読", 44, "tx", true); name.ToolTip = Ui.Tip("つんどく"); var say = Ui.Tx("A Tsundoku makes its home in a nest of stolen books. It covets stories it will never read. The only way to defeat it is by working through your own stack.", 17, "dim"); say.MaxWidth = 620; say.LineHeight = 26; say.HorizontalAlignment = HorizontalAlignment.Left;
        string un = b.S("unit"), blow = un == "hours" ? "minute" : un == "books" ? "title" : "文字"; string line = b.B("won") ? "It’s at rest. Another one wakes tomorrow." : !b.B("begun") ? "The Tsundoku will wake on January 1st." : b.B("full") ? "All it takes to land a blow is one " + blow + " at a time." : ""; var t = Ui.V(name, Ui.Tx("Tsundoku, the Unread", 21, "tx", true), Ui.M(say, 0, 12), Ui.M(Ui.Tx(Wounds(b.S("by"), un) + " can wound it. The terms of your battle can be adjusted in Options.", 17), 0, 10), line != "" ? Ui.M(Ui.Tx(line, 17, "acc"), 0, 8) : null); t.VerticalAlignment = VerticalAlignment.Center; var beast = Beast(); beast.Width = 330; beast.Height = 218;
        var c = Ui.V(Ui.Cols("* 20 auto", t, null, beast), Ui.M(Ui.Cols("* 20 auto", Ui.Even(Ui.Bar(24, "card2", Math.Max(0.004, part), T.HpAt(part))), null, Ui.Even(Ui.Mixed(25, Battle.Hp(un, left), "tx!", " HP", "dim!"))), 0, 14, 0, 0)); return new Border { Child = c, Background = T.B("deep"), CornerRadius = new CornerRadius(16), Padding = new Thickness(34, 24, 34, 30), Margin = new Thickness(0, 4, 0, 0) };
    }
    public static string Wounds(string by, string unit = "chars") {
        var l = new List<string>(); foreach (var x in new[] { "book|books", "audio|audiobooks", "vn|visual novels" }) if (Array.IndexOf(by.Split(','), x.Split('|')[0]) >= 0) l.Add(x.Split('|')[1]); if (l.Count == 3) return unit == "hours" ? "Time spent on anything you read" : unit == "books" ? "Anything you finish" : "Anything you read"; string s = Words.List(l); return "Only " + (unit == "hours" ? "time spent on " : unit == "books" ? "finished " : "") + s;
    }
    // The heap itself: unread books, and something looking out from under an open cover.
    static Viewbox Beast() {
        var c = new Canvas { Width = 440, Height = 290 }; Action<string, string> path = (data, col) => c.Children.Add(new Path { Data = Geometry.Parse(data), Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(col)) }); path("M42 250H402V284H42Z", "#2a1712"); path("M386 256H400V278H386Z", "#5f4634"); path("M69 219 379 208 380 244 71 255Z", "#4a1d17"); path("M363 214 377 214 378 237 364 238Z", "#6b4f3a"); path("M96 218 104 217 105 253 97 254Z", "#7a3324"); path("M89 178 359 192 357 222 87 208Z", "#33201c"); path("M89 184 103 185 102 203 88 202Z", "#6b4f3a"); path("M92 186 100 128 222 92 344 134 350 190Z", "#070403");
        var eyes = new Canvas { Width = 440, Height = 290, RenderTransformOrigin = new Point(.5, .54) }; foreach (var x in new[] { new[] { 184.0, 156, 187, 157 }, new[] { 258.0, 158, 255, 159 } }) { Action<double, double, double, double, string, double> el = (cx, cy, rx, ry, col, op) => { var e = new Ellipse { Width = rx * 2, Height = ry * 2, Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(col)), Opacity = op }; Canvas.SetLeft(e, cx - rx); Canvas.SetTop(e, cy - ry); eyes.Children.Add(e); }; el(x[0], x[1], 24, 19, "#e2703a", .22); el(x[0], x[1], 14, 10, "#ffa45e", 1); el(x[2], x[3], 3.5, 8.5, "#110a07", 1); } var tr = new ScaleTransform(1, 1); eyes.RenderTransform = tr; if (T.Motion) { var bl = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(6.5), RepeatBehavior = RepeatBehavior.Forever }; bl.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromPercent(.94))); bl.KeyFrames.Add(new LinearDoubleKeyFrame(.08, KeyTime.FromPercent(.97))); bl.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromPercent(1))); Timeline.SetDesiredFrameRate(bl, 15); tr.BeginAnimation(ScaleTransform.ScaleYProperty, bl); } c.Children.Add(eyes);
        path("M64 150 218 78 222 92 82 164Z", "#8a6a50"); path("M376 156 226 78 222 92 360 170Z", "#6b4f3a"); path("M54 146 212 62Q222 57 232 62L388 150 378 160 224 78 66 154Z", "#74281c"); path("M212 62Q222 57 232 62L228 80H216Z", "#9c3b28"); path("M118 196c-4-12 2-22 10-22 6 0 8 6 8 12 2-8 14-8 14 2 4-6 13-4 12 6l-2 8Z", "#cdae90"); path("M288 200c-2-12 3-20 11-20 6 0 8 6 7 12 4-7 14-6 13 4 5-5 12-2 10 8l-2 4Z", "#b3937a"); path("M340 214q10 26 2 58l8-6 8 7q6-32-4-60Z", "#a83a26"); return new Viewbox { Child = c };
    }
}
