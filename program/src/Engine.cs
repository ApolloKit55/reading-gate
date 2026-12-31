// Reading Gate: the engine. It watches the reading and holds the block in Cold Turkey until the day's reading is done.
//   The day asks for one amount of reading, and any reading counts. A title with a Firm date has a share of it that has to be
//   read, too. If those shares come to more than the amount, the day is that much. Jiten comes on top.
//   With "Only when I press the button", nothing is locked until it's pressed. That part is in Button.cs.
//   Along the way, every 2 minutes of reading earns 1 minute of break, once Jiten is at 0.
// Locks are short and renewed, so if this stops for any reason, the block opens by itself (it fails open).
// A gate-day runs from "Start the day" to "End the day"; shares go by the calendar date, midnight to midnight.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

public class DayInfo { public DateTime Start, CountFrom, Last; public DateTime? ClosedAt; public string ClosedBy = ""; }
public class TodayInfo {
    public string DayId = "", CarryFor = "", TargetFor = "", DateFor = "", OpenDate = "", LockFor = "", JitenFor = "", RoughFor = "", RestFor = "", Stay = ""; public int Target, Carry, Breaks; public bool TargetSet, BreakWarned, JitenDone;
    public double DateHigh, ReadHigh, SpentSec, EarnRate = 0.5; public DateTime? BreakAsked, BreakStart, CheckAt, RoughUntil, OpenAt;
    public DateTime? PressAsked, PressAt, PressDone; public int PressNeed; public double PressHigh, PressSpent; public bool PressJiten; public List<object> PressFirm = new List<object>();   // the button (Button.cs)
    public string WaysFor = ""; public List<Leg> Ways = new List<Leg>(); public double OpenMin;   // each book's way to its stop, for the date (Stops.cs), and the minutes that were read when the day opened
}

public partial class Engine {
    // ---- fixed numbers ----
    const int LockMinutes = 2, RenewSeconds = 45, TickSec = 5, JitenEvery = 120, WakeIdleHours = 6, CrashHoldMinutes = 30, MinDayHours = 14, MaxDayHours = 36, BedGapHours = 2;
    const double MaxTickCharge = 20, FailOpenAfter = 10; public const int WaitDays = 7, Floor = 15, AmountStep = 5, Round = 5;

    // ---- what everything else reads ----
    public volatile Jo State; public event Action Changed; public Action<string, string> Notify; public Action WakeScreen;
    readonly ConcurrentQueue<Jo> queue = new ConcurrentQueue<Jo>(); readonly AutoResetEvent bell = new AutoResetEvent(false); volatile bool stop;
    public void Send(Jo cmd) { queue.Enqueue(cmd); bell.Set(); }
    public void Look() { bell.Set(); }
    public volatile bool WindowOpen; public Action<bool> Leaving;   // Leaving: the week is up, and the Gate removes itself. Whether its data goes, too
    public bool Fresh { get { return Dt.IsDay(Set.S("since")) && Dt.Between(Set.S("since"), calToday) <= 1; } }   // new on this computer, so there's nothing yet that a back-up could undo

    public Hoshi hoshi; public Gsm gsm; readonly Shut shut; public Jo Set; string ct = UsualCt, library = "";
    DateTime now = DateTime.Now, startedAt = DateTime.Now; string calToday, dayId; DayInfo day; TodayInfo t; bool fresh = true, listsOk;
    List<Sess> hoshiAll = new List<Sess>(), vnAll = new List<Sess>(), vnMonth = new List<Sess>(); public Dictionary<string, double> DayMin = new Dictionary<string, double>(); string dayMinFor = "";
    DateTime firstReportWeek;

    public Engine() {
        now = DateTime.Now; calToday = Dt.Day(now); shut = new Shut { Say = Say }; FindApps(); bool first = Newcomer();
        LoadSettings();
        if (first) Set["when"] = "hand";   // the milder one, until they pick
        if (first) { Set["welcome"] = true; if (!Gate.Dry) SaveSettings(); } LoadProjects();
        hoshi.AudioSince = Dt.Parse(Set.S("audioSince")) ?? Dt.Of(Set.S("since")); firstReportWeek = Dt.Wed(Dt.Parse(Set.S("reportsSince")) ?? Dt.Of(Set.S("since")));
        day = LoadDay(); dayId = IdOf(day.Start); t = LoadToday(dayId); var ls = Gate.ReadJo(Gate.D("gate-state.json")); wasLocked = ls != null && ls.B("locked");
    }

    // ================= settings =================
    // Stricter changes happen at once. Easier ones wait a week and can be called off until then. The daily
    // amount is its own thing: up or down, it starts tomorrow (see "the daily amount" below).
    string SetFile { get { return Gate.D("settings.json"); } }
    void LoadSettings() {
        var d = new Jo().Set("floor", Floor).Set("daily", 0).Set("dailySince", "").Set("dailyNext", null).Set("offerNo", "").Set("tripFrom", "").Set("earnRate", 0.5).Set("jiten", true).Set("ntCheckAt", "").Set("check", "").Set("since", Dt.Day(now)).Set("checkin", "own").Set("pending", new List<object>()).Set("wakeTarget", Floor).Set("programs", new List<object>()).Set("when", "day").Set("whenSince", "").Set("waits", false);
        bool asks = false;   // whether the weekly check-in and the one for a rough patch ever come up. Nobody gets either without asking for it
        d["weekly"] = asks; d["patch"] = asks; d["weeklyDay"] = 3;   // Wednesday (Sunday is 0)
        d["boss"] =   // what can wound the Tsundoku: any of "book", "audio", and "vn"
            "book,audio,vn"
            ;
        d["bossGoal"] =   // how much it takes: "chars:", "hours:", or "books:", and a number
            "chars:500000"
            ;
        bool had = File.Exists(SetFile); var j = Gate.Load(SetFile); if (j != null) foreach (var kv in j) d[kv.Key] = kv.Value; else if (had) Gate.Log("settings file unreadable, using the defaults");
        if (j != null && !j.ContainsKey("ntCheckAt")) d["ntCheckAt"] = "23:30";   // on by default before v46; a new install starts with it off
        d["earnRate"] = Math.Min(1, Math.Max(0, d.N("earnRate"))); if (d.S("ntCheckAt") != "" && !IsTime(d.S("ntCheckAt"))) d["ntCheckAt"] = "23:30"; d["check"] = Words.OneLine(d.S("check"), 40); if (!Dt.IsDay(d.S("since"))) d["since"] = Dt.Day(now);
        if (d.S("when") != "hand" && d.S("when") != "never") d["when"] = "day"; d["floor"] = Floor; if (d.I("weeklyDay") < 0 || d.I("weeklyDay") > 6) d["weeklyDay"] = 3; if (Wounds(d.S("boss")) != "") d["boss"] = Wounds(d.S("boss")); else d["boss"] = "book"; if (Battle.Unit(d.S("bossGoal")) == "") d["bossGoal"] = "chars:2000000"; if (!(d.G("pending") is List<object>)) d["pending"] = new List<object>(); if (!(d.G("programs") is List<object>)) d["programs"] = new List<object>(); Set = d; Project.Soft = Never; shut.Set(Set.Os("programs"));
    }
    public static string Wounds(string s) { var l = new List<string>(); foreach (var k in new[] { "book", "audio", "vn" }) if (Array.IndexOf((s ?? "").Split(','), k) >= 0) l.Add(k); return string.Join(",", l.ToArray()); }
    static bool IsTime(string s) { return Regex.IsMatch(s, @"^([01]\d|2[0-3]):[0-5]\d$"); }
    void SaveSettings() { Gate.Write(SetFile, J.Write(Set)); }
    Jo PendOf(string key) { foreach (var p in Set.Os("pending")) if (p.S("key") == key) return p; return null; }
    public static bool Easier(string key, object a, object b) {
        if (key == "earnRate") return J.Num(a) > J.Num(b); if (key == "jiten") return J.Num(b) != 0 && J.Num(a) == 0; if (key == "when") return Strict(a) < Strict(b); if (key == "waits") return J.Num(b) != 0 && J.Num(a) == 0; if (key == "check") return J.Str(b) != "" && J.Str(a) == ""; return false;
    }
    void SetSetting(string key, object v) {
        if (key == "earnRate") { v = Math.Round(J.Num(v), 4); if (J.Num(v) < 0 || J.Num(v) > 1) return; } else if (key == "jiten" || key == "weekly" || key == "patch") v = J.Num(v) != 0; else if (key == "weeklyDay") { v = Math.Round(J.Num(v)); if (J.Num(v) < 0 || J.Num(v) > 6) return; } else if (key == "ntCheckAt") { if (J.Str(v) != "" && !IsTime(J.Str(v))) return; }   // "" is off
        else if (key == "when") { v = J.Str(v) == "hand" || J.Str(v) == "never" ? v : "day"; if (t.PressAt != null || t.PressAsked != null) return; if (Auto && J.Str(v) == "day") Set["whenSince"] = calToday; }   // not while it's shut, or it would be a way out
        else if (key == "waits") v = J.Num(v) != 0;
        else if (key == "check") v = Words.OneLine(J.Str(v), 40); else if (key == "boss") { v = Wounds(J.Str(v)); if (J.Str(v) == "" || Battle.Past(BossDone, J.Str(v), Set.S("bossGoal"))) return; achieveAt = DateTime.MinValue; } else if (key == "bossGoal") { v = J.Str(v); if (Battle.Unit(J.Str(v)) == "" || Battle.Past(BossDone, Set.S("boss"), J.Str(v))) return; achieveAt = DateTime.MinValue; } else return;
        if (key == "patch" && J.Num(v) != 0 && !Set.B("patch")) Set["tripFrom"] = calToday;   // it counts from the day it's turned on, so turning it on is never a way in
        var old = PendOf(key); var pend = Set.A("pending"); if (old != null) pend.Remove(old);
        if (Easier(key, v, Set.G(key)) && !Welcoming && !(key == "when" && Trying) && (Waits || !CanFree)) {
            string at = Later; if (at != "" && old != null && old.S("at") != "" && !Easier(key, v, old.G("value"))) at = old.S("at");   // backing off part of a waiting change keeps its date
            pend.Add(new Jo().Set("key", key).Set("value", v).Set("at", at)); Gate.Log("setting: " + key + " to " + J.Str(v) + " asked for; it takes effect " + LaterWords(at));
        } else { Set[key] = v; Gate.Log(old != null ? "setting: " + key + " stays " + J.Str(v) + " (the waiting change is off)" : "setting: " + key + " is now " + (J.Str(v) == "" ? "off" : J.Str(v))); }
        Set["pending"] = pend; Project.Soft = Never;
        if (key == "waits" && Waits) { WaitsOn(); SaveProjects(); }
        SaveSettings();
    }
    void DuePending() {
        var pend = Set.A("pending"); var due = pend.FindAll(x => Due(((Jo)x).S("at"))); if (due.Count == 0) return; string why = Waits ? " (asked for a week ago)" : " (it was waiting for the Gate to open)";
        foreach (Jo p in due) { pend.Remove(p); if (p.S("key") == "readathonRemove") RemoveReadathon(p.S("value")); else if (p.S("key") == "remove") { bool del = J.Str(p.G("value")) == "delete"; SaveSettings(); if (Leaving != null) Leaving(del); } else { Set[p.S("key")] = p.G("value"); Gate.Log("setting: " + p.S("key") + " is now " + J.Str(p.G("value")) + why); } }
        Project.Soft = Never; SaveSettings(); bell.Set();
    }

