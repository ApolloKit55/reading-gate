// Reading Gate: projects. Up to three books or games at a time.
//   open   no date. It asks for nothing by itself: reading it is one way to reach the day's amount.
//   date   finish by a date. What's due is fixed when the date starts; missed days spread over the days
//          left, up to half again what the goal asked for a day at the start.
//   rate   a set amount a day, in minutes read. Reading more than that comes off the days after, and a day that's missed never
//          makes the next one bigger. (One from before v45 is in characters, has no minutes set, and still works the way it did.)
// The last two are Firm or Flexible. A Firm title's share has to be read before the Gate opens. It's part of the day's amount,
// not on top of it, and it never moves by itself: when its date can't be met any more, it says so, and changing it stops taking
// a week. A Flexible one doesn't hold the Gate, and its date moves instead. One from before v46.3 doesn't say, so it's Firm.
// Books go by Hoshi's bookmark, as long as what Hoshi has counted you reading backs it up. A jump isn't reading.
// Games count the characters Game Sentence Miner has logged.
// A book is as long as its main text, without the afterword or anything after that (Ends.cs).
// A book that was read loosely to the end (Loose.cs) starts over from its first page when it's taken out again.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

public class Pending { public string What, Mode = "", By = "", At; public int Rate, Mins; public double Total; public bool Flex; }
public class Snap { public string Day; public double Start, Due, Slope, Pace, Stop, Plain; public double? Gb, Read; }   // Stop: where today's share ends, when it ends at a stop, and Plain: what the share was before that (Stops.cs).   // Read: what Hoshi had counted in the book by the end of the date before
public class Project {
    public string Id, Name, Title, Key, Src, Mode, By = "", TotalFrom = "", Added, ADay = "", Done = "", DoneDay = "", Ahead = "off", Was = "";   // Was: the date it had before it moved or passed, until the card has said so
    public bool Flex; public static volatile bool Soft;   // Soft: the Gate never locks, so there's nothing for a Firm title to hold. It keeps what it was, for later
    public bool Moves { get { return Flex || Soft; } } public bool Firm { get { return Mode != "open" && !Moves; } } public static string Shown(string mode, bool flex) { return Soft ? "" : Kind(mode, flex); } public static string Kind(string mode, bool flex) { return mode == "open" || mode == "" ? "" : flex ? "flexible" : "firm"; }
    public int Rate, Mins, Deck; public double Total, APos, Base, Reach, Buf; public string BufDay = "";   // Buf: minutes read ahead on a set amount, as that date began
    public double? FromPos, FromRead; public List<Pending> Pend = new List<Pending>(); public Snap Snap;
    // as of this check
    public string MetOn = ""; public double MetDue; public int MetMins;   // the date its share was met, and what the share was, so lines taken out of GSM later can't unmeet it
    public double? Pos; public string Err = ""; public double ReadToday; public DateTime? ErrSince, WaitSince;
    public bool IsBook { get { return Src == "hoshi"; } }
    public Jo ToJo() {
        var p = new List<object>(); foreach (var x in Pend) p.Add(new Jo().Set("what", x.What).Set("mode", x.Mode).Set("by", x.By).Set("rate", x.Rate).Set("mins", x.Mins).Set("total", x.Total).Set("kind", Kind(x.Mode, x.Flex)).Set("at", x.At));
        var j = new Jo().Set("id", Id).Set("name", Name).Set("title", Title).Set("key", Key).Set("src", Src).Set("gameId", "").Set("mode", Mode).Set("by", By).Set("rate", Rate).Set("mins", Mins).Set("kind", Kind(Mode, Flex)).Set("was", Was).Set("total", Total).Set("totalFrom", TotalFrom).Set("deck", Deck)
            .Set("added", Added).Set("aDay", ADay).Set("aPos", APos).Set("baseSlope", Base).Set("done", Done).Set("doneDay", DoneDay).Set("reach", Reach).Set("fromPos", FromPos.HasValue ? (object)FromPos.Value : null).Set("fromRead", FromRead.HasValue ? (object)FromRead.Value : null).Set("ahead", Ahead).Set("buf", Math.Round(Buf, 2)).Set("bufDay", BufDay).Set("metOn", MetOn).Set("metDue", MetDue).Set("metMins", MetMins).Set("pending", p);
        return j.Set("snap", Snap == null ? null : new Jo().Set("day", Snap.Day).Set("date", Snap.Day).Set("start", Snap.Start).Set("due", Snap.Due).Set("slope", Snap.Slope).Set("pace", Snap.Pace).Set("stop", Snap.Stop).Set("plain", Snap.Plain).Set("gb", Snap.Gb.HasValue ? (object)Snap.Gb.Value : null).Set("read", Snap.Read.HasValue ? (object)Snap.Read.Value : null));
    }
    public static Project From(Jo j) {
        var p = new Project { Id = j.S("id"), Name = j.S("name"), Title = j.S("title"), Key = j.S("key"), Src = j.S("src"), Mode = j.S("mode"), By = j.S("by"), Rate = j.I("rate"), Mins = j.S("mode") == "rate" ? j.I("mins") : 0, Total = j.N("total"), TotalFrom = j.S("totalFrom"), Deck = j.I("deck"),
            Added = j.S("added"), ADay = j.S("aDay"), APos = j.N("aPos"), Base = j.N("baseSlope"), Done = j.S("done"), DoneDay = j.S("doneDay"), Reach = j.N("reach"), FromPos = j.Has("fromPos") ? (double?)j.N("fromPos") : null, FromRead = j.Has("fromRead") ? (double?)j.N("fromRead") : null, Ahead = j.S("ahead") == "ease" ? "ease" : "off", Flex = j.S("kind") == "flexible", Was = Dt.IsDay(j.S("was")) ? j.S("was") : "", Buf = Math.Max(0, j.N("buf")), BufDay = Dt.IsDay(j.S("bufDay")) ? j.S("bufDay") : "", MetOn = j.S("metOn"), MetDue = j.N("metDue"), MetMins = j.I("metMins") };
        foreach (var x in j.Os("pending")) if (x.S("what") != "") p.Pend.Add(new Pending { What = x.S("what"), Mode = x.S("mode"), By = x.S("by"), Rate = x.I("rate"), Mins = x.I("mins"), Total = x.N("total"), Flex = x.S("kind") == "flexible", At = x.S("at") });
        var s = j.O("snap"); if (s != null && Dt.IsDay(s.S("day"))) p.Snap = new Snap { Day = s.S("day"), Start = s.N("start"), Due = s.N("due"), Slope = s.N("slope"), Pace = s.N("pace"), Stop = s.N("stop"), Plain = s.Has("plain") ? s.N("plain") : s.N("due"), Gb = s.Has("gb") ? (double?)s.N("gb") : null, Read = s.Has("read") ? (double?)s.N("read") : null };
        return p;
    }
}
public class Waiting {
    public string Id, Name = "", Title, Key, Src, By = "", TotalFrom = "", When = "", Added, Missed = "", Asked = "", Ahead = "off"; public int Deck, Mins; public double Total; public bool Flex;   // By and Mins: the finish date or the daily amount it'll have once it starts, if it was given one
    public Jo ToJo() { return new Jo().Set("id", Id).Set("name", Name).Set("title", Title).Set("key", Key).Set("src", Src).Set("shape", "open").Set("by", By).Set("mins", Mins).Set("kind", By == "" && Mins == 0 ? "" : Project.Kind("date", Flex)).Set("total", Total).Set("totalFrom", TotalFrom).Set("deck", Deck).Set("when", When).Set("added", Added).Set("asked", Asked).Set("missed", Missed).Set("ahead", Ahead); }
    public static Waiting From(Jo j) { return new Waiting { Id = j.S("id"), Name = j.S("name"), Title = j.S("title"), Key = j.S("key"), Src = j.S("src"), By = Dt.IsDay(j.S("by")) ? j.S("by") : "", Mins = Dt.IsDay(j.S("by")) ? 0 : j.I("mins"), Flex = j.S("kind") == "flexible", Total = j.N("total"), TotalFrom = j.S("totalFrom"), Deck = j.I("deck"), When = j.S("when"), Added = j.S("added"), Asked = j.S("asked"), Missed = j.S("missed"), Ahead = j.S("ahead") == "ease" ? "ease" : "off" }; }
}

