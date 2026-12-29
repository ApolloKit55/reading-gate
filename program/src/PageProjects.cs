// Reading Gate: Projects. What's being read now, what's waiting, what's finished, and what's shelved, with your own notes on each.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

public class ProjectsPage : Page {
    string asking = ""; readonly HashSet<string> open = new HashSet<string>();
    readonly HashSet<string> told = new HashSet<string>();   // cards that said their date had moved. Once is enough.
    void Told() { foreach (var id in told) Send("projectSeen", "id", id); told.Clear(); }
    public override void Opened() { Told(); Send("projectChoices"); if (E.Achievements == null) Send("achieve"); asking = ""; open.Clear(); } public override void Closed() { Told(); }
    public override string Sig() { var a = E.Achievements; return asking + "|" + string.Join("|", new List<string>(open).ToArray()) + J.Write(S.O("projects"), false).GetHashCode() + S.B("closed") + E.Choices.Count + (a == null ? "" : J.Write(a.O("all").A("books"), false).GetHashCode().ToString()); }
    public static string When(string iso) { var d = Dt.Parse(iso); return d == null ? "" : Dt.Fmt(d.Value, "ddd, MMM d") + " at " + Dt.Time(d.Value); }
    static string Day(string iso) { var d = Dt.Parse(iso); return d == null ? "" : d.Value.Year == DateTime.Now.Year ? Dt.Short(d.Value) : Dt.Fmt(d.Value, "MMM d, yyyy"); }
    static string N(double n) { return Words.N0(n); }
    void Clear() { asking = ""; Again(); }
    Jo Choice(string key) { return E.Choices.Find(k => k.S("key") == key); }
    string CoverOf(string key) { string c = DayView.CoverOf(S, E, key); if (c != "") return c; foreach (var b in Books()) if (b.S("key") == key) return b.S("cover"); return ""; }
    List<Jo> Books() { var a = E.Achievements; return a == null ? new List<Jo>() : new List<Jo>(a.O("all").Os("books")); }