    // ================= programs to keep shut =================
    // Putting one on the list is right away. Taking one off waits until the day is open, except in its first few minutes, for a slip
    // of the mouse. A break doesn't count: 5m of reading shouldn't be a way to change the rules.
    public const int SlipMinutes = 10; bool CanFree { get { return Welcoming || Never || fullOpen || heldOpen || failOpen != ""; } }
    void ShutDo(Jo c) {
        var l = Set.A("programs"); localAt = DateTime.MinValue;
        if (c.S("cmd") == "shutAdd") {
            string p = c.S("path"), n = Words.OneLine(c.S("name"), 60), k = Apps.Key(p); if (n == "" || Apps.Refuse(p) != "" || l.Count >= 60 || l.Exists(x => x is Jo && Apps.Key(((Jo)x).S("path")) == k)) return;
            l.Add(new Jo().Set("name", n).Set("path", p).Set("at", Dt.Iso(now))); Gate.Log("programs: " + n + " is on the list");
        } else {
            var o = (Jo)l.Find(x => x is Jo && Apps.Key(((Jo)x).S("path")) == Apps.Key(c.S("path"))); if (o == null || !(CanFree || Slip(o))) return; l.Remove(o); Gate.Log("programs: " + o.S("name") + " is off the list");
        }
        Set["programs"] = l; SaveSettings(); shut.Set(Set.Os("programs"));
    }
    bool Slip(Jo x) { var a = x.T("at"); return a != null && a <= now && (now - a.Value).TotalMinutes < SlipMinutes; }
    List<object> ShutList() { var o = new List<object>(); foreach (var x in Set.Os("programs")) o.Add(new Jo().Set("name", x.S("name")).Set("path", x.S("path")).Set("free", CanFree || Slip(x)).Set("till", !CanFree && Slip(x) ? Dt.Iso(x.T("at").Value.AddMinutes(SlipMinutes)) : null)); return o; }

    // ================= the daily amount =================
    // One amount of reading a day, shared by everything. It goes down whenever you ask and up by 5m after a
    // week where 5 of 7 days reached it, and either way it starts tomorrow. It never goes under the floor.
    int Daily { get { return Math.Max(Floor, Set.I("daily")); } }
    bool Rough { get { return !Auto && t.RoughFor == calToday; } }
    static double Mid(List<double> v) { v.Sort(); int n = v.Count; return n == 0 ? 0 : n % 2 == 1 ? v[n / 2] : (v[n / 2 - 1] + v[n / 2]) / 2; }
    double MinOn(string d) { double v; return DayMin.TryGetValue(d, out v) ? v : 0; }
    void FirstAmount() {
        bool ch = false; if (Set.I("daily") < Floor) { Set["daily"] = Floor; ch = true; } if (!Dt.IsDay(Set.S("dailySince"))) { Set["dailySince"] = calToday; ch = true; } if (!Dt.IsDay(Set.S("tripFrom"))) { Set["tripFrom"] = calToday; ch = true; }
        if (ch) { SaveSettings(); Gate.Log("daily amount: starts at " + Words.HmPlain(Daily)); }
    }
    Jo Amounts = null; string AmtFile { get { return Gate.D("days.json"); } }
    void NoteDays() {   // each date's amount, so a week is judged by what each day asked at the time. A day that got to its stop sooner asked for that much
        if (Amounts == null) Amounts = Gate.ReadJo(AmtFile) ?? new Jo(); int asked = t.OpenDate == calToday && t.OpenMin > 0 && !Rough ? Math.Max(1, Math.Min(Daily, (int)Math.Floor(t.OpenMin + 0.5))) : Daily; if (Amounts.I(calToday) == asked) return;
        Amounts[calToday] = asked; foreach (var k in new List<string>(Amounts.Keys)) if (!Dt.IsDay(k) || Dt.Between(k, calToday) > 60) Amounts.Remove(k); Gate.Write(AmtFile, J.Write(Amounts));
    }
    int MetOf7() { int n = 0; for (int i = 1; i <= 7; i++) { string d = Dt.Add(calToday, -i); double a = Amounts != null && Amounts.Has(d) ? Amounts.N(d) : Daily; if (MinOn(d) >= a - 0.5) n++; } return n; }
    bool OfferUp() {
        if (Auto || Set.O("dailyNext") != null || !Dt.IsDay(Set.S("dailySince")) || Dt.Between(Set.S("dailySince"), calToday) < 7) return false;
        if (Dt.IsDay(Set.S("offerNo")) && Dt.Between(Set.S("offerNo"), calToday) < 7) return false; return MetOf7() >= 5;
    }
    void AmountNext(int v, string how) { Set["dailyNext"] = new Jo().Set("value", v).Set("date", Dt.Add(calToday, 1)); SaveSettings(); Gate.Log("daily amount: " + Words.HmPlain(v) + " from tomorrow (" + how + ")"); }
    void DueAmount() { var n = Set.O("dailyNext"); if (n == null || string.CompareOrdinal(n.S("date"), calToday) > 0) return; Set["daily"] = Math.Max(Floor, n.I("value")); Set["dailyNext"] = null; Set["dailySince"] = calToday; Set["offerNo"] = ""; SaveSettings(); t.Target = Daily; t.TargetFor = ""; Gate.Log("daily amount: now " + Words.HmPlain(Daily)); }

    // ================= the tripwire =================
    // Three dates in a row under 15m of any reading means something is wrong, and it isn't a reading problem.
    // Fewer than that is still a whole day when it got to its stop.
    bool Enough(string d) { double m = MinOn(d); return m >= Floor || (Amounts != null && Amounts.Has(d) && Amounts.N(d) < Floor && m >= Amounts.N(d) - 0.5); }
    bool Tripped() {
        if (Auto || !Set.B("patch") || !listsOk || !Dt.IsDay(Set.S("tripFrom")) || Enough(calToday) || (Rough && t.RestFor != calToday)) return false;
        for (int i = 1; i <= 3; i++) { string d = Dt.Add(calToday, -i); if (string.CompareOrdinal(d, Set.S("tripFrom")) < 0 || Enough(d)) return false; } return true;
    }

