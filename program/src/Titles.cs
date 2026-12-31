// Reading Gate: what you've set for a title yourself, and the menu it's all in. A title's own cover and line are kept in
// data\titles.json, by title, so they follow it from Waiting to finished, and they come before anything Hoshi or GSM has.
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

public partial class Engine {
    Jo ownJo; string OwnFile { get { return Gate.D("titles.json"); } } Jo OwnAll { get { if (ownJo == null) ownJo = Gate.Load(OwnFile) ?? new Jo(); return ownJo; } }
    string OwnLine(string key) { var o = OwnAll.O(key); return o == null ? "" : o.S("line"); }
    string OwnCover(string key) { var o = OwnAll.O(key); string f = o == null ? "" : o.S("cover"); return f != "" && File.Exists(Path.Combine(Gate.D("covers"), f)) ? f : ""; }
    Jo OwnState() { var s = new Jo(); foreach (var kv in OwnAll) { var o = kv.Value as Jo; if (o != null) s[kv.Key] = new Jo().Set("cover", OwnCover(kv.Key) != "").Set("line", o.S("line")); } return s; }
    List<object> Unvoiced() { LoadAch(); return new List<object>(ach.A("unvoiced")); }
    void OwnDo(Jo c) {
        string key = c.S("key"); if (!key.StartsWith("hoshi:") && !key.StartsWith("gsm:")) return; var o = OwnAll.O(key) ?? new Jo();
        if (c.S("cmd") == "titleLine") { string l = Words.OneLine(c.S("line"), 60); if (l == o.S("line")) return; if (l == "") o.Remove("line"); else o["line"] = l; Gate.Log("title: " + NameOf(key) + (l == "" ? " has its usual line again" : "'s line is now \"" + l + "\"")); }
        else {
            string f = c.S("file"), was = o.S("cover"); if (f != "" && (Path.GetFileName(f) != f || !File.Exists(Path.Combine(Gate.D("covers"), f)))) return; if (f == was) return; if (f == "") o.Remove("cover"); else o["cover"] = f;
            Gate.Log("title: " + NameOf(key) + (f == "" ? " has its usual cover again" : " has a cover of its own")); if (was != "") try { File.Delete(Path.Combine(Gate.D("covers"), was)); } catch { }
        }
        if (o.Count == 0) OwnAll.Remove(key); else OwnAll[key] = o; Gate.Write(OwnFile, J.Write(OwnAll)); choicesAt = DateTime.MinValue; coversFor = ""; achieveAt = DateTime.MinValue;
    }
}

