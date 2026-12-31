// Reading Gate: "Only when I press the button". Nothing's locked until it's pressed, on Today. Then the amount has to be read, counting from
// the press, and it opens again. Going to bed ends it, too, so a morning always starts open. The other way, "Every day", is in Engine.cs.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

public partial class Engine {
    // TakeBack: seconds to take a press back. BedHours: how long without a sign of anyone means they've gone to bed. TryDays: how long "Every day" can be undone right away.
    public const int TakeBack = 10, BedHours = 4, TryDays = 7;
    bool Hand { get { return Set.S("when") == "hand"; } }
    // "Never" only counts: nothing's ever shut, so there are no breaks to earn, no Firm shares, and no Readathons. Everything else is the same.
    bool Never { get { return Set.S("when") == "never"; } } bool Auto { get { return Hand || Never; } }   // days that begin by themselves, with no "Start the day" and no "End the day"
    static int Strict(object when) { string s = J.Str(when); return s == "never" ? 0 : s == "hand" ? 1 : 2; }
    // Whether something easier waits for 7 days. If it doesn't, all it waits for is the Gate to open, and "at" is empty.
    bool Waits { get { return Set.B("waits") && !Never; } }
    string Later { get { return Waits ? Dt.Iso(now.AddDays(WaitDays)) : ""; } } bool Due(string at) { if (!Waits) return CanFree; var a = Dt.Parse(at); return a != null && a <= now; }
    static string LaterWords(string at) { var d = Dt.Parse(at); return d == null ? "once the Gate's open" : d.Value.ToString("yyyy-MM-dd HH:mm"); }
    // What's waiting for the Gate to open gets its 7 days from now, once they're asked for.
    void WaitsOn() { foreach (Jo x in Set.A("pending")) if (x.S("at") == "") x["at"] = Later; foreach (var p in Projects) foreach (var x in p.Pend) if (x.At == "") { x.At = Later; projDirty = true; } }
    bool Trying { get { return Dt.IsDay(Set.S("whenSince")) && Dt.Between(Set.S("whenSince"), calToday) < TryDays; } }
    bool justShut;

    // What a press is made of. It's kept with the rest of today (gate-today.json), and a new gate-day doesn't end it.
    static object PressJo(TodayInfo f) { return f.PressAsked == null && f.PressAt == null && f.PressDone == null ? null : new Jo().Set("asked", Dt.IsoOr(f.PressAsked)).Set("at", Dt.IsoOr(f.PressAt)).Set("done", Dt.IsoOr(f.PressDone)).Set("need", f.PressNeed).Set("high", Math.Round(f.PressHigh, 2)).Set("spent", Math.Round(f.PressSpent, 1)).Set("jiten", f.PressJiten).Set("firm", f.PressFirm); }
    static TodayInfo PressFrom(TodayInfo o, Jo j) { if (j == null) return o; o.PressAsked = j.T("asked"); o.PressAt = j.T("at"); o.PressDone = j.T("done"); o.PressNeed = Math.Max(Floor, j.I("need")); o.PressHigh = Math.Max(0, j.N("high")); o.PressSpent = j.N("spent"); o.PressJiten = j.B("jiten"); o.PressFirm = j.A("firm"); return o; }
    static void PressOn(TodayInfo to, TodayInfo f) { if (f.PressAsked == null && f.PressAt == null) return; to.PressAsked = f.PressAsked; to.PressAt = f.PressAt; to.PressNeed = f.PressNeed; to.PressHigh = f.PressHigh; to.PressSpent = to.SpentSec + f.PressSpent - f.SpentSec; to.PressJiten = f.PressJiten; to.PressFirm = f.PressFirm; }
    void PressOff() { t.PressAsked = t.PressAt = null; t.PressNeed = 0; t.PressHigh = 0; t.PressSpent = 0; t.PressJiten = false; t.PressFirm = new List<object>(); }