public partial class Engine {
    public const int Slots = 3; const double CatchUpMax = 1.5; const int GraceMin = 60; public const double BookPace = 140, GamePace = 200;   // characters a minute, until there's enough reading to go by
    public List<Project> Projects = new List<Project>(); public List<Waiting> WaitList = new List<Waiting>(); public List<Jo> History = new List<Jo>();
    bool projBroken, projDirty; DateTime reachSavedAt = DateTime.MinValue;
    // The Firm titles, for the date: whether every share is met, whether one can't be read, what's left in words, the ones still
    // to go, and all of it in minutes: what's left, and the whole.
    bool projMet = true, projFallback; readonly List<string> projLeft = new List<string>(), firmDue = new List<string>(); double firmLeft, firmAll;
    string ProjFile { get { return Gate.D("projects.json"); } }

    void LoadProjects() {
        if (!File.Exists(ProjFile) && !File.Exists(ProjFile + ".bak")) return;
        foreach (var f in new[] { ProjFile, ProjFile + ".bak" }) {
            if (!File.Exists(f)) continue;
            try {
                var j = J.Obj(Gate.Read(f)); Projects.Clear(); WaitList.Clear(); History.Clear();
                foreach (var x in j.Os("projects")) if (x.S("id") != "" && x.S("key") != "") Projects.Add(Project.From(x));
                foreach (var x in j.Os("waiting")) if (x.S("id") != "" && x.S("key") != "") WaitList.Add(Waiting.From(x));
                foreach (var x in j.Os("history")) History.Add(x);
                if (f != ProjFile) Gate.Log("projects file unreadable, so the copy from the last save is in use");
                return;
            } catch (Exception e) { Gate.Log("projects file unreadable (" + f + "): " + e.Message); }
        }
        projBroken = true;   // nothing gets saved over a file that couldn't be read
    }
    void SaveProjects() {
        projDirty = false; if (projBroken || Gate.Dry) return;
        try { if (File.Exists(ProjFile)) File.Copy(ProjFile, ProjFile + ".bak", true); } catch { }
        var a = new List<object>(); foreach (var p in Projects) a.Add(p.ToJo()); var w = new List<object>(); foreach (var x in WaitList) w.Add(x.ToJo()); var h = new List<object>(); foreach (var x in History) h.Add(x);
        Gate.Write(ProjFile, J.Write(new Jo().Set("dayId", calToday).Set("date", calToday).Set("cal", calToday).Set("names", "titles").Set("projects", a).Set("waiting", w).Set("history", h)));
    }
    public List<Project> Active() { return Projects.FindAll(p => p.Done == ""); }
    Project FindP(string id) { return Projects.Find(p => p.Id == id); }
    string NewId(string pre) { string b = pre + now.ToString("yyyyMMddHHmmss"), id = b; int n = 1; while (Projects.Exists(p => p.Id == id) || WaitList.Exists(w => w.Id == id)) id = b + "-" + (++n); return id; }