    // ================= the day =================
    static string IdOf(DateTime d) { return DateTime.SpecifyKind(d, DateTimeKind.Local).ToUniversalTime().ToString("yyyyMMddHHmmss"); }
    DayInfo LoadDay() {
        var j = Gate.ReadJo(Gate.D("gate-day.json")); if (j == null || j.T("start") == null) { var d = new DayInfo { Start = now.Date, CountFrom = now.Date, Last = now }; SaveDay(d); return d; }
        var o = new DayInfo { Start = j.T("start").Value, CountFrom = j.T("countFrom") ?? j.T("start").Value, Last = j.T("lastActive") ?? now, ClosedAt = j.T("closedAt"), ClosedBy = j.S("closedBy") }; if (o.CountFrom > o.Start) o.CountFrom = o.Start; return o;
    }
    void SaveDay(DayInfo d) { Gate.Write(Gate.D("gate-day.json"), J.Write(new Jo().Set("lastActive", Dt.Iso(d.Last)).Set("closedAt", Dt.IsoOr(d.ClosedAt)).Set("closedBy", d.ClosedBy).Set("countFrom", Dt.Iso(d.CountFrom)).Set("start", Dt.Iso(d.Start)))); }
    DateTime? lastReadAt, wokeAt;
    // Notices input. A long sleep without "End the day" closes the day at the last sign of you before the gap.
    void UpdateDay() {
        var was = day.Last; if (lastReadAt != null && lastReadAt > day.Last && lastReadAt <= now.AddMinutes(1)) day.Last = lastReadAt.Value;   // reading on the Switch or tablet counts as being awake
        if (Hand && (now - day.Last).TotalHours >= BedHours) InBed();
        double idle = Idle.Seconds();
        if (idle >= 0) {
            var input = now.AddSeconds(-idle);
            if (input > day.Last.AddSeconds(30)) {
                double gap = (input - day.Last).TotalHours, age = (input - day.Start).TotalHours; if (gap >= WakeIdleHours) wokeAt = input;
                if (Auto) { if ((gap >= BedHours && Dt.Day(input) != Dt.Day(day.Start)) || age >= MaxDayHours) NextDay(input); } else if (day.ClosedAt == null && ((gap >= WakeIdleHours && age >= MinDayHours) || age >= MaxDayHours)) {
                    Gate.Log(string.Format("day closed: back after {0:N1} h idle without \"End the day\" (the day lasted {1:N1} h; last active {2:yyyy-MM-dd HH:mm:ss})", gap, age, day.Last));
                    day.ClosedAt = day.Last; day.ClosedBy = "auto"; RebuildWeek();
                }
                day.Last = input;
            }
        }
        if ((day.Last - was).TotalSeconds >= 30) SaveDay(day);
    }
    bool WakeReady() { return day.ClosedAt != null && (day.ClosedBy != "bed" || day.Last >= day.ClosedAt.Value.AddHours(BedGapHours)); }
    TodayInfo NewToday(string id) { return new TodayInfo { DayId = id, Target = Daily, EarnRate = Set.N("earnRate") }; }
    // What belongs to the calendar date rather than the gate-day carries into a new gate-day on the same date.
    TodayInfo CopyDate(TodayInfo to, TodayInfo f) {
        if (f == null) return to; PressOn(to, f); if (f.CarryFor == calToday) { to.Carry = f.Carry; to.CarryFor = calToday; } if (f.TargetFor == calToday && f.Target > to.Target) { to.Target = f.Target; to.TargetFor = calToday; }
        if (f.DateFor == calToday) { to.DateFor = calToday; to.DateHigh = f.DateHigh; } if (f.JitenFor == calToday && f.JitenDone) { to.JitenDone = true; to.JitenFor = calToday; } if (f.RoughFor == calToday) { to.RoughFor = calToday; to.RoughUntil = f.RoughUntil; to.RestFor = f.RestFor; } if (f.OpenDate == calToday) { to.OpenDate = f.OpenDate; to.OpenAt = f.OpenAt; to.OpenMin = f.OpenMin; } to.Stay = f.Stay; if (f.WaysFor == calToday) { to.WaysFor = calToday; to.Ways = f.Ways; } return to;
    }
    string TodayFile { get { return Gate.D("gate-today.json"); } }
    TodayInfo LoadToday(string id) {
        var j = Gate.ReadJo(TodayFile); if (j == null) return NewToday(id);
        var o = new TodayInfo { DayId = j.S("dayId"), Target = Math.Max(Daily, j.I("target")), TargetSet = j.B("targetSet"), Carry = Math.Max(0, j.I("carry")), CarryFor = j.S("carryFor"), TargetFor = j.S("targetFor"), DateFor = j.S("dateFor"), DateHigh = Math.Max(0, j.N("dateHigh")), OpenDate = j.S("openDate"), LockFor = j.S("lockFor"), Stay = j.S("stay"), JitenFor = j.S("jitenFor"), RoughFor = j.S("roughFor"), RestFor = j.S("restFor"), RoughUntil = j.T("roughUntil"), OpenAt = j.T("openAt"), OpenMin = j.N("openMin"), WaysFor = j.S("waysFor"),
            ReadHigh = Math.Max(0, j.N("readHigh")), SpentSec = Math.Max(0, j.N("spentSec")), BreakAsked = j.T("breakAsked"), BreakStart = j.T("breakStart"), BreakWarned = j.B("breakWarned"), Breaks = j.I("breaks"), JitenDone = j.B("jitenDone"), CheckAt = j.T("checkAt"), EarnRate = j.Has("earnRate") ? Math.Max(0, Math.Min(1, j.N("earnRate"))) : Set.N("earnRate") };
        foreach (var x in j.Os("ways")) if (x.S("key") != "") o.Ways.Add(Leg.Of(x)); PressFrom(o, j.O("press")); return o.DayId == id ? o : CopyDate(NewToday(id), o);
    }
    void SaveToday() {
        var ways = new List<object>(); foreach (var w in t.Ways) ways.Add(w.ToJo());
        Gate.Write(TodayFile, J.Write(new Jo().Set("dayId", t.DayId).Set("target", t.Target).Set("targetSet", t.TargetSet).Set("carry", t.Carry).Set("carryFor", t.CarryFor).Set("targetFor", t.TargetFor).Set("dateFor", t.DateFor).Set("dateHigh", Math.Round(t.DateHigh, 2)).Set("openDate", t.OpenDate).Set("lockFor", t.LockFor).Set("stay", t.Stay).Set("jitenFor", t.JitenFor).Set("roughFor", t.RoughFor).Set("restFor", t.RestFor).Set("roughUntil", Dt.IsoOr(t.RoughUntil)).Set("openAt", Dt.IsoOr(t.OpenAt))
            .Set("readHigh", Math.Round(t.ReadHigh, 2)).Set("spentSec", Math.Round(t.SpentSec, 1)).Set("breakAsked", Dt.IsoOr(t.BreakAsked)).Set("breakStart", Dt.IsoOr(t.BreakStart)).Set("breakWarned", t.BreakWarned).Set("breaks", t.Breaks).Set("jitenDone", t.JitenDone).Set("checkAt", Dt.IsoOr(t.CheckAt)).Set("earnRate", t.EarnRate).Set("press", PressJo(t)).Set("openMin", Math.Round(t.OpenMin, 2)).Set("waysFor", t.WaysFor).Set("ways", ways)));
    }

    // ================= Jiten =================
    // Its day is the calendar date, and midnight is its deadline. Asked in the background, so a slow answer never holds up a lock.
    string jitenDoneFor = "", jitenAnsFor = ""; int? jitenDue; bool? jitenAns; DateTime jitenAt = DateTime.MinValue; DateTime? jitenOkAt, jitenBad, jitenNull; string jitenWhy = ""; volatile bool jitenBusy;
    bool? Jiten(bool force) {
        if (jitenDoneFor == "") try { var f = Gate.D("jiten-done.txt"); if (File.Exists(f)) jitenDoneFor = File.ReadAllText(f).Trim(); } catch { }
        if (jitenDoneFor == calToday) { jitenDue = 0; return true; }
        if (!Web.HasKey("Jiten")) return null;
        double every = day.ClosedAt != null && !WindowOpen ? 600 : JitenEvery;
        if (!jitenBusy && !Gate.Dry && (force || (now - jitenAt).TotalSeconds >= every || jitenAnsFor != calToday)) {
            jitenAt = now; jitenBusy = true; string forDay = calToday;
            ThreadPool.QueueUserWorkItem(_ => {
                bool? a = null; int? due = null; string why = "";
                try {
                    var r = Web.Jiten("/srs/due-summary"); var j = r.Json() as Jo;
                    if (!r.Ok) why = r.Status > 0 ? "(" + r.Status + ") " + Words.OneLine(r.Text, 120) : r.Text; else if (j == null || !j.Has("reviewsDue")) why = "Jiten answered, but not with a review count";
                    else { int rv = j.I("reviewsDue"); if (j.Has("reviewBudgetLeft")) rv = Math.Min(rv, Math.Max(0, j.I("reviewBudgetLeft"))); due = rv + Math.Max(0, j.I("newCardsAvailable")); a = due == 0; }   // reviews and new cards are one workload
                } catch (Exception e) { why = e.Message; }
                queue.Enqueue(new Jo().Set("cmd", "_jiten").Set("day", forDay).Set("due", due.HasValue ? (object)due.Value : null).Set("why", why)); jitenBusy = false; bell.Set();
            });
        }
        return jitenAnsFor == calToday ? jitenAns : null;
    }
    void JitenAnswer(Jo c) {
        if (c.S("day") != calToday) return; jitenAnsFor = calToday; jitenWhy = c.S("why");
        if (!c.Has("due")) { jitenAns = null; Gate.LogOnce("jiten", "Jiten check failed: " + jitenWhy); return; }
        jitenOkAt = now; jitenDue = c.I("due"); jitenAns = jitenDue == 0; if (jitenAns == true) { jitenDoneFor = calToday; Gate.Write(Gate.D("jiten-done.txt"), calToday); }
    }

    // ================= Readathons =================
    // Nothing unlocks for good; breaks only. The block is the same as on any other day, so what stays open is up to it.
    bool raOn; DateTime? raUntil; string RaFile { get { return Gate.D("readathon.json"); } } string RaBook { get { return Gate.D("readathon-schedule.txt"); } }
    IEnumerable<string[]> RaLines() { foreach (var l in Gate.Lines(RaBook)) { if (l.Trim() == "" || l.TrimStart().StartsWith("#")) continue; var p = Regex.Split(l.Trim(), @"\s+"); if (p.Length >= 2 && Dt.Parse(p[0]) != null && Dt.Parse(p[1]) != null) yield return new[] { p[0], p[1] }; } }
    void CheckReadathon() {
        raOn = false; raUntil = null; if (Never) return; var j = Gate.ReadJo(RaFile);
        if (j != null) { raUntil = j.T("until"); raOn = raUntil != null ? now < raUntil : j.S("dayId") == dayId; if (raOn) return; }
        foreach (var p in RaLines()) { DateTime a = Dt.Parse(p[0]).Value, b = Dt.Parse(p[1]).Value; if (now >= a && now < b) { StartReadathon(b); Gate.Log("readathon on until " + Dt.Fmt(b, "ddd h:mmtt") + " (scheduled)"); return; } }
        raUntil = null;
    }
    void StartReadathon(DateTime? until) { Gate.Write(RaFile, J.Write(new Jo().Set("until", Dt.IsoOr(until)).Set("dayId", dayId))); raOn = true; raUntil = until; }
    void RemoveReadathon(string start) { var l = new List<string>(); foreach (var x in Gate.Lines(RaBook)) if (!x.Trim().StartsWith(start)) l.Add(x); Gate.Write(RaBook, string.Join("\r\n", l.ToArray())); Gate.Log("readathon removed from the schedule: " + start); }
    List<object> RaList() {
        var o = new List<object>(); foreach (var p in RaLines()) { if (Dt.Parse(p[1]) <= now) continue; string rm = null; foreach (var x in Set.Os("pending")) if (x.S("key") == "readathonRemove" && x.S("value") == p[0]) rm = x.S("at"); o.Add(new Jo().Set("start", p[0]).Set("end", p[1]).Set("removing", rm)); } return o;
    }