    // ---- the button ----
    void PressDo(Jo c) {
        if (c.S("cmd") == "pressBack") { if (t.PressAsked != null) { t.PressAsked = null; Gate.Log("the button: taken back"); } return; }
        if (!Hand || Welcoming || raOn || failOpen != "" || t.PressAsked != null || t.PressAt != null) return;
        if (c.B("now") && !Set.B("pressed")) ShutIt(); else { t.PressAsked = now; Gate.Log("the button was pressed"); }   // the first time, what it does was read and agreed to just now
    }
    void ShutIt() {
        t.PressAsked = null; t.PressDone = null; t.PressAt = now; t.PressNeed = Daily; t.PressHigh = 0; t.PressSpent = t.SpentSec; t.PressJiten = !DayJiten(jitNow); t.EarnRate = Set.N("earnRate"); t.PressFirm = FirmNow(); justShut = true;
        if (!Set.B("pressed")) { Set["pressed"] = true; SaveSettings(); }
    }
    // The Firm shares still to go, as they are right now. They're part of the promise, so what midnight or a change to a title does later doesn't touch it.
    List<object> FirmNow() { var l = new List<object>(); foreach (var p in Active()) { if (!p.Firm || p.Mode == "open" || p.Done != "") continue; double m = ShareLeft(p); if (m > 0.02) l.Add(new Jo().Set("key", p.Key).Set("min", Math.Round(m, 2)).Set("got", 0.0)); } return l; }
    // Returns whether anything changed: the 10 seconds are up, or it was shut just now.
    bool PressTick() {
        if (t.PressAsked != null && (failOpen != "" || raOn)) t.PressAsked = null; if (t.PressAsked != null && (now - t.PressAsked.Value).TotalSeconds >= TakeBack) ShutIt();
        if (t.PressAt != null && t.PressJiten && DayJiten(jitNow)) t.PressJiten = false; bool was = justShut; justShut = false; return was;
    }
    // Minutes read since the press. Like the day's, it never goes down.
    double SincePress() { if (t.PressAt == null) return 0; t.PressHigh = Math.Max(t.PressHigh, Reading.Min(hoshiAll, t.PressAt.Value) + Reading.Min(vnAll, t.PressAt.Value)); return t.PressHigh; }
    // Which Firm shares hold it: the ones that were left when the button was pressed, by minutes read since. A title that's finished, or gone, is let go.
    void PressFirms() {
        projMet = true; projFallback = false; firmLeft = firmAll = 0; projLeft.Clear(); firmDue.Clear(); if (t.PressAt == null) return; bool sameDay = Dt.Day(t.PressAt.Value) == calToday;
        foreach (var o in t.PressFirm) {
            var f = o as Jo; var p = f == null ? null : Active().Find(x => x.Key == f.S("key") && x.Done == ""); if (p == null) continue; double min = f.N("min"), got = Math.Max(f.N("got"), Reading.Min((p.IsBook ? hoshiAll : vnAll).FindAll(s => s.Key == p.Key && !s.Loose), t.PressAt.Value)); f["got"] = Math.Round(got, 2);
            double left = Math.Min(Rest(p), Math.Max(0, min - got)); if (sameDay && p.Snap != null && p.Snap.Day == calToday && p.Pos != null && ShareLeft(p) <= 0) left = 0; firmAll += min; if (left <= 0.02) continue; firmLeft += left; projMet = false; firmDue.Add(p.Key); projLeft.Add(Words.HmPlain(Math.Ceiling(left)) + " on " + p.Name);
        }
    }
    void PressMet() { PressOff(); t.PressDone = now; if (t.OpenDate != calToday) { t.OpenDate = calToday; t.OpenAt = now; achieveAt = DateTime.MinValue; } }

