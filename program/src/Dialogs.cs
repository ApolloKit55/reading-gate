// Reading Gate: the panels that open over a page: logging, picking a grammar point, and starting a project.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public class Composer {
    readonly Win W; readonly RGroup g; readonly Action<bool> then; readonly Jo carry; string day; TextBox h, m, chars, note; TextBlock err, meta; Btn send; readonly HashSet<string> tags = new HashSet<string>(); double min, ch; int seq; bool picked, here; readonly string looseTag = "", no = "";   // here: tagged as a loose read in the Gate alone, for when NihongoTracker has no tag for it
    public Composer(Win w, RGroup g, Action<bool> then) { W = w; this.g = g; this.then = then; here = g.Loose != ""; carry = Nt.CarryFor(g); var x = Nt.Crossing(g); day = x != null ? Nt.Suggest(g, x) : null; var st = g.Carry != null ? new LogStat { State = "none" } : Nt.Status(g); min = Math.Max(1, Math.Round((st.State == "more" ? st.LeftMin : g.Min) + (carry != null ? carry.N("min") : 0))); ch = Math.Round((st.State == "more" ? st.LeftChars : g.Chars) + (carry != null ? carry.N("chars") : 0)); foreach (var t in Nt.Tags) { string n = t.S("name"); if ((g.Tag == "raw" && n == "Raw Reading") || (g.Tag == "audio" && n.IndexOf("audiobook", StringComparison.OrdinalIgnoreCase) >= 0)) tags.Add(t.S("_id")); if (Nt.IsLoose(n) && looseTag == "") { looseTag = t.S("_id"); if (g.Loose != "") tags.Add(looseTag); } } if (g.Loose != "") ch = Math.Round(g.Raw); if (g.Src == "hoshi" && w.S.O("loose") != null) no = w.S.O("loose").O("no").S(g.Key); }
    // A loose read: only its time is sent. Its tag on NihongoTracker and the session's here go together.
    bool Loose { get { return g.Loose == "read" || (looseTag != "" ? tags.Contains(looseTag) : here); } }
    void Match2() { if (g.Src != "hoshi" || g.Loose == "read" || no != "" || Loose == (g.Loose != "")) return; var ds = new List<string>(); if (g.Carry == null) ds.Add(g.Date); foreach (var x in new[] { g.Carry, carry }) if (x != null) foreach (var y in x.A("dates")) ds.Add(J.Str(y)); foreach (var y in ds) W.E.Send(new Jo().Set("cmd", "looseDay").Set("key", g.Key).Set("date", y).Set("on", Loose)); }
    public void Show() { picked = !g.Titled || Nt.Titles.O(g.Key) != null; Draw(); }
    void Draw() { if (picked) Form(); else Match(); }
    void End(bool more) { W.Shut(); if (then != null) then(more); }
    static string Num(TextBox t) { var s = ""; foreach (char c in t.Text) if (char.IsDigit(c)) s += c; return s == "" ? "0" : s.Length > 8 ? s.Substring(0, 8) : s; }
    void Keep() { if (h == null) return; min = Math.Max(1, 60 * double.Parse(Num(h)) + double.Parse(Num(m))); if (chars != null) ch = double.Parse(Num(chars)); }
    void Form() {
        var map = Nt.Titles.O(g.Key) ?? new Jo(); var p = new StackPanel(); p.Children.Add(Ui.Lab("Log to NihongoTracker")); p.Children.Add(Ui.M(Ui.Tx(Talk.Name(W.S, g.Key, Words.CleanTitle(g.Title)), 25, "tx", true), 0, 6, 0, 2)); meta = Ui.Tx("", 15, "dim"); p.Children.Add(meta); Meta(map); if (g.Titled) p.Children.Add(Ui.M(Ui.Link("Change the match", () => { Keep(); picked = false; Draw(); }), -4, 2, 0, 6)); var x = Nt.Crossing(g);
        if (x != null) { var row = new WrapPanel(); foreach (var d in x) { string k = d; row.Children.Add(Ui.M(Chip(Dt.Head(Dt.Of(d)), d == day, () => { Keep(); day = k; Draw(); }), 0, 0, 8)); } p.Children.Add(Ui.Tx("This session ran past midnight. Count it for:", 15)); p.Children.Add(Ui.M(row, 0, 6)); string other = day == x[0] ? x[1] : x[0]; if (!Nt.HasLog(other)) p.Children.Add(Ui.M(Ui.Tx(Dt.Head(Dt.Of(other)) + " has nothing else logged yet.", 15, "acc"), 0, 5)); }
        h = Ui.Input(Math.Floor(min / 60).ToString("0"), "hours", 62); m = Ui.Input((min % 60).ToString("0"), "minutes", 62); chars = Loose ? null : Ui.Input(ch.ToString("0"), "characters", 130); FrameworkElement right = Ui.V(Ui.Tx("Characters", 15, "dim"), chars); if (Loose) { right = Ui.Tx("Only the time counts.", 16.5, "gold", true); right.VerticalAlignment = VerticalAlignment.Bottom; right.Margin = new Thickness(0, 0, 0, 9); } p.Children.Add(Ui.M(Ui.Wrap(Ui.M(Ui.V(Ui.Tx("Time", 15, "dim"), Ui.H(h, Ui.M(Ui.Tx("h", 16), 6, 0, 12), m, Ui.M(Ui.Tx("m", 16), 6))), 0, 0, 30), right), 0, 12));
        bool own = looseTag == "" && g.Src == "hoshi" && g.Loose != "read"; if (Nt.Tags.Count > 0 || own) { var row = new WrapPanel(); foreach (var t in Nt.Tags) { string id = t.S("_id"); bool lt = id == looseTag; var tb = Chip(t.S("name"), tags.Contains(id), () => { Keep(); if (!tags.Remove(id)) tags.Add(id); Draw(); }, lt); if (lt) Say(tb); row.Children.Add(Ui.M(tb, 0, 0, 8, 8)); } if (own) { var tb = Chip("ゆる読み", here, () => { Keep(); here = !here; Draw(); }, true); Say(tb); row.Children.Add(Ui.M(tb, 0, 0, 8, 8)); } p.Children.Add(Ui.M(row, 0, 12)); }
        note = Ui.Area(Store.O("drafts").S(g.Id), "How was it?", 130); note.MaxHeight = 260; note.TextChanged += (s, e) => { Store.O("drafts")[g.Id] = note.Text; Store.Soon(); }; note.LostFocus += (s, e) => Store.Flush(); p.Children.Add(Ui.M(note, 0, 8)); err = Ui.Tx("", 15, "red"); p.Children.Add(Ui.M(err, 0, 6)); send = Ui.Solid("Log", Send, 18);
        p.Children.Add(Ui.M(Ui.Cols("2* 10 1.3* 10 *", send, null, Ui.Ghost("Already logged", () => { Match2(); Nt.MarkLogged(g); End(true); }, 16), null, Ui.Ghost("Not now", () => { Store.Save(); End(true); }, 16)), 0, 8)); p.Children.Add(Ui.M(Ui.Mid("Your note is kept if you close this.", 15, "dim", false), 0, 10)); W.Panel(Ui.Scroll(p), 700, Store.Save); note.Loaded += (s, e) => { note.Focus(); note.CaretIndex = note.Text.Length; };
    }
    void Say(Btn b) { b.ToolTip = Ui.Tip(no != "" && g.Loose == "" ? no : "A loose read. Only the time counts."); if (no != "" && g.Loose == "") b.Enabled = false; }
    void Meta(Jo map) { var st = g.Carry != null ? new LogStat { State = "none" } : Nt.Status(g); var w = Nt.When(g, day); string k = g.Src == "gsm" ? "VN" : !g.Titled ? "Reading" : map.S("type") == "book" ? "Book" : "Light novel"; meta.Text = k + " · " + Dt.Head(w) + ", " + Dt.Time(w) + (g.Unclear ? " · audio guessed" : "") + (st.State == "more" ? " · " + Words.Hm(st.Min) + " already logged" : "") + (g.Carry != null ? " · not logged, " + Nt.CarryFrom(g.Carry) : carry != null ? " · includes " + Words.Hm(carry.N("min")) + " · " + Words.N0(carry.N("chars")) + " " + Nt.CarryFrom(carry) + " that never got logged" : "") + (!g.Titled ? "" : " · " + (map.S("mediaId") != "" ? "matched to " + map.S("title") : "no NihongoTracker match")); }
    static Btn Chip(string s, bool on, Action a, bool loose = false) { string c = loose ? "gold" : "acc"; var b = new Btn(Ui.Mid(s, 15, on ? (loose ? "goldink" : "ink") : "tx", true), on ? c : null, on ? c : "hover", on ? c : "edge", 10, new Thickness(13, 6, 13, 7)); b.Click += a; return b; }
    void Send() {
        Keep(); send.Enabled = false; send.Child = Ui.Mid("Sending…", 18, "ink", true); err.Text = ""; var tl = new List<object>(); foreach (var t in tags) tl.Add(t);
        Nt.Send(g, note.Text, (int)min, Loose ? -1 : ch, tl, day, carry, r => { if (r.Ok) { var l = r.Json() as Jo; if (Loose && g.Src != "gsm" && l != null) W.E.Send(new Jo().Set("cmd", "looseSent").Set("id", l.S("_id"))); Match2(); End(true); } else { send.Enabled = true; send.Child = Ui.Mid("Try again", 18, "ink", true); err.Text = "That didn't go through (" + (r.Status > 0 ? r.Status.ToString() : "no connection") + "): " + Words.OneLine(r.Text, 220) + " Your writing is still here."; } });
    }
    // ---- which entry is this? ----
    StackPanel res; TextBox q; int ty; void Match() {
        var p = new StackPanel(); p.Children.Add(Ui.Lab("Log to NihongoTracker")); p.Children.Add(Ui.M(Ui.Tx(Talk.Name(W.S, g.Key, Words.CleanTitle(g.Title)), 25, "tx", true), 0, 6, 0, 2)); p.Children.Add(Ui.Tx("Which NihongoTracker entry is this? You only pick once per title.", 15, "dim")); if (q == null) { q = Ui.Input(Words.CleanTitle(g.Title), "Search NihongoTracker"); ty = g.Src == "gsm" ? 0 : 1; } else if (q.Parent is Panel) ((Panel)q.Parent).Children.Remove(q);
        q.KeyDown += (s, e) => { if (e.Key == Key.Enter) Search(); }; p.Children.Add(Ui.M(Ui.Cols("* 10 auto", q, null, Ui.Solid("Search", Search, 16)), 0, 12, 0, 8)); p.Children.Add(Ui.Pick(new[] { "VN", "Light novel", "Anything" }, ty, i => { ty = i; Match(); })); res = new StackPanel(); var sc = Ui.Scroll(res); sc.MaxHeight = 330; sc.MinHeight = 160; p.Children.Add(Ui.M(sc, 0, 10));
        p.Children.Add(Ui.M(Ui.Cols("* 10 *", Ui.Ghost("Log without a match", () => { Nt.Titles[g.Key] = new Jo().Set("mediaId", null).Set("type", g.Src == "gsm" ? "vn" : "light-novel").Set("none", true); Nt.SaveTitles(); picked = true; Draw(); }, 16), null, Ui.Ghost("Back", () => { if (Nt.Titles.O(g.Key) != null) { picked = true; Draw(); } else End(false); }, 16)), 0, 14)); W.Panel(p, 700); Results(null); Search();
    }
    void Search() {
        if (q.Text.Trim().Length < 2) return; int my = ++seq; string s = Uri.EscapeDataString(q.Text.Trim()); Nt.Ask("GET", ty == 2 ? "/media/multi-search?search=" + s + "&perPage=10" : "/media/search?search=" + s + "&type=" + (ty == 0 ? "vn" : "light-novel") + "&perPage=8", null, null, r => { if (my != seq) return; var l = new List<Jo>(); foreach (var x in Web.List(r.Json())) { var m = x as Jo; if (m != null && Array.IndexOf(new[] { "vn", "light-novel", "manga", "book", "game", "reading" }, m.S("type")) >= 0) l.Add(m); } Results(l); });
    }
    void Results(List<Jo> found) {
        res.Children.Clear(); string t = Words.Fold(Words.CleanTitle(g.Title)); var mine = Nt.Recent.FindAll(m => { foreach (var n in Nt.Titled(m)) if (n.Contains(t) || t.Contains(n)) return true; return false; }); if (mine.Count > 4) mine = mine.GetRange(0, 4); if (mine.Count > 0) { res.Children.Add(Ui.M(Ui.Lab("From your logs"), 0, 6)); foreach (var m in mine) res.Children.Add(Row(m)); }
        if (found == null) { res.Children.Add(Ui.M(Ui.Tx("Searching…", 15, "dim"), 0, 10)); return; } found.RemoveAll(m => mine.Exists(x => x.S("contentId") == m.S("contentId"))); if (found.Count > 0) { res.Children.Add(Ui.M(Ui.Lab("Search results"), 0, 8)); foreach (var m in found) res.Children.Add(Row(m)); } else if (mine.Count == 0) res.Children.Add(Ui.M(Ui.Tx("Nothing found. Try a shorter or different search, or \"Anything.\"", 15, "dim"), 0, 10));
    }
    UIElement Row(Jo m) {
        var tt = m.O("title") ?? new Jo(); var im = new Border { Width = 44, Height = 62, CornerRadius = new CornerRadius(5), Background = T.B("card3") }; string u = m.S("contentImage"); if (u.StartsWith("http")) Net(u, im); string sub = tt.S("contentTitleRomaji") != "" ? tt.S("contentTitleRomaji") : tt.S("contentTitleEnglish"); var b = new Btn(Ui.Cols("auto * auto", im, Ui.M(Ui.V(Ui.Tx(Nt.Title(m), 16.5, "tx", true), sub != "" ? Ui.Tx(sub, 15, "dim") : null), 12, 4), Ui.M(Ui.Tx(m.S("type"), 15, "dim"), 10, 4)), null, "hover", null, 8, new Thickness(8, 6, 8, 6)); System.Windows.Automation.AutomationProperties.SetName(b, Nt.Title(m)); b.Click += () => { Nt.Titles[g.Key] = new Jo().Set("mediaId", m.S("contentId")).Set("type", m.S("type")).Set("title", Nt.Title(m)); Nt.SaveTitles(); picked = true; Draw(); }; return b;
    }
    static void Net(string url, Border into) { ThreadPool.QueueUserWorkItem(_ => { try { byte[] d; using (var c = new WebClient()) d = c.DownloadData(url); into.Dispatcher.BeginInvoke(new Action(() => { try { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 88; b.StreamSource = new MemoryStream(d); b.EndInit(); b.Freeze(); into.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill }; } catch { } })); } catch { } }); }
}