    // ---- the line a dated project climbs ----
    double Slope(Project p) {
        if (p.Mode == "date" && p.By != "" && p.Total > 0 && p.ADay != "") {
            int days = Math.Max(1, Dt.Between(p.ADay, p.By) + 1); double s = Math.Max(0, (p.Total - p.APos) / days);
            return p.Base > 0 && s > p.Base * CatchUpMax + 0.01 ? p.Base * CatchUpMax : s;
        }
        return p.Mode != "rate" ? 0 : p.Mins > 0 ? p.Mins * PaceOf(p) : p.Rate;
    }
    // A set amount a day goes by the minutes read in it since midnight, whatever pace that was at.
    static bool Amount(int m) { return m >= AmountStep && m <= 240 && m % AmountStep == 0; }
    double MinToday(string key) { double m = 0; foreach (var s in key.StartsWith("gsm:") ? vnAll : hoshiAll) if (s.Key == key && !s.Loose && s.End > now.Date) m += s.Min * Reading.Part(s, now.Date); return m + 0.02; }
    // Reading past the amount is kept, and comes off the days after. A day that's short of it uses up what was kept, unless the
    // title is Flexible: then a missed day costs nothing. It's added up again from the reading itself, a week back, so minutes
    // that reach Hoshi's stats late still get in.
    static double Over(double had, double read, int mins, bool flex) { double n = had + read - mins; return n >= -0.05 ? Math.Max(0, n) : flex ? had : 0; }
    double Kept(Project p, string day) {
        if (p.Mins <= 0 || p.BufDay == "" || Dt.Between(p.BufDay, day) <= 0) return p.Mins > 0 ? p.Buf : 0; var from = Dt.Of(p.BufDay); var l = new List<Sess>(); var b = hoshi.ByKey(p.Key);
        if (b != null) { foreach (var r in b.Rows) { if (r.End <= from) break; if (LooseAs(p.Key, r.Start) == "") l.Add(r); } } else foreach (var s in vnMonth) if (s.Key == p.Key && s.End > from) l.Add(s);
        var by = Reading.ByDay(l); double v = p.Buf; for (string d = p.BufDay; string.CompareOrdinal(d, day) < 0; d = Dt.Add(d, 1)) { double m; by.TryGetValue(d, out m); v = Over(v, m, p.Mins, p.Moves); } return v;
    }
    double Want(Project p) { return Math.Max(0, p.Mins - Kept(p, calToday)); }   // what a set amount still asks of today
    // A title's share for today, in minutes: all of it, and what's still to go.
    double ShareAll(Project p) { return p.Mode == "open" || p.Snap == null || p.Snap.Day != calToday ? 0 : p.Snap.Stop > 0 ? (p.Snap.Stop - p.Snap.Start) / PaceOf(p) : p.Mins > 0 ? Math.Min(Want(p), MinToday(p.Key) + Rest(p)) : p.Snap.Due / PaceOf(p); }
    // What's left of a book, in minutes, so its last day asks for no more than there is. A VN's length is only a guess, so it doesn't count.
    double Rest(Project p) { return p.IsBook && p.Total > 0 && p.Pos != null ? Math.Max(0, p.Total - p.Pos.Value) / PaceOf(p) : double.MaxValue; }
    // It would take more than half again what it asked at the start to make the date.
    bool TooMuch(Project p) { return p.Mode == "date" && p.By != "" && p.Total > 0 && p.ADay != "" && p.Base > 0 && (p.Total - p.APos) / Math.Max(1, Dt.Between(p.ADay, p.By) + 1) > p.Base * CatchUpMax + 0.01; }
    bool NoFit(Project p) { return p.Done == "" && p.Firm && TooMuch(p); }   // a Firm date that can't be met any more
    // When it would finish, at the most it asks for.
    string Projected(Project p) { double sl = Slope(p); if (p.Mode != "date" || p.ADay == "" || p.Total <= 0 || sl <= 0) return ""; return Dt.Add(p.ADay, (int)Math.Max(0, Math.Ceiling((p.Total - p.APos) / sl - 0.001) - 1)); }
    // A Flexible date moves as far as it takes for a day to ask what it did at the start.
    void MoveBy(Project p, string day, double start, bool quiet) {
        p.ADay = day; p.APos = start; if (Dt.Between(p.By, day) <= 0 && !TooMuch(p)) return; string old = p.By; p.By = Dt.Add(day, Math.Max(1, (int)Math.Ceiling((p.Total - start) / p.Base - 0.001)) - 1); if (p.Was == "") p.Was = old;
        if (!quiet) Gate.Log("project " + p.Name + ": too far behind for " + old + ", and it's Flexible, so its date is " + p.By + " now");
    }
    double PaceOf(Project p) { return p.Snap != null && p.Snap.Pace > 0 ? p.Snap.Pace : p.IsBook ? BookPace : GamePace; }
    // Minutes still to read of a title's share for today, going by its usual pace.
    double ShareLeft(Project p) { return p.Mode == "open" || p.Snap == null || p.Snap.Day != calToday || p.Pos == null ? 0 : p.Snap.Stop > 0 ? ToStop(p) : p.Mins > 0 ? Math.Min(Rest(p), Math.Max(0, Want(p) - MinToday(p.Key))) : Math.Max(0, p.Snap.Due - Progress(p)) / PaceOf(p); }
    void SetBase(Project p) { p.Base = 0; if (p.ADay != "") p.Base = Slope(p); }
    double LineAt(Project p, string day) { double v = p.APos + Slope(p) * (Dt.Between(p.ADay, day) + 1); return p.Total > 0 ? Math.Min(v, p.Total) : v; }
    // What a goal would ask a day if its line started today.
    double Ask(string mode, string by, int rate, double total, double from) {
        if (mode == "date") { int d = Dt.Between(calToday, by) + 1; return d < 1 ? double.MaxValue : Math.Max(0, (total - from) / d); }
        return mode == "rate" ? rate : 0;
    }
    double From(Project p) {
        double s = p.Snap != null && p.Snap.Day == calToday ? p.Snap.Start : p.Pos.HasValue ? p.Pos.Value : p.APos;
        if (p.ADay != "" && p.Ahead != "ease" && p.Mode != "open") { double y = LineAt(p, Dt.Add(calToday, -1)); if (y < s) s = y; }
        return s;
    }
    public static string Goal(string mode, string by, int rate, int mins, bool flex) { return mode == "open" ? "no date" : (mode == "date" ? "finish by " + by : (mins > 0 ? Words.HmPlain(mins) : Words.N0(rate)) + " a day") + (flex ? ", Flexible" : ", Firm"); }
    // The date's due, fixed for the date. Returns "rebased", "eased", or "moved" when the line started over.
    string TakeSnap(Project p, string day, double start, double pace, bool quiet) {
        string how = "";
        if (p.Mode == "date" && p.By != "" && Dt.Between(p.By, day) > 0) {
            if (p.Moves && p.Base > 0 && p.Total > start + 0.5) { MoveBy(p, day, start, quiet); how = "moved"; }
            else { if (!quiet) Gate.Log("project " + p.Name + ": " + p.By + " has passed, so it has no date now"); p.Was = p.By; p.Mode = "open"; p.By = ""; p.ADay = ""; p.Base = 0; p.Flex = false; }
        }
        double due = 0, sl = 0;
        if (p.Mode == "rate" && p.Mins > 0) { 
            p.ADay = day; p.APos = start; if (p.BufDay == "") { p.BufDay = day; p.Buf = 0; } else if (Dt.Between(p.BufDay, day) > 7) { string wk = Dt.Add(day, -7); p.Buf = Kept(p, wk); p.BufDay = wk; }
            double pc = pace > 0 ? pace : p.IsBook ? BookPace : GamePace; sl = Math.Round(p.Mins * pc); due = Math.Round(Math.Max(0, p.Mins - Kept(p, day)) * pc); p.Rate = (int)sl;
        }   // the characters are only a rough idea of it
        else if (p.Mode != "open") {
            double last = p.Base > 0 ? p.Base : p.Snap != null && p.Snap.Slope > 0 ? p.Snap.Slope : p.Rate;
            string yday = Dt.Add(day, -1);
            if (p.ADay == "") { p.ADay = day; p.APos = start; SetBase(p); }
            else if (Dt.Between(p.ADay, day) >= 1 && start < LineAt(p, yday) - 0.5) { p.ADay = day; p.APos = start; how = "rebased"; }
            else if (p.Ahead == "ease" && Dt.Between(p.ADay, day) >= 1 && start > LineAt(p, yday) + 0.5 && !(p.Total > 0 && start >= p.Total - 0.5)) { p.ADay = day; p.APos = start; how = "eased"; }
            if (p.Moves && TooMuch(p)) { MoveBy(p, day, start, quiet); how = "moved"; }
            due = Math.Max(0, LineAt(p, day) - start); if (p.Total > 0) due = Math.Min(due, Math.Max(0, p.Total - start));
            sl = Slope(p);
            if (!p.IsBook && p.Total > 0 && start >= p.Total - 0.5 && last > 0) { due = last; sl = last; }   // past its count isn't finished until you say so
            if (sl <= 0) sl = last;
            due = Math.Ceiling(due / 10) * 10;
        }
        p.Snap = new Snap { Day = day, Start = Math.Round(start), Due = due, Slope = Math.Round(sl, 1), Pace = pace, Gb = p.IsBook ? (double?)null : gsm.Extra(p.Key.Substring(4)), Read = p.Snap != null && p.Snap.Day == day ? p.Snap.Read : null };
        BendShare(p); return how;
    }
    // Spreads a lead at once (lighter days), or spends it (days off). Cheap when there's nothing to do.
    bool UseEase(Project p) {
        if (p.Ahead != "ease" || p.Mode == "open" || p.Done != "" || p.ADay == "" || p.Snap == null || p.Snap.Day != calToday) return false;
        if (Dt.Between(p.ADay, calToday) < 1 || (p.Total > 0 && p.Snap.Start >= p.Total - 0.5) || p.Snap.Start <= LineAt(p, Dt.Add(calToday, -1)) + 0.5) return false;
        double was = p.Snap.Due; TakeSnap(p, calToday, p.Snap.Start, p.Snap.Pace, true);
        Gate.Log("project " + p.Name + ": ahead, so the rest is spread over the days left: " + Words.N0(p.Snap.Due) + " due today (it was " + Words.N0(was) + ")"); return true;
    }
    bool UseDaysOff(Project p) {
        if (p.Ahead != "off" || p.Done != "" || p.Mode != "date" || p.By == "" || p.Total <= 0 || p.ADay == "" || p.Snap == null || p.Snap.Day != calToday) return false;
        double st = p.Snap.Start; if (st >= p.Total - 0.5) return false; int n = Dt.Between(calToday, p.By) + 1; if (n < 1) return false;
        double sl = p.Base > 0 ? p.Base : Slope(p); if (sl <= 0) return false;
        double was = p.Snap.Plain, due = Math.Ceiling(Math.Max(0, p.Total - sl * (n - 1) - st) / 10) * 10; if (due >= was) return false;
        p.ADay = Dt.Add(calToday, -1); p.APos = p.Total - sl * (n + 1); TakeSnap(p, calToday, st, p.Snap.Pace, true);
        Gate.Log("project " + p.Name + ": on days off, so today's lead comes off today: " + Words.N0(p.Snap.Due) + " due today (it was " + Words.N0(was) + ")"); return true;
    }
    void UseChange(Project p, string mode, string by, int rate, int mins, double total, bool flex) {
        bool line = mode != p.Mode || by != p.By || mins != p.Mins || (mins == 0 && rate != p.Rate) || total != p.Total; if (mode == "open") flex = false; if (!line && flex == p.Flex) return; p.Was = ""; double kept = Kept(p, calToday);
        if (line) {   // only going from Firm to Flexible, or back, leaves the line as it was, along with what it asked at the start
            double from = From(p); if (mode == "open") { p.ADay = ""; p.Base = 0; } else if (p.ADay != "" || p.Mode == "open") { p.ADay = calToday; p.APos = from; }
            p.Mode = mode; p.By = by; p.Rate = rate; p.Mins = mins; p.Total = total; if (mode != "open") SetBase(p);
        }
        p.Flex = flex; p.Buf = mode == "rate" && mins > 0 ? kept : 0; p.BufDay = mode == "rate" && mins > 0 ? calToday : "";   // what was read ahead stays, whatever the new amount is
        if (p.Snap != null && p.Snap.Day == calToday) TakeSnap(p, calToday, p.Snap.Start, p.Snap.Pace, false);
    }
    bool InGrace(Project p) { var a = Dt.Parse(p.Added); return a != null && (now - a.Value).TotalMinutes < GraceMin; }
    bool Stuck(Project p) { return p.ErrSince != null && (now - p.ErrSince.Value).TotalMinutes >= 60; }
    // Close enough to the end to call it finished by hand: 99% of a book, or half of what a game holds (skipped repeats, optional
    // branches, and OCR gaps keep the count short, and nothing in the data can see a game's last line).
    bool CanFinish(Project p) { if (!p.IsBook && p.Total <= 0) return true; return p.Pos != null && p.Total > 0 && p.Pos >= p.Total * (p.IsBook ? 0.99 : 0.5); }
    DateTime? BackAt(string key) {   // when a finished title can come back as a project
        DateTime? last = null;
        foreach (var h in History) if (h.S("key") == key) { string w = h.S("done") != "" ? h.S("done") : h.S("how") == "shelved" && h.B("quick") ? h.S("ended") : ""; var d = Dt.Parse(w); if (d != null && (last == null || d > last)) last = d; }
        foreach (var p in Projects) if (p.Key == key && p.Done != "") { var d = Dt.Parse(p.Done); if (d != null && (last == null || d > last)) last = d; }
        return Waits && last != null && last.Value.AddDays(WaitDays) > now ? (DateTime?)last.Value.AddDays(WaitDays) : null;
    }
    void Close(Project p, string how, bool quick) {
        History.Add(new Jo().Set("name", p.Name).Set("title", p.Title).Set("key", p.Key).Set("src", p.Src).Set("added", p.Added).Set("ended", Dt.Iso(now)).Set("how", how).Set("done", p.Done).Set("total", p.Total).Set("pos", p.Pos ?? 0.0).Set("quick", quick).Set("loose", LooseRead(p.Key) != null));
        Projects.Remove(p); choicesAt = DateTime.MinValue;
    }
    void Complete(Project p, string why, bool byHand) {
        if (byHand && p.Snap != null && p.Snap.Day == calToday && day.ClosedAt == null) {
            // Finishing one by hand doesn't make the day shorter: what was left of it is any reading from here.
            double left = 0; foreach (var x in Active()) if (x.Firm) left += ShareLeft(x); int m = p.Firm && !Rough && ShareLeft(p) > 0 ? (int)Math.Ceiling((t.Ways.Count > 0 ? dayGot : t.DateHigh) + left - Need - 0.001) : 0;
            if (m > 0) { if (t.CarryFor != calToday) t.Carry = 0; t.Carry += m; t.CarryFor = calToday; why += "; " + Words.HmPlain(m) + " of today's share moves to any reading"; }
        }
        p.Done = Dt.Iso(LastDay(p)); p.DoneDay = dayId; p.Pend.Clear(); Gate.Log("project finished: " + p.Name + why + (Dt.Day(Dt.Parse(p.Done).Value) != calToday ? ", last read " + p.Done.Substring(0, 10) : "")); choicesAt = DateTime.MinValue; achieveAt = DateTime.MinValue;
    }
    void AddProject(Jo c) {
        if (projBroken) return; string key = c.S("key"); bool book = key.StartsWith("hoshi:");
        if (Active().Count >= Slots) { Gate.Log("project not started: all three slots are taken"); return; }
        if (!(book || key.StartsWith("gsm:")) || key.Length < 6 || Active().Exists(p => p.Key == key)) return;
        var back = BackAt(key); if (back != null) { Gate.Log("project not started: " + key + " was finished less than a week ago"); return; }
        string title = book ? Words.CleanTitle(key.Substring(6)) : key.Substring(4), from = ""; double total = 0;
        if (book) { var b = hoshi.ByKey(key); if (b != null) { total = b.Total; if (b.Name != "") title = b.Name; } from = "book"; if (total <= 0) { Gate.Log("project not started: can't find the length of " + title + " in Hoshi"); return; } }
        else { total = Math.Max(0, Math.Round(c.N("total"))); if (total > 0) from = c.S("totalFrom") == "gsm" || c.S("totalFrom") == "jiten" ? c.S("totalFrom") : "typed"; var g = gsm.Find(key); if (g != null && g.Title != "") title = g.Title; }
        string mode = c.S("mode"), by = ""; int rate = 0, mins = 0;
        if (mode == "date") { by = c.S("by"); if (total <= 0 || !Dt.IsDay(by) || Dt.Between(calToday, by) < 0) return; }
        else if (mode == "rate") { mins = c.I("mins"); if (!Amount(mins)) return; }
        else mode = "open"; if (LooseRead(key) != null) { mode = "open"; by = ""; mins = 0; } bool flex = mode != "open" && c.S("kind") == "flexible";   // a loose read has nothing to finish by a date
        string name = Words.OneLine(c.S("name"), 40); if (name == "") name = Words.ShortTitle(title);
        foreach (var old in Projects.FindAll(p => p.Key == key && p.Done != "")) Close(old, "finished", false);   // finished today, and started again
        Projects.Add(new Project { Id = NewId("p"), Name = name, Title = title, Key = key, Src = book ? "hoshi" : "gsm", Mode = mode, By = by, Rate = rate, Mins = mins, Flex = flex, Total = total, TotalFrom = from, Deck = c.I("deck"), Added = Dt.Iso(now), Ahead = c.S("ahead") == "ease" ? "ease" : "off" });
        WaitList.RemoveAll(w => w.Key == key);
        Gate.Log("project started: " + name + " (" + title + "), " + Goal(mode, by, rate, mins, flex) + (total > 0 ? ", " + Words.N0(total) + " in all" : "")); SaveProjects(); fresh = true;
    }
    void ChangeProject(Project p, Jo c) {
        string mode = c.S("mode"), by = c.S("by"); int rate = c.I("rate"), mins = 0; double total = p.Total; if (mode != "open" && LooseRead(p.Key) != null) return;
        if (!p.IsBook && c.Has("total") && c.S("total") != "") total = Math.Max(0, Math.Round(c.N("total")));
        if (mode == "date") { if (total <= 0 || !Dt.IsDay(by) || Dt.Between(calToday, by) < 0) return; rate = 0; } else if (mode == "rate") { mins = c.I("mins"); if (mins > 0 ? !Amount(mins) : rate < 100 || rate > 500000) return; if (mins > 0) rate = (int)Math.Round(mins * PaceOf(p)); by = ""; } else { mode = "open"; by = ""; rate = 0; }
        bool flex = mode != "open" && (c.S("kind") != "" ? c.S("kind") == "flexible" : p.Flex); if (Never && mode != "open" && p.Mode != "open") flex = p.Flex; if (c.S("ahead") != "") p.Ahead = c.S("ahead") == "ease" ? "ease" : "off";
        var old = p.Pend.Find(x => x.What == "change"); p.Pend.RemoveAll(x => x.What == "change");
        if (total != p.Total && !p.IsBook) p.TotalFrom = total > 0 ? "typed" : "";
        double from = From(p), cur = p.Mode == "open" ? 0 : p.ADay != "" ? Slope(p) : Ask(p.Mode, p.By, p.Rate, p.Total, from), nw = Ask(mode, by, rate, total, from);
        // Only a Firm title holds the Gate, so only making one of those easier waits: a later date, a smaller share, Flexible, or no
        // date at all. Once its date can't be met any more, there's nothing left for the wait to protect.
        bool hold = mode != "open" && !flex; if (!hold) nw = 0; bool easier = p.Firm && !InGrace(p) && !NoFit(p) && (!hold || nw < cur - 0.5 || (p.Mode == "date" && mode == "date" && p.Total > 0 && total < p.Total));
        if (easier && (Waits || !CanFree)) {
            string at = Later; if (at != "" && old != null && old.At != "" && nw >= (old.Flex ? 0 : Ask(old.Mode, old.By, old.Mins > 0 ? (int)Math.Round(old.Mins * PaceOf(p)) : old.Rate, old.Total, from)) - 0.5 && total >= old.Total) at = old.At;
            p.Pend.Add(new Pending { What = "change", Mode = mode, By = by, Rate = rate, Mins = mins, Total = total, Flex = flex, At = at });
            Gate.Log("project " + p.Name + ": " + Goal(mode, by, rate, mins, flex) + " asked for; it takes effect " + LaterWords(at));
        } else { UseChange(p, mode, by, rate, mins, total, flex); Gate.Log("project " + p.Name + ": now " + Goal(p.Mode, p.By, p.Rate, p.Mins, p.Flex) + (old != null ? " (the waiting change is off)" : "")); }
        UseEase(p); UseDaysOff(p); SaveProjects();
    }
    // Shelving waits a week, unless it changes nothing about when the Gate opens (no date, or a Flexible one), it's the first hour,
    // it can't be read, or its date can't be met any more.
    bool CanDropNow(Project p) { return !p.Firm || InGrace(p) || Stuck(p) || NoFit(p) || (!Waits && CanFree); }
    static string Soft0(Project p) { return p.Flex ? "Flexible" : "nothing's Firm while it never locks"; }
    void ShelveProject(Project p) {
        if (p.Done != "" || (p.Pend.Exists(x => x.What == "drop") && !CanDropNow(p))) return;
        if (!p.Firm) { Gate.Log("project shelved: " + p.Name + " (" + (p.Mode == "open" ? "no date" : Soft0(p)) + ", so the Gate asks the same)"); Close(p, "shelved", false); }
        else if (NoFit(p)) { Gate.Log("project shelved: " + p.Name + " (" + p.By + " couldn't be met any more)"); Close(p, "shelved", false); }
        else if (InGrace(p)) { Gate.Log("project shelved: " + p.Name + " (within its first hour)"); Close(p, "shelved", false); }
        else if (Stuck(p)) { Gate.Log("project shelved: " + p.Name + " (it couldn't be read)"); Close(p, "shelved", true); }
        else if (CanDropNow(p)) { Gate.Log("project shelved: " + p.Name); Close(p, "shelved", false); }
        else { p.Pend.Add(new Pending { What = "drop", At = Later }); Gate.Log("project " + p.Name + ": shelving it asked for; it leaves " + LaterWords(Later)); }
        SaveProjects();
    }
    bool WaitInput(Waiting w, Jo c) {
        string nm = Words.OneLine(c.S("name"), 40); if (nm != "") w.Name = nm; else if (w.Name == "") w.Name = Words.ShortTitle(w.Title);
        if (w.Src == "gsm" && c.Has("total") && c.S("total") != "") { w.Total = Math.Max(0, Math.Round(c.N("total"))); w.TotalFrom = w.Total > 0 ? (c.S("totalFrom") == "gsm" || c.S("totalFrom") == "jiten" ? c.S("totalFrom") : "typed") : ""; if (c.Has("deck")) w.Deck = c.I("deck"); }
        if (c.Has("by")) { string by = c.S("by"); if (by != "" && (w.Total <= 0 || !Dt.IsDay(by) || Dt.Between(calToday, by) < 0)) return false; int m = by == "" ? c.I("mins") : 0; if (m != 0 && !Amount(m)) return false; bool loose = LooseRead(w.Key) != null; w.By = loose ? "" : by; w.Mins = loose ? 0 : m; w.Flex = (w.By != "" || w.Mins > 0) && c.S("kind") == "flexible"; }
        if (c.S("ahead") != "") w.Ahead = c.S("ahead") == "ease" ? "ease" : "off";
        if (w.Total <= 0) w.By = ""; if (!c.Has("when")) return true; string wh = c.S("when"); if (wh != "" && (!Dt.IsDay(wh) || Dt.Between(calToday, wh) < 0)) return false;
        if (wh != w.When) { w.Asked = ""; w.Missed = ""; } w.When = wh; return true;
    }
    void AddWaiting(Jo c) {
        if (projBroken) return; string key = c.S("key"); bool book = key.StartsWith("hoshi:"); if (!(book || key.StartsWith("gsm:")) || Active().Exists(p => p.Key == key) || WaitList.Exists(x => x.Key == key)) return;
        var w = new Waiting { Id = NewId("w"), Key = key, Src = book ? "hoshi" : "gsm", Title = book ? Words.CleanTitle(key.Substring(6)) : key.Substring(4), Added = Dt.Iso(now) };
        if (book) { var b = hoshi.ByKey(key); if (b == null || b.Total <= 0) return; w.Total = b.Total; if (b.Name != "") w.Title = b.Name; } else { var g = gsm.Find(key); if (g != null && g.Title != "") w.Title = g.Title; }
        if (!WaitInput(w, c)) return; WaitList.Add(w); Gate.Log("waiting: " + w.Name + " (" + w.Title + ")" + (w.When != "" ? ", starting " + w.When : ", no start date")); SaveProjects();
    }
    bool StartWaiting(Waiting w, string why) {
        if (Active().Count >= Slots || BackAt(w.Key) != null) return false;
        bool dated = w.By != "" && Dt.Between(calToday, w.By) >= 0; if (w.By != "" && !dated) Gate.Log("waiting: " + w.Name + "'s finish date, " + w.By + ", has passed, so it starts with no date");
        AddProject(new Jo().Set("key", w.Key).Set("name", w.Name).Set("total", w.Total).Set("totalFrom", w.TotalFrom).Set("deck", w.Deck).Set("mode", dated ? "date" : w.Mins > 0 ? "rate" : "open").Set("by", dated ? w.By : "").Set("mins", w.Mins).Set("kind", w.Flex ? "flexible" : "firm").Set("ahead", w.Ahead));
        bool ok = Active().Exists(p => p.Key == w.Key); if (ok && why != "") Gate.Log("project " + w.Name + " started " + why); return ok;
    }

