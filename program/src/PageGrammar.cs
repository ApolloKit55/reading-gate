// Reading Gate: all the grammar. Every point there is, in the book's order, and a label on each that you can change right there.
// Clicking a point opens its page from the book. The list grows as it's scrolled, because all of it at once is a lot to draw.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

public class GrammarPage : Page {
    static readonly string[][] Kinds = { new[] { "", "All" }, new[] { "new", GPoint.Words("new") }, new[] { "shaky", GPoint.Words("shaky") }, new[] { "solid", GPoint.Words("solid") }, new[] { "proven", GPoint.Words("proven") }, new[] { "skip", GPoint.Words("skip") } };
    const int First0 = 50; string kind = "", level = "", find = "", open = "", pick = "", next = ""; int show = First0, shown = 3;
    readonly Dictionary<string, string> said = new Dictionary<string, string>();   // labels changed here, until the engine has them, too
    readonly Dictionary<string, Dictionary<string, string>> was = new Dictionary<string, Dictionary<string, string>>();   // a lesson marked all at once: what its points were before
    readonly Dictionary<string, Border> rows = new Dictionary<string, Border>(); readonly Dictionary<string, Border> heads = new Dictionary<string, Border>(); StackPanel list; WrapPanel chips; ScrollViewer roll; List<GPoint> fits = new List<GPoint>(); int drawn; string head = "";
    public override string Sig() { return "grammar" + E.Grammar.Count; }
    public override void Opened() { said.Clear(); was.Clear(); open = pick = next = find = ""; show = First0; }
    string Stand(GPoint g) { string s; if (said.TryGetValue(g.Id, out s)) { if (g.Stand != s && !(s == "solid" && g.Stand == "proven")) return s; said.Remove(g.Id); } return g.Stand; }
    static string Place(GPoint g) { return g.Level + ", lesson " + g.Lesson; }
    public override UIElement Build() {
        var back = Ui.Ghost("Back to Today", () => W.Go("today"), 16); if (E.Grammar.Count == 0) { var no = Ui.V(Ui.Mid("There’s no grammar list here.", 24, "tx", true), Ui.M(back, 0, 18)); no.VerticalAlignment = VerticalAlignment.Center; no.HorizontalAlignment = HorizontalAlignment.Center; return no; }
        var q = Ui.Input(find, "Find a point", 290); q.HorizontalAlignment = HorizontalAlignment.Right; q.VerticalAlignment = VerticalAlignment.Center; q.TextChanged += (s, e) => { if (find == q.Text.Trim()) return; find = q.Text.Trim(); Fresh(); };
        chips = new WrapPanel(); list = new StackPanel(); roll = Ui.Scroll(Ui.M(list, 0, 0, 14, 30)); roll.ScrollChanged += (s, e) => { if (roll.IsLoaded && drawn < fits.Count && roll.VerticalOffset + roll.ViewportHeight > roll.ExtentHeight - 900) { show = drawn + 40; Grow(); } };
        Chips(); Fill(); var c = Ui.Card(Ui.Rows("auto auto auto *", Ui.Cols("auto 20 * 16 auto", back, null, Ui.Even(Ui.Tx("All grammar", 26, "tx", true)), null, q), Ui.M(chips, 0, 14, 0, 6), Ui.Rule(), roll), 28); c.Padding = new Thickness(28, 18, 18, 0); return Ui.M(c, 46, 22, 46, 18);
    }
    Btn Chip(string s, string n, bool hot, Action a) { var t = Ui.Mixed(15, s, hot ? "ink!" : "tx!", n == "" ? "" : "  " + n, hot ? "ink" : "dim"); t.LineHeight = double.NaN; var b = new Btn(t, hot ? "acc" : null, hot ? "acc" : "hover", hot ? "acc" : "edge", 19, new Thickness(14, 8, 14, 9)) { Margin = new Thickness(0, 0, 8, 8) }; AutomationProperties.SetName(b, s + (hot ? ", on" : "")); b.Click += a; return b; }
    void Chips() {
        var n = new Dictionary<string, int>(); foreach (var g in E.Grammar) { string s = Stand(g); n[s] = (n.ContainsKey(s) ? n[s] : 0) + 1; } chips.Children.Clear();
        foreach (var k in Kinds) { string x = k[0]; chips.Children.Add(Chip(k[1], Words.N0(x == "" ? E.Grammar.Count : n.ContainsKey(x) ? n[x] : 0), kind == x, () => { kind = kind == x ? "" : x; Fresh(); })); }
        foreach (var l in new[] { "N5", "N4", "N3", "N2", "N1" }) { string x = l; var b = Chip(l, "", level == l, () => { level = level == x ? "" : x; Fresh(); }); if (l == "N5") b.Margin = new Thickness(16, 0, 8, 8); chips.Children.Add(b); }
    }
    // Something else is being looked for, so it starts at the top again.
    void Fresh() { show = First0; open = pick = ""; Chips(); Fill(); roll.ScrollToTop(); }
    void Fill() {
        string f = Words.Fold(find); fits = E.Grammar.FindAll(g => (find == "" || Words.Fold(g.Name).Contains(f) || g.Means.IndexOf(find, StringComparison.OrdinalIgnoreCase) >= 0) && (kind == "" || Stand(g) == kind) && (level == "" || g.Level == level)); list.Children.Clear(); rows.Clear(); heads.Clear(); drawn = 0; head = "";
        if (fits.Count == 0) { list.Children.Add(Ui.M(Ui.Tx(find == "" && level == "" && kind == "proven" ? "Nothing yet. A point gets here by itself, once you’ve read it right in a new sentence more than a month after its lesson." : find == "" && level == "" && kind == "skip" ? "Nothing’s skipped." : "Nothing matches that.", 17, "dim"), 0, 24)); return; } Grow();
    }
    void Grow() {
        for (; drawn < fits.Count && drawn < show; drawn++) {
            var g = fits[drawn]; string h = Place(g); if (h != head) { head = h; var b = new Border { Margin = new Thickness(0, drawn == 0 ? 10 : 22, 0, 2) }; heads[h] = b; list.Children.Add(b); Head(h); } else list.Children.Add(Ui.Rule());
            var r = new Border { Padding = new Thickness(0, 6, 0, 6) }; rows[g.Id] = r; list.Children.Add(r); Row(g);
        }
    }
    // A lesson's name, and marking all of it at once. It can be put back until you leave the page.
    void Head(string h) {
        Border b; if (!heads.TryGetValue(h, out b)) return; Btn all = null;
        if (was.ContainsKey(h)) all = Ui.Link("Put them back", () => { var o = was[h]; was.Remove(h); Set(o); }, 15.5);
        else if (find == "" && kind == "") { var o = new Dictionary<string, string>(); foreach (var g in E.Grammar) if (Place(g) == h) { string s = Stand(g); if (s == "new" || s == "shaky") o[g.Id] = s; } if (o.Count > 0) all = Ui.Link("I know this whole lesson", () => { var to = new Dictionary<string, string>(); foreach (var k in o.Keys) to[k] = "solid"; was[h] = o; Set(to); }, 15.5); }
        var t = Ui.Even(Ui.Tx(h, 17, "acc", true)); b.Child = all == null ? (UIElement)t : Ui.Cols("* auto", t, all); b.MinHeight = 34;
    }
    void Set(Dictionary<string, string> to, bool one = false) {
        var l = new Jo(); var hs = new List<string>(); foreach (var kv in to) { said[kv.Key] = kv.Value; l[kv.Key] = kv.Value; } Send("grammarLabel", "set", l); pick = ""; Chips();
        foreach (var k in to.Keys) { var g = E.Grammar.Find(x => x.Id == k); Row(g); if (g != null && !hs.Contains(Place(g))) hs.Add(Place(g)); } foreach (var h in hs) { if (one) was.Remove(h); Head(h); }
    }
    static string Ink(string s) { return s == "new" ? "acc" : s == "proven" ? "green" : s == "shaky" ? "tx" : "dim"; }
    // One point: its name, its label, and whichever of the two is open under it.
    void Row(GPoint g) {
        Border b; if (g == null || !rows.TryGetValue(g.Id, out b)) return; string id = g.Id, st = Stand(g); bool isOpen = open == id, picking = pick == id;
        var nm = new Btn(Ui.V(Ui.Tx(g.Name, 19, "tx", true), Ui.Tx(g.Means, 15.5, "dim")), isOpen ? "well" : null, "hover", null, 10, new Thickness(10, 6, 10, 7)); AutomationProperties.SetName(nm, g.Name + (isOpen ? ", open" : "")); nm.Click += () => Turn(isOpen ? "" : id, "");
        var w = Ui.Even(Ui.Tx(GPoint.Words(st), 16, Ink(st), true)); w.TextWrapping = TextWrapping.NoWrap; var lb = new Btn(Ui.Cols("* auto", w, Ui.Arrow(picking)), picking ? "well" : null, "hover", st == "new" ? "acc" : st == "proven" ? "green" : "edge", 10, new Thickness(14, 9, 14, 10)) { MinWidth = 148, VerticalAlignment = VerticalAlignment.Center }; AutomationProperties.SetName(lb, g.Name + ": " + GPoint.Words(st) + ". Change it"); lb.Click += () => Turn("", picking ? "" : id);
        var v = Ui.V(Ui.Cols("* 16 auto", nm, null, lb));
        if (picking) {
            var c = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right }; foreach (var k in new[] { "new", "shaky", "solid", "skip" }) { if (k == "solid" && st == "proven") continue; string x = k; bool hot = st == k; var o = new Btn(Ui.Mid(k == "skip" ? "Skip for now" : GPoint.Words(k), 16, hot ? "ink" : "tx", true), hot ? "acc" : "well", hot ? "acc" : "hover", hot ? "acc" : "edge", 10, new Thickness(16, 9, 16, 10)) { Margin = new Thickness(10, 0, 0, 0) }; o.Click += () => { if (x == st) Turn("", ""); else Set(new Dictionary<string, string> { { id, x } }, true); }; c.Children.Add(o); }
            v.Children.Add(Ui.M(c, 0, 8, 0, 4)); if (st == "proven") v.Children.Add(Ui.M(Right(Ui.Tx("You proved this one. Picking another label takes that off, and only a lesson puts it back.", 15.5, "dim")), 0, 2, 0, 4));
        }
        if (isOpen) {
            var p = new StackPanel();
            var n = GrammarNotes.Of(id); if (n != null) GramCard.Explain(p, n, shown, () => { shown = 99; Row(g); }); else p.Children.Add(Ui.Tx("There’s no explanation saved for this one.", 17, "dim")); v.Children.Add(new Border { Child = p, Background = T.B("card2"), CornerRadius = new CornerRadius(12), Padding = new Thickness(20, 16, 20, 18), Margin = new Thickness(0, 8, 0, 6) });
        }
        b.Child = v;
    }
    static TextBlock Right(TextBlock t) { t.TextAlignment = TextAlignment.Right; return t; }
    // Only one point is open at a time, or having its label changed.
    void Turn(string o, string p) { var again = new List<string> { open, pick, o, p }; if (o != open) shown = 3; open = o; pick = p; foreach (var id in again) if (id != "") Row(E.Grammar.Find(g => g.Id == id)); }

}