    public override UIElement Build() {
        var pr = S.O("projects"); var p = new StackPanel { MaxWidth = 1240 }; if (pr.B("broken")) p.Children.Add(Ui.Tx("The projects file couldn't be read, so projects are paused. Health, in Options, has what to do.", 17, "red"));
        // ---- reading now ----
        p.Children.Add(Head("Reading now", "", null, 0)); var g = Tiles(3); int used = 0; foreach (var x in pr.Os("list")) { Tile(g, Active(x)); if (!x.Has("done")) used++; } int free = pr.I("slots") - used;
        if (free > 0) { var t = Ui.V(Ui.Tx(free == 1 ? "One slot open." : free + " slots open.", 18, "tx", true), Ui.Tx("Start something from Waiting whenever you're ready. An empty slot is fine too.", 15.5, "dim")); t.VerticalAlignment = VerticalAlignment.Center; Tile(g, Dashed(t)); } p.Children.Add(g);
        // ---- waiting ----
        var ws = new List<Jo>(pr.Os("waiting")); var add = Ui.Ghost("Add a book or game", () => new ProjectForm(W, null).Show(), 16); p.Children.Add(Head("Waiting", ws.Count == 0 ? "" : Words.S(ws.Count, "title", "titles"), add, 30));
        p.Children.Add(ws.Count == 0 ? Ui.Tx("Nothing waiting.", 16, "dim") : Grouped(ws, (l, x) => Row(l, x, "w:" + x.S("id"), x.S("late") == "true" ? "needs a new date" : x.S("when") != "" ? "starts " + Day(x.S("when")) : "", true, Waits)));
        // ---- finished ----
        var shelf = new List<Jo>(pr.Os("shelf")); var off = new HashSet<string>(); foreach (var x in shelf) off.Add(x.S("key")); foreach (var x in pr.Os("list")) if (!x.Has("done")) off.Add(x.S("key")); var done = Books().FindAll(b => b.S("how") != "routes" || !off.Contains(b.S("key"))); if (E.Achievements == null) foreach (var x in pr.Os("finished")) done.Add(x);
        var rows = new List<Jo>(); foreach (var b in done) rows.Add(new Jo().Set("name", b.S("title")).Set("title", b.S("full") != "" ? b.S("full") : b.S("title")).Set("key", b.S("key")).Set("src", b.S("src")).Set("total", b.Has("chars") ? b.N("chars") : b.N("total")).Set("at", b.S("at")).Set("began", b.S("began")).Set("author", b.S("author")).Set("note", b.S("note")).Set("plain", b.Has("plain") ? b.S("plain") : b.S("src") == "gsm" ? "Visual novel" : "Book").Set("cover", b.S("cover")));
        Comparison<Jo> late = (a, b) => string.CompareOrdinal(b.S("at"), a.S("at")); rows.Sort(late); Action<List<UIElement>, Jo> over = (l, x) => Row(l, x, "f:" + x.S("key") + x.S("at"), (x.S("through") != "" ? "read through " + Day(x.S("through")) : (x.B("shelved") ? "shelved " : "finished ") + Day(x.S("at"))), false, Over);
        p.Children.Add(Head("Finished", rows.Count == 0 ? "" : Words.S(rows.Count, "title", "titles"), null, 30)); p.Children.Add(rows.Count == 0 ? Ui.Tx("What you finish shows up here.", 16, "dim") : Grouped(rows, over));
        // ---- shelved ----
        var away = new List<Jo>(); foreach (var x in shelf) { var y = new Jo(); foreach (var kv in x) y[kv.Key] = kv.Value; away.Add(y.Set("shelved", true)); } away.Sort(late);
        p.Children.Add(Head("Shelved", away.Count == 0 ? "" : Words.S(away.Count, "title", "titles"), null, 30)); p.Children.Add(away.Count == 0 ? Ui.Tx("Nothing shelved. A title you set aside goes here, and keeps its place.", 16, "dim") : Grouped(away, over));
        // ---- the totals, in the page's order ----
        p.Children.Add(Head("Totals", "", null, 30)); p.Children.Add(Totals(pr, ws, done, shelf));
        return Ui.M(Ui.Scroll(Ui.M(p, 0, 0, 14, 60)), 46, 20, 34, 0);
    }
    static UIElement Head(string a, string b, UIElement right, double top) { var h = Ui.H(Ui.Tx(a, 22, "acc", true), b != "" ? Ui.M(Ui.Tx(b, 16, "dim"), 16, 4) : null); if (right != null) ((FrameworkElement)right).VerticalAlignment = VerticalAlignment.Center; return Ui.M(Ui.Cols("* auto", h, right), 0, top, 0, 10); }
    static Grid Tiles(int n) { var g = new Grid(); for (int i = 0; i < n; i++) g.ColumnDefinitions.Add(new ColumnDefinition()); g.Margin = new Thickness(-8, 0, -8, 0); g.Tag = 0; return g; }
    static void Tile(Grid g, FrameworkElement e) { int n = (int)g.Tag, c = g.ColumnDefinitions.Count; if (n % c == 0) g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); e.Margin = new Thickness(8); g.Children.Add(Ui.At(e, n % c, n / c)); g.Tag = n + 1; }
    static FrameworkElement Dashed(UIElement c) { var g = new Grid { MinHeight = 170 }; g.Children.Add(new Rectangle { Stroke = T.B("line"), StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 4, 3 }, RadiusX = 16, RadiusY = 16 }); g.Children.Add(Ui.M((FrameworkElement)c, 26, 16, 26, 16)); return g; }
    // Novels first, then a small divider, then VNs.
    static UIElement Grouped(List<Jo> all, Action<List<UIElement>, Jo> row) {
        var l = new List<UIElement>(); foreach (var x in all) if (x.S("src") != "gsm") row(l, x); int at = l.Count; foreach (var x in all) if (x.S("src") == "gsm") row(l, x);
        var v = new StackPanel(); for (int i = 0; i < l.Count; i++) { if (i == at && i > 0) { var r = new Rectangle { Height = 2, Fill = T.B("line"), VerticalAlignment = VerticalAlignment.Center }; v.Children.Add(Ui.M(Ui.Cols("auto 14 *", Ui.Even(Ui.Tx("Visual novels", 15, "dim")), null, r), 12, 12, 12, 6)); } else if (i > 0) v.Children.Add(new Rectangle { Height = 1, Fill = T.B("line"), Opacity = 0.6 }); v.Children.Add(l[i]); } return new Border { Child = v, Background = T.Glass, BorderBrush = T.B("glassline"), BorderThickness = new Thickness(1.4), CornerRadius = new CornerRadius(16), Padding = new Thickness(6) }; }
    static Ellipse Dot(bool on) { return new Ellipse { Width = 9, Height = 9, Fill = T.B("acc"), VerticalAlignment = VerticalAlignment.Center, Visibility = on ? Visibility.Visible : Visibility.Hidden, ToolTip = "Has a note" }; }

    // ---- a line in a list: a cover, a name, and what little else says something. A click opens it. ----
    void Row(List<UIElement> into, Jo x, string id, string when, bool dim, Func<Jo, Ellipse, UIElement> more) {
        bool on = open.Contains(id); string cov = x.S("cover") != "" ? x.S("cover") : CoverOf(x.S("key")); var c = Ui.Cover(cov, "", 38, 54); c.VerticalAlignment = VerticalAlignment.Center; if (dim && !on) c.Opacity = 0.8; var dot = Dot(Notes.Of(x.S("key")) != ""); var nm = Ui.Tx(x.S("name"), 18.5, "tx", on); nm.VerticalAlignment = VerticalAlignment.Center; var arrow = Ui.Arrow(on);
        Func<string, string, UIElement> side = (s, col) => { var t = Ui.Tx(s, 16, col); t.HorizontalAlignment = HorizontalAlignment.Right; t.VerticalAlignment = VerticalAlignment.Center; return t; };
        var b = new Btn(Ui.Cols("38 16 * 100 190 34 26", c, null, x.B("loose") ? (UIElement)Ui.Even(Ui.Wrap(nm, Ui.M(Ui.Even(Ui.Loose()), 16))) : nm, x.N("total") > 0 && !x.B("loose") ? side(N(x.N("total")), "dim") : null, when != "" ? side(when, when.StartsWith("starts") || when.StartsWith("needs") ? "acc" : "dim") : null, Ui.M(Center(dot), 14), arrow), on ? "well" : null, "hover", null, 11, new Thickness(12, 7, 12, 7)); AutomationProperties.SetName(b, x.S("name")); b.Click += () => { if (!open.Remove(id)) open.Add(id); asking = ""; Again(); };
        if (!on) { into.Add(b); return; } into.Add(Ui.V(b, Ui.M(Ui.Cols("124 26 * 30 1.05*", Ui.Cover(cov, x.S("name"), 124, 178), null, more(x, dot), null, NoteBox(x, dot, 150)), 66, 14, 22, 20)));
    }
    static FrameworkElement Center(FrameworkElement e) { e.HorizontalAlignment = HorizontalAlignment.Center; return e; }
    public static UIElement NoteBox(Jo x, Ellipse dot, double h) {
        string key = x.S("key"); var said = Ui.Tx("", 15, "green"); var t = Ui.Area(Notes.Of(key), "Anything you like: why you added it, what mood it's for, or what you thought of it.", h); t.MaxHeight = 420; AutomationProperties.SetName(t, "Notes on " + x.S("name"));
        t.TextChanged += (s, e) => { if (t.Text == Notes.Of(key)) return; Notes.Set(key, t.Text); if (dot != null) dot.Visibility = t.Text.Trim() != "" ? Visibility.Visible : Visibility.Hidden; said.Text = "Saved"; }; return Ui.V(Ui.Cols("* auto", Ui.Tx("Notes", 15.5, "dim"), said), Ui.M(t, 0, 4));
    }
    UIElement Title(Jo x) { var c = Choice(x.S("key")); string au = x.S("author") != "" ? x.S("author") : c != null ? c.S("author") : ""; return Ui.V(Ui.Tx(Words.CleanTitle(x.S("title")), 20, "tx", true), Ui.M(Ui.Tx((au != "" ? au + " · " : "") + (x.S("src") == "gsm" ? "VN" : "Book") + (x.N("total") > 0 ? " · " + N(x.N("total")) + " characters" : ""), 16, "dim"), 0, 2, 0, 8)); }

    UIElement Waits(Jo x, Ellipse dot) {
        string id = x.S("id"); var v = Ui.V(Title(x)); if (x.B("late")) v.Children.Add(Ui.Tx("Its start date came with no slot open, so it's waiting for a new one.", 16, "acc")); else if (x.S("when") != "") v.Children.Add(Ui.Tx("Starts " + Day(x.S("when")), 16)); if (x.S("by") != "") v.Children.Add(Ui.Tx("Finish " + Talk.Goal(new Jo().Set("mode", "date").Set("by", x.S("by")).Set("kind", x.S("kind"))), 16)); else if (x.I("mins") > 0) v.Children.Add(Ui.Tx(Talk.Goal(new Jo().Set("mode", "rate").Set("mins", x.I("mins")).Set("kind", x.S("kind"))), 16)); var back = x.T("backAt");
        int act = 0; foreach (var y in S.O("projects").Os("list")) if (!y.Has("done")) act++; var w = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) }; bool room = act < S.O("projects").I("slots") && !S.B("closed") && back == null; if (room) w.Children.Add(Ui.M(Ui.Solid("Start it now", () => { open.Clear(); Send("projectWaitStart", "id", id); }, 17), 0, 0, 10, 8)); w.Children.Add(Ui.M(Ui.Ghost("Change", () => new TitleMenu(W, "waiting", x).Show(), 17), 0, 0, 10, 8)); var rm = Ui.Link("Take it off the list", () => { asking = "off" + id; Again(); }, 16); rm.VerticalAlignment = VerticalAlignment.Center; w.Children.Add(Ui.M(rm, 0, 0, 0, 8)); v.Children.Add(w);
        if (!room) v.Children.Add(Ui.Tx(back != null ? "You finished it lately, so it can start again " + Day(x.S("backAt")) + "." : S.B("closed") ? "It can start once the day does." : "All the slots are taken right now.", 15.5, "dim")); if (asking == "off" + id) { var a = new StackPanel(); Ui.Ask("Take it off the list? Your notes on it are kept.", "Take it off", () => { asking = ""; Send("projectWaitRemove", "id", id); }, a, Clear); v.Children.Add(a); } return v;
    }
    UIElement Over(Jo x, Ellipse dot) {
        var v = Ui.V(Title(x)); string key = x.S("key"); string be = x.S("began") != "" ? x.S("began") : x.S("added"); if (be != "") v.Children.Add(Ui.Tx("Started " + Day(be), 16));
        if (!x.B("shelved")) { v.Children.Add(Ui.Tx("Finished " + Day(x.S("at")), 16)); if (x.S("note") != "" && x.S("note") != "Visual novel" && x.S("note") != "Book") v.Children.Add(Ui.Tx(x.S("note"), 16, "acc")); v.Children.Add(Ui.M(Left(Ui.Ghost("Change", () => new TitleMenu(W, "done", x).Show(), 17)), 0, 14)); return v; }
        if (x.B("loose")) v.Children.Add(Ui.M(Ui.Wrap(Ui.Loose()), 0, 0, 0, 6)); if (x.S("through") != "") v.Children.Add(Ui.Tx("Read through " + Day(x.S("through")), 16)); else v.Children.Add(Ui.Tx("Shelved " + Day(x.S("at")) + (x.N("total") > 0 && x.N("pos") > 0 && !x.B("loose") ? ", " + Math.Min(100, Math.Floor(100 * x.N("pos") / x.N("total"))) + "% read" : ""), 16)); foreach (var b in Books()) if (b.S("key") == key && b.S("note") != "") v.Children.Add(Ui.Tx(b.S("note") + ", finished " + Day(b.S("at")), 16, "acc")); v.Children.Add(Ui.Tx(x.S("through") != "" ? "Taking it out again starts a normal read, from the first page." : "It keeps your place.", 16, "dim"));
        var w = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) }; w.Children.Add(Ui.M(Ui.Ghost("Take it out", () => new ProjectForm(W, Choice(key) ?? new Jo().Set("key", key).Set("title", x.S("title")).Set("total", x.N("total"))).Show(), 17), 0, 0, 10, 8)); w.Children.Add(Ui.M(Ui.Ghost("Change", () => new TitleMenu(W, "shelved", x).Show(), 17), 0, 0, 12, 8)); var hd = Ui.Link("Hide it from here", () => Send("projectShelfHide", "key", key), 16); hd.VerticalAlignment = VerticalAlignment.Center; w.Children.Add(Ui.M(hd, 0, 0, 0, 8)); v.Children.Add(w); return v;
    }

    // ---- a card for each one on the go ----
    FrameworkElement Active(Jo x) {
        string id = x.S("id"); double pos = x.N("pos"), tot = x.N("total"); bool fin = x.Has("done"), loose = x.B("loose"); var dot = Dot(Notes.Of(x.S("key")) != ""); var dots = new Btn(Ui.Mid("•••", 15, "tx", true), null, "hover", "acc", 9, new Thickness(10, 5, 10, 6)) { VerticalAlignment = VerticalAlignment.Top, ToolTip = Ui.Tip("Name, goal, notes, cover, and the rest") }; AutomationProperties.SetName(dots, "More: " + x.S("name")); dots.Click += () => new TitleMenu(W, "active", x).Show();
        var t = new StackPanel(); t.Children.Add(Ui.Cols("auto 16 * auto", Ui.Cover(CoverOf(x.S("key")), x.S("name"), 78, 112), null, Ui.V(Ui.Tx(x.S("name"), 19, "tx", true), Ui.Tx(fin ? "Finished" : char.ToUpperInvariant(Talk.Goal(x)[0]) + Talk.Goal(x).Substring(1), 16, fin ? "green" : "dim"), loose ? Ui.M(Ui.Wrap(Ui.Loose()), 0, 8) : null, Ui.M(Left(dot), 0, 6)), fin ? null : dots));
        if (loose) t.Children.Add(Ui.M(Ui.Tx(Words.Hm(x.N("looseMin")) + " so far", 16), 0, 14)); else if (tot > 0) { t.Children.Add(Ui.M(Ui.Bar(10, "well", pos / tot, "acc"), 0, 14, 0, 6)); t.Children.Add(Ui.Tx(N(pos) + " of " + N(tot) + " · " + Math.Floor(100 * pos / tot) + "%", 16)); } else t.Children.Add(Ui.M(Ui.Tx(N(pos) + " characters so far", 16), 0, 12)); if (x.S("err") != "") t.Children.Add(Ui.Tx("Can't read it: " + x.S("err") + ".", 15.5, "red"));
        if (x.S("mode") != "open" && !fin && x.B("today")) t.Children.Add(Ui.Tx(x.B("met") ? "Done for today" : x.I("mins") > 0 ? Words.Hm(x.N("shareMin") - x.N("leftMin")) + " of " + Words.Hm(x.N("shareMin")) + " today" : Words.Hm(x.N("shareMin")) + " today · " + N(x.N("due")), 16, x.B("met") ? "green" : "dim"));
        double kept = fin ? 0 : x.N("kept"), mins = x.N("mins"); if (kept >= 1) { double days = Math.Floor((kept + 0.01) / mins); t.Children.Add(Ui.Tx(Words.Hm(kept) + " ahead, so " + (days < 1 ? "tomorrow only asks for " + Words.Hm(Math.Ceiling(mins - kept)) : days < 2 ? "tomorrow asks for nothing" : "the next " + Words.Count(days) + " days ask for nothing") + ".", 16, "acc")); }
        // A Flexible date that moved says so once. A Firm one that can't be met any more says so until it's changed, and that starts today.
        if (x.S("was") != "" && !fin) { told.Add(id); string was = Dt.Short(Dt.Of(x.S("was"))); t.Children.Add(Ui.M(Ui.Tx(x.S("mode") == "open" ? was + " passed, so it has no date now." : "The date moved from " + was + ", so it still asks for about " + Words.Hm(x.N("askMin")) + " a day.", 17), 0, 12)); }
        if (x.B("noFit")) {
            string to = x.S("projected"); t.Children.Add(Ui.M(Ui.Tx(Dt.Short(Dt.Of(x.S("by"))) + " doesn't fit any more. The most it asks for is " + Words.Hm(x.N("askMin")) + " a day, and that finishes around " + Dt.Short(Dt.Of(to)) + ".", 17), 0, 12, 0, 10)); var w = new WrapPanel(); w.Children.Add(Ui.M(Ui.Solid("Move it to " + Dt.Short(Dt.Of(to)), () => Send("projectChange", "id", id, "mode", "date", "by", to, "kind", "firm"), 16), 0, 0, 10, 8)); w.Children.Add(Ui.M(Ui.Ghost("Make it Flexible", () => Send("projectChange", "id", id, "mode", "date", "by", x.S("by"), "kind", "flexible"), 16), 0, 0, 10, 8)); w.Children.Add(Ui.M(Ui.Ghost("Shelve it", () => { asking = "away" + id; Again(); }, 16), 0, 0, 0, 8)); t.Children.Add(w);
            if (asking == "away" + id) { var ask0 = new StackPanel(); t.Children.Add(ask0); Ui.Ask("Back on the shelf now? It keeps your place.", "Shelve it", () => { asking = ""; Send("projectDrop", "id", id); }, ask0, Clear); }
        }
        foreach (var q in x.Os("pending")) { string w = q.S("what"); t.Children.Add(Ui.M(Ui.Wrap(Ui.M(Ui.Tx(Later(x, q), 15.5, "acc"), 0, 3, 6), Ui.Link("Keep it as it is", () => Send("projectKeep", "id", id, "what", w), 15.5)), 0, 6)); }
        return Ui.Card(t, 22, 16);
    }
    // A change that's waiting out its week, in words.
    public static string Later(Jo x, Jo q) {
        string at = When(q.S("at")) + ".", m = q.S("mode"); if (q.S("what") == "drop") return "Goes back on the shelf " + at; if (m == "open") return (x.S("mode") == "rate" ? "Its daily amount" : "Its date") + " comes off " + at;
        bool same = m == x.S("mode") && q.S("by") == x.S("by") && q.I("mins") == x.I("mins") && (m != "rate" || q.I("mins") > 0 || q.N("rate") == x.N("rate")); if (same) return "Becomes " + (q.S("kind") == "flexible" ? "Flexible " : "Firm ") + at;
        return (m == "date" ? "Moves to " + Dt.Short(Dt.Of(q.S("by"))) : "Goes to " + (q.I("mins") > 0 ? Words.HmPlain(q.N("mins")) : N(q.N("rate"))) + " a day") + (q.S("kind") != x.S("kind") ? " and becomes Flexible " : " ") + at;
    }
    static FrameworkElement Left(FrameworkElement e) { e.HorizontalAlignment = HorizontalAlignment.Left; return e; }

    UIElement Totals(Jo pr, List<Jo> ws, List<Jo> done, List<Jo> shelf) {
        double left = 0, read = 0, wait = 0, fin = 0, sh = 0; int act = 0, wn = 0; foreach (var x in pr.Os("list")) if (!x.Has("done")) { act++; if (x.B("loose")) continue; read += x.N("pos"); left += Math.Max(0, x.N("total") - x.N("pos")); } foreach (var x in ws) { wait += x.N("total"); wn++; } foreach (var b in done) fin += b.Has("chars") ? b.N("chars") : b.N("total"); foreach (var x in shelf) if (!x.B("loose")) sh += x.N("pos");
        var l = Ui.V(Ui.Tx("Left to read", 16, "dim"), Ui.Mixed(38, N(left + wait), "tx!", "  characters", "dim"), Ui.Tx(N(left) + " in what you're reading, and " + N(wait) + " in Waiting.", 16, "dim"));
        var r = new StackPanel(); Action<string, string, int, string> row = (c, n, k, s) => { var e = new Ellipse { Width = 12, Height = 12, Fill = T.B(c), VerticalAlignment = VerticalAlignment.Center }; var q = Ui.Even(Ui.Tx(N(k), 17)); q.HorizontalAlignment = HorizontalAlignment.Right; var z = Ui.Even(Ui.Tx(s, 17)); z.HorizontalAlignment = HorizontalAlignment.Right; if (r.Children.Count > 0) r.Children.Add(Ui.Rule(6, 6)); r.Children.Add(Ui.Cols("26 * 60 170", e, Ui.Even(Ui.Tx(n, 17)), q, z)); }; row("acc", "Reading", act, N(read) + " read"); row("dim", "Waiting", wn, N(wait)); row("green", "Finished", done.Count, N(fin)); row("line", "Shelved", shelf.Count, N(sh) + " read"); return Ui.M(Ui.Cols("1.2* 16 *", Ui.Card(l, 24, 16), null, Ui.Card(r, 24, 16)), 0, 0);
    }
}