// What's logged already. There's nothing left to send, so it's where "Already logged" and ゆる読み can be taken back.
public class Logged {
    readonly Win W; readonly List<RGroup> gs; public Logged(Win w, List<RGroup> gs) { W = w; this.gs = gs; }
    public void Show() {
        var g0 = gs[0]; string no = g0.Src == "hoshi" ? W.S.O("loose").O("no").S(g0.Key) : "no"; bool day = false, read = false; var ds = new List<string>(); var p = Ui.V(Ui.Lab("Logged ✓"), Ui.M(Ui.Tx(Talk.Name(W.S, g0.Key, Words.CleanTitle(g0.Title)), 25, "tx", true), 0, 6, 0, 6));
        foreach (var g in gs) { var one = g; string how = g.Src == "gsm" ? "VN" : Nt.TagName(g.Tag); if (g.Loose == "day") day = true; if (g.Loose == "read") read = true; if (!ds.Contains(g.Date)) ds.Add(g.Date); var row = Ui.Wrap(Ui.M(Ui.Tx(Words.Hm(g.Min) + (g.Loose != "" ? "" : " · " + Words.S(g.Chars, "character", "characters")) + (how != "" ? " · " + how : ""), 17), 0, 2, 14)); if (Nt.Status(g).Marked) row.Children.Add(Ui.Link("It isn't logged yet", () => { Nt.Unmark(one); W.Shut(); }, 16)); p.Children.Add(Ui.M(row, 0, 4)); }
        Action<bool> tag = on => { foreach (var d in ds) W.E.Send(new Jo().Set("cmd", "looseDay").Set("key", g0.Key).Set("date", d).Set("on", on)); W.Shut(); };
        if (day || read) p.Children.Add(Ui.M(Ui.Loose(), 0, 14, 0, 0)); if (day) p.Children.Add(Ui.M(Ui.Link("Count its characters after all", () => tag(false), 16), -4, 6)); else if (!read && no == "") p.Children.Add(Ui.M(Ui.Link("Make it ゆる読み", () => tag(true), 16), -4, 12));
        if (day || (!read && no == "")) p.Children.Add(Ui.Tx("This is only for the Gate. The log on NihongoTracker stays as it was sent.", 15, "dim")); var c = Ui.Ghost("Close", W.Shut, 17); p.Children.Add(Ui.M(c, 0, 20)); W.Panel(p, 600, null, true);
    }
}

