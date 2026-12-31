// Reading Gate: Today. The top card says what to do, and the one under it says what's been read, with one line for each title.
// Gentle view asks for 5m of one title at a time. Full view shows every title, and what's left of the day.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

public class TodayPage : Page {
    // What the beast is doing, by how much is left of it.
    static readonly string[][] Flavor = {
        new[] { "Its eyes are pools of ink…", "It bathes in the lamplight…", "It makes a sound like fluttering pages…", "It hoards stories and keeps them to itself…", "Its hide is bound in cracked leather…", "It bristles with a ridge of old spines…", "It breathes out the smell of old paper…", "It sheds loose pages from its mane…", "Its claws are tipped like pen nibs…", "It coils around a stack of unread books…" },
        new[] { "The beast stirs…", "A low growl fills the room…", "It watches you, unbothered…", "The beast bares its teeth…", "It circles slowly…", "The beast shifts its weight…", "Its pages rustle in warning…", "Its tail lashes once…", "It flexes its claws…", "A single page tears loose…" },
        new[] { "The beast roars…", "It shakes off the blow…", "The beast snarls…", "It paces, wary now…", "Its binding creaks…", "It bellows in fury…", "A crack runs through its hide…", "It lunges and misses…", "It digs in its claws…", "It bleeds ink…" },
        new[] { "It begins to shudder…", "Its breath grows labored…", "The beast staggers…", "Its roar cracks…", "Pages scatter from its wounds…", "It stumbles…", "Its claws scrape for footing…", "Its growl turns to a wheeze…", "Its ink runs thin…", "It backs away…" },
        new[] { "The beast trembles…", "It sways on its feet…", "Its ink-pool eyes are clouding…", "Its knees buckle…", "It can barely stand…", "Its head droops…", "Its leather peels away in flakes…", "Its breath rattles…", "It looks for an escape…", "It whimpers…" },
        new[] { "It’s on its last legs…", "The beast falls to its knees…", "It lets out a ragged breath…", "It can hardly lift its head…", "One more blow…", "It barely stirs…", "The lamplight fades from its eyes…", "It crumples…", "Its last growl fades…", "Its hoard spills open…" }
    };
    static readonly string[] Ends = { "Tsundoku rests.", "Tsundoku settles.", "Tsundoku fades." };
    bool askLock; string flav = "", ending = "", passed = ""; int band = -1; double shownFrac = -1; bool shownFull, wasOpen, seenOpen; DateTime stateAt = DateTime.Now; string stateOf = "";
    TextBlock brkA, brkB, count; Grid bossBox; FrameworkElement hero; Btn breakBtn; readonly Random rnd = new Random(); HashSet<string> doneBefore; string doneDay = ""; DateTime breakAt = DateTime.MinValue;
    public void Fold() { DayView.Reset(); askLock = false; flav = ""; passed = ""; }   // the window closed, so the next look starts in the usual view
    public override void Opened() { Damage(); } public override void Returned() { Damage(); }

    // ---- where the day stands ----
    static List<Jo> Proj(Jo s) { var l = new List<Jo>(); var p = s.O("projects"); if (p != null) foreach (var x in p.Os("list")) l.Add(x); return l; }
    static string Up(double min) { return Words.HmPlain(Math.Ceiling(min - 0.02)); }   // what's left is rounded up, so it never says 0m too soon
    double CharsToday() { double n = 0; string d = Dt.Day(DateTime.Now); foreach (var x in S.Os("sessions")) if (x.S("date") == d) n += x.N("chars"); return n; }
    // A 5m was just finished, and the next one hasn't started. Asking for something else moves on from it.
    string Pass { get { return S.S("calDate") + S.O("round").S("n"); } } bool Paused { get { return DayView.Ask(S).O("round").B("pause") && passed != Pass; } }

    public override string Sig() {
        string gs = ""; foreach (var g in Nt.Groups()) gs += g.Id + g.Loose + Math.Floor(g.Min) + "," + g.Chars + Nt.Status(g).State + ";"; string ps = ""; foreach (var x in Proj(S)) ps += x.S("id") + x.S("leftMin") + x.S("shareMin") + x.B("met") + x.S("done") + x.S("err") + x.S("name") + x.S("by") + x.S("kind") + x.B("noFit") + x.A("pending").Count; foreach (var x in S.Os("read")) ps += x.S("key") + Math.Floor(x.N("min")) + x.S("chars") + x.S("marks") + x.S("loose"); var ask = DayView.Ask(S); var r = ask.O("round");
        return gs + ps + Press.Sig(S) + J.Write(S.O("loose"), false) + "|" + DayView.Full + askLock + passed + S.B("fullOpen") + S.B("heldOpen") + S.B("roughOpen") + S.S("roughUntil") + S.B("rough") + S.S("breakState") + S.S("jiten") + S.S("jitenDue") + S.B("jitenMet") + Math.Ceiling(ask.N("left")) + "/" + Math.Ceiling(ask.N("all")) + r.S("n") + Math.Ceiling(r.N("left")) + r.B("pause") + r.B("last") + S.A("only").Count + J.Write(S.O("amount"), false) + J.Write(S.O("covers"), false).GetHashCode() + (S.O("grammar") == null ? "" : J.Write(S.O("grammar"), false)) + Store.S("ask") + Store.S("fitSeen") + Nt.Err + Nt.Carry().Count + Nt.Ok + S.S("check") + S.S("checkAt") + S.B("trip") + (S.Has("checkinLocal") ? "c" : "") + (int)(Talk.ToMidnight() / 5) + S.B("readathon") + S.S("failOpen") + HealthPage.Late(S).Count;
    }