    // ================= holding the block =================
    bool? holding; DateTime lastRenew = DateTime.MinValue, lockUntil = DateTime.UtcNow.AddMinutes(LockMinutes), lastStop = DateTime.MinValue; string holdSet = ""; bool jitenReallyDone, ctHere = true;
    readonly Dictionary<string, DateTime> blkUntil = new Dictionary<string, DateTime>(), blkStop = new Dictionary<string, DateTime>(); DateTime? ctOkAt, ctBad; string ctWhy = "";
    void Ct(params string[] a) {
        if (Gate.Dry || !File.Exists(ct)) return; var sb = new StringBuilder(); foreach (var x in a) { if (sb.Length > 0) sb.Append(' '); sb.Append(x.IndexOf(' ') >= 0 ? "\"" + x + "\"" : x); }
        try { HiddenRun.Run(ct, sb.ToString(), 15000); ctOkAt = now; ctBad = null; ctWhy = ""; } catch (Exception e) { Gate.LogOnce("ct", "Cold Turkey command failed: " + e.Message); if (ctBad == null) ctBad = now; ctWhy = e.Message; }
    }
    List<string> UseBlocks() {
        var l = new List<string>(); l.Add(Block);
        return l;
    }
    void Hold(bool hold, string why, bool keepStopping) {
        var u = DateTime.UtcNow; foreach (var b in AllBlocks) if (!blkUntil.ContainsKey(b)) { blkUntil[b] = lockUntil; blkStop[b] = u.AddMinutes(10); }
        var use = new List<string>();
        if (hold) {
            use = UseBlocks(); string set = string.Join(", ", use.ToArray());
            if (holding != true || (u - lastRenew).TotalSeconds >= RenewSeconds || holdSet != set) {
                foreach (var b in use) { Ct("-start", b, "-lock", LockMinutes.ToString()); blkUntil[b] = u.AddMinutes(LockMinutes); blkStop[b] = u.AddMinutes(LockMinutes + 10); }
                if (holdSet != "" && holdSet != set) Gate.Log("locking " + set); holdSet = set; lastRenew = u; lockUntil = ctHere ? u.AddMinutes(LockMinutes) : u;   // with no Cold Turkey, there's no lock to wait out before a break
            }
            if (holding != true) Gate.Log("locked (" + why + ")");
        } else {
            if (holding != false) { Gate.Log("open (" + why + ")"); foreach (var b in new List<string>(blkStop.Keys)) blkStop[b] = (blkUntil[b] > u ? blkUntil[b] : u).AddMinutes(10); }
            holdSet = "";
        }
        // Cold Turkey ignores -stop while a lock runs, so blocks not in use are asked again until their lock has run out.
        if ((u - lastStop).TotalSeconds >= 30) { bool did = false; foreach (var b in AllBlocks) if (!use.Contains(b) && u >= blkUntil[b].AddSeconds(2) && ((keepStopping && !hold) || u < blkStop[b])) { Ct("-stop", b); did = true; } if (did) lastStop = u; }
        holding = hold;
    }

    // ================= what's left of the day =================
    // Any reading, of any kind, in minutes.
    int Need { get { return Hand ? (t.PressAt != null ? t.PressNeed : 0) : Rough ? Floor : t.Target + (t.CarryFor == calToday ? t.Carry : 0); } }
    // What's left is the larger of two numbers: the rest of that amount, and the Firm shares still to go. So once a Firm title is
    // all that's left, reading something else doesn't bring the end any closer, though it still earns break time.
    double dayLeft, dayAll; bool onlyFirm; Jo round; List<object> readToday = new List<object>();
    void Measure(double dMin, bool done) {
        ReadToday(); var ask = MeasureWays(Need); double rest = ask != null ? ask.N("left") : Math.Max(0, Need - dMin), firm = Rough ? 0 : firmLeft; dayLeft = Math.Max(rest, firm); if (!done && dayLeft < 0.1) dayLeft = 0.1; dayAll = Math.Max(Math.Max(ask != null ? ask.N("all") : Need, Rough ? 0 : firmAll), dayLeft); onlyFirm = firm > 0 && rest <= firm;
        if (ask != null) { foreach (var k in new List<string>(asks.Keys)) { var a = asks.O(k); a["left"] = Math.Max(a.N("left"), done ? firm : Math.Max(0.1, firm)); a["all"] = Math.Max(Math.Max(a.N("all"), Rough ? 0 : firmAll), a.N("left")); } if (!onlyFirm) { round = ask.O("round"); return; } }   // a book's day can be a little longer or shorter than the amount (Stops.cs)
        // The day in rounds of 5m, from its start. Extra minutes carry over, and less than one into a round still shows the last one as just done.
        double got = dayAll - dayLeft + 0.02, from = Math.Floor(got / Round) * Round, size = Math.Min(Round, dayAll - from), into = got - from; bool pause = from >= Round && into < 1 && dayLeft > 0;
        if (pause && onlyFirm) { Jo last = null; foreach (Jo x in readToday) if (last == null || string.CompareOrdinal(x.S("last"), last.S("last")) > 0) last = x; if (last == null || (!firmDue.Contains(last.S("key")) && dMin - (Need - firm) >= 1)) pause = false; }   // read on past it with something else
        double n = from / Round; bool lastOne = dayLeft <= Round + 0.02;
        if (onlyFirm) {   // from here on, the rounds are the share's own, so none is left over from what else was read. They're all as long, and never more than 5m.
            int parts = Leg.Parts(firmAll); double each = firmAll / parts, mine = Math.Max(0, firmAll - firm), at = Math.Floor(mine / each + 0.004); size = Math.Min(Round, each); into = Math.Max(0, mine - at * each) * size / each; lastOne = at >= parts - 1;
            if (mine >= 0.08) pause = at >= 1 && into < 1 && dayLeft > 0; n = Math.Floor((dayAll - firmAll + 0.02) / Round) + at;
        }
        round = new Jo().Set("n", n).Set("left", Math.Round(Math.Max(0, Math.Min(size, size - into + 0.02)), 2)).Set("size", Math.Round(size, 2)).Set("last", lastOne).Set("pause", pause);
    }
    // What's been read since midnight: one entry for each title, in the order they were first read, with a mark for every 5m of
    // the day that was finished on it.
    void ReadToday() {
        var l = new List<Jo>(); var all = new List<Sess>(hoshiAll); all.AddRange(vnAll); all.RemoveAll(s => s.End <= now.Date); all.Sort((a, b) => a.Start.CompareTo(b.Start)); double sum = 0.02;
        foreach (var s in all) {
            double part = Reading.Part(s, now.Date), was = Math.Floor(sum / Round), add = t.Ways.Exists(w => !w.Timed && w.Key == s.Key) ? 0 : s.Min * part; var o = l.Find(x => x.S("key") == s.Key); if (o == null) { o = new Jo().Set("key", s.Key).Set("src", s.Src).Set("name", NameOf(s.Key)).Set("min", 0.0).Set("chars", 0.0).Set("marks", 0.0).Set("loose", "").Set("last", ""); l.Add(o); }
            sum += add; o["min"] = o.N("min") + s.Min * part; o["chars"] = o.N("chars") + s.Chars * part; o["marks"] = o.N("marks") + Math.Floor(sum / Round) - was; if (s.Loose) o["loose"] = s.As; if (string.CompareOrdinal(Dt.Iso(s.End), o.S("last")) > 0) o["last"] = Dt.Iso(s.End);
        }
        foreach (var w in t.Ways) if (!w.Timed) { var o = l.Find(x => x.S("key") == w.Key); if (o != null) o["marks"] = o.N("marks") + w.Passed + (w == t.Ways.FindLast(x => x.Key == w.Key) && w.Done ? Math.Floor((o.N("min") - w.Min1 + 0.02) / Round) : 0); }   // a book on its way to a stop has the rounds of that way
        l.RemoveAll(o => o.N("min") < 1 && o.N("chars") <= 0 && o.N("marks") <= 0); readToday = new List<object>(); foreach (var o in l) { o["min"] = Math.Round(o.N("min"), 1); o["chars"] = Math.Round(o.N("chars")); readToday.Add(o); }   // a few seconds with nothing read isn't reading
    }