// What a title asks for, if anything: no date, a finish date, or a set amount a day. The last two are Firm or Flexible, and
// neither is picked beforehand, unless it was answered before.
public class Share {
    public string Mode = "open"; public DateTime By; public int Mins = 10; public bool? Flex; public bool Touched, Ease = true;
    public bool Ready { get { return Mode == "open" || Flex != null; } } public string Kind { get { return Mode == "open" ? "" : Flex == true ? "flexible" : "firm"; } }
    readonly string mode0, by0, kind0; readonly int mins0; readonly bool ease0; public bool Changed { get { return Touched && (Mode != mode0 || Kind != kind0 || (Mode == "date" && (Dt.Day(By) != by0 || Ease != ease0)) || (Mode == "rate" && Mins != mins0)); } }
    public Share(Jo was) {
        By = DateTime.Today.AddDays(28); if (was != null) { bool dated = Dt.IsDay(was.S("by")); int m = was.I("mins"); Mode = dated ? "date" : m > 0 || was.S("mode") == "rate" ? "rate" : "open"; if (dated) By = Dt.Of(was.S("by")); if (By < DateTime.Today) By = DateTime.Today; if (m > 0) Mins = m; else if (was.S("mode") == "rate") Mins = Math.Max(5, (int)Math.Ceiling(was.N("askMin") / 5) * 5); if (Mode != "open") Flex = was.S("kind") != "firm"; string a = was.S("aheadAs") != "" ? was.S("aheadAs") : was.S("ahead"); Ease = a != "off" || Mode != "date"; mins0 = m; }
        if (Project.Soft) Flex = true; mode0 = Mode; by0 = Dt.Day(By); kind0 = Kind; ease0 = Ease;
    }
    public Jo Put(Jo c) { c.Set("mode", Mode).Set("by", Mode == "date" ? Dt.Day(By) : "").Set("mins", Mode == "rate" ? Mins : 0).Set("kind", Kind); if (Mode == "date") c["ahead"] = Ease ? "ease" : "off"; return c; }
    // long0: its length is known, so it can have a date. left: characters still to read.
    public void Draw(StackPanel p, Win W, string key, bool long0, double left, double pace, DateTime from, Action again) {
        Action go = () => { Touched = true; again(); }; if (By < from) By = from; if (!long0 && Mode == "date") Mode = "open"; var names = long0 ? new[] { "No date", "Finish by a date", "A set amount a day" } : new[] { "No date", "A set amount a day" }; int on = Mode == "open" ? 0 : Mode == "date" ? 1 : names.Length - 1;
        p.Children.Add(Ui.M(Ui.Tx("Goal", 18, "tx", true), 0, 18, 0, 2)); p.Children.Add(Ui.M(Ui.Pick(names, on, i => { Mode = i == 0 ? "open" : i == 1 && long0 ? "date" : "rate"; go(); }), 0, 6)); if (pace <= 0) pace = key.StartsWith("gsm:") ? Engine.GamePace : Engine.BookPace; double min = Mins;
        if (Mode == "open") { p.Children.Add(Ui.M(Ui.Tx("It asks for nothing of its own. Reading it counts toward the day, like anything else." + (long0 ? "" : " With its length filled in, it could have a finish date, too."), 15.5, "dim"), 0, 8)); return; }
        if (Mode == "date") {
            var line = Ui.Wrap(Ui.M(new DateBox(W, "Finish date", By, from, "", d => { By = d.Value; go(); }), 0, 0, 16)); p.Children.Add(Ui.M(line, 0, 12, 0, 0)); int days = (int)(By - from).TotalDays + 1; double per = left / days; min = per / pace; if (left > 0) line.Children.Add(Ui.M(Ui.Even(Ui.Tx("About " + Talk.Est(per, pace) + " of it a day.", 16, "acc")), 0, 8, 0, 8));
            p.Children.Add(Ui.M(Ui.Wrap(Ui.M(Ui.Even(Ui.Tx("When you read ahead", 15.5, "dim")), 0, 0, 12), Ui.Pick(new[] { "Lighter days", "Days off" }, Ease ? 0 : 1, i => { Ease = i == 0; go(); })), 0, 10));
        } else {
            p.Children.Add(Ui.M(Ui.H(Ui.Round("−", () => { if (Mins > 5) { Mins -= 5; go(); } }), Ui.Wide(Ui.Mid(Words.HmPlain(Mins), 20, "tx", true), 110), Ui.Round("+", () => { if (Mins < 240) { Mins += 5; go(); } }), Ui.M(Ui.Even(Ui.Tx("of it a day", 17, "dim")), 14)), 0, 12)); p.Children.Add(Ui.M(Ui.Tx("Read past it, and the extra comes off the days after. Missing a day never makes the next one bigger.", 15.5, "dim"), 0, 8));
        }
        if (Project.Soft) { Flex = true; return; }   // nothing's ever shut, so there's nothing to choose
        p.Children.Add(Ui.M(Ui.Tx("Is it Firm or Flexible?", 18, "tx", true), 0, 18, 0, 0)); bool dt = Mode == "date";
        p.Children.Add(Ui.M(Ui.Cols("* 14 *", One("Firm", (Press.On(W.S) ? "Once you press the button, the Gate stays locked" : "The Gate stays locked") + (dt ? " until you've read its share for the day." : " until you've read that much of it."), dt ? "For a challenge, or any date that can't move." : "For a challenge, or a habit you want to protect.", Flex == false, () => { Flex = false; go(); }), null, One("Flexible", dt ? "Any reading opens the Gate. If you fall too far behind, the date moves." : "Any reading opens the Gate. A missed day costs nothing.", dt ? "For a date you'd like to make." : "For something you'd like to keep up with.", Flex == true, () => { Flex = true; go(); })), 0, 10));
        // Firm shares are part of the daily amount until they come to more than it.
        if (Flex != false) return; double others = 0, daily = W.S.O("amount").N("daily"); foreach (var x in W.S.O("projects").Os("list")) if (!x.Has("done") && x.S("key") != key && x.S("kind") == "firm") others += x.N("askMin"); if (min + others > daily + 0.5) p.Children.Add(Ui.M(Ui.Tx((others > 0 ? "With your other Firm titles, that" : "That") + " makes a day about " + Talk.Est(min + others, 1) + ", instead of " + Words.Hm(daily) + ".", 16, "acc"), 0, 12));
    }
    static Btn One(string name, string a, string b, bool on, Action go) { var c = new Btn(Ui.V(Ui.Tx(name, 21, on ? "acc" : "tx", true), Ui.M(Ui.Tx(a, 16), 0, 6, 0, 6), Ui.Tx(b, 16, "dim")), on ? "hover" : "card2", "hover", on ? "acc" : "edge", 14, new Thickness(18, 13, 18, 15)); AutomationProperties.SetName(c, name); c.Click += go; return c; }
}