    // ---- going to bed, and the next morning ----
    void InBed() {
        if (t.PressAt != null || t.PressAsked != null) { Gate.Log("the button's press is over: no sign of anyone since " + day.Last.ToString("yyyy-MM-dd HH:mm")); PressOff(); SaveToday(); } if (t.PressDone != null) { t.PressDone = null; SaveToday(); }
        var ra = Gate.ReadJo(RaFile); if (ra != null && ra.T("until") == null && ra.S("dayId") == dayId) { Gate.Write(RaFile, J.Write(new Jo().Set("until", Dt.Iso(now)).Set("dayId", dayId))); Gate.Log("the Readathon ends: it was on until the next wake-up"); }
    }
    // There's no "Start the day" here, so days begin by themselves. This doesn't start with "new gate-day", because the reports would take it for a wake-up.
    void NextDay(DateTime at) { Gate.Log("a new day starts by itself (last active " + day.Last.ToString("yyyy-MM-dd HH:mm") + ")"); day.CountFrom = day.ClosedAt ?? day.Last; day.Start = at; day.ClosedAt = null; day.ClosedBy = ""; SaveDay(day); fresh = true; reportsAt = DateTime.MinValue; }

    // What the window needs to know. need: what pressing it would ask for right now, or what it's asking for already.
    Jo PressState() {
        if (!Hand) return null; bool on = t.PressAt != null; double need = t.PressNeed; var firm = new List<object>(); if (!on) { double all = 0; foreach (Jo f in FirmNow()) { all += f.N("min"); var p = FindKey(f.S("key")); firm.Add(new Jo().Set("name", p == null ? "" : p.Name).Set("min", Math.Ceiling(f.N("min") - 0.001))); } need = Math.Max(Daily, Math.Ceiling(all - 0.001)); }
        return new Jo().Set("on", on).Set("in", t.PressAsked == null ? null : (object)Math.Max(0, Math.Ceiling(TakeBack - (now - t.PressAsked.Value).TotalSeconds))).Set("done", t.PressDone != null).Set("first", !Set.B("pressed")).Set("need", need).Set("firm", firm).Set("jiten", !on && !DayJiten(jitNow));
    }
    Project FindKey(string key) { foreach (var p in Active()) if (p.Key == key) return p; return null; }
}

// ================= in the window =================
public static class Press {
    public static bool On(Jo s) { return s.B("hand"); } public static bool Never(Jo s) { return s.B("never"); } public static bool Auto(Jo s) { return On(s) || Never(s); } public static Jo Of(Jo s) { return s.O("press") ?? new Jo(); }
    // When something easier happens: "right away", "once the Gate’s open", or the day it is a week from now.
    public static bool Waits(Jo s) { return s.O("settings").B("waits"); } public static string Later(Jo s) { return Waits(s) ? Day(Dt.Iso(DateTime.Now.AddDays(Engine.WaitDays))) : s.B("free") ? "right away" : "once the Gate’s open"; }
    public static string Day(string iso) { var d = Dt.Parse(iso); return d == null ? "once the Gate’s open" : Dt.Fmt(d.Value, "ddd, MMM d") + " at " + Dt.Time(d.Value); }
    public static string First(Jo s) { return On(s) ? "wait until the Gate’s open" : "finish the day’s reading first"; } public static string Once(Jo s) { return On(s) ? "once the Gate’s open" : "once the day’s reading is done"; }   // when something that's locked can be changed
    public static string Sig(Jo s) { var p = Of(s); return On(s) + "" + Never(s) + p.B("on") + p.Has("in") + p.B("done") + p.B("first") + p.S("need") + p.B("jiten") + Nothing(s); }
    // Nothing would stay shut: no programs, and no block. When Cold Turkey couldn't say what it has, the Gate doesn't know, so it doesn't claim to.
    public static bool NoBlock(Jo s) { var ct = s.O("links").O("ct"); return !ct.B("ok") || Turkey.Gone(ct.S("block")); } public static bool Nothing(Jo s) { return NoBlock(s) && s.O("settings").A("programs").Count == 0; }