    // ================= one check =================
    readonly Stopwatch clock = Stopwatch.StartNew(); double lastMono, lastAwake; DateTime? lastWall; bool failedOpen; DateTime? loopErrSince; Jo loopErr; bool fullOpen, heldOpen; double bankSec, earned; string failOpen = "";
    bool wasBreak, wasLocked;   // wasLocked: it was locked when the program last stopped, so starting it again gives nobody more time
    readonly List<double> speed = new List<double>(); DateTime reportsAt = DateTime.MinValue, shelfAt = DateTime.MinValue, wakeAt = DateTime.MinValue, stateAt = DateTime.MinValue; string soFarOn = "", midnightOn = "", lastState = ""; Jo ntCheck; DateTime? nightlyAt;
    // When the last check ended, on the clock that stops while the computer sleeps. The window's side of the program looks at it (App.cs).
    static double beat; public static double Beat { get { return Interlocked.CompareExchange(ref beat, 0, 0); } }
    public void Run() {
        Gate.Log("watcher started (" + Gate.Version + ")" + DownFor());
        Interlocked.Exchange(ref beat, Idle.Awake()); while (!stop) {
            try { Tick(); loopErrSince = null; } catch (Exception e) {
                Gate.LogOnce("loop", "error: " + e.Message + " " + Words.OneLine(e.StackTrace ?? "", 300)); loopErr = new Jo().Set("at", Dt.Iso(DateTime.Now)).Set("err", e.Message);
                // Locked when the errors began: keep that lock for up to 30 minutes, then let it lapse and say so.
                if (loopErrSince == null) loopErrSince = DateTime.Now;
                if (holding == true) {
                    if ((DateTime.Now - loopErrSince.Value).TotalMinutes < CrashHoldMinutes) { shut.Keep(true, Shut.Already); if ((DateTime.UtcNow - lastRenew).TotalSeconds >= RenewSeconds) { foreach (var b in holdSet.Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries)) Ct("-start", b, "-lock", LockMinutes.ToString()); lastRenew = DateTime.UtcNow; lockUntil = lastRenew.AddMinutes(LockMinutes); } }
                    else NoteOnce("The gate keeps hitting an error, so the block has stopped renewing: " + e.Message + ". The log, under Upkeep in Options, has the details.");
                }
            }
            Interlocked.Exchange(ref beat, Idle.Awake()); bell.WaitOne(t.PressAsked != null ? 1000 : TickSec * 1000);
        }
    }
    public void Stop() { stop = true; bell.Set(); }
    string DownFor() { try { var j = Gate.ReadJo(Gate.D("gate-state.json")); var u = j == null ? null : j.T("updated"); if (u != null && (DateTime.Now - u.Value).TotalMinutes >= 3) return " - it was down for " + Words.HmPlain((DateTime.Now - u.Value).TotalMinutes); } catch { } return ""; }
    bool ShownToday(string key) { var j = Gate.ReadJo(Gate.D("pop-ups-shown.json")); return j != null && j.S("date") == calToday && j.A("keys").Contains(key); }
    void MarkShown(string key) { var j = Gate.ReadJo(Gate.D("pop-ups-shown.json")); var l = j != null && j.S("date") == calToday ? j.A("keys") : new List<object>(); if (!l.Contains(key)) l.Add(key); Gate.Write(Gate.D("pop-ups-shown.json"), J.Write(new Jo().Set("keys", l).Set("date", calToday))); }
    void Say(string title, string text) { if (Notify != null && !Gate.Dry) Notify(title, text); }
    void NoteOnce(string text, string title = "Reading Gate isn't locking.") { if (ShownToday("gate")) return; MarkShown("gate"); Gate.Log("pop-up: " + title + " " + text); Say(title, text); }

    public void Tick() {
        now = DateTime.Now; calToday = Dt.Day(now); double mono = clock.Elapsed.TotalSeconds, delta = Math.Min(Math.Max(0, mono - lastMono), MaxTickCharge); lastMono = mono; bool dirty = false; double aw = Idle.Awake();
        if (lastWall != null) { double gap = (now - lastWall.Value).TotalSeconds; if (gap >= 90) Gate.Log(aw - lastAwake < gap / 2 ? "back after " + Words.HmPlain(gap / 60) + " with the computer asleep or off" : "the watcher stalled for " + Words.HmPlain(gap / 60) + " between checks, with the computer awake"); }
        lastWall = now; lastAwake = aw; DueAmount(); UpdateDay(); if (Auto && day.ClosedAt != null) NextDay(now); if (Never && (t.BreakAsked != null || t.RoughUntil != null)) { t.BreakAsked = t.BreakStart = t.RoughUntil = null; dirty = true; } dayId = IdOf(day.Start); if (t.DayId != dayId) { t = CopyDate(NewToday(dayId), t); dirty = true; }
        if (wokeAt != null) { if (Dt.Day(wokeAt.Value) == calToday && t.OpenDate != "" && t.OpenDate != calToday && t.LockFor != calToday) { t.LockFor = calToday; dirty = true; Gate.Log("held open ends: back after a long time away, so " + calToday + "'s share takes over"); } wokeAt = null; }
        CheckReadathon();

        // ---- reading ----
        var cmds = new List<Jo>(); Jo q; while (queue.TryDequeue(out q)) cmds.Add(q); ReadInbox(cmds);
        hoshi.MayBeEmpty = !Set.B("hoshiHad") && GsmOk; bool ch = hoshi.Poll(now) | gsm.Poll(now) | fresh | dayMinFor != calToday; fresh = false; if (hoshi.Books.Count > 0 && !Set.B("hoshiHad")) { Set["hoshiHad"] = true; SaveSettings(); }
        if (ch) {
            var from = day.CountFrom < now.Date ? day.CountFrom : now.Date; if (t.PressAt != null && t.PressAt < from) from = t.PressAt.Value; hoshiAll = hoshi.Since(from); vnMonth = gsm.Since(now.AddDays(-45)); vnAll = gsm.Since(from);
            if (hoshi.BadSince == null && gsm.BadSince == null) { listsOk = true; var all = hoshi.Since(now.Date.AddDays(-45)); all.AddRange(vnMonth); DayMin = Reading.ByDay(all); dayMinFor = calToday; }
            foreach (var s in hoshiAll) if (lastReadAt == null || s.End > lastReadAt) lastReadAt = s.End; foreach (var s in vnAll) if (lastReadAt == null || s.End > lastReadAt) lastReadAt = s.End;
        }
        FirstAmount(); NoteDays();
        foreach (var c in cmds) { if (c.S("cmd") == "_jiten") JitenAnswer(c); else if (c.S("cmd") == "_checkin") localAt = DateTime.MinValue; else if (c.S("cmd") == "_achieve") AchieveAnswer(c); else if (c.S("cmd") == "_ends") EndAnswer(c); }
        bool? jit = Jiten(cmds.Exists(c => c.S("cmd") == "refreshJiten")); jitNow = jit;
        if (t.JitenDone && t.JitenFor != calToday) { t.JitenDone = false; dirty = true; } if (jit == true && !t.JitenDone) { t.JitenDone = true; t.JitenFor = calToday; dirty = true; }

        // ---- a source that can't be read opens the gate, but only after 10 minutes ----
        // Without Cold Turkey, the Gate still counts, and still keeps programs shut. It only speaks up if Cold Turkey was here before.
        failOpen = ""; ctHere = File.Exists(ct); LookAtBlocks(); if (ctHere && !Set.B("ctSeen")) { Set["ctSeen"] = true; SaveSettings(); } bool ctLost = !ctHere && Set.B("ctSeen") && !Never;
        if (ctLost && shut.Count == 0) failOpen = "Can't find Cold Turkey"; else if (hoshi.BadSince != null && (now - hoshi.BadSince.Value).TotalMinutes >= FailOpenAfter) failOpen = "Can't read Hoshi's stats"; else if (hoshi.Off && (gsm.Off || gsm.Missing)) failOpen = "Can't see any reading app"; else if (gsm.BadSince != null && (now - gsm.BadSince.Value).TotalMinutes >= FailOpenAfter) failOpen = "Can't read Game Sentence Miner's stats";
        if (Welcoming) { failOpen = ""; ctLost = false; }
        if (failOpen != "" && !failedOpen) { Gate.Log("failing open: " + failOpen); if (!(Fresh && failOpen == "Can't see any reading app")) { if (Never) NoteOnce(failOpen + ", so what you read isn't being counted. Health, in Options, has what to try.", "Reading Gate can't see your reading."); else NoteOnce(failOpen + ", so nothing is locked until it's fixed. Health, in Options, has what to try."); } } if (failOpen == "" && failedOpen) Gate.Log("stopped failing open"); failedOpen = failOpen != "";
        if (ctLost && failOpen == "") NoteOnce("Can't find Cold Turkey, so only your programs are locked. Health, in Options, has what to try.", "Websites aren't blocked right now.");
        if (failOpen == "" && ctBad != null && holding == true && (now - ctBad.Value).TotalMinutes >= FailOpenAfter) NoteOnce("Cold Turkey hasn't taken a command since " + Dt.Time(ctBad.Value) + ", so the block may not be holding. Health, in Options, has what to try.");

        // ---- totals. They never go down within a day: a re-estimate or a half-saved file can't take reading away ----
        double novel = Reading.Min(hoshiAll.FindAll(s => s.Start >= day.CountFrom), day.CountFrom), vn = Reading.Min(vnAll, day.CountFrom), read = Math.Max(novel + vn, t.ReadHigh); if (read > t.ReadHigh + 0.05) { t.ReadHigh = read; dirty = true; }
        double dNovel = Reading.Min(hoshiAll, now.Date), dVn = Reading.Min(vnAll, now.Date); if (t.DateFor != calToday) { t.DateFor = calToday; t.DateHigh = 0; dirty = true; }
        double dMin = Math.Max(dNovel + dVn, t.DateHigh); if (dMin > t.DateHigh + 0.05) { t.DateHigh = dMin; dirty = true; }
        if (t.TargetFor != "" && t.TargetFor != calToday && t.Target > Daily) { t.Target = Daily; t.TargetFor = ""; dirty = true; Gate.Log("a new date, so the raised target is back to the daily amount"); }
        if (t.TargetFor != calToday && t.Target != Daily) { t.Target = Daily; dirty = true; }
        if (jit == null) { if (jitenNull == null) jitenNull = now; } else jitenNull = null; if (jit == null && Web.HasKey("Jiten") && jitenWhy != "") { if (jitenBad == null) jitenBad = now; } else if (jit != null) jitenBad = null;
        bool jitenMet = JitenMet(jit);

        // ---- breaks (time is charged before anything you asked for, by a stopwatch, so sleep can't distort it) ----
        double high = t.PressHigh, got = SincePress(); if (got > high + 0.05) dirty = true;
        earned = t.PressAt != null ? got * 60 * t.EarnRate + t.PressSpent : read * 60 * t.EarnRate; if (t.BreakStart != null && delta > 0) { t.SpentSec = Math.Min(t.SpentSec + delta, Math.Max(t.SpentSec, earned)); dirty = true; } bankSec = Math.Max(0, earned - t.SpentSec);
        foreach (var c in cmds) try { if (Do(c, jitenMet)) dirty = true; } catch (Exception e) { Gate.Log("couldn't do " + c.S("cmd") + ": " + e.Message); }
        if (t.ReadHigh == 0 && read > 0) { read = 0; earned = 0; bankSec = 0; }   // a new day has just started
        if (Hand && PressTick()) { dirty = true; got = 0; earned = t.PressSpent; bankSec = 0; }   // breaks are earned from the press, too

        bool closed = day.ClosedAt != null; jitenMet = JitenMet(jit); jitenReallyDone = jit == true || t.JitenDone;
        if ((now - choicesAt).TotalMinutes >= (WindowOpen ? 30 : 240)) BuildChoices(); MakeCovers();
        LookForEnds(); Positions(); Lengths(); UpdateProjects(closed); var ps = ProjectsState(closed); if (Hand) PressFirms();

        // ---- open or not ----
        int need = Need; if (DayGot(dMin, need)) dirty = true; double counts = Hand ? got : dayGot; bool readOk = counts >= need, projOk = projMet || Rough, pressMet = t.PressAt != null && readOk && projOk && jitenMet; if (pressMet) { PressMet(); dirty = true; }
        // A day that has opened stays open: a bigger amount, a new Firm title, or Jiten's first key can't shut it again. What was opened
        // counts for that way of locking only, so switching to "Every day" still looks at what's been read.
        bool kept = !Hand && t.Stay == StayAs; if (kept) readOk = projOk = jitenMet = true;
        fullOpen = readOk && projOk && jitenMet && !raOn && !closed; Measure(counts, readOk && projOk);
        if (kept) { dayLeft = 0; onlyFirm = false; }
        bool real = !Hand && fullOpen && (Never || jit == true || t.JitenDone || !Set.B("jiten") || !Web.HasKey("Jiten")) && !projFallback && failOpen == ""; if (real && t.OpenDate != calToday) { t.OpenDate = calToday; t.OpenAt = now; t.OpenMin = dMin; dirty = true; achieveAt = DateTime.MinValue; }
        if (real && t.Stay != StayAs) { t.Stay = StayAs; dirty = true; }
        heldOpen = !Auto && !fullOpen && t.OpenDate == Dt.Add(calToday, -1) && t.LockFor != calToday && !raOn && !closed; bool roughOpen = t.RoughUntil != null && now < t.RoughUntil && !closed; bool eff = fullOpen || heldOpen;
        if (t.RoughUntil != null && now >= t.RoughUntil) { t.RoughUntil = null; dirty = true; if (!eff) { Gate.Log("the hour is up"); Say("The hour is up.", "The block is back. " + (readOk ? "Your reading for today is done." : "15m of anything opens it for the day, whenever you're ready.")); } }
        if (t.BreakAsked != null) {
            if (eff || roughOpen) { t.BreakAsked = null; t.BreakStart = null; dirty = true; }
            else if (t.BreakStart != null) {
                if (bankSec <= 0) { t.BreakAsked = null; t.BreakStart = null; dirty = true; Gate.Log("break over (bank empty)"); Say("Break's over.", "The block is back. The next 5m is all it's asking for."); }
                else if (bankSec <= 60 && !t.BreakWarned) { t.BreakWarned = true; dirty = true; Say("One minute left on your break.", "Save what you're doing. The block comes back at 0:00."); }
            } else if (!ctHere || DateTime.UtcNow >= lockUntil.AddSeconds(2)) { t.BreakStart = now; t.Breaks++; dirty = true; Gate.Log("break started"); }
        }
        if (dirty) SaveToday();
        if (Welcoming) Hold(false, "being set up", false); else if (Never) Hold(false, "it never locks", false); else if (failOpen != "") Hold(false, "failing open: " + failOpen, false); else if (closed) Hold(true, "the day is closed", false);
        else if (fullOpen && Hand && !pressMet) Hold(false, "nothing's locked until the button is pressed", false);
        else if (fullOpen) Hold(false, "target met: " + Words.HmPlain(Hand ? counts : read) + " read, reviews done" + (firmAll > 0 && !Rough && projMet ? ", Firm shares done" : ""), false); else if (heldOpen) Hold(false, "still open from " + t.OpenDate + "; " + calToday + "'s share is ready whenever you are", false);
        else if (roughOpen) Hold(false, "an hour off, from the check-in", true); else if (t.BreakAsked != null) Hold(false, "break", true);
        else Hold(true, Hand && t.PressAt == null ? "a Readathon" : Words.HmPlain(counts) + " of " + Words.HmPlain(need) + " read since " + (Hand ? "the button was pressed" : "midnight") + (projLeft.Count > 0 && !Rough ? "; Firm, and still to go: " + Words.List(projLeft) : ""), false);

        shut.Keep(holding == true || (failOpen == "" && t.BreakAsked != null && t.BreakStart == null), wasLocked ? 0 : wasBreak ? Shut.AfterBreak : Shut.Already); wasLocked = false; wasBreak = t.BreakStart != null;   // a break that's waiting for its lock to run out hasn't begun

        Midnight(); Background(closed); try { DuePending(); } catch (Exception e) { Gate.Log("settings: " + e.Message); }
        Publish(ps, closed, jit, jitenMet, read, novel, vn, dMin, dNovel, dVn, need, roughOpen, counts);
        if (WakeReady() && (now - day.Last).TotalMinutes < 2 && (now - wakeAt).TotalMinutes >= 20) { wakeAt = now; if (WakeScreen != null) WakeScreen(); }
        double work = clock.Elapsed.TotalSeconds - mono; speed.Add(work); if (speed.Count > 30) speed.RemoveAt(0); if (work >= 20) Gate.Log("slow check: " + Math.Round(work) + "s");
    }
    string StayAs { get { return calToday + " " + Set.S("when"); } }
    bool? jitNow; bool JitenMet(bool? j) { return Never || (Hand ? t.PressAt == null || !t.PressJiten || DayJiten(j) : DayJiten(j)); }
    bool DayJiten(bool? j) { return j == true || t.JitenDone || !Set.B("jiten") || !Web.HasKey("Jiten") || (jitenNull != null && (now - jitenNull.Value).TotalMinutes >= FailOpenAfter); }
    void ReadInbox(List<Jo> cmds) { if (Gate.Dry) return; try { if (!Directory.Exists(Gate.Inbox)) return; var f = Directory.GetFiles(Gate.Inbox, "*.json"); Array.Sort(f); foreach (var x in f) { var j = Gate.ReadJo(x); if (j != null) cmds.Add(j); File.Delete(x); } } catch { } }

    // ================= what you ask for =================
    // Returns whether today's numbers changed.
    bool Do(Jo c, bool jitenMet) {
        string cmd = c.S("cmd"); Project p; Waiting w;
        switch (cmd) {
            case "setSetting": SetSetting(c.S("key"), c.G("value")); localAt = DateTime.MinValue; return false;
            case "dailySet": { int v = c.I("value"); if (v < Floor || v > 720 || v % AmountStep != 0) return false; if (v < Daily && !Hand && (Waits || !CanFree)) { AmountNext(v, "lowered"); return true; } Set["dailyNext"] = null; if (v != Daily) { Set["daily"] = v; Set["dailySince"] = calToday; Set["offerNo"] = ""; t.Target = v; t.TargetFor = ""; Gate.Log("daily amount: now " + Words.HmPlain(v)); } SaveSettings(); return true; }
            case "dailyLower": { int v = c.I("value"); if (v >= Floor && v < Daily && v % AmountStep == 0) AmountNext(v, "lowered"); return false; }
            case "dailyKeep": if (Set.O("dailyNext") != null) { Set["dailyNext"] = null; SaveSettings(); Gate.Log("daily amount: stays " + Words.HmPlain(Daily)); } return false;
            case "dailyRaise": if (OfferUp()) AmountNext(Daily + AmountStep, "5 of 7 days reached it"); return false;
            case "dailyStay": Set["offerNo"] = calToday; SaveSettings(); return false;
            case "roughRest":   // "Leave it here", after Resting: 15m of anything is enough for today already, and the hour waits for its button
                if (day.ClosedAt == null && Tripped() && t.RestFor != calToday) { t.RoughFor = t.RestFor = calToday; Gate.Log("rough patch: resting, and today asks for 15m of any reading"); } return true;
            case "roughOpen":   // the check-in's button: an hour open, and today only asks for 15m of anything
                if (day.ClosedAt == null && (Tripped() || (Rough && t.RoughUntil == null && c.B("again")))) { t.RoughFor = calToday; t.RestFor = ""; t.RoughUntil = now.AddMinutes(60); Set["tripFrom"] = calToday; SaveSettings(); Gate.Log("rough patch: open for an hour, and today asks for 15m of any reading"); } return true;
            case "lockNow": if (t.OpenDate != "" && t.OpenDate != calToday && t.LockFor != calToday) { t.LockFor = calToday; Gate.Log("locked for " + calToday + "'s share, as asked from the window"); } return true;
            case "press": case "pressBack": PressDo(c); return true;
            case "setTarget": { int m = c.I("minutes"); if (m > t.Target && m % AmountStep == 0 && m <= 1440) { Gate.Log("target raised to " + Words.HmPlain(m)); t.Target = m; t.TargetFor = calToday; } return true; }
            case "jitenAsk": { var was = PendOf("jiten"); if (was != null) Set.A("pending").Remove(was); Set["jiten"] = false; SaveSettings(); return false; }   // its first key: reviews aren't required until that's picked
            case "projectAdd": AddProject(c); return false;
            case "projectChange": p = FindP(c.S("id")); if (p != null && p.Done == "") ChangeProject(p, c); return false;
            case "projectDrop": p = FindP(c.S("id")); if (p != null) ShelveProject(p); return false;
            case "projectKeep": p = FindP(c.S("id")); if (p != null && p.Pend.RemoveAll(x => x.What == c.S("what")) > 0) { Gate.Log("project " + p.Name + ": kept as it is (the waiting " + c.S("what") + " is off)"); SaveProjects(); } return false;
            case "projectFinish": p = FindP(c.S("id")); if (p != null && p.Done == "" && CanFinish(p)) { Complete(p, " (marked finished)", true); SaveProjects(); } return true;
            case "projectSeen": p = FindP(c.S("id")); if (p != null && p.Was != "") { p.Was = ""; SaveProjects(); } return false;   // the card has said that its date moved
            case "projectRename": p = FindP(c.S("id")); { string nm = Words.OneLine(c.S("name"), 40); if (p != null && nm != "" && nm != p.Name) { Gate.Log("project renamed: " + p.Name + " is now " + nm); p.Name = nm; SaveProjects(); } } return false;
            case "projectWait": AddWaiting(c); return false;
            case "projectWaitEdit": w = WaitList.Find(x => x.Id == c.S("id")); if (w != null) { var n = Waiting.From(w.ToJo()); if (WaitInput(n, c)) { WaitList[WaitList.IndexOf(w)] = n; Gate.Log("waiting: " + n.Name + " changed"); SaveProjects(); } } return false;
            case "projectWaitRemove": if (WaitList.RemoveAll(x => x.Id == c.S("id")) > 0) { Gate.Log("waiting: one taken off"); SaveProjects(); } return false;
            case "projectWaitStart": w = WaitList.Find(x => x.Id == c.S("id")); if (w != null && day.ClosedAt == null) StartWaiting(w, ""); return false;
            case "projectShelfHide": { bool hit = false; foreach (var h in History) if (h.S("key") == c.S("key") && h.S("how") == "shelved") { h["hidden"] = true; hit = true; } if (hit) SaveProjects(); return false; }
            case "projectChoices": if ((now - choicesAt).TotalSeconds > 60) choicesAt = DateTime.MinValue; return false;
            case "grammarPick": case "grammarUngot": case "grammarKeep": case "grammarPark": case "grammarLabel": GrammarDo(c); return false;
            case "achieve": achieveAt = DateTime.MinValue; return false; case "goalSet": case "goalClear": case "goalSettle": case "achieveUnvoiced": case "achieveSeen": AchieveDo(c); return false;
            case "looseDay": case "looseBook": case "looseSent": LooseDo(c); return false;
            case "titleCover": case "titleLine": OwnDo(c); return false;
            case "readathonAdd": {
                // A day from midnight, or from the hour that was picked, by this computer's clock.
                int h = c.I("hour"); if (!Dt.IsDay(c.S("day")) || h < 0 || h > 23) return false; var a = Dt.Of(c.S("day")).AddHours(h); if (a.AddDays(1) <= now) return false; Func<DateTime, string> at = d => new DateTimeOffset(DateTime.SpecifyKind(d, DateTimeKind.Local)).ToString("yyyy-MM-dd'T'HH:mm:sszzz", System.Globalization.CultureInfo.InvariantCulture); string s = at(a), e = at(a.AddDays(1));
                var l = new List<string>(Gate.Lines(RaBook)); if (l.Exists(x => x.Trim().StartsWith(s))) return false; while (l.Count > 0 && l[l.Count - 1] == "") l.RemoveAt(l.Count - 1); l.Add(s + "\t" + e); Gate.Write(RaBook, string.Join("\r\n", l.ToArray())); Gate.Log("readathon scheduled: " + s + " to " + e); return false;
            }
            case "readathonRemove": { if (!Waits && CanFree) { RemoveReadathon(c.S("start")); return false; } foreach (var x in Set.Os("pending")) if (x.S("key") == "readathonRemove" && x.S("value") == c.S("start")) return false; Set.A("pending").Add(new Jo().Set("key", "readathonRemove").Set("value", c.S("start")).Set("at", Later)); SaveSettings(); Gate.Log("readathon removal asked for: " + c.S("start")); return false; }
            case "readathonKeep": Set.A("pending").RemoveAll(x => ((Jo)x).S("key") == "readathonRemove" && ((Jo)x).S("value") == c.S("start")); SaveSettings(); Gate.Log("readathon kept: " + c.S("start")); return false;
            case "readathon": if (!raOn && !Never) { var u = c.T("until"); if (u <= now) u = null; StartReadathon(u); Gate.Log("readathon on until " + (u != null ? Dt.Fmt(u.Value, "ddd h:mmtt") : "next wake-up")); } return false;
            case "startDay":
                if (WakeReady()) {
                    string was = dayId; bool byHand = day.ClosedBy == "manual"; Gate.Log(string.Format("new gate-day: started from the wake-up screen ({0:N1} h after the last day closed)", (now - day.ClosedAt.Value).TotalHours));
                    day.CountFrom = day.ClosedAt.Value; day.Start = now; day.ClosedAt = null; day.ClosedBy = ""; SaveDay(day); dayId = IdOf(day.Start); t = CopyDate(NewToday(dayId), t); fresh = true; reportsAt = DateTime.MinValue; t.ReadHigh = 0;
                    if (c.B("check") && Set.S("check") != "") { t.CheckAt = now; Gate.Log("morning check: " + Set.S("check")); }
                    if (byHand && raOn && raUntil == null) { var ra = Gate.ReadJo(RaFile); if (ra != null && ra.S("dayId") == was) StartReadathon(null); }   // starting a new day by hand isn't a way out of one
                    bell.Set();
                }
                if (day.ClosedAt == null && !t.TargetSet) { t.TargetSet = true; Gate.Log("target for today: " + Words.HmPlain(t.Target)); } return true;
            case "endDay": if (day.ClosedAt == null && !Auto) { day.ClosedAt = now; day.ClosedBy = "bed"; SaveDay(day); t.BreakAsked = null; t.BreakStart = null; t.RoughUntil = null; Gate.Log("day ended: good night (" + Words.HmPlain(t.ReadHigh) + " read)"); RebuildWeek(); } return true;
            case "reopenDay": if (day.ClosedAt != null && day.ClosedBy == "bed" && (now - day.ClosedAt.Value).TotalHours < BedGapHours) { day.ClosedAt = null; day.ClosedBy = ""; SaveDay(day); Gate.Log("day picked back up"); } return true;
            case "newDayNow": if (day.ClosedAt == null && !Auto) { day.ClosedAt = now; day.ClosedBy = "manual"; SaveDay(day); RebuildWeek(); t.BreakAsked = null; t.BreakStart = null; Gate.Log("day closed by hand (start a new day now)"); } return true;
            case "breakStart": if (!Never && t.BreakAsked == null && day.ClosedAt == null && jitenMet && bankSec >= 30 && failOpen == "") { t.BreakAsked = now; t.BreakWarned = bankSec <= 90; Gate.Log("break asked for (" + Words.HmPlain(bankSec / 60) + " in the bank)"); } return true;
            case "breakStop": if (t.BreakAsked != null) { t.BreakAsked = null; t.BreakStart = null; Gate.Log("break ended early (" + Words.HmPlain(bankSec / 60) + " left in the bank)"); } return true;
            case "checkinSave": SaveCheckin(c); return false;
            case "report": ReportDo(c); return false;
            case "shutAdd": case "shutRemove": ShutDo(c); return false;
            case "link": LinkDo(c); return true; case "welcomeDaily": case "welcomeWhen": case "welcomeDone": WelcomeDo(c); return true;
            case "renew": lastRenew = DateTime.MinValue; return false;   // before an update: the lock is made as long as it gets
            case "ctForget": if (!File.Exists(ct)) { Set["ctSeen"] = false; SaveSettings(); Gate.Log("Cold Turkey: not used any more"); } return false;
#if TESTING
            case "hang": Thread.Sleep(c.I("sec") * 1000); return false;
#endif
        }
        return false;
    }

    // ================= before midnight =================
    void Midnight() {
        if (Gate.Dry || Welcoming || Set.S("ntCheckAt") == "" || string.CompareOrdinal(now.ToString("HH:mm"), Set.S("ntCheckAt")) < 0 || midnightOn == calToday) return; midnightOn = calToday; if (ShownToday("midnight")) return; MarkShown("midnight"); string d = calToday; var n = now;
        ThreadPool.QueueUserWorkItem(_ => {
            bool? logged = null; string why = "";
            try {
                if (Web.HasKey("NihongoTracker")) {
                    var me = Web.Nt("GET", "/users/me").Json() as Jo; string u = me == null ? "" : me.S("username") != "" ? me.S("username") : me.O("user") != null ? me.O("user").S("username") : "";
                    if (u == "") why = "couldn't find your username"; else { var r = Web.Nt("GET", "/users/" + Uri.EscapeDataString(u) + "/logs?limit=5&start=" + Uri.EscapeDataString(Dt.UtcIso(n.Date)) + "&end=" + Uri.EscapeDataString(Dt.UtcIso(n.AddMinutes(1)))); if (!r.Ok) why = "(" + r.Status + ")"; else { logged = false; foreach (var x in Web.List(r.Json())) { var l = x as Jo; var ld = l == null ? null : l.T("date"); if (ld != null && Dt.Day(ld.Value) == d) logged = true; } } }
                    ntCheck = new Jo().Set("at", Dt.Iso(n)).Set("ok", logged != null).Set("err", why);
                }
            } catch (Exception e) { why = e.Message; }
            bool jl = jitenDoneFor != d && jitenAns == false, nl = logged == false; string away = Words.HmPlain((n.Date.AddDays(1) - n).TotalMinutes) + " away", dn = Dt.Weekday(n), cards = jitenDue == null ? "Some cards are" : jitenDue == 1 ? "1 card is" : jitenDue + " cards are";
            if (jl || nl) Gate.Log("before midnight: " + (jl ? "Jiten has " + jitenDue + " due" : "") + (jl && nl ? ", and " : "") + (nl ? "NihongoTracker has nothing for today yet" : "") + " (pop-up)");
            if (jl && nl) Say("Two things before midnight.", cards + " still due on Jiten, and NihongoTracker has nothing for " + dn + " yet. Midnight is " + away + ".\n\nFor NihongoTracker, anything counts, even one anime episode.");
            else if (jl) Say("Jiten before midnight.", cards + " still due on Jiten, and midnight is " + away + "."); else if (nl) Say("Nothing logged for today yet.", "NihongoTracker has nothing for " + dn + " so far, and midnight is " + away + ".\n\nAnything counts, even one anime episode.");
        });
    }

    // ================= what the window shows =================
    Jo Health() {
        if ((now - healthAt).TotalSeconds >= 60) { healthAt = now; healthFiles = new Jo(); try { foreach (var f in Directory.GetFiles(Gate.D("health"), "*.json")) { var j = Gate.ReadJo(f); if (j != null) healthFiles[Path.GetFileNameWithoutExtension(f)] = j; } } catch { } }
        var wk = Dt.Wed(now); var last = wk.AddDays(-7); string miss = null; if (last >= firstReportWeek && now >= wk.AddHours(3) && (now - startedAt).TotalHours >= 1 && !HasWeek(last)) miss = Dt.Day(last);
        var sp = new List<double>(speed);
        return new Jo().Set("version", Gate.Version).Set("since", Dt.Iso(startedAt)).Set("nightlyAt", Dt.IsoOr(nightlyAt)).Set("weeklyMissing", miss).Set("speed", sp.Count < 5 ? null : new Jo().Set("median", Math.Round(Mid(sp), 2)).Set("n", sp.Count))
            .Set("hoshi", new Jo().Set("ok", Dt.IsoOr(hoshi.OkAt)).Set("bad", Dt.IsoOr(hoshi.BadSince)).Set("books", hoshi.Books.Count).Set("err", hoshi.Why).Set("old", hoshi.OldBad).Set("off", hoshi.Off))
            .Set("gsm", new Jo().Set("ok", Dt.IsoOr(gsm.OkAt)).Set("bad", Dt.IsoOr(gsm.BadSince)).Set("missing", gsm.Missing).Set("err", gsm.Why).Set("off", gsm.Off))
            .Set("audio", new Jo().Set("ok", Dt.IsoOr(hoshi.AudioOkAt)).Set("bad", Dt.IsoOr(hoshi.AudioBadSince)).Set("books", hoshi.AudioBooks).Set("lastPlayed", Dt.IsoOr(hoshi.AudioLast)).Set("err", hoshi.AudioWhy))
            .Set("ct", new Jo().Set("ok", Dt.IsoOr(ctOkAt)).Set("bad", Dt.IsoOr(ctBad)).Set("found", File.Exists(ct)).Set("seen", Set.B("ctSeen")).Set("holding", holding == true).Set("err", ctWhy).Set("gone", Turkey.Gone(Block)).Set("block", Block)).Set("jiten", new Jo().Set("ok", Dt.IsoOr(jitenOkAt)).Set("bad", Dt.IsoOr(jitenBad)).Set("key", Web.HasKey("Jiten")).Set("stuck", Keys.Stuck("Jiten")).Set("err", jitenWhy))
            .Set("shut", new Jo().Set("bad", Dt.IsoOr(shut.BadSince)).Set("name", shut.Bad).Set("err", shut.BadWhy)).Set("nt", ntCheck).Set("loop", loopErr).Set("files", healthFiles);
    }
    DateTime healthAt = DateTime.MinValue; Jo healthFiles = new Jo(); DateTime localAt = DateTime.MinValue; Jo local; string stateKey = "";
    void Publish(Jo ps, bool closed, bool? jit, bool jitenMet, double read, double novel, double vn, double dMin, double dNovel, double dVn, int need, bool roughOpen, double counts) {
        if ((now - localAt).TotalSeconds >= 60) { localAt = now; try { local = CheckinDue(); } catch { local = null; } }
        string br = t.BreakStart != null ? "running" : t.BreakAsked != null ? "starting" : "none"; var ses = new List<Sess>(hoshiAll.FindAll(s => s.Start >= day.CountFrom)); foreach (var s in vnAll) if (s.Start >= day.CountFrom) ses.Add(s); ses.Sort((a, b) => a.Start.CompareTo(b.Start));
        var sl = new List<object>(); foreach (var s in ses) sl.Add(new Jo().Set("key", s.Key).Set("title", s.Title).Set("src", s.Src).Set("start", Dt.Iso(s.Start)).Set("end", Dt.Iso(s.End)).Set("date", Dt.Day(s.Start)).Set("min", s.Min).Set("chars", s.Chars).Set("kind", s.Kind).Set("loose", s.As).Set("raw", s.Raw));
        string bank = Words.HmPlain(bankSec / 60); var cov = Covers();
        string tray = Welcoming ? "Reading Gate · not set up yet" : closed ? "Reading Gate · the day is closed" : Never ? "Reading Gate · " + Words.HmPlain(dMin) + " read today" + (fullOpen ? ", and that’s the day" : ", " + Words.HmPlain(Math.Ceiling(dayLeft - 0.02)) + " to go") : fullOpen && Hand ? "Reading Gate · open until you lock it" : fullOpen ? "Reading Gate · " + Words.HmPlain(read) + " read · open for the day" : heldOpen ? "Reading Gate · still open from " + Dt.Weekday(Dt.Of(t.OpenDate)) : roughOpen ? "Reading Gate · open until " + Dt.Time(t.RoughUntil.Value) : t.BreakStart != null ? "Reading Gate · on a break · " + bank + " left" : dayLeft > 0 ? "Reading Gate · 5m at a time · bank " + bank : "Reading Gate · Jiten cards left · bank " + bank;
        var nx = Set.O("dailyNext"); bool offer = !closed && OfferUp(), trip = !closed && Tripped();
        var set = new Jo().Set("earnRate", Set.N("earnRate")).Set("jiten", Set.B("jiten")).Set("ntCheckAt", Set.S("ntCheckAt")).Set("check", Set.S("check")).Set("weekly", Set.B("weekly")).Set("weeklyDay", Set.I("weeklyDay")).Set("patch", Set.B("patch")).Set("boss", Set.S("boss")).Set("bossGoal", Set.S("bossGoal")).Set("programs", ShutList()).Set("waits", Waits).Set("when", Set.S("when")).Set("whenTill", Trying ? Dt.Add(Set.S("whenSince"), TryDays) : null).Set("pending", new List<object>(Set.A("pending"))).Set("readathons", RaList());
        var st = new Jo().Set("updated", Dt.Iso(now)).Set("hand", Hand).Set("never", Never).Set("press", PressState()).Set("dayStart", Dt.Iso(day.Start)).Set("dayId", dayId).Set("target", t.Target).Set("need", need).Set("left", Math.Round(dayLeft, 2)).Set("all", Math.Round(dayAll, 2)).Set("round", round).Set("asks", asks).Set("readOk", counts >= need).Set("only", onlyFirm ? new List<object>(firmDue.ToArray()) : new List<object>()).Set("read", readToday).Set("covers", cov).Set("carry", t.CarryFor == calToday ? t.Carry : 0).Set("minTarget", Floor)
            .Set("amount", new Jo().Set("daily", Daily).Set("next", nx == null ? null : (object)nx.I("value")).Set("min", Floor).Set("step", AmountStep).Set("offer", offer).Set("met", offer ? MetOf7() : 0)).Set("trip", trip).Set("rough", Rough).Set("roughUntil", Dt.IsoOr(t.RoughUntil)).Set("roughOpen", roughOpen)
            .Set("novelMin", Math.Round(novel, 1)).Set("vnMin", Math.Round(vn, 1)).Set("readMin", Math.Round(read, 1)).Set("dateMin", Math.Round(dMin, 1)).Set("dateNovel", Math.Round(dNovel, 1)).Set("dateVn", Math.Round(dVn, 1)).Set("check", Set.S("check")).Set("checkAt", Dt.IsoOr(t.CheckAt))
            .Set("jiten", jit == null ? "unknown" : jit == true ? "done" : "due").Set("jitenDue", jitenDue.HasValue ? (object)jitenDue.Value : null).Set("jitenMet", jitenMet).Set("earnedSec", Math.Round(earned)).Set("spentSec", Math.Round(t.SpentSec)).Set("bankSec", Math.Round(bankSec)).Set("breakState", br).Set("breakStartsInSec", br == "starting" && ctHere ? Math.Max(0, Math.Ceiling((lockUntil.AddSeconds(2) - DateTime.UtcNow).TotalSeconds)) : 0)
            .Set("fullOpen", fullOpen || heldOpen).Set("heldOpen", heldOpen).Set("openDate", t.OpenDate).Set("calDate", calToday).Set("locked", holding == true).Set("failOpen", failOpen).Set("readathon", raOn).Set("readathonUntil", raOn ? Dt.IsoOr(raUntil) : null).Set("breaks", t.Breaks).Set("countFrom", Dt.Iso(day.CountFrom))
            .Set("closed", closed).Set("closedAt", Dt.IsoOr(day.ClosedAt)).Set("closedBy", day.ClosedBy).Set("wakeReady", WakeReady()).Set("canReopen", closed && day.ClosedBy == "bed" && (now - day.ClosedAt.Value).TotalHours < BedGapHours)
            .Set("welcome", Welcoming).Set("links", LinkState()).Set("ntKey", Web.HasKey("NihongoTracker")).Set("checkin", Gate.ReadJo(Path.Combine(Gate.Reports, "check-in.json"))).Set("checkinLocal", local).Set("health", Health()).Set("free", CanFree).Set("canPut", CanFree || Fresh).Set("settings", set).Set("earnRate", t.EarnRate).Set("sessions", sl).Set("loose", LooseState()).Set("projects", ps).Set("grammar", GrammarState()).Set("tray", tray).Set("weeks", repCovers);
        State = st;
        // The window is told straight away; the file on disk is only for looking at, so it's written when something changed, or once a minute.
        string key = dMin + "|" + bankSec + "|" + br + fullOpen + heldOpen + closed + need + jitenDue + Math.Round(dayLeft, 1) + "|" + projLeft.Count;
        if (key != stateKey || (now - stateAt).TotalSeconds >= 60) {
            stateKey = key; stateAt = now; Gate.Write(Gate.D("gate-state.json"), J.Write(st, false));
            Gate.Write(Gate.D("status.txt"), StatusText(dMin, need, read));
        }
        var ev = Changed; if (ev != null) ev();
    }
    public string StatusText(double dMin, int need, double read) {
        bool closed = day.ClosedAt != null; return "Updated " + now.ToString("HH:mm:ss") + " - gate-day started " + Dt.Fmt(day.Start, "ddd h:mmtt") + "\r\nRead since midnight: " + Words.HmPlain(dMin) + (Hand ? "" : " of " + Words.HmPlain(need)) + (t.PressAt != null ? " · since the button: " + Words.HmPlain(t.PressHigh) + " of " + Words.HmPlain(need) : "") + " · this gate-day: " + Words.HmPlain(read) + "\r\n"
            + (firmAll > 0 && !Rough ? "Firm: " + (projLeft.Count > 0 ? Words.List(projLeft) + " still to go" : "done for today") + "\r\n" : "") + "Daily amount: " + Words.HmPlain(Daily) + "   Bank: " + Words.HmPlain(bankSec / 60) + "\r\n"
            + StopText() + (Never ? "OPEN - it never locks" : failOpen != "" ? "OPEN - failing open: " + failOpen : closed ? "LOCKED - the day is closed" : fullOpen ? (Hand ? "OPEN until the button is pressed" : "OPEN for the day") : heldOpen ? "OPEN - still open from " + t.OpenDate : t.RoughUntil != null ? "OPEN - an hour off" : t.BreakAsked != null ? "OPEN - on a break" : "LOCKED");
    }
    public string DryRun() { Gate.Dry = true; Tick(); return StatusText(t.DateHigh, Need, t.ReadHigh); }
}