public class GramPicker {
    readonly Win W; readonly List<string> on = new List<string>(); string mark = "shaky", level = "", find = ""; int show = 40; StackPanel list; TextBlock count; Btn set; WrapPanel chips; TextBox q;
    readonly Dictionary<string, bool> parked = new Dictionary<string, bool>(); bool Parked(GPoint g) { bool v; return parked.TryGetValue(g.Id, out v) ? v : g.Parked; }   // what was pressed here, until the engine has it
    public GramPicker(Win w) { W = w; var g = w.S.O("grammar"); if (g != null && g.B("fresh")) foreach (var x in g.Os("points")) if (x.S("id") != "") on.Add(x.S("id")); }
    public void Show() {
        var p = Ui.Rows("auto auto auto * auto", null, null, null, null, null); p.Height = Math.Min(760, W.Room); string say = "Pick up to three", how = "From your own map. Whatever you pick shows on Today until you change it.";
        p.Children.Add(Ui.V(Ui.Tx(say, 25, "tx", true), Ui.Tx(how, 15, "dim"))); q = Ui.Input("", "Find a point"); q.TextChanged += (s, e) => { find = q.Text.Trim(); show = 40; List(); }; p.Children.Add(Ui.At(Ui.M(q, 0, 12, 0, 8), 0, 1)); chips = new WrapPanel(); p.Children.Add(Ui.At(chips, 0, 2)); list = new StackPanel(); p.Children.Add(Ui.At(Ui.M(Ui.Scroll(list), 0, 8, 0, 10), 0, 3)); count = Ui.Tx("", 15.5, "dim"); count.VerticalAlignment = VerticalAlignment.Center;
        set = Ui.Solid("", () => { if (on.Count == 0) return; var l = new List<object>(); foreach (var x in on) l.Add(x); W.E.Send(new Jo().Set("cmd", "grammarPick").Set("ids", l)); W.Shut(); }, 17); p.Children.Add(Ui.At(Ui.Cols("* auto 10 auto", count, set, null, Ui.Ghost("Not now", W.Shut, 17)), 0, 4));
        W.Panel(p, 860); List();
    }
    Btn Chip(string s, bool hot, Action a) { var b = new Btn(Ui.Mid(s, 15, hot ? "ink" : "tx", true), hot ? "acc" : null, hot ? "acc" : "hover", hot ? "acc" : "edge", 15, new Thickness(14, 5, 14, 6)) { Margin = new Thickness(0, 0, 8, 6) }; b.Click += a; return b; }
    static Btn Mid(string s, Action a) { var b = Ui.Chip(s, a); b.VerticalAlignment = VerticalAlignment.Center; return b; }
    void List() {
        var got = new HashSet<string>(); var gs = W.S.O("grammar"); if (gs != null) foreach (var x in gs.A("got")) got.Add(J.Str(x));   // the ones an older version marked solid from the card
        var kinds = new List<string> { "shaky", "new", "parked", "got it" };
        var lvls = new List<string> { "N5", "N4", "N3", "N2", "N1" };
        chips.Children.Clear(); foreach (var k in kinds) { if (k == "got it" && got.Count == 0) continue; string x = k; chips.Children.Add(Chip(k == "parked" || k == "shaky" || k == "new" ? GPoint.Words(k == "parked" ? "skip" : k) : char.ToUpperInvariant(k[0]) + k.Substring(1), mark == k, () => { mark = mark == x ? "" : x; show = 40; List(); })); } foreach (var k in lvls) { string x = k; chips.Children.Add(Chip(k, level == k, () => { level = level == x ? "" : x; show = 40; List(); })); }
        list.Children.Clear(); int n = 0; string head = ""; string f = Words.Fold(find); var all = W.E.Grammar;
        foreach (var g in all) {
            bool lined = false;
            if (find != "" ? !(Words.Fold(g.Name).Contains(f) || g.Means.IndexOf(find, StringComparison.OrdinalIgnoreCase) >= 0) : mark == "parked" ? !Parked(g) : mark == "has lines" ? !lined || Parked(g) : mark == "got it" ? !(got.Contains(g.Id) && g.Mark == "solid") : Parked(g) || (mark != "" ? g.Mark != mark : g.Mark == "solid")) continue; if (level != "" && g.Level != level) continue; if (++n > show) continue;
            string hd = g.Level + ", lesson " + g.Lesson; if (hd != head) { head = hd; list.Children.Add(Ui.M(Ui.Lab(hd), 0, 10, 0, 2)); } string id = g.Id, tag = ""; bool hot = on.Contains(id);
            var row = new Btn(Ui.Cols("auto * auto", Ui.Mark(hot ? "yes" : "plain"), Ui.M(Ui.V(Ui.Tx(g.Name, 18.5, "tx", true), Ui.Tx(g.Means, 15, "dim")), 14), Ui.M(Ui.Tx(GPoint.Words(g.Stand) + tag, 15, g.Stand == "new" ? "acc" : "dim"), 10, 4, 6)), hot ? "well" : null, "hover", null, 10, new Thickness(10, 7, 10, 8)); System.Windows.Automation.AutomationProperties.SetName(row, g.Name); row.Click += () => { if (!on.Remove(id) && on.Count < 3) on.Add(id); List(); }; bool pk = Parked(g); if (mark == "got it" && find == "") { var gp = g; list.Children.Add(Ui.Cols("* auto", row, Ui.M(Mid("Set it back", () => { W.E.Send(new Jo().Set("cmd", "grammarUngot").Set("id", id)); gp.Mark = "shaky"; List(); }), 8, 0, 10))); continue; } list.Children.Add(Ui.Cols("* auto", row, Ui.M(Mid(pk ? "Bring it back" : "Skip for now", () => { W.E.Send(new Jo().Set("cmd", "grammarPark").Set("id", id).Set("on", !pk)); parked[id] = !pk; List(); }), 8, 0, 10)));
        }
        if (n == 0) list.Children.Add(Ui.M(Ui.Tx(find != "" ? "Nothing on the map matches that." : "Nothing here.", 16, "dim"), 0, 16)); if (n > show) list.Children.Add(Ui.M(Ui.Ghost("Show " + Math.Min(40, n - show) + " more of " + (n - show), () => { show += 40; List(); }, 16), 0, 12)); var names = new List<string>(); foreach (var x in on) { var g = all.Find(y => y.Id == x); if (g != null) names.Add(g.Name); } count.Text = names.Count == 0 ? "" : string.Join(" · ", names.ToArray()); set.Child = Ui.Mid(on.Count > 1 ? "Set as this week's points" : "Set as this week's point", 17, "ink", true); set.Enabled = on.Count > 0;
    }
}

