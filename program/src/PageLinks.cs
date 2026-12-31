// Reading Gate: the rows for everything the Gate is connected to, in Options > Connections, and the welcome screens, which use the same ones.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public class Linker {
    readonly Page P; string open = "", asking = ""; static readonly Dictionary<string, string> said = new Dictionary<string, string>(); static string busy = ""; static bool asks;   // asks: Jiten's first key was just saved, so it's asked whether reviews are required. said: how the last thing went, by row. It starts with "!" when it didn't work
    public Linker(Page p) { P = p; }
    Win W { get { return P.W; } } Jo S { get { return P.S; } } Jo L(string k) { return S.O("links").O(k); } bool First { get { return S.B("welcome"); } }
    public void Opened() { open = asking = ""; asks = false; said.Clear(); if (L("ct").B("ok") && (Turkey.State != "ok" || (DateTime.Now - Turkey.At).TotalMinutes > 1)) Turkey.Look(); }
    public string Sig() { var h = S.O("health"); string s = open + asking + asks + busy + Turkey.State + string.Join(",", Turkey.Names.ToArray()) + J.Write(S.O("links"), false) + S.B("ntKey") + h.O("jiten").B("key") + Late("Jiten") + Late("NihongoTracker"); foreach (var x in said) s += x.Key + x.Value; return s; }
    static void Say(string k, string v) { if (v == "") said.Remove(k); else said[k] = v; }
    void Link(string what, string path) { Say(what == "block" ? "ct" : what, ""); open = asking = ""; P.Send("link", "what", what, "path", path); }


    // One row: a mark, its name, how it stands, and what can be done about it.
    FrameworkElement Item(string key, string mark, string name, string detail, bool bad, params UIElement[] under) {
        var v = Ui.V(Ui.Tx(name, 18, "tx", true), Ui.Tx(detail, 15.5, bad ? "tx" : "dim")); string m; if (said.TryGetValue(key, out m)) v.Children.Add(Ui.M(Ui.Tx(m.TrimStart('!'), 15.5, m.StartsWith("!") ? "red" : "acc"), 0, 6)); foreach (var u in under) if (u != null) v.Children.Add(u);
        return Ui.M(Ui.Cols("auto *", Ui.Mark(mark, mark == "bad" ? "!" : ""), Ui.M(v, 16, 1)), 0, 12, 0, 12);
    }
    static WrapPanel Buttons(params UIElement[] b) { var w = new WrapPanel { Margin = new Thickness(0, 9, 0, 0) }; foreach (var x in b) if (x != null) w.Children.Add(Ui.M(x, 0, 0, 10, 4)); return w; }
    static Btn B(string s, Action a) { return Ui.Ghost(s, a, 15.5); }

    // ---- where the reading comes from ----
    public FrameworkElement Hoshi() {
        var o = L("hoshi"); var show = B(o.B("ok") ? "Use a different folder" : "Show the Gate its folder", () => Folder("hoshi", "Hoshi Reader’s Books folder. It has one folder in it for each book.", f => { string sub = System.IO.Path.Combine(f, "Books"); if (!Books(f) && Books(sub)) f = sub; return Books(f) ? f : ""; }, "There are no books of Hoshi Reader’s in that folder. Look for one called Books, with a folder in it for each book."));
        return App("hoshi", "Hoshi Reader", o, "For novels. Your books are in " + o.S("dir") + ".", First && !o.B("there") ? "It’s not on this computer, and that’s fine if you don’t use it. If you do, open it once and add a book, or show the Gate where it keeps them." : "Can’t find its books. If you have it, open it once and add a book, or show the Gate where it keeps them.", show, "https://github.com/Manhhao/Hoshi-Reader-Desktop", "Books you read in it don’t count until it’s connected.");
    }
    public FrameworkElement Gsm() {
        var o = L("gsm"); var show = B(o.B("ok") ? "Use a different folder" : "Show the Gate its folder", () => Folder("gsm", "Game Sentence Miner’s folder: the one with gsm.db in it.", f => File.Exists(System.IO.Path.Combine(f, "gsm.db")) ? f : "", "There’s no gsm.db in that folder. Look for the one called GameSentenceMiner."));
        return App("gsm", "Game Sentence Miner", o, "For visual novels. Its records are in " + o.S("dir") + ".", First && !o.B("there") ? "It’s not on this computer, and that’s fine if you don’t use it. If you do, open it once, or show the Gate the folder with gsm.db in it." : "Can’t find its records. If you have it, open it once, or show the Gate the folder with gsm.db in it.", show, "https://github.com/bpwhelan/GameSentenceMiner", "Visual novels don’t count until it’s connected.");
    }
    FrameworkElement App(string k, string name, Jo o, string fine, string lost, Btn show, string site, string unused) {
        bool ok = o.B("ok"), off = o.B("off"), free = o.B("free"); var get = ok || o.B("there") ? null : B("Get " + name, () => Win.Open(site)); if (off) return Item(k, "plain", name, "Not used. " + unused, false, Buttons(o.B("there") ? B("Use it", () => Link(k, "")) : First ? null : get, show));
        return Item(k, ok ? "yes" : First ? "plain" : "bad", name, ok ? fine : lost, !ok && !First, free ? (UIElement)Buttons(get, show, o.B("last") ? null : B("I don’t use it", () => Link(k, "none"))) : null);
    }
    static bool Books(string d) { try { if (Directory.Exists(d)) foreach (var x in Directory.GetDirectories(d)) if (File.Exists(System.IO.Path.Combine(x, "metadata.json")) || File.Exists(System.IO.Path.Combine(x, "statistics.json"))) return true; } catch { } return false; }
    void Folder(string k, string what, Func<string, string> check, string no) {
        using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = what, ShowNewFolderButton = false }) { if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return; string f = check(d.SelectedPath); if (f == "") { Say(k, "!" + no); P.Again(); return; } Link(k, f); }
    }

    // ---- Cold Turkey, and which of its blocks the Gate holds ----
    public FrameworkElement Blocker() {
        var o = L("ct"); string b = o.S("block"), st = Turkey.State; bool gone = Turkey.Gone(b), free = o.B("freeBlock") || gone;   // straight from its answer: the engine only looks every few seconds
        var find = B(o.B("ok") ? "It’s somewhere else" : "Show the Gate where it is", () => { var d = new Microsoft.Win32.OpenFileDialog { Title = "Find Cold Turkey Blocker.exe", Filter = "Cold Turkey Blocker|Cold Turkey*.exe|Programs|*.exe" }; if (d.ShowDialog(W) != true) return; if (!System.IO.Path.GetFileName(d.FileName).StartsWith("Cold Turkey", StringComparison.OrdinalIgnoreCase)) { Say("ct", "!That isn’t Cold Turkey Blocker.exe."); P.Again(); return; } Link("ct", d.FileName); });
        if (!o.B("ok")) return Item("ct", !First && S.O("health").O("ct").B("seen") ? "bad" : "plain", "Cold Turkey", "It’s not on this computer, or not in its usual place. It’s what blocks websites, and the free one is enough. Without it, the Gate still locks programs.", false, Buttons(B("Get Cold Turkey", () => Win.Open("https://getcoldturkey.com")), find));
        if (st == "asking" && busy == "") return Item("ct", "yes", "Cold Turkey", "Looking at your blocks…", false);
        bool unsure = st == "old" || st == "quiet", pick = open == "block" || gone; string now = gone && First ? "It blocks websites, and it keeps them in lists called blocks. Choose one, and the Gate turns it on and off for you." : gone ? "Cold Turkey has no block called “" + b + "”, so websites aren’t being blocked." : (First && unsure ? "The Gate looks for a block called “" + b + "”." : "The Gate uses the block called “" + b + "”, and turns it on and off by itself.");
        if (unsure) now += st == "old" ? " This version of Cold Turkey can’t list its blocks, so the Gate can’t check that it’s there." : " Cold Turkey didn’t answer just now, so the Gate can’t check that it’s there. If its window is open, close it, and quit it from its icon near the clock.";
        if (!free) return Item("ct", "yes", "Cold Turkey", now, false, unsure ? Buttons(B("Look for blocks again", Turkey.Look)) : null);
        string went; bool failed = said.TryGetValue("ct", out went) && went.StartsWith("!"); var under = new List<UIElement>(); if (busy == "ct") under.Add(Ui.M(Ui.Tx("Making it…", 15.5, "acc"), 0, 8));
        else if (pick || (First && unsure)) {
            var others = Turkey.Names.FindAll(x => !string.Equals(x, b, StringComparison.OrdinalIgnoreCase));
            if (st == "ok" && others.Count > 0) { var w = Buttons(); foreach (var x in others) { string n = x; var c = B("Use “" + n + "”", () => Link("block", n)); w.Children.Add(Ui.M(c, 0, 0, 10, 8)); } under.Add(w); }
            if (unsure) { var box = Ui.Input("", "The block’s name", 260, 60); Action go = () => { string n = box.Text.Trim(), no = Turkey.Bad(n); if (no != "") { Say("ct", "!" + no); P.Again(); return; } box.Text = ""; Link("block", n); }; box.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) go(); }; under.Add(Ui.M(Ui.H(box, Ui.M(B("Use that one", go), 10)), 0, 10)); }
            if (!Turkey.Knows(Turkey.Usual)) under.Add(Ui.M(Ui.V(Ui.Tx((others.Count > 0 || unsure ? "Or let the Gate make one." : "The Gate can make one.") + " This is the strict one: it blocks every website, email included, except for a few that help with reading, like jisho.org and jiten.moe. To only block what distracts you, make a block in Cold Turkey, and pick it here.", 15.5, "dim"),
                st == "ok" ? Buttons(B("Make the strict one", Make), gone ? B("Look for blocks again", Turkey.Look) : null, failed && asking != "file" ? B("Make it as a file instead", () => { asking = "file"; P.Again(); }) : null) : Buttons(B("Make it as a file", () => { ByHand(); asking = "file"; P.Again(); }))), 0, 12));
            if (asking == "file") under.Add(Ui.M(Ui.V(st == "ok" ? Buttons(B("Make it as a file", ByHand)) : null, Ui.M(Ui.Tx("1. In Cold Turkey, go to Blocks, then Import, and choose the file “" + Turkey.Usual + " block”.\n2. Leave the new block turned off. The Gate turns it on by itself.\n3. Close Cold Turkey, and quit it from its icon near the clock.", 15.5), 0, 6), Buttons(B("It’s in there now", () => { asking = ""; Link("block", Turkey.Usual); Turkey.Look(); })))));
        }
        var last = Buttons(pick && !gone ? B("Keep this one", () => { open = ""; P.Again(); }) : !pick && !(First && unsure) ? B("Use a different block", () => { open = "block"; Turkey.Look(); P.Again(); }) : null, unsure || (gone && Turkey.Knows(Turkey.Usual)) ? B("Look for blocks again", Turkey.Look) : null, First ? null : find); if (last.Children.Count > 0) under.Add(last); return Item("ct", gone ? (First ? "plain" : "bad") : "yes", "Cold Turkey", now, gone && !First, under.ToArray());
    }
    void Make() { if (busy != "") return; busy = "ct"; Say("ct", ""); ThreadPool.QueueUserWorkItem(_ => { string m; try { m = Turkey.Make(); P.Send("link", "what", "block", "path", Turkey.Usual); } catch (Exception e) { m = "!" + e.Message; } W.Dispatcher.BeginInvoke(new Action(() => { busy = ""; open = ""; Say("ct", m); W.Refresh(); })); }); P.Again(); }
    void ByHand() { try { string f = Turkey.AsFile(); System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + f + "\"").Dispose(); Win.Open(Turkey.Exe); } catch (Exception e) { Say("ct", "!Couldn’t make the file: " + e.Message); P.Again(); } }

    // ---- the keys ----
    string Late(string n) { var h = S.O("health"); if (n == "Jiten") { var j = h.O("jiten"); return j.Has("bad") ? j.S("err") : ""; } return Nt.Err ?? ""; }
    public FrameworkElement Key(string n) {
        bool jt = n == "Jiten", has = jt ? S.O("health").O("jiten").B("key") : S.B("ntKey"), stuck = Keys.Stuck(n), ed = open == n; string late = has ? Late(n) : "", site = jt ? "jiten.moe" : "nihongotracker.app";
        string about = stuck ? "The key you saved can’t be opened any more. Windows only opens it on the computer, and the account, that saved it. Paste it in again." : has ? (late != "" ? "There’s a key, but it isn’t answering: " + Words.OneLine(late, 140).TrimEnd('.') + "." : jt ? "Connected. The Gate sees how many reviews are due, and your numbers are in Reports." : "Connected. What you’ve read can be logged from Today.")
            : jt ? "For reviews. The Gate can see how many are due" + (Press.Never(P.S) ? "." : ", and wait for them before it opens.") : "For logging what you’ve read, without leaving the Gate.";
        var under = new List<UIElement>(); if (busy == n) under.Add(Ui.M(Ui.Tx("Asking " + n + " if it works…", 15.5, "acc"), 0, 8));
        else if (ed || !has) {
            var box = Ui.Input("", "Paste your " + n + " key", 330, 400); Action go = () => { string k = box.Text.Trim(); if (busy != "") return; busy = n; Say(n, ""); Save(n, k); box.Text = ""; P.Again(); }; box.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) go(); }; under.Add(Ui.M(Ui.Wrap(Ui.M(box, 0, 0, 10, 6), Ui.M(B("Check and save", go), 0, 0, 10, 6), ed && has ? Ui.M(B("Keep the old one", () => { open = ""; P.Again(); }), 0, 0, 0, 6) : null), 0, 10));
            under.Add(Ui.M(Ui.Tx("A key lets the Gate see your account without your password. You make one in your settings there.", 15, "dim"), 0, 2)); under.Add(Ui.M(Ui.Link("Open " + site, () => Win.Open("https://" + site), 15), -4, 2));
        } else {
            // Taking out Jiten's key would be the same as not requiring reviews, which takes 7 days.
            bool must = jt && S.O("settings").B("jiten") && !First; under.Add(Buttons(B("Use a new key", () => { open = n; P.Again(); }), must ? null : B("Disconnect it", () => { try { Keys.Set(n, ""); Say(n, "Its key is gone from this computer."); Gate.Log("keys: " + n + "'s was taken out"); } catch (Exception e) { Say(n, "!" + e.Message); } After(n); })));
            if (jt && !First && asks && !Press.Never(S)) under.Add(Ui.M(Ui.Wrap(Ui.M(Ui.Even(Ui.Tx("Do reviews have to be done before the Gate opens?", 16)), 0, 0, 16), Ui.Pick(new[] { "Yes", "No" }, S.O("settings").B("jiten") ? 0 : 1, i => { if ((i == 0) != S.O("settings").B("jiten")) P.Send("setSetting", "key", "jiten", "value", i == 0); })), 0, 12, 0, 2));
            if (must) under.Add(Ui.Tx("To disconnect it, set Jiten reviews to “Not required” in Rules first.", 15, "dim"));
        }
        return Item(n, has && late == "" && !stuck ? "yes" : (has || stuck) && !First ? "bad" : "plain", n, about, has && late != "" || stuck, under.ToArray());
    }
    void After(string n) { if (n == "Jiten") P.Send("refreshJiten"); else P.Send("link"); if (n != "Jiten") Nt.Forget(); W.Refresh(); }
    void Save(string n, string k) { ThreadPool.QueueUserWorkItem(_ => { string m; try { m = Keys.Try(n, k); if (m == "") {
        if (n == "Jiten" && !First && !Keys.Has(n) && !Keys.Stuck(n)) { P.Send("jitenAsk"); asks = true; }
        Keys.Set(n, k); Gate.Log("keys: " + n + "'s was saved"); } } catch (Exception e) { m = e.Message; } W.Dispatcher.BeginInvoke(new Action(() => { busy = ""; if (m == "") { open = ""; Say(n, "It works, and it’s saved."); } else Say(n, "!" + m); After(n); })); }); }
}