    // ---- what's about to happen, a line at a time. Every one has to be true for whoever's reading it ----
    public static UIElement Point(string s) { return Ui.M(Ui.Cols("auto *", new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = T.B("acc"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(3, 6.5, 0, 0) }, Ui.M(Ui.Tx(s, 17), 14)), 0, 8); }
    public static List<string> Shuts(Jo s) {
        var l = new List<string>(); var ct = s.O("links").O("ct"); if (ct.B("ok") && !NoBlock(s)) l.Add(Turkey.State == "ok" || Turkey.State == "" ? "Your websites lock right away." : "The websites in Cold Turkey’s “" + ct.S("block") + "” block lock right away, if it has one by that name.");
        if (s.O("settings").A("programs").Count > 0) l.Add("Any program on your list that’s open closes after " + Words.HmPlain(Shut.Already / 60) + ", so save your work first."); return l;
    }
    // The first press ever. After that, the button gives 10 seconds to take it back instead.
    public static void Ask(Win w) {
        var s = w.S; var p = Of(s); string need = Words.HmPlain(p.N("need")); if (Nothing(s)) { Empty(w); return; }
        var c = Ui.V(Ui.Tx("Lock the Gate until you’ve read for " + need + "?", 27, "tx", true)); foreach (var x in Shuts(s)) c.Children.Add(Point(x));
        c.Children.Add(Point("It all opens once you’ve read for " + need + ", starting from now" + (p.B("jiten") ? ", and your Jiten reviews are done." : "."))); var firm = new List<string>(); foreach (var f in p.Os("firm")) firm.Add(Words.HmPlain(f.N("min")) + " of " + f.S("name")); if (firm.Count > 0) c.Children.Add(Point("That has to include " + Words.List(firm) + ", because " + (firm.Count == 1 ? "it’s" : "they’re") + " Firm."));
        c.Children.Add(Point("Once it’s locked, there’s no taking it back.")); c.Children.Add(Point("If you go to bed before you’ve read enough, it’s open again in the morning."));
        c.Children.Add(Point("If something urgent comes up, the way out is in Options, under Upkeep."));
        var yes = Ui.Solid("Lock the Gate", () => { w.E.Send(new Jo().Set("cmd", "press").Set("now", true)); w.Shut(); }, 18.5); yes.MinHeight = 52; var no = Ui.Ghost("Leave it open", w.Shut, 18.5); no.MinHeight = 52;
        c.Children.Add(Ui.M(Ui.Cols("2* 10 *", yes, null, no), 0, 24)); c.Children.Add(Ui.M(Ui.Tx("This only comes up the first time. After that, you get " + Engine.TakeBack + "s to take it back.", 15.5, "dim"), 0, 14)); w.Panel(Ui.Scroll(c), 800, null, true);
    }
    static void Empty(Win w) {
        var c = Ui.V(Ui.Tx("There’s nothing to lock yet", 27, "tx", true), Ui.M(Ui.Tx("Pick a program, or one of Cold Turkey’s blocks, and the button locks it.", 17, "dim"), 0, 10)); Func<string, string, Btn> b = (name, at) => { var x = Ui.Ghost(name, () => { w.Shut(); w.Options(at); }, 18); x.MinHeight = 52; return x; };
        c.Children.Add(Ui.M(Ui.Cols("* 10 * 10 *", b("Choose programs", "programs"), null, b("Set up Cold Turkey", "links"), null, Ui.Ghost("Not now", w.Shut, 18)), 0, 24)); w.Panel(c, 800, null, true);
    }

    // ---- the choice itself, on the welcome screens ----
    public static UIElement Choice(string name, bool on, Action pick, params string[] says) {
        var v = Ui.V(Ui.Tx(name, 19, "tx", true)); foreach (var x in says) v.Children.Add(Ui.M(Ui.Tx(x, 16.5, "dim"), 0, 5)); var ring = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(2.2), BorderBrush = T.B(on ? "acc" : "edge"), VerticalAlignment = VerticalAlignment.Top, Child = on ? new Ellipse { Width = 13, Height = 13, Fill = T.B("acc"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } : null };
        var b = new Btn(Ui.Cols("auto *", ring, Ui.M(v, 18)), "glass", "hover", on ? "acc" : "edge", 18, new Thickness(24, 19, 24, 21)); AutomationProperties.SetName(b, name + (on ? ", chosen" : "")); b.Click += pick; return b;
    }
}