// The week's grammar, one point at a time, on a single screen. "Learn More" opens the full explanation under it, from your
// own grammar book. Nothing here changes how a point is marked. That takes a line you haven't seen, so it's for the checks to do.
public class GramCard {
    readonly Win W; int at; bool open; int shown = 3; public GramCard(Win w) { W = w; }
    Jo G { get { return W.S.O("grammar") ?? new Jo(); } }
    static List<object> Rows(object o) { return o as List<object> ?? new List<object>(); }
    // Text with the grammar itself picked out: \u27e6 and \u27e7 stand around it in the notes.
    static TextBlock Rich(string s, double size, string color, bool jp = false) { var parts = new List<object>(); bool on = false; foreach (var p in System.Text.RegularExpressions.Regex.Split(s, "([\u27e6\u27e7])")) { if (p == "\u27e6") on = true; else if (p == "\u27e7") on = false; else if (p != "") { parts.Add(p); parts.Add(on ? "acc!" : color); } } var t = Ui.Mixed(size, parts.ToArray()); t.LineHeight = size * (jp ? 1.6 : 1.5); return t; }
    static UIElement Pair(string ja, string en) { return Ui.M(Ui.V(Rich(ja, 21, "tx", true), en != "" ? Rich(en, 16, "dim") : null), 18, 7, 0, 7); }
    public void Show() { Draw(); }
    void Draw() {
        var pts = new List<Jo>(G.Os("points")); var p = Ui.Rows("auto auto auto", null, null, null); var head = new StackPanel(); bool fresh = G.B("fresh"); if (at >= pts.Count) at = Math.Max(0, pts.Count - 1);
        head.Children.Add(Ui.Cols("* auto", Ui.Tx(fresh || pts.Count == 0 ? "This week's grammar" : "New week? Keep these, or pick others", 16, "acc", true), G.B("pool") ? Ui.Link("Change it", () => new GramPicker(W).Show(), 16) : null));
        if (pts.Count > 1) { var names = new List<string>(); foreach (var x in pts) names.Add(x.S("name")); head.Children.Add(Ui.M(Ui.Pick(names.ToArray(), at, i => { at = i; open = false; shown = 3; Draw(); }), 0, 8)); } p.Children.Add(head);
        bool back = G.B("reviews"); string later = "There’s something from before to look at again, whenever you like.";
        if (pts.Count == 0) { p.Children.Add(Ui.At(Ui.M(Ui.V(Ui.Tx("Nothing picked right now. That's fine too.", 18, "dim"), back ? Ui.M(Ui.Wrap(Ui.M(Ui.Even(Ui.Tx(later, 18)), 0, 0, 12), Ui.Link("Take a look", () => Check(""), 18)), 0, 12) : null), 0, 18), 0, 1)); p.Children.Add(Ui.At(Two(Ui.Ghost("Close", W.Shut, 19), Ui.Solid("Pick a point", () => new GramPicker(W).Show(), 19)), 0, 2)); W.Panel(p, 880, null, true); return; }
        var g = pts[at]; string id = g.S("id"); var body = new StackPanel(); body.Children.Add(Ui.Tx(g.S("name"), 44, "tx", true)); body.Children.Add(Ui.Tx(g.S("means"), 22)); string sub = g.S("at") != "" ? g.S("at") : g.S("where"); if (sub != "") body.Children.Add(Ui.Tx(sub, 15.5, "dim"));
        if (id != "") {
            var more = new Btn(Ui.H(Ui.Mid("Learn More", 17, "acc", true), Ui.Arrow(open)), open ? "well" : null, "hover", "edge", 10, new Thickness(16, 7, 16, 8)) { HorizontalAlignment = HorizontalAlignment.Left }; System.Windows.Automation.AutomationProperties.SetName(more, "Learn More"); more.Click += () => { open = !open; shown = 3; Draw(); }; body.Children.Add(Ui.M(more, 0, 16, 0, 4));
            if (open) { body.Children.Add(Ui.Rule(12, 12)); var n = GrammarNotes.Of(id); if (n != null) Explain(body, n, shown, () => { shown = 99; Draw(); }); else body.Children.Add(Ui.Tx(GrammarNotes.Any ? "There's no explanation saved for this one." : "Explanations come from data\\grammar-notes.jsonl, and it isn't there.", 17, "dim")); }
        }
        var sc = Ui.Scroll(Ui.M(body, 0, 12, 14, 6)); sc.MaxHeight = Math.Max(200, W.Room - 130); p.Children.Add(Ui.At(sc, 0, 1));
        // Closing it from here also settles a new week with the same points in it. A click outside only closes it.
        Action got = () => { if (!fresh) W.E.Send(new Jo().Set("cmd", "grammarKeep")); }; int left = g.I("left"); Btn try1 = left > 0 ? Ui.Solid(left == g.I("of") ? "Try " + left + " lines" : left == 1 ? "Try the last line" : "Try the last " + left + " lines", () => { got(); Check(g.S("lesson")); }, 19) : back ? Ui.Solid("Take a look", () => { got(); Check(""); }, 19) : null; Action close = () => { got(); W.Shut(); };
        p.Children.Add(Ui.At(try1 == null ? Two(Ui.Solid("Got it", close, 19), null) : Two(Ui.Ghost("Got it", close, 19), try1), 0, 2)); W.Panel(p, 880, null, true);
    }
    void Check(string lesson) {
    }
    static UIElement Two(Btn a, Btn b) { a.MinHeight = 58; if (b == null) return Ui.M(a, 0, 14); b.MinHeight = 58; return Ui.M(Ui.Cols("* 14 *", a, null, b), 0, 14); }
    // A point's own page from the book: shown is how many of its examples, and all is what shows the rest.
    public static void Explain(StackPanel p, Jo n, int shown, Action all) {
        if (n.S("note") != "") p.Children.Add(Ui.M(Rich(n.S("note"), 17, "acc"), 0, 0, 0, 10));
        var st = n.A("structure"); if (st.Count > 0) { var g = new Grid(); int c = 0; foreach (var col in st) { g.ColumnDefinitions.Add(new ColumnDefinition()); var v = new StackPanel { Margin = new Thickness(0, 0, 16, 0) }; foreach (var x in Rows(col)) v.Children.Add(Rich(J.Str(x), 17, "tx")); g.Children.Add(Ui.At(v, c++)); } p.Children.Add(Ui.M(new Border { Child = Ui.V(Ui.Lab("How it's put together"), Ui.M(g, 0, 5)), Background = T.B("well"), CornerRadius = new CornerRadius(12), Padding = new Thickness(18, 12, 6, 14) }, 0, 0, 0, 8)); }
        foreach (var b in n.Os("about")) p.Children.Add(b.S("t") == "ex" ? Pair(b.S("ja"), b.S("en")) : b.S("t") == "head" ? Ui.M(Ui.Tx(b.S("x"), 17, "acc", true), 0, 14, 0, 0) : Ui.M(Rich(b.S("x"), 18, "tx"), 0, 7, 0, 7));
        var ex = n.A("examples"); if (ex.Count > 0) { p.Children.Add(Ui.M(Ui.Lab("More examples"), 0, 18, 0, 2)); for (int i = 0; i < ex.Count && i < shown; i++) { var r = Rows(ex[i]); p.Children.Add(Pair(J.Str(r[0]), J.Str(r[1]))); } if (ex.Count > shown) p.Children.Add(Ui.M(Ui.Link("Show " + (ex.Count - shown) + " more", all, 16), 14, 2)); }
        foreach (var k in new[] { "synonyms|Close to it", "antonyms|The opposite" }) { var y = k.Split('|'); var l = n.A(y[0]); if (l.Count == 0) continue; p.Children.Add(Ui.M(Ui.Lab(y[1]), 0, 18, 0, 4)); foreach (var x in l) { var r = Rows(x); p.Children.Add(Ui.M(Ui.Mixed(17, J.Str(r[0]).Replace("\u27e6", "").Replace("\u27e7", ""), "tx!", "   " + J.Str(r[1]).Replace("\u27e6", "").Replace("\u27e7", ""), "dim"), 0, 2)); } }
        p.Children.Add(Ui.M(Ui.Tx("From your copy of the Bunpro grammar book.", 15, "dim"), 0, 18));
    }
}