    public override UIElement Build() {
        // Everything fits on one screen, down to the two buttons. When there isn't room, as with Larger text, the space around things goes
        // first, then the list under the top card scrolls by itself, and last of all everything is drawn a little smaller.
        if (S.A("read").Count > 0 && !Store.On("readOnce", false)) Store.Set("readOnce", true);
        double had = W.PageHeight; tight = had > 0 && had < Roomy; int gap = tight ? 10 : 14, top = tight ? 12 : 20, low = tight ? 16 : 28; hero = Hero(); lines = null; var main = Main(); var end = (FrameworkElement)Bottom(); var g = Ui.Rows("auto " + gap + " * " + gap + " auto", hero, null, main, null, end); g.Margin = new Thickness(46, top, 46, low); Cheers(); var sc = Ui.Scroll(g); var k = new ScaleTransform(1, 1); g.LayoutTransform = k;
        sc.SizeChanged += (s, e) => {
            double h = sc.ActualHeight, w = sc.ActualWidth; if (h < 50 || w < 200) return; if (h < Roomy != tight) { W.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Again)); return; }
            double f = 1, need = 0, tall = h - top - low; for (int i = 0; i < 3; i++) { var room = new Size(Math.Max(100, (w - 92) / f), double.PositiveInfinity); hero.Measure(room); lines.Measure(new Size(room.Width - 58, double.PositiveInfinity)); end.Measure(room); need = hero.DesiredSize.Height + Math.Max(176, Math.Min(350, lines.DesiredSize.Height + 76)) + end.DesiredSize.Height + gap * 2 + 1; double n = Math.Max(0.86, Math.Min(1, tall / need)); if (Math.Abs(n - f) < 0.003) break; f = n; }
            k.ScaleX = k.ScaleY = f; g.Height = Math.Max(tall / f - 0.5, hero.DesiredSize.Height + 176 + end.DesiredSize.Height + gap * 2);   // the margins stay outside of the scaling
        }; return sc;
    }
    const double Roomy = 700; bool tight; StackPanel lines;

    // ---- the top card: what to do ----
    FrameworkElement Hero() {
        bool open = S.B("fullOpen") && !S.B("heldOpen"), held = S.B("heldOpen"), rough = S.B("roughOpen"), ra = S.B("readathon"), full = DayView.Full, fight = false, hand = Press.On(S), never = Press.Never(S), done = Press.Of(S).B("done"); var ask = DayView.Ask(S); double left = ask.N("left"); var a = DayView.Now(S); var only = DayView.Only(S); var r = ask.O("round"); var top = new StackPanel(); var low = new StackPanel(); bossBox = new Grid();
        Action<string, string> head = (x, y) => top.Children.Add(Ui.Mixed(34, x, open || held || rough ? "green!" : "tx!", y != "" ? " " + y : "", "dim")); Action<UIElement> say = x => top.Children.Add(Ui.M(x, 0, 4)); string until = S.Has("readathonUntil") ? Dt.Fmt(S.T("readathonUntil").Value, "ddd h:mm tt") : "your next wake-up";
        if (full && only.Count > 0 && !S.A("only").Contains(a.S("key"))) a = DayView.Asks(S).Find(x => S.A("only").Contains(x.S("key"))) ?? a;   // there's nothing to pick in Full view, so it shows what opens the Gate
        if (S.S("failOpen") != "") { head(never ? "Not counting" : "Not locking", ""); say(Ui.Tx(S.S("failOpen") + ". Health, in Options, has what to try.", 17, "dim")); }
        else if (open && hand && !done) { head("Open", "until you lock it"); low.Children.Add(Ui.Tx("Tsundoku, the Unread", 19, "tx", true)); low.Children.Add(Ui.M(Ui.Tx("It’s asleep on its hoard…", 17, "dim"), 0, 4)); }
        else if (open) { head(never ? "Done" : "Open", never ? "for today" : hand ? "until you lock it again" : "for the day"); if (ending == "") ending = Ends[(int)(DateTime.Today - new DateTime(2026, 1, 1)).TotalDays % 3]; low.Children.Add(Ui.Tx(ending, 26, "tx", true)); low.Children.Add(Ui.M(Ui.Tx("Its stories are yours.", 19, "dim"), 0, 4)); }
        else if (held) {
            head("Open", "until you sleep"); string mw = Talk.MidWords(S, false); if (askLock) say(Ui.Wrap(Ui.M(Ui.Tx("Lock it until today's reading is done?", 17), 0, 2, 8), Ui.Link("Lock it", () => { askLock = false; Send("lockNow"); Again(); }, 16), Ui.Link("Never mind", () => { askLock = false; Again(); }, 16)));
            else say(Ui.Wrap(Ui.M(Ui.Tx(Dt.Weekday(DateTime.Now) + "'s reading can start whenever you like." + (mw != "" ? " " + mw : ""), 17, "dim"), 0, 2, 8), Ui.Link("Lock it now", () => { askLock = true; Again(); }, 16)));
        }
        else if (rough) { head("Open", "until " + Dt.Time(S.T("roughUntil").Value)); say(Ui.Tx("Today only asks for 15m of anything, whenever you're ready.", 17, "dim")); }
        else if (left > 0) {
            fight = true; double all = ask.N("all"), day = Math.Max(0.02, Math.Min(1, left / Math.Max(1, all))), bar = full ? day : Paused ? 0 : Math.Min(1, r.N("left") / Math.Max(0.1, r.N("size")));
            if (full) top.Children.Add(Ui.Mixed(34, Up(left), "acc!", hand ? " left until it opens" : " left today", "dim")); else if (Paused) top.Children.Add(Ui.Mixed(34, "5m done", "green!"));
            else { double n = r.B("pause") ? r.N("size") : r.N("left"); bool whole = Math.Ceiling(n - 0.02) >= Math.Ceiling(r.N("size") - 0.02); if (r.B("pause")) bar = 1; top.Children.Add(Ui.Mixed(34, (r.B("last") ? "Last " : "") + Up(n), "acc!", whole || r.B("last") ? " of " : " more of ", "dim", a.S("name"), "tx!")); }
            if (only.Count > 0 && !S.A("only").Contains(a.S("key"))) say(Ui.Tx("This still earns break time, but only " + Words.List(only) + (only.Count == 1 ? " opens" : " open") + " the Gate now.", 17, "acc"));
            if (ra) say(Ui.Tx("Readathon: breaks only, until " + until + ".", 16, "acc"));
            // Its color and its lines go by the whole day, whichever view it is.
            int bd = day > .97 ? 0 : day > .75 ? 1 : day > .5 ? 2 : day > .25 ? 3 : day > .1 ? 4 : 5; if (flav == "" || bd != band) { string was = flav; do flav = Flavor[bd][rnd.Next(Flavor[bd].Length)]; while (flav == was); band = bd; } Boss(bar, day, flav); low.Children.Add(bossBox);
        } else if (Talk.JitenNeeded(S)) { head("Jiten", !S.Has("jitenDue") ? "cards left" : S.I("jitenDue") == 1 ? "1 card left" : S.I("jitenDue") + " cards left"); say(Ui.Tx("The reading's done. Tsundoku is down.", 17, "dim")); }
        else if (ra) { head("Readathon", ""); say(Ui.Tx("Breaks only, until " + until + ".", 17, "dim")); }
        else head("Done", "for today");
        var btns = new WrapPanel { VerticalAlignment = VerticalAlignment.Center }; if (Win.HasHoshi && a.S("src") != "gsm") { var b = Ui.Solid("Open Hoshi", W.OpenHoshi, 18); b.MinHeight = 50; b.Padding = new Thickness(26, 8, 26, 9); btns.Children.Add(Ui.M(b, 0, 0, 12, 8)); }
        if (fight && !full && DayView.Asks(S).Count > 1) { var b = DayView.Swap(() => { passed = Pass; DayView.Next(S); Again(); }, 17); b.MinHeight = 50; btns.Children.Add(Ui.M(b, 0, 0, 12, 8)); }
        var row = Ui.Cols("* auto", btns, Checks()); row.MinHeight = tight ? 50 : 58; row.Margin = tight ? new Thickness(0, 6, 0, 6) : new Thickness(0, 12, 0, 10); var mid = Ui.V(top, row, low); mid.VerticalAlignment = VerticalAlignment.Center;
        var cov = tight ? DayView.Cover(S, E, a, 145, 210) : DayView.Cover(S, E, a, 166, 240);
        if (a.S("key") == DayView.Any && (full || !fight)) { cov.Height -= 34; var any = Ui.Mid("Anything you like", 16, "dim", true); any.TextWrapping = TextWrapping.NoWrap; cov = Ui.V(cov, Ui.M(any, 0, 10)); }
        var c = Ui.Card(Ui.Cols("auto 34 *", cov, null, mid), 24); c.Padding = tight ? new Thickness(28, 18, 30, 18) : new Thickness(32, 24, 32, 24); return c;
    }
    // The morning check and Jiten: two small ticks, or Jiten's count while cards are due.
    FrameworkElement Checks() {
        var h = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; Func<bool, string, string, FrameworkElement> one = (yes, s, col) => { var t = Ui.Even(Ui.Tx(s, 16, col)); t.TextWrapping = TextWrapping.NoWrap; return Ui.H(yes ? Ui.M(Ui.TickMark("green", 1.05), 0, 0, 10) : null, t); };
        if (!Press.Auto(S) && (S.S("check") != "" || S.Has("checkAt"))) { var t = S.T("checkAt"); h.Children.Add(Ui.M(one(t != null, (S.S("check") == "" ? "Morning check" : S.S("check")) + " · " + (t == null ? "not ticked" : (t.Value.Date == DateTime.Today ? "" : Dt.Fmt(t.Value, "ddd") + " ") + Dt.Time(t.Value)), "dim"), 24)); }
        if (Talk.JitenOff(S)) return h; string j = S.S("jiten"); if (j == "done") { h.Children.Add(Ui.M(one(true, "Jiten", "dim"), 24)); return h; }
        var b = new Btn(Ui.H(one(false, "Jiten", "dim"), Ui.M(Ui.Even(Ui.Tx(j == "due" ? S.S("jitenDue") + " due" : "can't check", 16, j != "due" ? "dim" : Talk.JitenNeeded(S) ? "red" : "tx", j == "due")), 8)), null, "hover", null, 8, new Thickness(8, 4, 8, 5)) { ToolTip = Ui.Tip((j == "due" ? "Before midnight, in " + Words.HmPlain(Talk.ToMidnight()) + ". " : "") + "Click to check again.") }; AutomationProperties.SetName(b, "Jiten"); b.Click += () => Send("refreshJiten"); h.Children.Add(Ui.M(b, 16)); return h;
    }

    // ---- the beast. The bar is the 5m in Gentle view, and the whole day in Full ----
    void Boss(double bar, double day, string line) {
        var b = new HpBar { Height = 20, Back = T.B("deep"), Fill = T.B(T.HpAt(day)), Part = bar }; if (shownFull == DayView.Full && shownFrac > bar + 0.002 && T.Motion) b.BeginAnimation(HpBar.PartProperty, new DoubleAnimation(shownFrac, bar, TimeSpan.FromSeconds(1.1)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); shownFrac = bar; shownFull = DayView.Full;
        bossBox.Children.Clear(); bossBox.Children.Add(Ui.V(Ui.Tx("Tsundoku, the Unread", 19, "tx", true), Ui.M(b, 0, 6, 0, 6), Ui.Tx(line, 17, "dim")));
    }
    // Coming back after reading: what you just read lands on it, once, and fades.
    void Damage() {
        if (S == null || hero == null || !W.Seen) return; string d = Dt.Day(DateTime.Now); double n = CharsToday(); var last = Store.All.O("hit"); double was = last != null && last.S("date") == d ? last.N("chars") : 0; if (last == null || last.S("date") != d || last.N("chars") != n) Store.Set("hit", new Jo().Set("date", d).Set("chars", n)); if (n - was < 1 || (last == null && was == 0)) return; flav = ""; if (bossBox == null || !T.Cheer) return; if (bossBox.Children.Count == 0) return;
        var t = new TextBlock { Text = "−" + Words.N0(n - was), FontSize = 34, FontWeight = FontWeights.Bold, Foreground = T.B("glow"), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, Margin = new Thickness(Math.Max(10, (bossBox.ActualWidth > 0 ? bossBox.ActualWidth : 700) * Math.Max(0, shownFrac) - 30), -12, 0, 0) }; var mv = new TranslateTransform(); t.RenderTransform = mv; bossBox.Children.Add(t); var box = bossBox; if (T.Motion) { Ui.Move2(mv, TranslateTransform.YProperty, 18, -26, 2.2); MorningPage.Shake(box); } var a = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(2.6) }; a.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(0))); a.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromPercent(.12))); a.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromPercent(.65))); a.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(1))); a.Completed += (s, e) => box.Children.Remove(t); t.BeginAnimation(UIElement.OpacityProperty, a); W.Burst(box, 18, 300);
    }
    // Something got done, or the gate opened, while this was on screen.
    void Cheers() {
        var now = new HashSet<string>(); foreach (var x in Proj(S)) if (x.Has("done") || (x.S("mode") != "open" && x.B("met") && x.B("today") && x.N("due") > 0)) now.Add(x.S("id")); if (S.S("jiten") == "done") now.Add("jiten"); for (int i = S.O("round").I("n"); i > 0; i--) now.Add("5m" + i); if (S.N("left") <= 0) now.Add("amount"); bool open = S.B("fullOpen") && !S.B("heldOpen"); string d = S.S("calDate"); bool firstLook = doneBefore == null || doneDay != d;
        if (!firstLook && W.Seen) { bool any = false; foreach (var x in now) if (!doneBefore.Contains(x)) any = true; if (open && !wasOpen && seenOpen && (!Press.On(S) || Press.Of(S).B("done"))) { var h = hero; W.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => { W.Grand(); Ui.FadeIn(h, 1.6); })); } else if (any) { var h = hero; W.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => W.Burst(h, 46, 460))); } } doneBefore = now; doneDay = d; wasOpen = open; seenOpen = true;
    }

    // ---- the card underneath: what's been read ----
    UIElement Main() {
        var p = new StackPanel(); var gr = S.O("grammar"); bool wait = false; topRow = null;
        var hd = Ui.Cols("auto 18 auto * auto", Ui.Even(Ui.Tx("Today", 19, "tx", true)), null, DayView.Switch(Again), null, gr == null ? null : Ui.H(wait ? null : (FrameworkElement)GramHead(gr), S.O("grammar").B("pool") ? Ui.M(Ui.Link("All grammar", () => W.Go("grammar"), 16), 10) : null));
        foreach (var late in HealthPage.Late(S)) { p.Children.Add(Note("bad", late.Name + " needs a look", late.Why, Ui.Ghost("See Health", () => W.Options("health"), 15))); break; }
        if (S.B("trip")) p.Children.Add(Note("todo", "It’s been a bit", "There's a check-in here whenever you want it, and it can open the gate for an hour.", Ui.Ghost("How are you feeling?", () => W.Go("rough"), 15)));
        var nofit = Proj(S).FindAll(x => x.B("noFit") && !Store.S("fitSeen").Contains(x.S("id") + x.S("by")));   // said once for each date
        if (nofit.Count > 0) { var names = new List<string>(); foreach (var x in nofit) names.Add(x.S("name")); bool one = nofit.Count == 1; p.Children.Add(Note("todo", one ? Dt.Short(Dt.Of(nofit[0].S("by"))) + " doesn't fit any more" : nofit.Count + " dates don't fit any more", Words.List(names) + " can change today, with no wait. " + (one ? "The card" : "The cards") + " on Projects " + (one ? "has" : "have") + " the choices.", Ui.Ghost("See Projects", () => { string s = Store.S("fitSeen"); foreach (var x in nofit) s += "|" + x.S("id") + x.S("by"); Store.Set("fitSeen", s); W.Go("projects"); }, 15))); }
        if (S.Has("checkinLocal")) p.Children.Add(Note("todo", "Weekly check-in", "Look back at last week and pick next week's plan.", Ui.Ghost("Start", () => W.Go("checkin"), 15)));
        if (DayView.Full) FullLines(p); else GentleLines(p); lines = p; var c = Ui.Card(Ui.Rows("auto auto *", hd, Ui.Rule(tight ? 7 : 10, 0), Ui.More(Ui.Scroll(p)))); c.Padding = tight ? new Thickness(28, 10, 28, 6) : new Thickness(28, 14, 28, 10); return c;
    }
    static UIElement Note(string mark, string a, string b, UIElement right) { ((FrameworkElement)right).VerticalAlignment = VerticalAlignment.Center; return Ui.M(Ui.Cols("auto * auto", Ui.Mark(mark, mark == "bad" ? "!" : ""), Ui.M(Ui.V(Ui.Tx(a, 16.5, "tx", true), Ui.Tx(b, 15, "dim")), 14, 1, 14), right), 0, 9, 0, 9); }
    UIElement topRow;   // the line under what comes first of all, so there aren't two
    void Add(StackPanel p, UIElement row) { if (p.Children.Count > 0 && p.Children[p.Children.Count - 1] != topRow) p.Children.Add(Ui.Rule()); p.Children.Add(row); }
    void Nothing(StackPanel p) {
        if (!Store.On("readOnce", false)) { Start(p); return; }
        p.Children.Add(Ui.M(Ui.Tx("What you read shows up here.", 17, "dim"), 0, 16));
    }
    // Until the first reading shows up: what counts, where it goes, and where titles are picked.
    void Start(StackPanel p) {
        var l = S.O("links"); bool h = l.O("hoshi").B("ok"), g = l.O("gsm").B("ok"); string say = h && g ? "Open a book in Hoshi, or a VN with Game Sentence Miner running, and your time shows up here." : h ? "Open a book in Hoshi, and your time shows up here." : g ? "Read a VN with Game Sentence Miner running, and your time shows up here." : "Nothing’s connected yet, so the Gate can’t see what you read.";
        p.Children.Add(Ui.M(Ui.Tx(say, 18), 0, 16, 0, 6)); if (!h && !g) p.Children.Add(Ui.M(Ui.Link("See Connections", () => W.Options("links"), 17), -4, 0)); else p.Children.Add(Ui.Wrap(Ui.M(Ui.Even(Ui.Tx("Want more structure than “read whatever”?", 17, "dim")), 0, 3, 6), Ui.Link("Set up a project", () => W.Go("projects"), 17)));
    }
    // Gentle: a line for each title read today, with a mark for every 5m finished on it. No numbers.
    void GentleLines(StackPanel p) { int n = 0; foreach (var r in S.Os("read")) { n++; Add(p, Line(r, Find(r.S("key")), r.I("marks") > 0 ? DayView.Marks(r.I("marks")) : null, "")); } if (n == 0) Nothing(p); }
    Jo Find(string key) { return Proj(S).Find(x => x.S("key") == key); }
    // Full: a line for every title on the go, in the same order as on Projects, and then whatever else was read. A bar is for a title's own share.
    void FullLines(StackPanel p) {
        if (Nt.Key && Nt.Err != "") Add(p, Ui.M(Ui.Tx(Nt.Err, 15, "red"), 0, 8)); var am = S.O("amount");
        if (am.B("offer")) Add(p, Note("yes", am.I("met") + " of the last 7 days reached " + Words.Hm(am.N("daily")) + ".", "Want to try " + Words.HmPlain(am.N("daily") + 5) + " from tomorrow? Only if it still feels light.", Ui.H(Ui.Solid("Try " + Words.HmPlain(am.N("daily") + 5), () => Send("dailyRaise"), 15), Ui.M(Ui.Ghost("Stay at " + Words.HmPlain(am.N("daily")), () => Send("dailyStay"), 15), 8))));
        var read = new List<Jo>(S.Os("read")); int n = 0; foreach (var x in Proj(S)) { n++; Add(p, Line(read.Find(y => y.S("key") == x.S("key")), x, Share(x), null)); } foreach (var r in read) if (Find(r.S("key")) == null) { n++; Add(p, Line(r, null, null, null)); } if (n == 0) Nothing(p); if (!Nt.Key) return;
        // Reading from before today that never got logged.
        string today = Dt.Day(DateTime.Now); var old = Nt.Groups().FindAll(g => !Now(g, today) && Nt.Status(g).State != "logged"); old.AddRange(Nt.LoneCarry()); if (old.Count == 0) return; p.Children.Add(Ui.Rule()); p.Children.Add(Ui.M(Ui.Lab("Not logged yet from before"), 0, 16, 0, 2)); bool first = true;
        foreach (var g in old) { var one = g; string name = Talk.Name(S, g.Key, Words.CleanTitle(g.Title)); if (!first) p.Children.Add(Ui.Rule()); first = false; p.Children.Add(Row(Small(g.Key), Ui.V(Ui.Tx(name, 18, "tx", true), Ui.Tx(g.Carry != null ? Cap(Nt.CarryFrom(g.Carry)) : "From " + Dt.Head(Dt.Of(g.Date)), 15, "dim")), Count(g.Min, g.Chars, g.Loose != ""), LogBtn(() => new Composer(W, one, null).Show()))); }
    }
    static string Cap(string s) { return s == "" ? s : char.ToUpperInvariant(s[0]) + s.Substring(1); }
    static bool Now(RGroup g, string today) { return g.Date == today || (g.Last != null && g.Last.T("end") != null && Dt.Day(g.Last.T("end").Value) == today); }
    static string Count(double min, double chars, bool loose) { return Words.Hm(min) + (loose || chars <= 0 ? "" : " · " + Words.S(chars, "character", "characters")); }
    UIElement Share(Jo x) {
        if (x.Has("done") || x.S("mode") == "open") return null; string goal = Talk.Goal(x); double all = x.N("shareMin"), got = Math.Max(0, all - x.N("leftMin")); if (x.B("failed") || x.B("stuck") || !x.B("today")) return Ui.Tx("Can't see how far it's got" + (x.S("kind") == "firm" ? ", so it isn't holding the Gate." : "."), 15.5, "dim");
        if (S.B("rough")) return Ui.Tx("Off for today · " + goal, 15.5, "dim"); if (all <= 0) return Ui.Tx((x.N("kept") >= 1 ? "You read ahead, so nothing's due today · " : "Nothing due today · ") + goal, 15.5, "dim"); var bar = Ui.Bar(10, "deep", x.B("met") ? 1 : got / all, x.B("met") ? "green" : "acc"); bar.Width = 330; bar.VerticalAlignment = VerticalAlignment.Center; return Ui.M(Ui.Wrap(Ui.M(bar, 0, 5, 14, 4), Ui.Even(Ui.Tx(Words.Hm(x.B("met") ? all : got) + " of " + Words.Hm(all) + (x.I("mins") <= 0 ? ", " + goal : goal.Contains(" · ") ? goal.Substring(goal.IndexOf(" · ")) : ""), 15.5, "dim"))), 0, 2);
    }
    // One line for a title: its cover, its name, what goes under it, how much was read (null works it out), and its log.
    UIElement Line(Jo r, Jo x, UIElement under, string count) {
        string key = r != null ? r.S("key") : x.S("key"); var nm = Ui.Even(Ui.Tx(x != null ? x.S("name") : r.S("name"), 18, "tx", true)); var mid = Ui.V(r != null && r.S("loose") != "" ? (UIElement)Ui.Wrap(Ui.M(nm, 0, 0, 16), Ui.Even(Ui.Loose(14))) : nm, under == null ? null : Ui.M(under, 0, 3)); if (x != null && x.Has("done")) mid.Children.Add(Ui.Tx("Finished", 15.5, "green", true));
        if (count == null) count = r == null ? (x.Has("done") ? "" : "Not read today") : r.N("min") < 1 ? "Less than 1m" : Count(r.N("min"), r.N("chars"), r.S("loose") != ""); return Row(Small(key), mid, count, r == null ? null : Log(key));
    }
    // A line's cover, or the frame that stands for "anything you like" when it goes by no title.
    FrameworkElement Small(string key) { return Sess.Titled(key) ? Ui.Cover(DayView.CoverOf(S, E, key), "", 39, 56) : DayView.Cover(S, E, new Jo().Set("key", DayView.Any), 39, 56); }
    static UIElement Row(FrameworkElement cover, FrameworkElement mid, string count, FrameworkElement log) { cover.VerticalAlignment = VerticalAlignment.Center; mid.VerticalAlignment = VerticalAlignment.Center; var c = Ui.Even(Ui.Tx(count, 16.5, "dim")); c.TextWrapping = TextWrapping.NoWrap; var g = Ui.Cols("39 18 * auto auto", cover, null, mid, count == "" ? null : Ui.M(c, 18), log == null ? null : Ui.M(log, 18)); g.MinHeight = 64; g.Margin = new Thickness(0, 4, 0, 4); return g; }
    static Btn LogBtn(Action a) { var b = new Btn(Ui.Mid("Log", 16, "tx", true), null, "hover", "acc", 10, new Thickness(18, 8, 18, 9)) { MinWidth = 76, VerticalAlignment = VerticalAlignment.Center }; b.Click += a; return b; }
    // A title read two ways, by eye and with audio, is two logs, one after the other.
    FrameworkElement Log(string key) {
        if (!Nt.Key) return null; string today = Dt.Day(DateTime.Now); var gs = Nt.Groups().FindAll(g => g.Key == key && Now(g, today)); if (gs.Count == 0) return null; var left = gs.FindAll(g => Nt.Status(g).State != "logged"); if (left.Count > 0) return LogBtn(() => LogNext(left));
        var b = new Btn(Ui.Mid("Logged ✓", 16, "green", true), null, "hover", null, 10, new Thickness(12, 8, 12, 9)) { VerticalAlignment = VerticalAlignment.Center }; b.Click += () => new Logged(W, gs).Show(); return b;
    }
    void LogNext(List<RGroup> q) { if (q.Count == 0) { Again(); return; } var g = q[0]; q.RemoveAt(0); new Composer(W, g, more => { if (more) LogNext(q); }).Show(); }

    // ---- the week's grammar ----
    UIElement GramHead(Jo g) {
        var pts = new List<string>(); foreach (var x in g.Os("points")) pts.Add(x.S("name")); bool ask = g.B("pool") && (pts.Count == 0 || !g.B("fresh")); var t = Ui.Mixed(17, "Grammar  ", "acc", pts.Count > 0 ? string.Join(" · ", pts.ToArray()) : "Pick a point", "tx!", ask && pts.Count > 0 ? "  · new week" : g.B("lines") ? "  · lines ready" : "", "acc"); t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.MaxWidth = 560; t.LineHeight = double.NaN; var b = new Btn(Ui.H(t, Ui.Arrow(false)), null, "hover", null, 8, new Thickness(8, 2, 8, 3)); System.Windows.Automation.AutomationProperties.SetName(b, "Grammar"); b.Click += () => { if (pts.Count == 0 && !g.B("reviews")) new GramPicker(W).Show(); else new GramCard(W).Show(); }; return b;
    }

    // ---- the two buttons, with the bank on the first ----
    UIElement Bottom() {
        bool open = S.B("fullOpen") || S.B("roughOpen"); int tall = tight ? 50 : 56; var end = Ui.Ghost("End the day", () => W.Go("bed"), 19); end.MinHeight = tall; brkA = count = null; if (Press.Never(S)) return new Grid(); bool hand = Press.On(S); if (hand && open) return S.S("failOpen") != "" ? new Grid() : (UIElement)Button(tall); if (open) return end; string br = S.S("breakState"); bool can = br != "none" || (!Talk.JitenNeeded(S) && S.N("bankSec") >= 30); string ink = br == "none" ? "tx" : "ink"; brkA = Ui.Mid("", 19, ink, true); brkB = Ui.Mid("", 18, br == "none" ? "dim" : "ink", false); var lab = Ui.H(brkA, brkB); lab.HorizontalAlignment = HorizontalAlignment.Center;
        breakBtn = br == "none" ? new Btn(lab, "well", "hover", "acc", 12, new Thickness(18, 9, 18, 10)) : new Btn(lab, "acc", "glow", "acc", 12, new Thickness(18, 9, 18, 10)); breakBtn.Click += Break; AutomationProperties.SetName(breakBtn, br == "running" ? "Back to reading" : br == "starting" ? "Never mind" : "Take a break"); breakBtn.MinHeight = tall; breakBtn.Enabled = can; if (!can) breakBtn.Opacity = 0.75; if (hand) return breakBtn; return Ui.Cols("* 14 *", breakBtn, null, end);
    }
    // "Only when I press the button": it has the bottom of the page to itself, and it's where breaks are once it's shut.
    Btn Button(int tall) {
        var p = Press.Of(S); bool going = p.Has("in"); string ink = going ? "ink" : "tx"; var a = Ui.Mid(going ? "Leave it open" : "Lock the Gate", 19, ink, true); var b = Ui.Mid(going ? "" : "until I’ve read for " + Words.HmPlain(p.N("need")) + (p.B("jiten") ? ", and done my Jiten reviews" : ""), 18.5, ink, false); b.Margin = new Thickness(going ? 14 : 8, b.Margin.Top, 0, b.Margin.Bottom); if (going) count = b;
        var lab = Ui.H(a, b); lab.HorizontalAlignment = HorizontalAlignment.Center; var btn = new Btn(lab, going ? "acc" : "well", going ? "glow" : "hover", "acc", 12, new Thickness(18, 9, 18, 10)) { MinHeight = tall }; AutomationProperties.SetName(btn, a.Text);
        btn.Click += () => { if ((DateTime.Now - breakAt).TotalSeconds < 1) return; breakAt = DateTime.Now; if (going) Send("pressBack"); else if (p.B("first") || Press.Nothing(S)) Press.Ask(W); else Send("press"); }; return btn;
    }
    void Break() { if ((DateTime.Now - breakAt).TotalSeconds < 2) return; breakAt = DateTime.Now; Send(S.S("breakState") == "none" ? "breakStart" : "breakStop"); }
    static string Clock(double s) { int n = (int)Math.Max(0, Math.Floor(s)); return n >= 3600 ? n / 3600 + ":" + (n / 60 % 60).ToString("00") + ":" + (n % 60).ToString("00") : n / 60 + ":" + (n % 60).ToString("00"); }
    public override void Live() {
        if (S != null && count != null) { double l = Press.Of(S).N("in") - (DateTime.Now - (S.T("updated") ?? DateTime.Now)).TotalSeconds; string w = l > 0.4 ? "Locks in " + Math.Ceiling(l) + "s" : "Locking it now…"; if (count.Text != w) count.Text = w; }
        if (brkA == null || S == null) return; if (stateOf != S.S("updated")) { stateOf = S.S("updated"); stateAt = S.T("updated") ?? DateTime.Now; } double since = (DateTime.Now - stateAt).TotalSeconds; string br = S.S("breakState"), a, b; double r = S.N("earnRate"), bank = S.N("bankSec");
        if (br == "running") { a = "Back to reading"; b = Clock(bank - since) + " left"; } else if (br == "starting") { double l = S.N("breakStartsInSec") - since; a = "Never mind"; b = l > 0 ? "Opens in " + Clock(l) : "Unlocking now…"; }
        else if (Talk.JitenNeeded(S)) { a = "Breaks open once Jiten is at 0"; b = bank >= 30 ? Words.HmPlain(bank / 60) : ""; } else { a = "Take a break"; b = bank >= 30 ? (bank < 60 ? Clock(bank) : Words.HmPlain(bank / 60)) : Talk.EarnsShort(r); }
        if (brkA.Text != a) brkA.Text = a; if (brkB.Text != b) { brkB.Text = b; brkB.Margin = new Thickness(b == "" ? 0 : 14, brkB.Margin.Top, 0, brkB.Margin.Bottom); }
    }
}