public partial class OptionsPage {
    Linker links; Linker Links0 { get { if (links == null) links = new Linker(this); return links; } }
    string LinksLine() { var l = S.O("links"); if (!l.O("hoshi").B("off") && !l.O("hoshi").B("ok") || !l.O("gsm").B("off") && !l.O("gsm").B("ok") || !Press.Never(S) && l.O("ct").B("ok") && Turkey.Gone(l.O("ct").S("block"))) return "Something’s missing"; int n = 0; foreach (var k in new[] { "hoshi", "gsm", "ct" }) if (l.O(k).B("ok") && !(k == "ct" && Press.Never(S))) n++; if (S.O("health").O("jiten").B("key")) n++; if (S.B("ntKey")) n++; return n == 0 ? "Nothing connected" : n + " connected"; }
    UIElement LinksPane() {
        var k = Links0; var p = new StackPanel(); p.Children.Add(Head("Reading", "Where the Gate sees what you’ve read. It only ever looks." + (S.B("canPut") ? "" : " What’s working can be changed " + Press.Once(S) + "."))); p.Children.Add(Ui.Card(Ui.V(k.Hoshi(), Ui.Rule(), k.Gsm()
            ), 20, 16));
        if (!Press.Never(S)) { p.Children.Add(Ui.M(Head("Blocking", "What blocks websites. " + (S.B("canPut") ? "Programs have a page of their own." : "It can be changed " + Press.Once(S) + ".")), 0, 24, 0, 12)); p.Children.Add(Ui.Card(k.Blocker(), 20, 16)); }
        p.Children.Add(Ui.M(Head("Accounts", "Neither one is needed. Keys are encrypted by Windows, and stay on this computer."), 0, 24, 0, 12)); p.Children.Add(Ui.Card(Ui.V(k.Key("Jiten"), Ui.Rule(), k.Key("NihongoTracker")), 20, 16)); return p;
    }
}