// Setting a title for an achievement: what's being read and what's waiting first, then the rest of Hoshi's shelves, then
// whatever was already finished this year.
public class GoalPicker {
    readonly Win W; readonly string id, place; readonly Jo cur; string genre = ""; int show = 24; TextBox find; WrapPanel chips; StackPanel list; readonly HashSet<string> taken = new HashSet<string>();
    public GoalPicker(Win w, string id, string place, Jo cur) { W = w; this.id = id; this.place = place; this.cur = cur; if (id != "genres") return; foreach (var x in w.E.Achievements.O("goals").O("genres").Os("places")) if (x.S("place") != place && x.S("genre") != "") taken.Add(x.S("genre")); genre = cur.S("genre"); if (genre == "") genre = Array.Find(Engine.Genres, g => !taken.Contains(g)); }
    public void Show() {
        var g = Engine.AimOf(id); var f = Engine.FamOf(id); string hint = id == "covers" ? "A book with a " + place + " cover." : id == "genres" ? "Choose a genre, then a book for it. The same book can fill more than one." : g.Hint; var p = Ui.Rows("auto auto auto *", null, null, null, null); p.Height = Math.Min(820, W.Room + 60); var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
        if (cur.Has("key")) btns.Children.Add(Ui.M(Ui.Ghost("No title", () => { Tell("goalClear", ""); }, 16), 0, 0, 10)); btns.Children.Add(Ui.Ghost("Not now", W.Shut, 16)); p.Children.Add(Ui.Cols("* 20 auto", Ui.V(Ui.Tx(g != null ? g.Name : f.Name, 27, "tx", true), Ui.Tx(hint, 16, "dim"), Ui.Tx("Swap it any time before you finish it.", 16, "dim")), null, btns)); chips = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) }; p.Children.Add(Ui.At(chips, 0, 1)); Chips();
        find = Ui.Input("", "Find a title"); find.TextChanged += (s, e) => { show = 24; Fill(); }; p.Children.Add(Ui.At(Ui.M(find, 0, 12, 0, 8), 0, 2)); list = new StackPanel(); p.Children.Add(Ui.At(Ui.Scroll(Ui.M(list, 0, 0, 12, 0)), 0, 3)); W.Panel(p, 980, null, true); Fill();
    }
    void Chips() { chips.Children.Clear(); if (id != "genres") return; foreach (var x in Engine.Genres) { string k = x; bool on = genre == k; var b = new Btn(Ui.Mid(k, 15, on ? "ink" : "tx", true), on ? "acc" : null, on ? "acc" : "hover", on ? "acc" : "edge", 12, new Thickness(14, 6, 14, 7)) { Margin = new Thickness(0, 0, 8, 8) }; if (taken.Contains(k)) { b.Enabled = false; b.ToolTip = Ui.Tip("Already has a book"); } b.Click += () => { genre = k; Chips(); }; chips.Children.Add(b); } }
    void Tell(string cmd, string key) { W.E.Send(new Jo().Set("cmd", cmd).Set("id", id).Set("place", place).Set("key", key).Set("genre", genre)); W.Shut(); }
    bool Fits(string f, string title, string more) { return f == "" || Words.Fold(title + more).Contains(f); }
    void Fill() {
        list.Children.Clear(); string f = Words.Fold(find.Text); bool games = id == "reunion"; var a = W.E.Achievements; var done = new HashSet<string>(); foreach (var x in a.O("all").Os("books")) if (x.S("how") != "routes") done.Add(x.S("key")); var loose = W.S.O("loose").A("reads"); var pr = W.S.O("projects"); var first = new List<string>(); foreach (var x in pr.Os("list")) if (!x.Has("done")) { first.Add(x.S("key")); done.Remove(x.S("key")); } foreach (var x in pr.Os("waiting")) first.Add(x.S("key"));
        var l = new List<Jo>(); foreach (var k in first) { var c = W.E.Choices.Find(x => x.S("key") == k); if (c != null) l.Add(c); } foreach (var c in W.E.Choices) if (!l.Contains(c)) l.Add(c); l.RemoveAll(c => c.B("fin") || done.Contains(c.S("key")) || loose.Contains(c.S("key")) || (c.S("src") == "gsm" && !games)); int longest = 0; bool only = id == "longtitle" && a.I("year") > 2026; if (only) { foreach (var c in l) longest = Math.Max(longest, Engine.TitleLength(c.S("title"))); l.RemoveAll(c => Engine.TitleLength(c.S("title")) < Engine.LongTitle); }
        var grid = new WrapPanel(); int n = 0; foreach (var c in l) { string nm = Talk.Name(W.S, c.S("key"), c.S("title")); if (!Fits(f, c.S("title") + nm, c.S("author")) || ++n > show) continue; grid.Children.Add(Tile(c.S("key"), c.S("cover"), nm, "")); } list.Children.Add(grid); if (n > show) list.Children.Add(Ui.M(Ui.Ghost("Show more", () => { show += 24; Fill(); }, 16), 10, 6, 0, 0)); if (n == 0) list.Children.Add(Ui.M(Ui.Tx(W.E.Choices.Count == 0 ? "Looking at Hoshi's shelves. Try again in a moment." : only && f == "" ? "Nothing on Hoshi's shelves is long enough yet. The longest title there has " + longest + " characters." : "Nothing on the shelves matches.", 16, "dim"), 4, 10));
        var old = new WrapPanel(); foreach (var x in a.Os("books")) if (x.S("how") != "routes" && (x.S("src") != "gsm" || games) && !(only && Engine.TitleLength(x.S("full") != "" ? x.S("full") : x.S("title")) < Engine.LongTitle) && Fits(f, x.S("title") + x.S("full"), x.S("author"))) { var at = x.T("at"); old.Children.Add(Tile(x.S("key"), x.S("cover"), x.S("title"), at == null ? "" : Dt.Fmt(at.Value, "MMM d, yyyy"))); }
        if (old.Children.Count == 0) return; list.Children.Add(Ui.Rule(16, 14)); list.Children.Add(Ui.Tx("Already finished in " + a.S("year"), 17, "tx", true)); list.Children.Add(Ui.M(Ui.Tx("Forgot to set it first? These still count, right away.", 16, "dim"), 0, 0, 0, 6)); list.Children.Add(old);
    }
    Btn Tile(string key, string cover, string name, string sub) { var t = Ui.Tx(name, 15, "tx", true); t.Width = 128; t.MaxHeight = 64; t.TextTrimming = TextTrimming.CharacterEllipsis; var b = new Btn(Ui.V(Ui.Cover(cover, name, 128, 182), Ui.M(t, 0, 7), sub != "" ? Ui.Tx(sub, 15, "dim") : null), null, "hover", null, 10, new Thickness(9)) { VerticalAlignment = VerticalAlignment.Top }; System.Windows.Automation.AutomationProperties.SetName(b, name); b.Click += () => Tell("goalSet", key); return b; }
}