// Everything about one title, in one place. What you type is kept as you go. A goal is only changed by its own button, because
// making a Firm one easier waits a week.
//   active   a project       waiting   on the list       done   finished       shelved   set aside
public class TitleMenu {
    readonly Win W; readonly string kind, key, id; Jo x; Share fin; string cover, asking = "", oops = ""; TextBox name, line, total; readonly Later keep; TextBlock said; string lineNow;
    public TitleMenu(Win w, string kind, Jo x) { W = w; this.kind = kind; this.x = x; key = x.S("key"); id = x.S("id"); fin = new Share(x); cover = CoverNow(); lineNow = Mine.S("line"); keep = new Later(Keep); W.E.Send(new Jo().Set("cmd", "projectChoices")); }
    // A book on the completed shelf, as this menu wants it.
    public static Jo FromShelf(Jo b) { return new Jo().Set("key", b.S("key")).Set("name", b.S("title")).Set("title", b.S("full") != "" ? b.S("full") : b.S("title")).Set("src", b.S("src")).Set("total", b.N("chars")).Set("author", b.S("author")).Set("note", b.S("note")).Set("plain", b.S("plain")).Set("at", b.S("at")).Set("cover", b.S("cover")); }
    string CoverNow() { string c = DayView.CoverOf(W.S, W.E, key); return c != "" ? c : x.S("cover"); }
    Jo Mine { get { var o = W.S.O("projects").O("own"); return (o == null ? null : o.O(key)) ?? new Jo(); } }
    void Tell(string cmd, params object[] kv) { var c = new Jo().Set("cmd", cmd); for (int i = 0; i + 1 < kv.Length; i += 2) c[(string)kv[i]] = kv[i + 1]; W.E.Send(c); }
    bool Vn { get { return key.StartsWith("gsm:"); } } bool Live { get { return kind == "active" || kind == "waiting"; } }

    // ---- what's typed ----
    double Length { get { double n; return total != null && double.TryParse(total.Text.Replace(",", "").Trim(), out n) ? Math.Max(0, Math.Round(n)) : x.N("total"); } }
    void Keep() {
        if (name != null && name.Text.Trim() != "" && name.Text.Trim() != x.S("name")) { x["name"] = name.Text.Trim(); if (kind == "active") Tell("projectRename", "id", id, "name", name.Text); else Tell("projectWaitEdit", "id", id, "name", name.Text); }
        if (line != null) { string l = line.Text.Trim() == x.S("plain") ? "" : line.Text.Trim(); if (l != lineNow) { lineNow = l; Tell("titleLine", "key", key, "line", l); } }
        said.Text = "Saved";
    }
    void Watch(TextBox t) { t.TextChanged += (s, e) => { said.Text = ""; keep.Start(); }; t.LostKeyboardFocus += (s, e) => keep.Now(); }
    // The engine answers in a moment. Then it's drawn again from what's really so.
    void Then() {
        string at = W.S.S("updated"); int n = 0; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; t.Tick += (s, e) => {
            if (!W.Paneled || W.Top0 != this) { t.Stop(); return; } if (W.S.S("updated") == at && ++n < 25) return; t.Stop(); var now = new List<Jo>(W.S.O("projects").Os(kind == "waiting" ? "waiting" : "list")).Find(y => y.S("id") == id); if (Live && now == null) { W.Shut(); return; } if (Live) { x = now; fin = new Share(x); } Draw();
        }; t.Start();
    }