    // Characters a minute on a title, from its recent reading. 0 when there's too little to go on.
    public double Pace(string key) {
        double m = 0, c = 0; var b = hoshi.ByKey(key);
        if (b != null) { var cut = now.AddDays(-60); var rs = b.Rows.FindAll(r => LooseAs(key, r.Start) == ""); foreach (var r in rs) if (r.Start >= cut) { m += r.Min; c += r.Chars; } if (m < 10) { m = 0; c = 0; foreach (var r in rs) { m += r.Min; c += r.Chars; } } }
        else foreach (var s in vnMonth) if (s.Key == key) { m += s.Min; c += s.Chars; }
        return m >= 10 ? Math.Round(c / m, 1) : 0;
    }
    // Where each project stands right now. An unreadable source keeps its last good position.
    void Positions() {
        foreach (var p in Active()) {
            string err = ""; double? pos = null; double today = 0; bool back = false;
            if (p.IsBook) {
                var b = hoshi.ByKey(p.Key); if (b == null || b.Archived) err = "Hoshi doesn't have it any more, so it may have been archived or renamed"; else { pos = b.HasMark ? b.Pos : 0; if (LooseRead(p.Key) == null && LooseThrough(p.Key) != null) { double got = Counted(b); if (got < b.Total * 0.9) pos = Math.Min(pos.Value, got / 0.95 + Math.Min(200, got)); } today = Reading.Chars(hoshiAll, p.Key, now.Date); }
            } else if (gsm.Missing) err = "can't find GSM's database"; else if (gsm.BadSince != null) err = gsm.Why; else { var g = gsm.Find(p.Key); pos = (g == null ? 0 : g.Chars) + gsm.Extra(p.Key.Substring(4)); }
            if (err != "") { p.Err = err; if (p.ErrSince == null) { p.ErrSince = now; Gate.Log("project " + p.Name + ": can't read how far it's got: " + err); } continue; }
            if (p.ErrSince != null) { p.ErrSince = null; Gate.Log("project " + p.Name + ": readable again"); }
            p.Err = ""; p.ReadToday = today;
            // Going back in a book never takes reading away: it stays at the furthest point counted reading has reached.
            if (p.IsBook && p.Reach > pos) { back = true; pos = p.Reach; }
            p.Pos = pos; if (p.IsBook && !back) NoteTurn(p.Key, pos.Value);
            if (p.IsBook && !back && p.Snap != null && p.Snap.Day == calToday) { double got = p.Snap.Start + Progress(p); if (got > p.Reach + 0.5) { p.Reach = Math.Round(got); if ((now - reachSavedAt).TotalMinutes >= 2) { reachSavedAt = now; projDirty = true; } } }
        }
    }
    double Progress(Project p) {
        if (p.Pos == null || p.Snap == null) return 0; double g = p.Pos.Value - p.Snap.Start;
        if (!p.IsBook && p.Snap.Gb != null) g -= gsm.Extra(p.Key.Substring(4)) - p.Snap.Gb.Value;
        if (p.IsBook) g = Math.Min(g, p.ReadToday / 0.95 + Math.Min(200, p.ReadToday));   // nothing read, nothing counted
        return Math.Max(0, g);
    }
    // Where a book stood when the date began. Hoshi's bookmark is the word on it, up to what Hoshi has counted in the book,
    // looked at two ways: everything since the project started, whatever day it's from, so reading that reaches Hoshi's stats
    // late still gets in, and what's been added since the last date's start, with some room, because the count can run a little
    // short. Past both, a bookmark is a jump. It's never behind where counted reading had already got to.
    double StartOf(Project p) {
        var b = hoshi.ByKey(p.Key); double at = p.Pos.Value - p.ReadToday; if (b == null) return Math.Max(0, at); Anchor(p, b); if (p.Snap == null) return Math.Max(0, at);
        double before = b.ReadChars - p.ReadToday, since = Math.Max(0, before - (p.Snap.Read ?? StartedBefore(b, Dt.Of(p.Snap.Day)))), whole = p.FromPos.Value + before - p.FromRead.Value;
        return Math.Max(p.Snap.Day == calToday ? p.Snap.Start : p.Reach, Math.Max(0, Math.Min(at, Math.Max(whole, p.Snap.Start + since / 0.95 + Math.Min(200, since)))));
    }
    // The place and the count a project started from. One from before these were kept starts at the front of the book when
    // Hoshi's count covers all of it, and otherwise from the last date's start.
    void Anchor(Project p, Book b) {
        if (p.FromPos != null && p.FromRead != null) return; projDirty = true;
        if (p.Snap == null) { p.FromPos = Math.Max(0, p.Pos.Value - p.ReadToday); p.FromRead = b.ReadChars - p.ReadToday; }
        else if (p.Pos.Value <= b.ReadChars + 200) { p.FromPos = 0; p.FromRead = 0; }
        else { p.FromPos = p.Snap.Start; p.FromRead = StartedBefore(b, Dt.Of(p.Snap.Day)); }
    }
    static double StartedBefore(Book b, DateTime d) { double n = 0; foreach (var r in b.Rows) if (r.Start < d) n += r.Chars; return n; }
    static double EndedBefore(Book b, DateTime d) { double n = 0; foreach (var r in b.Rows) if (r.End <= d) n += r.Chars; return n; }
    // Reading from an earlier date that only reached Hoshi's stats after this date's share was set. The start moves up to
    // where the book really stood, and the share is worked out again from there, but it never asks more than it did.
    void LateReading(Project p, Book b) {
        double got = EndedBefore(b, now.Date); if (p.Snap.Read != null && got - p.Snap.Read.Value < 100) return;
        double st = StartOf(p), was = p.Snap.Start, due = p.Snap.Due, stop = p.Snap.Stop; p.Snap.Read = got; projDirty = true; if (st < was + 1) return;
        if (p.ADay == calToday) p.APos = st; TakeSnap(p, calToday, st, p.Snap.Pace, true);
        if (stop > st + 1) { p.Snap.Stop = stop; p.Snap.Due = Math.Round(stop - st); } else if (p.Snap.Due > due) { p.Snap.Due = due; p.Snap.Stop = 0; }   // the stop stays where it was
        Gate.Log("project " + p.Name + ": Hoshi's count backs up its bookmark, so it stands at " + Words.N0(st) + " now (it was " + Words.N0(was) + ")" + (p.Mode == "open" ? "" : "; " + Words.N0(p.Snap.Due) + " due today"));
    }
    // The day's bookkeeping: changes whose week is up, finished books, and each date's dues.
    void UpdateProjects(bool closed) {
        foreach (var p in Projects.ToArray()) {
            if (p.Done != "") { if (p.DoneDay != dayId && !closed) { Close(p, "finished", false); projDirty = true; } continue; }
            if (UseEase(p) | UseDaysOff(p)) projDirty = true;
            foreach (var x in p.Pend.ToArray()) {
                if (!Due(x.At)) continue; p.Pend.Remove(x); projDirty = true; string why = Waits ? " (asked for a week ago)" : " (it was waiting for the Gate to open)";
                if (x.What == "drop") { Gate.Log("project shelved: " + p.Name + why); Close(p, "shelved", false); break; }
                UseChange(p, x.Mode, x.By, x.Rate, x.Mins, x.Total, x.Flex); Gate.Log("project " + p.Name + ": now " + Goal(p.Mode, p.By, p.Rate, p.Mins, p.Flex) + why);
            }
        }
        if (!closed && listsOk && !projBroken) {
            var due = WaitList.FindAll(w => w.When != "" && w.Missed == "" && Dt.Between(w.When, calToday) >= 0); due.Sort((a, b) => string.CompareOrdinal(a.When + a.Added, b.When + b.Added));
            foreach (var w in due) { projDirty = true; if (StartWaiting(w, "on its start date")) Positions(); else { w.Missed = calToday; Gate.Log("waiting: " + w.Name + "'s start date came with no free slot, so it waits for a new date"); } }
        }
        foreach (var p in Active()) {
            if (p.Pos == null || p.Err != "") continue; var b = hoshi.ByKey(p.Key);
            if (p.IsBook && b != null && LooseRead(p.Key) != null) { if (ReadThrough(p, b)) { projDirty = true; continue; } }
            else if (p.IsBook && b != null && Ended(p, b) && Counted(b) >= p.Total * 0.9) { Complete(p, "", false); projDirty = true; continue; }
            if (!listsOk) continue; if (p.Snap != null && p.Snap.Day == calToday) { if (p.IsBook && b != null) LateReading(p, b); continue; }
            double start;
            if (p.IsBook) start = StartOf(p);
            else { var g = gsm.Find(p.Key); start = (g == null ? 0 : gsm.Before(g, calToday)) + gsm.Extra(p.Key.Substring(4)); }
            string how = TakeSnap(p, calToday, start, Pace(p.Key), false); projDirty = true; if (p.IsBook && b != null) p.Snap.Read = EndedBefore(b, now.Date);
            Gate.Log("project " + p.Name + ": " + (p.Mode == "open" ? "no date, so nothing of its own is due" : p.Mins > 0 ? Words.HmPlain(p.Mins) + " due today" : Words.N0(p.Snap.Due) + " due today") + " (" + Words.N0(start) + " so far" + (p.Total > 0 ? " of " + Words.N0(p.Total) : "") + ")"
                + (NoFit(p) ? "; " + p.By + " doesn't fit any more, and at the most it asks for, it would finish " + Projected(p) : how == "eased" ? "; ahead, so the rest is spread over the days left" : how == "rebased" ? "; behind, so the rest is spread over the days left" : ""));
        }
        if (projDirty) SaveProjects();
    }
    // What the window shows, and whether every Firm share is met for the date.
    Jo ProjectsState(bool closed) {
        var list = new List<object>(); projMet = true; projFallback = false; firmLeft = 0; firmAll = 0; projLeft.Clear(); firmDue.Clear();
        foreach (var p in Projects) {
            var s = p.Snap; bool ok = s != null && s.Day == calToday; double prog = ok && p.Pos != null ? Progress(p) : 0; int ahead = 0; bool met = true, failed = false, stuck = false;
            if (ok && p.Pos != null && p.Mode != "open" && p.Mins == 0 && p.Ahead != "ease" && p.ADay != "") { double L = LineAt(p, calToday); if (s.Slope > 0 && p.Pos > L && !(p.Total > 0 && p.Pos >= p.Total)) ahead = (int)Math.Floor((p.Pos.Value - L) / s.Slope); }
            double pace = PaceOf(p), share = ShareAll(p), left = 0;
            if (p.Done == "") {
                failed = p.Err != "" && p.ErrSince != null && (now - p.ErrSince.Value).TotalMinutes >= FailOpenAfter;
                if (!ok && !closed) { if (p.WaitSince == null) p.WaitSince = now; stuck = (now - p.WaitSince.Value).TotalMinutes >= FailOpenAfter; } else p.WaitSince = null;
                bool done = ok && p.Pos != null && (p.Mins > 0 ? ShareLeft(p) <= 0 : prog >= s.Due || AtStop(p)); if (done && p.Mode != "open") { if (p.MetOn != calToday || p.MetDue != s.Due || p.MetMins != p.Mins) { p.MetOn = calToday; p.MetDue = s.Due; p.MetMins = p.Mins; projDirty = true; } } else if (ok && p.MetOn == calToday && s.Due <= p.MetDue && p.Mins <= p.MetMins && (p.Mins > 0) == (p.MetMins > 0)) done = true; met = done || failed || stuck || p.Mode == "open"; if (p.Firm && (failed || stuck) && !done) projFallback = true;
                if (!met) left = ok && p.Pos != null ? ShareLeft(p) : p.Mins > 0 ? p.Mins : share > 0 ? share : 5;   // not known yet counts as one 5m
                if (p.Firm && !failed && !stuck) { firmAll += Math.Max(share, left); firmLeft += left; }
                if (!met && p.Firm && !closed) { projMet = false; firmDue.Add(p.Key); projLeft.Add(ok && p.Pos != null ? Words.HmPlain(Math.Ceiling(left)) + (p.Mins > 0 ? "" : " (" + Words.N0(s.Due - prog) + ")") + " on " + p.Name : p.Name); }
            } else if (p.Firm) firmAll += share;
            string projected = Projected(p);
            var pend = new List<object>(); foreach (var x in p.Pend) pend.Add(new Jo().Set("what", x.What).Set("mode", x.Mode).Set("by", x.By).Set("rate", x.Rate).Set("mins", x.Mins).Set("kind", Project.Shown(x.Mode, x.Flex)).Set("total", x.Total).Set("at", x.At));
            list.Add(new Jo().Set("id", p.Id).Set("name", p.Name).Set("title", p.Title).Set("key", p.Key).Set("src", p.Src).Set("mode", p.Mode).Set("by", p.By).Set("rate", p.Rate).Set("mins", p.Mins).Set("kind", Project.Shown(p.Mode, p.Flex)).Set("was", p.Was).Set("noFit", NoFit(p)).Set("total", Math.Round(p.Total)).Set("totalFrom", p.TotalFrom)
                .Set("pos", p.Pos.HasValue ? (object)Math.Round(p.Pos.Value) : null).Set("err", p.Done == "" ? p.Err : "").Set("errSince", Dt.IsoOr(p.ErrSince)).Set("failed", failed).Set("stuck", stuck && p.Mode != "open").Set("today", ok)
                .Set("start", ok ? (object)s.Start : null).Set("due", ok ? (object)s.Due : null).Set("shareMin", Math.Ceiling(share - 0.001)).Set("leftMin", Math.Ceiling(left - 0.001)).Set("askMin", Math.Ceiling(Slope(p) / pace - 0.001)).Set("progress", Math.Round(prog)).Set("met", met).Set("slope", s != null ? s.Slope : Math.Round(Slope(p), 1)).Set("from", Math.Round(From(p)))
                .Set("ahead", ahead).Set("kept", p.Done == "" && p.Mins > 0 ? Math.Floor(Over(Kept(p, calToday), MinToday(p.Key), p.Mins, true) + 0.05) : 0).Set("aheadAs", p.Ahead).Set("projected", projected != "" && string.CompareOrdinal(projected, p.By) > 0 ? projected : null).Set("pace", s != null ? s.Pace : 0).Set("added", p.Added).Set("done", p.Done == "" ? null : p.Done)
                .Set("loose", LooseRead(p.Key) != null).Set("looseMin", LooseMin(p.Key)).Set("canFinish", p.Done == "" && LooseRead(p.Key) == null && CanFinish(p)).Set("canDropNow", CanDropNow(p)).Set("pending", pend).Set("last", Dt.IsoOr(LastRead(p.Key))));
        }
        // What the next day would ask of each one, for the wake-up screen. A new date's shares aren't fixed until the day starts.
        var preview = new List<object>(); if (closed) { firmLeft = 0; firmAll = 0; }
        if (closed) foreach (var p in Active()) {
            bool known = p.Pos != null && p.Err == ""; var c = p; double left = 0;
            if (known && p.Mode != "open") { if (p.Snap == null || p.Snap.Day != calToday) { c = Project.From(p.ToJo()); c.Pos = p.Pos; TakeSnap(c, calToday, p.IsBook ? StartOf(p) : Math.Max(0, p.Pos.Value - p.ReadToday), p.Snap != null ? p.Snap.Pace : 0, true); left = ShareAll(c); } else left = ShareLeft(p); }
            if (c.Firm && known) { firmLeft += left; firmAll += ShareAll(c); if (left > 0) firmDue.Add(p.Key); }
            preview.Add(new Jo().Set("name", p.Name).Set("key", p.Key).Set("src", p.Src).Set("mode", c.Mode).Set("by", c.By).Set("rate", c.Rate).Set("mins", c.Mins).Set("kind", Project.Shown(c.Mode, c.Flex)).Set("known", known).Set("leftMin", Math.Ceiling(left - 0.001)));
        }
        var wl = new List<object>(); var ws = new List<Waiting>(WaitList); ws.Sort((a, b) => string.CompareOrdinal((a.When == "" ? "9999" : a.When) + a.Added, (b.When == "" ? "9999" : b.When) + b.Added));
        foreach (var w in ws) wl.Add(w.ToJo().Set("kind", w.By == "" && w.Mins == 0 ? "" : Project.Shown("date", w.Flex)).Set("late", w.Missed != "").Set("backAt", Dt.IsoOr(BackAt(w.Key))));
        var shelf = new List<object>(); var fin = new List<object>(); var seen = new HashSet<string>(); foreach (var p in Active()) seen.Add(p.Key); foreach (var w in WaitList) seen.Add(w.Key);
        var seenF = new HashSet<string>(); foreach (var p in Projects) if (p.Done != "") { seenF.Add(p.Key); fin.Add(new Jo().Set("key", p.Key).Set("name", p.Name).Set("title", p.Title).Set("src", p.Src).Set("at", p.Done)); }
        for (int i = History.Count - 1; i >= 0; i--) {
            var h = History[i]; string k = h.S("key"); if (k == "") continue; var o = new Jo().Set("key", k).Set("name", h.S("name")).Set("title", h.S("title")).Set("src", h.S("src")).Set("at", h.S("done") != "" ? h.S("done") : h.S("ended")).Set("total", h.N("total")).Set("pos", h.N("pos")).Set("added", h.S("added")).Set("loose", h.B("loose")).Set("through", h.S("through"));
            if (h.S("how") == "finished" && !h.B("hidden") && seenF.Add(k)) fin.Add(o);
            if (seen.Add(k) && h.S("how") == "shelved" && !h.B("hidden")) shelf.Add(o);
        }
        return new Jo().Set("slots", Slots).Set("date", calToday).Set("broken", projBroken).Set("list", list).Set("preview", preview).Set("waiting", wl).Set("shelf", shelf).Set("finished", fin).Set("unvoiced", Unvoiced()).Set("own", OwnState());
    }
    DateTime? LastRead(string key) {
        var b = hoshi.ByKey(key); if (b != null) return b.Rows.Count > 0 ? (DateTime?)b.Rows[0].End : null; var g = gsm.Find(key); return g != null && g.Last > 0 ? (DateTime?)Dt.FromMs(g.Last * 1000) : null;
    }
}