// Choosing programs to keep shut, from the Start menu and whatever is open right now.
public class AppPicker {
    readonly Win W; readonly List<Apps.Found> on = new List<Apps.Found>(); List<Apps.Found> all; int show = 40; TextBox find; StackPanel list; TextBlock names, note; Btn set;
    public AppPicker(Win w) { W = w; }
    public void Show() {
        var p = Ui.Rows("auto auto * auto auto", null, null, null, null, null); p.Height = Math.Min(780, W.Room); p.Children.Add(Ui.Cols("* 20 auto", Ui.V(Ui.Tx("Which programs?", 25, "tx", true), Ui.Tx("The Gate closes these while it’s locked, and anything unsaved in them is lost.", 15.5, "dim")), null, Ui.M(Ui.Ghost("Find it myself", Browse, 16), 0, 4)));
        find = Ui.Input("", "Find a program"); find.TextChanged += (s, e) => { show = 40; Fill(); }; p.Children.Add(Ui.At(Ui.M(find, 0, 12, 0, 8), 0, 1)); list = new StackPanel(); p.Children.Add(Ui.At(Ui.M(Ui.Scroll(Ui.M(list, 0, 0, 12, 0)), 0, 4, 0, 6), 0, 2)); note = Ui.Tx("", 15.5, "acc"); p.Children.Add(Ui.At(note, 0, 3)); names = Ui.Tx("", 15.5, "dim"); names.VerticalAlignment = VerticalAlignment.Center;
        set = Ui.Solid("Lock them", () => { if (on.Count == 0) return; foreach (var a in on) W.E.Send(new Jo().Set("cmd", "shutAdd").Set("name", a.Name).Set("path", a.Path)); W.Shut(); }, 17); p.Children.Add(Ui.At(Ui.M(Ui.Cols("* 14 auto 10 auto", names, null, set, null, Ui.Ghost("Not now", W.Shut, 17)), 0, 6), 0, 4)); W.Panel(p, 860); Fill(); Apps.Look(l => W.Dispatcher.BeginInvoke(new Action(() => { foreach (var o in on) if (!l.Exists(x => x.Key == o.Key)) l.Insert(0, o); all = l; Fill(); })));
    }
    void Browse() {
        var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose a program", Filter = "Programs|*.exe;*.lnk", DereferenceLinks = false }; if (d.ShowDialog(W) != true) return; bool ln = d.FileName.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase); string p = ln ? Apps.Target(d.FileName) : d.FileName, no = p == "" ? "That shortcut doesn’t lead to a program." : Apps.Refuse(p), k = Apps.Key(p); if (no == "" && Listed().Contains(k)) no = "That’s already on the list."; note.Text = no; if (no != "") return;
        if (!on.Exists(x => x.Key == k)) on.Add(new Apps.Found { Name = ln ? System.IO.Path.GetFileNameWithoutExtension(d.FileName) : Apps.NameOf(p), Path = p, Key = k }); if (all != null && !all.Exists(x => x.Key == k)) all.Insert(0, on[on.Count - 1]); find.Text = ""; Fill();
    }
    HashSet<string> Listed() { var h = new HashSet<string>(); foreach (var x in W.S.O("settings").Os("programs")) h.Add(Apps.Key(x.S("path"))); return h; }
    void Fill() {
        list.Children.Clear(); string f = Words.Fold(find.Text); int n = 0; string head = ""; var listed = Listed(); if (all == null) list.Children.Add(Ui.M(Ui.Tx("Looking at what’s installed.", 16, "dim"), 4, 14));
        else foreach (var a in all) {
            var x = a; if (listed.Contains(a.Key) || !Words.Fold(a.Name).Contains(f) || ++n > show) continue; bool hot = on.Exists(y => y.Key == x.Key); string hd = a.Open ? "Open right now" : "Installed"; if (hd != head) { head = hd; list.Children.Add(Ui.M(Ui.Lab(hd), 0, 10, 0, 4)); }
            var row = new Btn(Ui.Cols("auto auto *", Ui.Mark(hot ? "yes" : "plain"), Ui.M(Ui.Icon(a.Path, 30), 12), Ui.M(Ui.Even(Ui.Tx(a.Name, 17.5, "tx", true)), 14)), hot ? "well" : null, "hover", null, 10, new Thickness(10, 6, 10, 6)); System.Windows.Automation.AutomationProperties.SetName(row, a.Name + (hot ? ", chosen" : "")); row.Click += () => { if (on.RemoveAll(y => y.Key == x.Key) == 0) on.Add(x); note.Text = ""; Fill(); }; list.Children.Add(row);
        }
        if (all != null && n == 0) list.Children.Add(Ui.M(Ui.Tx((f == "" ? "Nothing’s here yet." : "Nothing by that name.") + " Open the program once, and it’ll be here, or use “Find it myself”.", 16, "dim"), 4, 14)); if (n > show) list.Children.Add(Ui.M(Ui.Ghost("Show more", () => { show += 40; Fill(); }, 16), 0, 10));
        names.Text = on.Count == 0 ? "" : Words.List(on.ConvertAll(y => y.Name)) + (on.Count == 1 ? " stays" : " stay") + (Press.On(W.S) ? " on the list until you take " + (on.Count == 1 ? "it" : "them") + " off, and you can do that whenever the Gate’s open." : " on the list until the day’s reading is done. You have " + Engine.SlipMinutes + "m to change your mind."); set.Child = Ui.Mid(on.Count > 1 ? "Lock them" : "Lock it", 17, "ink", true); set.Enabled = on.Count > 0;
    }
}