    public void Show() { Draw(); }
    void Again() { keep.Now(); Draw(); }
    void Draw() {
        if (kind == "active") foreach (var y in W.S.O("projects").Os("list")) if (y.S("id") == id) x = y; bool dirty = Live && fin.Changed; said = Ui.Tx("", 15, "green");
        var c = Ui.Cover(cover, x.S("name"), 168, 242); c.AllowDrop = true; c.DragOver += (s, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.Bitmap) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; }; c.Drop += (s, e) => { e.Handled = true; Take(e.Data); };
        if (cover.StartsWith("own-")) c.MouseRightButtonUp += (s, e) => { e.Handled = true; Ui.Menu(c, new[] { "Use the usual cover" }, i => { Tell("titleCover", "key", key, "file", ""); Then(); cover = ""; Usual(); }); };
        var left = Ui.V(c, Side("Change the cover", Browse), oops != "" ? Ui.M(Ui.Tx(oops, 15, "red"), 0, 8) : null); left.Width = 168; left.VerticalAlignment = VerticalAlignment.Top;
        var p = new StackPanel(); string au = x.S("author"); var ch = W.E.Choices.Find(y => y.S("key") == key); if (au == "" && ch != null) au = ch.S("author"); double len = Live ? Length : x.N("total");
        p.Children.Add(Ui.Tx(Words.CleanTitle(x.S("title")), 21, "tx", true)); p.Children.Add(Ui.Tx((au != "" ? au + " · " : "") + (Vn ? "VN" : "Book") + (len > 0 ? " · " + Words.N0(len) + " characters" : ""), 16, "dim"));
        if (kind == "done") p.Children.Add(Ui.Tx("Finished " + Dt.Fmt(x.T("at") ?? DateTime.Today, "MMM d, yyyy"), 16)); if (kind == "active" && x.B("loose")) p.Children.Add(Ui.M(Ui.Loose(), 0, 8, 0, 0));
        if (Live) { string nm = name != null ? name.Text : x.S("name"); name = Ui.Input(nm, "Name", double.NaN, 40); Watch(name); p.Children.Add(Ui.M(Ui.Cols("* auto", Ui.Tx("Name", 15.5, "dim"), said), 0, 14, 0, 4)); p.Children.Add(name); }
        if (kind == "done") { string ln = line != null ? line.Text : x.S("note"); line = Ui.Input(ln, x.S("plain"), double.NaN, 60); AutomationProperties.SetName(line, "Subtitle"); Watch(line); p.Children.Add(Ui.M(Ui.Cols("* auto", Ui.Tx("Subtitle, under its cover on the Completed Shelf", 15.5, "dim"), said), 0, 14, 0, 4)); p.Children.Add(line); }
        if (Vn && Live) { string v = total != null ? total.Text : x.N("total") > 0 ? x.N("total").ToString("0") : ""; total = Ui.Input(v, "Characters in all", 230); var set = Ui.Ghost("Save", Resize, 15.5); Func<bool> diff = () => Length != x.N("total"); set.Visibility = diff() ? Visibility.Visible : Visibility.Hidden; total.TextChanged += (s, e) => set.Visibility = diff() ? Visibility.Visible : Visibility.Hidden; total.KeyDown += (s, e) => { if (e.Key == Key.Enter && diff()) Resize(); }; p.Children.Add(Ui.M(Ui.Tx("Length in characters, if you know it", 15.5, "dim"), 0, 14, 0, 4)); p.Children.Add(Ui.H(total, Ui.M(set, 10))); }
        if (kind == "waiting") { bool dated = x.S("when") != ""; p.Children.Add(Ui.M(Ui.Tx("Start date", 18, "tx", true), 0, 18, 0, 2)); p.Children.Add(Ui.M(new DateBox(W, "Start date", dated ? (DateTime?)Dt.Of(x.S("when")) : null, DateTime.Today, "None", d => StartOn(d == null ? "" : Dt.Day(d.Value))), 0, 6)); p.Children.Add(Ui.M(Ui.Tx(dated ? "It starts by itself that day, if a slot is open. Moving it, or taking the date off, is always free." : "It starts when you press Start.", 15.5, "dim"), 0, 8)); }
        if (Live) Goal(p, ch, len, dirty);
        if (kind == "active" && !Vn) Loose(p);
        p.Children.Add(Ui.M((FrameworkElement)ProjectsPage.NoteBox(x, null, 96), 0, 20));
        var low = new StackPanel(); if (asking != "") { var ask = new StackPanel(); low.Children.Add(Ui.M(ask, 0, 0, 0, 10)); Confirm(ask); }
        var acts = new StackPanel { Orientation = Orientation.Horizontal }; if (kind == "active") { if (x.B("canFinish")) acts.Children.Add(Ui.M(Ui.Ghost("I finished it", () => { asking = "fin"; Again(); }, 17), 0, 0, 10)); if (x.B("canDropNow") || !new List<Jo>(x.Os("pending")).Exists(q => q.S("what") == "drop")) acts.Children.Add(Ui.Ghost("Shelve it", () => { asking = "drop"; Again(); }, 17)); }
        FrameworkElement end = Ui.Solid("Done", W.Shut, 17); if (dirty) { var save = Ui.Solid(fin.Ready ? "Save the goal" : "Firm or Flexible?", () => { keep.Now(); if (kind == "active") Tell2(fin, len); else W.E.Send(fin.Put(new Jo().Set("cmd", "projectWaitEdit").Set("id", id))); Then(); }, 17); save.Enabled = fin.Ready; end = Ui.H(Ui.Ghost("Never mind", () => { fin = new Share(x); Again(); }, 17), Ui.M(save, 10)); }
        low.Children.Add(Ui.Cols("auto * auto", acts, null, end)); var body = Ui.Cols("168 30 *", left, null, p); W.Panel(Ui.Rows("* auto", Ui.More(Ui.Scroll(Ui.M(body, 0, 0, 14, 4))), Ui.M(low, 0, 16, 0, 0)), 960, () => { keep.Now(); Notes.Flush(); }, !dirty); W.Top0 = this;
    }
    static Btn Side(string s, Action a) { var b = Ui.Chip(s, a, true); b.Padding = new Thickness(6, 5, 6, 6); b.Margin = new Thickness(0, 8, 0, 0); b.HorizontalAlignment = HorizontalAlignment.Stretch; return b; }
    void Resize() { double n = Length; x["total"] = n; if (kind == "waiting") Tell("projectWaitEdit", "id", id, "total", n); else { var s = new Share(x); Tell2(s, n); } Then(); }
    void Tell2(Share s, double n) { var c = s.Put(new Jo().Set("cmd", "projectChange").Set("id", id)); if (x.S("mode") == "rate" && x.I("mins") == 0 && s.Mode == "rate" && !s.Touched) c.Set("mins", 0).Set("rate", x.N("rate")); if (Vn) c["total"] = n; W.E.Send(c); }
    void StartOn(string d) { keep.Now(); x["when"] = d; Tell("projectWaitEdit", "id", id, "when", d); Then(); }

    void Goal(StackPanel p, Jo ch, double len, bool dirty) {
        if (W.S.O("loose").A("reads").Contains(key)) return;   // a loose read has nothing to count toward one
        bool act = kind == "active"; double pos = act ? x.N("pos") : ch != null ? ch.N("pos") : 0, pace = act && x.N("pace") > 0 ? x.N("pace") : ch != null ? ch.N("pace") : 0;
        fin.Draw(p, W, key, len > 0, Math.Max(0, len - pos), pace, kind == "waiting" && x.S("when") != "" && Dt.Of(x.S("when")) > DateTime.Today ? Dt.Of(x.S("when")) : DateTime.Today, Again);
        foreach (var q in x.Os("pending")) if (q.S("what") == "change") p.Children.Add(Ui.M(Ui.Tx(ProjectsPage.Later(x, q), 15.5, "acc"), 0, 12));
        if (dirty && act && x.S("kind") == "firm" && (x.B("noFit") || Press.Later(W.S) != "right away")) p.Children.Add(Ui.M(Ui.Tx(x.B("noFit") ? Dt.Short(Dt.Of(x.S("by"))) + " doesn't fit any more, so any change starts right away." : "It's Firm now, so making it easier waits " + (Press.Waits(W.S) ? "7 days" : "until the Gate’s open") + ": a later date, less a day, Flexible, or no date."
            , 15.5, "acc"), 0, 14));
    }
    void Loose(StackPanel p) {
        bool on = x.B("loose"); string no = W.S.O("loose").O("no").S(key); p.Children.Add(Ui.M(Ui.Tx("ゆる読み", 18, "tx", true), 0, 20, 0, 2)); p.Children.Add(Ui.Tx(on ? "Only the time counts, for the whole book." : no != "" ? "For skimming, where only the time counts. " + no : "For skimming, where only the time counts. This covers the whole book.", 15.5, "dim")); if (no != "" && !on) return;
        p.Children.Add(Ui.M(Ui.Pick(new[] { "Off", "On" }, on ? 1 : 0, i => { if ((i == 1) == on) return; Tell("looseBook", "key", key, "on", i == 1); keep.Now(); Then(); }), 0, 8));
    }
    void Confirm(StackPanel ask) {
        if (asking == "fin") Ui.Ask("Finished it?", "I finished it", () => { keep.Now(); Tell("projectFinish", "id", id); W.Shut(); }, ask, () => { asking = ""; Again(); });
        else Ui.Ask(x.B("canDropNow") ? "Back on the shelf now? It keeps your place." : "Back on the shelf? It leaves " + Press.Later(W.S) + ", and keeps your place.", "Shelve it", () => { keep.Now(); Tell("projectDrop", "id", id); W.Shut(); }, ask, () => { asking = ""; Again(); });
    }

    // ---- a cover of your own: from a file, or dropped on the old one ----
    void Browse() { var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose a cover", Filter = "Pictures|*.jpg;*.jpeg;*.png;*.webp;*.gif;*.bmp;*.tif;*.tiff|All files|*.*" }; if (d.ShowDialog(W) == true) FromFile(d.FileName); }
    void Take(IDataObject d) {
        try {
            if (d != null && d.GetDataPresent(DataFormats.FileDrop)) { var f = d.GetData(DataFormats.FileDrop) as string[]; if (f != null && f.Length > 0) { FromFile(f[0]); return; } }
            if (d != null && d.GetDataPresent("PNG")) { var m = d.GetData("PNG") as MemoryStream; if (m != null) { Use(BitmapFrame.Create(m, BitmapCreateOptions.None, BitmapCacheOption.OnLoad)); return; } }
            if (d != null && d.GetDataPresent(DataFormats.Bitmap, true)) { var b = d.GetData(DataFormats.Bitmap, true) as BitmapSource; if (b != null) { Use(new FormatConvertedBitmap(b, PixelFormats.Bgr24, null, 0)); return; } }   // some programs copy pictures that say they're see-through all over
            Bad("That isn't a picture. A JPG or a PNG works.");
        } catch (Exception e) { Bad("That picture couldn't be opened."); Gate.Log("cover: " + e.Message); }
    }
    void FromFile(string f) { try { using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) Use(BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad)); } catch (Exception e) { Bad("That file couldn't be opened as a picture. A JPG or a PNG works."); Gate.Log("cover: " + Path.GetFileName(f) + ": " + e.Message); } }
    void Bad(string s) { oops = s; Again(); }
    // Shrunk to fit 480 by 720, on white in case it's see-through, and saved beside the others.
    void Use(BitmapSource b) {
        double k = Math.Min(1, Math.Min(480.0 / b.PixelWidth, 720.0 / b.PixelHeight)); int w = Math.Max(1, (int)Math.Round(b.PixelWidth * k)), h = Math.Max(1, (int)Math.Round(b.PixelHeight * k)); var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality); using (var c = v.RenderOpen()) { c.DrawRectangle(Brushes.White, null, new Rect(0, 0, w, h)); c.DrawImage(b, new Rect(0, 0, w, h)); }
        var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); r.Render(v); string n = "own-" + Engine.Hash(key) + "-" + DateTime.UtcNow.Ticks.ToString("x") + ".jpg"; Directory.CreateDirectory(Gate.D("covers")); var enc = new JpegBitmapEncoder { QualityLevel = 88 }; enc.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(r, PixelFormats.Bgr24, null, 0))); using (var o = File.Create(Path.Combine(Gate.D("covers"), n))) enc.Save(o);
        oops = ""; cover = n; x["cover"] = n; Tell("titleCover", "key", key, "file", n); keep.Now(); Draw(); Then();
    }
    void Usual() { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) }; t.Tick += (s, e) => { t.Stop(); x.Remove("cover"); cover = CoverNow(); if (W.Paneled && W.Top0 == this) Draw(); }; t.Start(); }
}