// ================= the first run =================
// One thing to a screen, with a way back from each. Everything's saved as it's picked, and nothing is locked until the last button.
public class WelcomePage : Page {
    int at; Linker k; string unit = "chars"; double size = 500000; string bad = "";
    static readonly string[] Names = { "hello", "reading",
        "when",
        "amount", "blocking", "accounts", "tsundoku", "room" };
    string[] Pages { get { return Press.Never(S) ? Array.FindAll(Names, x => x != "blocking") : Names; } }   // with nothing to shut, there's nothing to pick
    Linker K { get { if (k == null) k = new Linker(this); return k; } }
    public override void Opened() { K.Opened(); }
    public override string Sig() { return at + Home.BootFor + K.Sig() + S.O("amount").I("daily") + J.Write(S.O("settings"), false) + unit + size + T.Room + bad + Job.Name + Job.Now + S.B("fullOpen") + S.B("jitenMet") + Math.Floor(S.N("dateMin")); }
    static void Center(StackPanel p, string head, string text) { p.Children.Add(Ui.Mid(head, 38, "tx", true)); p.Children.Add(Ui.M(Middle(text, 18, "dim"), 0, 10, 0, 22)); }
    // Each line is broken by hand, and centered by itself.
    static StackPanel Middle(string s, double size, string color) { var v = new StackPanel(); foreach (var x in s.Split('\n')) v.Children.Add(Ui.M(Ui.Mid(x, size, color, false), 0, size * 0.2, 0, size * 0.2)); return v; }
    void Turn(int n) { at = Math.Max(0, Math.Min(Pages.Length - 1, n)); bad = ""; W.Fresh(); }
    public void Back() { if (at > 0) Turn(at - 1); }
    public override UIElement Build() {
        var p = new StackPanel { Width = 780 }; var Names = Pages; at = Math.Min(at, Names.Length - 1); string on = Names[at]; if (on == "hello") Hello(p); else if (on == "reading") Reading(p); else if (on == "when") When(p); else if (on == "amount") Amount(p); else if (on == "blocking") Blocking(p); else if (on == "accounts") Accounts(p); else if (on == "tsundoku") Monster(p); else Room(p);
        var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; for (int i = 1; i < Names.Length; i++) dots.Children.Add(new Border { Width = i == at ? 26 : 10, Height = 10, CornerRadius = new CornerRadius(5), Margin = new Thickness(5), Background = T.B(i == at ? "acc" : "well"), BorderBrush = T.B(i < at ? "acc" : "edge"), BorderThickness = new Thickness(1.4) });
        if (at > 0) { bool last = at == Names.Length - 1; var next = Ui.Solid(!last ? "Next" : End == "shut" ? "Finish, and lock the Gate" : "Finish", () => { if (last) Send("welcomeDone"); else Turn(at + 1); }, 18); next.MinWidth = 150; p.Children.Add(Ui.M(Ui.Cols("auto * auto", Ui.Ghost("Back", Back, 18), dots, next), 0, 28)); dots.VerticalAlignment = VerticalAlignment.Center; }
        return Ui.More(Ui.Scroll(new Grid { Children = { p }, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 40) }).Centered());
    }
    void Hello(StackPanel p) {
        Center(p, "Reading Gate", "It keeps your distractions locked until you’ve done some reading in Japanese.\nPick an amount, read whatever you like,\nand everything opens for the rest of the day.\nOr have it lock nothing, and only keep count."); p.Children.Add(OptionsPage.Sizes(W)); var go = Ui.Solid("Set it up", () => Turn(1), 20); go.MinHeight = 56; go.MinWidth = 300; go.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(go); p.Children.Add(Ui.M(Ui.Mid("Nothing is locked until the very last button, and it tells you when you get there.", 16, "dim", false), 0, 14, 0, 26));
        var from = Ui.Link("I’m bringing it from another computer", FromFile, 16); from.HorizontalAlignment = HorizontalAlignment.Center; from.Enabled = !Job.Busy; p.Children.Add(from); if (Job.Name == "put back") p.Children.Add(Ui.M(Ui.Mid(Job.Now + "…", 16, "acc", false), 0, 8)); else { var l = Job.Last("put back"); if (l != null && !l.B("ok")) { p.Children.Add(Ui.M(Ui.Tx(l.S("text"), 16, "red"), 0, 8)); } }
    }
    void FromFile() { var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose the file from the other computer, or a back-up", Filter = "Back-ups|*.zip" }; if (d.ShowDialog(W) != true) return; string f = d.FileName; Job.Go("put back", "Looking at the file", () => Vault.PutBack(f, E), () => App.Again("bringing everything from another computer")); }
    void Reading(StackPanel p) {
        Center(p, "Where do you read?", "The Gate sees how long you’ve read by looking at these.\nIt never changes anything of theirs, and one is enough."); p.Children.Add(Ui.Card(Ui.V(K.Hoshi(), Ui.Rule(), K.Gsm()), 24, 16));
        var l = S.O("links"); if (!l.O("hoshi").B("ok") && !l.O("gsm").B("ok")) p.Children.Add(Ui.M(Ui.Tx("With neither one, the Gate can’t see any reading, so it stays open. You can still go on, and connect one later in Options.", 16, "acc"), 4, 14, 4));
    }
    void When(StackPanel p) {
        bool hand = Press.On(S), never = Press.Never(S); Center(p, "When should it lock?", "However much help you’d like, even if that’s none.\nYou can switch later, in Options."); p.Children.Add(Press.Choice("Locked on demand", hand, () => Send("welcomeWhen", "value", "hand"), "Everything’s open until you press “Lock the Gate”. Then only reading opens it, with no taking it back. If you go to bed first, it’s open again in the morning."));
        p.Children.Add(Ui.M(Press.Choice("Locked every day", !hand && !never, () => Send("welcomeWhen", "value", "day"), "It’s already locked when you wake up, and it opens once you’ve read enough. That’s every single day, the busy ones and the bad ones included.", "You can switch whenever you like. If it’s locked at the time, the change waits until it opens."), 0, 12));
        p.Children.Add(Ui.M(Press.Choice("Unlocked", never, () => Send("welcomeWhen", "value", "never"), "It counts what you read, and everything stays open."), 0, 12));
        var say = Ui.V(Ui.Tx("Start with Windows", 18, "tx", true), Ui.Tx(!hand && !never ? "This is required for locking every day." : Home.Boot ? "It starts when you sign in, and stays in your system tray." : "If not, it only runs while its window is up.", 15.5, "dim")); say.VerticalAlignment = VerticalAlignment.Center;
        FrameworkElement pick = !hand && !never ? null : Ui.Pick(new[] { "No", "Yes" }, Home.Boot ? 1 : 0, i => { bad = ""; try { Home.SetBoot(i == 1 ? "yes" : "no"); } catch (Exception e) { bad = e.Message; } W.Fresh(); }); if (pick != null) pick.VerticalAlignment = VerticalAlignment.Center;
        p.Children.Add(Ui.M(Ui.Cols("* 16 auto", say, null, pick), 26, 20, 26)); if (bad != "") p.Children.Add(Ui.M(Ui.Tx(bad, 15.5, "red"), 26, 8, 26));
    }
    void Amount(StackPanel p) {
        int d = S.O("amount").I("daily"), lo = S.O("amount").I("min"); if (Press.On(S)) Center(p, "How much each time?", "Any reading counts, from the moment you press the button.\nStart small: you can always press it again."); else Center(p, "How much a day?", "Any reading counts.\nStart small: " + (Press.Never(S) ? "it’s the same on your worst days, too." : "the Gate asks for this on your worst days, too."));
        var step = Ui.H(Ui.Round("−", () => { if (d > lo) Send("welcomeDaily", "value", d - 5); }), Ui.Wide(Ui.Mid(Words.HmPlain(d), 44, "acc", true), 220), Ui.Round("+", () => { if (d < 720) Send("welcomeDaily", "value", d + 5); })); step.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(Ui.Card(Ui.V(step, Ui.M(Ui.Mid("The least it can be is " + Words.HmPlain(lo) + "." + (Press.Never(S) ? "" : Talk.EarnsToo(S.O("settings").N("earnRate"))), 16, "dim", false), 0, 14)), 30, 16));
        p.Children.Add(Ui.M(Ui.Mid("You can change it in Options whenever you like.", 16, "dim", false), 0, 14));
    }
    void Blocking(StackPanel p) {
        Center(p, "What should it lock?", Press.On(S) ? "Press the button, and these stay locked until you’ve read enough.\nThey open on breaks, and nothing happens to them before you press it." : "These stay locked until the day’s reading is done, and they open on breaks.\nNothing happens to them until the last button."); var ps = S.O("settings").A("programs"); var names = new List<string>(); foreach (var x in S.O("settings").Os("programs")) names.Add(x.S("name")); var rows = new StackPanel();
        rows.Children.Add(Ui.M(Ui.Cols("auto *", Ui.Mark(ps.Count > 0 ? "yes" : "plain"), Ui.M(Ui.V(Ui.Tx("Programs", 18, "tx", true), Ui.Tx(ps.Count == 0 ? "Games, chat, or anything else that pulls you away. The Gate closes them by itself." : Words.List(names) + (ps.Count == 1 ? " stays" : " stay") + " locked while the Gate is.", 15.5, "dim"), Ui.M(Ui.Ghost(ps.Count == 0 ? "Choose programs" : "Add another", () => new AppPicker(W).Show(), 15.5), 0, 9)), 16, 1)), 0, 12, 0, 12)); ((FrameworkElement)((StackPanel)((Grid)((Grid)rows.Children[0])).Children[1]).Children[2]).HorizontalAlignment = HorizontalAlignment.Left;
        foreach (var x in S.O("settings").Os("programs")) { string path = x.S("path"), n = x.S("name"); var off = Ui.Link("Take it off", () => Send("shutRemove", "path", path), 15.5); System.Windows.Automation.AutomationProperties.SetName(off, "Take " + n + " off"); off.VerticalAlignment = VerticalAlignment.Center; rows.Children.Add(Ui.M(Ui.Cols("auto * auto", Ui.Icon(path, 28), Ui.M(Ui.Even(Ui.Tx(n, 16.5)), 12), off), 44, 4, 0, 4)); }
        rows.Children.Add(Ui.Rule()); rows.Children.Add(K.Blocker()); p.Children.Add(Ui.Card(rows, 24, 16));
        if (Press.Nothing(S)) p.Children.Add(Ui.M(Ui.Tx("Nothing’s picked yet, so nothing would be locked. You can still go on, and pick later in Options.", 15, "acc"), 4, 12, 0));
    }
    void Accounts(StackPanel p) {
        Center(p, "Jiten and NihongoTracker", "If you use them. You can skip this, and add them later in Options."); var c = new StackPanel(); c.Children.Add(K.Key("Jiten"));
        if (S.O("health").O("jiten").B("key") && !Press.Never(S)) { bool jt = S.O("settings").B("jiten"); c.Children.Add(Ui.M(Ui.Cols("* auto", Ui.Even(Ui.Tx("Reviews have to be done before the Gate opens", 16)), Ui.Pick(new[] { "Yes", "No" }, jt ? 0 : 1, i => Send("setSetting", "key", "jiten", "value", i == 0))), 44, 0, 0, 12)); }
        c.Children.Add(Ui.Rule()); c.Children.Add(K.Key("NihongoTracker")); p.Children.Add(Ui.Card(c, 24, 16)); p.Children.Add(Ui.M(Ui.Mid("Keys are encrypted by Windows, and stay on this computer.", 16, "dim", false), 0, 14));
    }
    void Monster(StackPanel p) {
        string g = S.O("settings").S("bossGoal"); unit = Battle.Unit(g); size = Battle.Size(g); Center(p, "The Tsundoku", "It’s made of every book you’ve bought and haven’t read,\nand reading is the only thing that hurts it.\nIt’s a long fight, a year or so, and it never keeps the Gate locked."); var us = new[] { "chars", "hours", "books" }; var first = new double[] { 500000, 100, 12 };
        double by = unit == "chars" ? size >= 1000000 ? 100000 : 50000 : unit == "hours" ? size >= 200 ? 50 : 10 : 1; Action<string, double> set = (u, n) => { if (n >= 1) Send("setSetting", "key", "bossGoal", "value", u + ":" + J.Str(n)); }; var pick = Ui.Pick(new[] { "Characters", "Hours", "Finished titles" }, Array.IndexOf(us, unit), i => set(us[i], first[i])); pick.HorizontalAlignment = HorizontalAlignment.Center;
        var step = Ui.H(Ui.Round("−", () => set(unit, Math.Max(by, Math.Ceiling(size / by) * by - by))), Ui.Wide(Ui.Mid(Words.N0(size), 40, "acc", true), 300), Ui.Round("+", () => set(unit, Math.Floor(size / by) * by + by))); step.HorizontalAlignment = HorizontalAlignment.Center;
        p.Children.Add(Ui.Card(Ui.V(Ui.Mid("Its HP is counted in", 16, "dim", false), Ui.M(pick, 0, 10, 0, 22), step, Ui.M(Ui.Mid(unit == "chars" ? "A light novel is around 100,000 characters." : unit == "hours" ? "Fifteen minutes a day comes to about 90 hours in a year." : "Books, audiobooks, and visual novels all count.", 16, "dim", false), 0, 14)), 30, 16)); p.Children.Add(Ui.M(Ui.Mid("What can wound it, and how much it takes, can be changed in Options.", 16, "dim", false), 0, 14));
    }
    // What the last button does: "shut", or why it won't. "never": it never locks. "button": it only locks from the button. "blind": it can't see any reading. "none": nothing's picked. "open": the day's reading is done already.
    string End { get { return !S.O("links").O("hoshi").B("ok") && !S.O("links").O("gsm").B("ok") ? "blind" : Press.Never(S) ? "never" : Press.Nothing(S) ? "none" : Press.On(S) ? "button" : S.B("fullOpen") ? "open" : "shut"; } }
    void Room(StackPanel p) {
        Center(p, "Pick a room", "Each one has its own colors and decorations.\nYou can switch whenever you like."); p.Children.Add(Ui.Card(OptionsPage.Rooms(W), 24, 16));
        string end = End; double read = Math.Floor(S.N("dateMin")); if (end != "shut") { p.Children.Add(Ui.M(Middle("That’s everything.\n" + (end == "blind" ? "The Gate can’t see any reading yet, " + (Press.Never(S) ? "so there’s nothing to count.\nYou can connect something in Options." : "so it stays open until it can.") : end == "never" ? "Nothing’s ever locked. You can change that in Options." : end == "none" ? "Nothing’s picked, so nothing gets locked.\nYou can pick later in Options." : end == "button" ? "Nothing locks until you press “Lock the Gate” on Today." : "You’ve already read for " + Words.HmPlain(read) + " today, so nothing locks until tomorrow."), 17, "tx"), 0, 22)); return; }
        // What the button is about to do. Every line has to be true for whoever's reading it.
        var c = Ui.V(Ui.Tx("That’s everything. When you press the button:", 18, "tx", true)); Action<string> say = s => c.Children.Add(Press.Point(s)); foreach (var x in Press.Shuts(S)) say(x);
        say("It all opens once you’ve read for " + Words.HmPlain(S.O("amount").I("daily")) + (S.B("jitenMet") ? "." : ", and your Jiten reviews are done.") + (read >= 1 ? " You’ve already read for " + Words.HmPlain(read) + " today." : ""));
        say("If something urgent comes up, the way out is in Options, under Upkeep.");
        p.Children.Add(Ui.M(Ui.Card(c, 24, 16), 0, 16));
    }
}