// Starting a project, or putting one in Waiting. Changing one is in its own menu (Titles.cs).
public class ProjectForm {
    readonly Win W; Jo pick; readonly bool given; bool later; string when = ""; Share fin = new Share(null); TextBox name, total, find; int show = 24; WrapPanel grid;
    public ProjectForm(Win w, Jo choice) { W = w; pick = choice; given = choice != null; W.E.Send(new Jo().Set("cmd", "projectChoices")); }
    public void Show() { if (pick != null) Form(); else Picker(); }
    void Picker() {
        var p = Ui.Rows("auto auto *", null, null, null); p.Height = Math.Min(800, W.Room); p.Children.Add(Ui.Cols("* auto", Ui.V(Ui.Tx("Which one?", 25, "tx", true), Ui.Tx("Books from Hoshi's shelves, and games from the last 3 months.", 15, "dim")), Center(Ui.Ghost("Not now", W.Shut, 16)))); find = Ui.Input(find == null ? "" : find.Text, "Find a title"); find.TextChanged += (s, e) => { show = 24; Fill(); }; p.Children.Add(Ui.At(Ui.M(find, 0, 12, 0, 6), 0, 1)); grid = new WrapPanel(); p.Children.Add(Ui.At(Ui.More(Ui.Scroll(grid)), 0, 2)); W.Panel(p, 980); Fill();
    }
    void Fill() {
        grid.Children.Clear(); int n = 0; string f = Words.Fold(find.Text); var used = new HashSet<string>(); foreach (var x in W.S.O("projects").Os("list")) if (!x.Has("done")) used.Add(x.S("key")); foreach (var c in W.E.Choices) { if (used.Contains(c.S("key")) || c.B("fin")) continue; if (f != "" && !Words.Fold(c.S("title") + c.S("author")).Contains(f)) continue; if (++n > show) continue; var ch = c; var b = new Btn(Ui.V(Ui.Cover(c.S("cover"), Words.ShortTitle(c.S("title")), 118, 168), Ui.M(Cut(c.S("title"), 118), 0, 6), Ui.Tx(c.S("shelf") == "Other" ? "Book" : c.S("shelf"), 15, "dim")), null, "hover", null, 10, new Thickness(9)); System.Windows.Automation.AutomationProperties.SetName(b, c.S("title")); b.Click += () => { pick = ch; Form(); }; grid.Children.Add(b); }
        if (n > show) grid.Children.Add(Ui.M(Ui.Ghost("Show more", () => { show += 24; Fill(); }, 16), 10, 60)); if (n == 0) grid.Children.Add(Ui.M(Ui.Tx("Nothing matches. New books show up a few minutes after Hoshi has them.", 16, "dim"), 4, 16));
    }
    static Btn Center(Btn b) { b.VerticalAlignment = VerticalAlignment.Center; return b; }
    static TextBlock Cut(string s, double w) { var t = Ui.Tx(Words.CleanTitle(s), 15, "tx", true); t.Width = w; t.MaxHeight = 62; t.TextTrimming = TextTrimming.CharacterEllipsis; t.LineHeight = 20; return t; }
    void Form() {
        var x = pick; bool vn = x.S("key").StartsWith("gsm:"); double tot = x.N("total"); string nm = name != null ? name.Text : Words.ShortTitle(x.S("title")); var p = new StackPanel(); string cov = x.S("cover"); if (cov == "") { var c = W.E.Choices.Find(y => y.S("key") == x.S("key")); if (c != null) cov = c.S("cover"); }
        name = Ui.Input(nm, "Name", double.NaN, 40); p.Children.Add(Ui.Cols("auto 20 *", Ui.Cover(cov, x.S("title"), 78, 112), null, Ui.V(Ui.Lab(later ? "For later" : "New project"), Ui.M(Ui.Tx(Words.CleanTitle(x.S("title")), 19, "tx", true), 0, 4, 0, 8), name)));
        if (vn) { string v = total != null ? total.Text : tot > 0 ? tot.ToString("0") : ""; total = Ui.Input(v, "Characters in all, if you know", 280); total.LostKeyboardFocus += (s, e) => { if (W.Paneled && total.Text != v) Form(); }; p.Children.Add(Ui.M(Ui.V(Ui.Tx("Length in characters" + (tot > 0 ? "" : " (leave it empty if you don't know)"), 15, "dim"), total), 0, 14)); }
        double typed, all = total == null ? tot : double.TryParse(total.Text.Replace(",", ""), out typed) ? typed : 0; if (W.S.O("loose").A("reads").Contains(x.S("key"))) { fin = new Share(null); p.Children.Add(Ui.M(Ui.Loose(), 0, 18, 0, 0)); p.Children.Add(Ui.M(Ui.Tx("So there's no goal to set.", 15.5, "dim"), 0, 6)); }
        else fin.Draw(p, W, x.S("key"), all > 0, Math.Max(0, all - x.N("pos")), x.N("pace"), later && when != "" ? Dt.Of(when) : DateTime.Today, Form);
        int slots = 0; foreach (var y in W.S.O("projects").Os("list")) if (!y.Has("done")) slots++; if (slots >= W.S.O("projects").I("slots")) { later = true; p.Children.Add(Ui.M(Ui.Tx("All three slots are taken, so it goes to Waiting.", 15.5, "dim"), 0, 16)); } else p.Children.Add(Ui.M(Ui.V(Ui.Tx("When it starts", 18, "tx", true), Ui.M(Ui.Pick(new[] { "Now", "Later, from Waiting" }, later ? 1 : 0, i => { later = i == 1; Form(); }), 0, 6)), 0, 18, 0, 0));
        if (later) p.Children.Add(Ui.M(Ui.V(Ui.Tx("Start date", 18, "tx", true), Ui.M(new DateBox(W, "Start date", when == "" ? null : (DateTime?)Dt.Of(when), DateTime.Today, "None", d => { when = d == null ? "" : Dt.Day(d.Value); Form(); }), 0, 6)), 0, 18, 0, 0));
        var go = Ui.Solid(!fin.Ready ? "Pick one first" : later ? "Add to Waiting" : "Start it", Save, 18); go.Enabled = fin.Ready; Put(W, p, Ui.Cols("2* 10 *", go, null, Ui.Ghost(given ? "Not now" : "Back", () => { if (given) { W.Shut(); return; } pick = null; name = null; total = null; fin = new Share(null); Picker(); }, 18)));
    }
    // What's asked scrolls if it has to, and the buttons under it always show.
    public static void Put(Win W, UIElement p, Grid buttons) { W.Panel(Ui.Rows("* auto", Ui.More(Ui.Scroll(p)), Ui.M(buttons, 0, 22, 0, 0)), 720); }
    void Save() {
        if (!fin.Ready) return; var c = fin.Put(new Jo().Set("name", name.Text)); double tt; if (total != null && double.TryParse(total.Text.Replace(",", ""), out tt)) { c["total"] = tt; if (tt == pick.N("total") && tt > 0) c["totalFrom"] = "gsm"; } if (fin.Mode == "date" && total != null && !c.Has("total")) return;
        c["key"] = pick.S("key"); if (later) { c["cmd"] = "projectWait"; c["when"] = when; } else { c["cmd"] = "projectAdd"; if (pick.Has("deck")) c["deck"] = pick.I("deck"); } W.E.Send(c); W.Shut();
    }
}
