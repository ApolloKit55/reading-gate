// Reading Gate: the reports, worked out from the reading itself. A week runs Wednesday to Tuesday, and its numbers are saved once it
// ends (Reports\data\week-*.json), so it opens right away and stays the same. This week so far, and All time, are worked out when
// they're opened. It all runs on threads of its own, so the watcher never waits for it.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

// The reading as it was at one moment, copied on the watcher's thread, for the other threads to work from.
public class Glimpse {
    public class At { public string Title, Key; public double Pct = -1; public List<string> Shelves = new List<string>(); }
    public DateTime Now, AudioSince; public List<Sess> Hoshi; public List<At> Books = new List<At>(); public HashSet<string> Audio = new HashSet<string>(); public string Db = ""; public double Gap; public List<Jo> Logs = new List<Jo>();
}

public partial class Engine {
    public volatile Jo SoFar, Story; public volatile int RepStamp; DateTime storyAt = DateTime.MinValue, soFarAt = DateTime.MinValue;
    // Two lanes: one for the night's work, which can take minutes, and one for whatever is being looked at.
    class Lane {
        readonly Queue<Action> q = new Queue<Action>(); bool busy; readonly ThreadPriority how; public Lane(ThreadPriority p) { how = p; }
        public void Add(Action a) { lock (q) { q.Enqueue(a); if (busy) return; busy = true; } new Thread(Go) { IsBackground = true, Name = "reports", Priority = how }.Start(); }
        void Go() { while (true) { Action a; lock (q) { if (q.Count == 0) { busy = false; return; } a = q.Dequeue(); } try { a(); } catch (Exception e) { Gate.LogOnce("reports", "reports: " + e.Message + " " + Words.OneLine(e.StackTrace ?? "", 300), 60); } } }
    }
    readonly Lane night = new Lane(ThreadPriority.BelowNormal), view = new Lane(ThreadPriority.Normal);
    Glimpse TakeGlimpse() {
        var o = new Glimpse { Now = now, AudioSince = hoshi.AudioSince, Hoshi = hoshi.Off ? new List<Sess>() : hoshi.Since(DateTime.MinValue), Db = gsm.Off || gsm.Missing ? "" : gsm.Db, Gap = gsm.SessionGap };
        foreach (var b in hoshi.Books.Values) { var a = new Glimpse.At { Title = b.Title, Key = b.Key }; if (b.HasMark && b.Total > 0) a.Pct = b.AtEnd ? Math.Max(0.99, Math.Min(1, b.Pos / b.Total)) : Math.Min(0.989, b.Pos / b.Total); var m = b.Archived ? null : b.Meta.Get(); var sh = m == null ? null : m.O("shelves"); if (sh != null) foreach (var kv in sh) if (kv.Value is Jo && ((Jo)kv.Value).B("value")) a.Shelves.Add(kv.Key); o.Books.Add(a); if (b.HasAudio) o.Audio.Add(b.Key); }
        try { o.Logs.AddRange(Nt.Logs.ToArray()); } catch { } return o;
    }
    void Worked() { RepStamp++; bell.Set(); }

    // ---- which weeks there are ----
    public static string WeekFile(string day) { return Path.Combine(Gate.Reports, "data", "week-" + day + ".json"); }
    public static List<string> WeekDays() { var l = new List<string>(); try { foreach (var f in Directory.GetFiles(Path.Combine(Gate.Reports, "data"), "week-*.json")) { string d = Path.GetFileNameWithoutExtension(f).Substring(5); if (Dt.IsDay(d)) l.Add(d); } } catch { } l.Sort(string.CompareOrdinal); l.Reverse(); return l; }
    readonly HashSet<string> weekOk = new HashSet<string>(), weekAsked = new HashSet<string>(); string weekAskedOn = "";
    bool HasWeek(DateTime w) { string d = Dt.Day(w); if (weekOk.Contains(d)) return true; var j = Gate.ReadJo(WeekFile(d)); if (j == null || j.I("v") < WeekMaker.Form) return false; weekOk.Add(d); return true; }
    // The finished weeks that aren't there, or were saved by an older version. Each is tried once a day.
    List<DateTime> WeeksDue() { if (weekAskedOn != calToday) { weekAskedOn = calToday; weekAsked.Clear(); } var l = new List<DateTime>(); for (var w = firstReportWeek; w.AddDays(7) <= now.Date; w = w.AddDays(7)) if (!HasWeek(w) && weekAsked.Add(Dt.Day(w))) l.Add(w); return l; }
    void MakeWeeks(Lane on, List<DateTime> weeks, bool past, bool nightly) {
        if (Gate.Dry || (weeks.Count == 0 && !past && !nightly)) return; var k = TakeGlimpse(); weeks.Sort(); on.Add(() => {
            if (past) Past.Refresh(); var m = new WeekMaker(k); string fail = ""; DateTime last = Dt.Wed(k.Now).AddDays(-7);
            foreach (var w in weeks) try { m.Save(w); if (w == last) Past.Note("weekly", true, Dt.Short(w) + " to " + Dt.Short(w.AddDays(6)), ""); } catch (Exception e) { fail = e.Message; Gate.Log("report for the week of " + Dt.Day(w) + ": " + e.Message + " " + Words.OneLine(e.StackTrace ?? "", 200)); if (w == last) Past.Note("weekly", false, "", fail); }
            storyAt = DateTime.MinValue; soFarAt = DateTime.MinValue; if (weeks.Count > 0) Gate.Log("reports: " + Words.S(weeks.Count, "week", "weeks") + " worked out" + (fail != "" ? ", with trouble" : "")); Worked(); });
    }
    // Opened in the window: this week so far ("now"), everything ("all"), or a week that has to be worked out again first.
    void ReportDo(Jo c) {
        string what = c.S("what"); if (what == "past") { weekAsked.Clear(); MakeWeeks(night, WeeksDue(), true, true); nightlyAt = now; return; }
        if (what == "now") { if (SoFar != null && (now - soFarAt).TotalMinutes < 1) return; soFarAt = now; var k = TakeGlimpse(); view.Add(() => { var a = Dt.Wed(k.Now); SoFar = new WeekMaker(k).Week(a, (int)(k.Now.Date - a).TotalDays + 1, true); Worked(); }); return; }
        if (what == "all") { if (Story != null && (now - storyAt).TotalMinutes < 30) return; storyAt = now; var k = TakeGlimpse(); view.Add(() => { Story = new StoryMaker(k).Make(); Worked(); GC.Collect(); }); return; }
        if (Dt.IsDay(what) && Dt.Of(what) >= firstReportWeek && !HasWeek(Dt.Of(what))) MakeWeeks(view, new List<DateTime> { Dt.Of(what) }, false, false);
    }
}

// What both kinds of report read: your logs, the gate's own log, Jiten's reviews, and the names things go by.
public class Facts {
    public class Log { public DateTime At; public string Type, Title, Text, Hay; public double Min, Chars, Eps; public List<string> Tags = new List<string>(); public bool Loose; public string Kind = ""; }
    protected readonly Glimpse K; readonly Jo names; protected static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    public Facts(Glimpse k) { K = k; var n = Gate.ReadJo(Gate.D("names.json")); names = n == null ? null : n.O("titles"); }
    public static string Hr(double min) { return Words.HmPlain(Math.Round(min)); }
    protected static string N(double x) { return Words.N0(x); }
    protected static double Pace(double min, double ch) { return min > 0 ? ch / (min / 60) : 0; }
    protected static double Median(List<double> v) { v.Sort(); int n = v.Count; return n == 0 ? 0 : n % 2 == 1 ? v[n / 2] : (v[n / 2 - 1] + v[n / 2]) / 2; }
    // One name for each title: what the rest of the program calls it, or its folder without the notes at the end.
    protected string Name(string t) { string s = names == null ? "" : names.S(Words.NameKey(t)); return s != "" ? s : Words.CleanTitle(Words.NoPlatform(t)); }

    static readonly Regex Marks = new Regex(@"[\s\p{P}\p{S}]"); protected static string Bare(string t) { return Marks.Replace((t ?? "").ToLowerInvariant(), ""); }
    List<Log> logs; protected List<Log> Logs { get {
        if (logs != null) return logs; logs = new List<Log>(); var tag = new Dictionary<string, string>(); var seen = new HashSet<string>(); try { foreach (var x in Web.List(J.Parse(Gate.Read(Past.F("nt-tags.json"))))) if (x is Jo) tag[((Jo)x).S("_id")] = ((Jo)x).S("name"); } catch { }
        var all = new List<object>(); foreach (var x in K.Logs) all.Add(x); try { all.AddRange(Web.List(J.Parse(Gate.Read(Past.F("nt-logs.json"))))); } catch { }   // today's first: the nightly copy doesn't have them yet
        foreach (var x in all) {
            var l = x as Jo; var at = l == null ? null : l.T("date"); if (at == null || (l.S("_id") != "" && !seen.Add(l.S("_id")))) continue; var o = new Log { At = at.Value, Type = l.S("type"), Title = Nt.Title(l.O("media")), Text = l.S("description"), Min = l.N("time"), Chars = l.N("chars"), Eps = l.N("episodes") };
            foreach (var g in l.A("tags")) { var j = g as Jo; string id = j != null ? j.S("_id") : J.Str(g), n = j != null && j.S("name") != "" ? j.S("name") : ""; if (n == "") tag.TryGetValue(id, out n); if (string.IsNullOrEmpty(n)) continue; o.Tags.Add(n); if (Nt.IsLoose(n)) o.Loose = true; else if (n.IndexOf("audio", StringComparison.OrdinalIgnoreCase) >= 0) o.Kind = "audio"; else if (n.IndexOf("raw", StringComparison.OrdinalIgnoreCase) >= 0) o.Kind = "eyes"; }
            var t = l.O("media") == null ? null : l.O("media").O("title"); o.Hay = Bare((t == null ? "" : t.S("contentTitleNative") + " " + t.S("contentTitleRomaji") + " " + t.S("contentTitleEnglish")) + " " + (o.Text.Length > 300 ? o.Text.Substring(0, 300) : o.Text)); logs.Add(o);
        }
        logs.Sort((a, b) => a.At.CompareTo(b.At)); return logs; } }

    // Jiten, day by day: reviews, new cards, first tries, and first tries that were right. A first try is a card's first review of a
    // day when it was last seen a day or more before, which is how Jiten measures its own retention.
    protected class Card { public DateTimeOffset First, Last; public int N; public bool Right; public string Word; }
    protected Dictionary<string, Card> Cards; Dictionary<string, int[]> days; protected Dictionary<string, int[]> Jiten { get {
        if (days != null) return days; days = new Dictionary<string, int[]>(); Cards = new Dictionary<string, Card>(); string f = Past.F("jiten-reviews.tsv"); if (!File.Exists(f)) return days;
        using (var r = new StreamReader(new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), Encoding.UTF8)) for (string l = r.ReadLine(); l != null; l = r.ReadLine()) {
            if (l == "" || l.StartsWith("utc")) continue; var c = l.Split('\t'); DateTimeOffset t; if (c.Length < 7 || !DateTimeOffset.TryParse(c[0], Inv, DateTimeStyles.AssumeUniversal, out t)) continue; string d = Dt.Day(t.LocalDateTime), k = c[1] + "|" + c[2]; int[] a; if (!days.TryGetValue(d, out a)) days[d] = a = new int[4]; bool right = c[3] != "1"; Card w; a[0]++;
            if (!Cards.TryGetValue(k, out w)) { a[1]++; Cards[k] = new Card { First = t, Last = t, N = 1, Right = right, Word = c[6] }; continue; } if ((t - w.Last).TotalDays >= 1) { a[2]++; if (right) a[3]++; } w.N++; w.Last = t;
        }
        return days; } }
    protected static double Target() { var s = Gate.ReadJo(Past.F("jiten-settings.json")); return s == null ? 0 : s.N("desiredRetention"); }
}

public class Tot { public int N; public double Min, Ch; public double Pace { get { return Min > 0 ? Ch / (Min / 60) : 0; } } public void Add(Sess s) { N++; Min += s.Min; Ch += s.Chars; } public Jo ToJo() { return new Jo().Set("min", Math.Round(Min, 1)).Set("ch", Ch).Set("n", N); } }

public class WeekMaker : Facts {
    public const int Form = 2;   // goes up when a saved week needs something it didn't have before, and then they're all worked out again
    public static readonly string[] Kinds = { "eyes", "audio", "unclear", "loose", "vn" };
    readonly List<Sess> read = new List<Sess>(); readonly List<string[]> glog = new List<string[]>(); List<Sess> vnAll; DateTime vnFrom, vnTo;
    public WeekMaker(Glimpse k) : base(k) {
        var fix = new Dictionary<string, string>(); foreach (var l in Gate.Lines(Path.Combine(Gate.Reports, "session-kinds.txt"))) { var m = Regex.Match(l, @"^\s*(\d{4}-\d\d-\d\d)\s+(audio|eyes)\b"); if (m.Success) fix[m.Groups[1].Value] = m.Groups[2].Value; }
        foreach (var s in k.Hoshi) { if (s.Loose) s.Kind = "loose"; else if (s.Kind != "audio" && k.Audio.Contains(s.Key)) { string t = Said(s); if (t != "") s.Kind = t; else if (fix.TryGetValue(Dt.Day(s.Start), out t)) s.Kind = t; } read.Add(s); } read.Sort((a, b) => a.Start.CompareTo(b.Start));
        foreach (var l in Gate.Lines(Gate.D("gate-log.txt"))) if (l.Length > 21 && l[4] == '-' && l[13] == ':') glog.Add(new[] { l.Substring(0, 19), l.Substring(21) });
    }
    // How a book with an audiobook was read that day, by your own log's tag. It settles what the audiobook's position can't, when the logs agree.
    string Said(Sess s) { string b = Bare(s.Title), k = ""; if (b.Length < 2) return ""; foreach (var l in Logs) { if (l.Kind == "" || l.At.Date != s.Start.Date || !l.Hay.Contains(b)) continue; if (k != "" && k != l.Kind) return ""; k = l.Kind; } return k; }
    static DateTime At(string s) { DateTime d; return DateTime.TryParseExact(s, "yyyy-MM-dd HH:mm:ss", Inv, DateTimeStyles.None, out d) ? d : DateTime.MinValue; }
    static string T(DateTime d) { return d.ToString("s", Inv); }
    List<Sess> Vn(DateTime a, DateTime b) { if (K.Db == "") return new List<Sess>(); if (vnAll == null || a < vnFrom || b > vnTo) { vnAll = Gsm.Window(K.Db, a, b, K.Gap); vnFrom = a; vnTo = b; } return vnAll.FindAll(s => s.Start >= a && s.Start < b); }
    static Dictionary<string, Tot> ByKind(IEnumerable<Sess> l) { var o = new Dictionary<string, Tot>(); foreach (var k in Kinds) o[k] = new Tot(); foreach (var s in l) o[s.Kind].Add(s); return o; }
    static Tot Sum(IEnumerable<Sess> l) { var t = new Tot(); foreach (var s in l) t.Add(s); return t; }
    static string Main(List<Sess> l) { var k = ByKind(l); string m = "eyes"; foreach (var x in Kinds) if (k[x].Min > k[m].Min) m = x; return m; }
    static List<List<Sess>> ByTitle(List<Sess> l) { var o = new List<List<Sess>>(); foreach (var s in l) { var g = o.Find(x => x[0].Title == s.Title); if (g == null) o.Add(new List<Sess> { s }); else g.Add(s); } o.Sort((a, b) => Sum(b).Min.CompareTo(Sum(a).Min)); return o; }

    // Your pace by eye alone: the most recent 3 hours of it, however far back that goes, so weeks of VNs or audiobooks leave it where
    // it was. Sittings under a minute, and ones too fast to be reading, are left out.
    Jo Base(DateTime to) {
        double m = 0, c = 0; Sess a = null, b = null; for (int i = read.Count - 1; i >= 0 && m < 180; i--) { var s = read[i]; if (s.Kind != "eyes" || s.Start >= to || s.Start < to.AddDays(-365) || s.Min < 1 || s.Chars / s.Min * 60 > 25000) continue; m += s.Min; c += s.Chars; a = s; if (b == null) b = s; }
        return m < 60 ? null : new Jo().Set("pace", c / m * 60).Set("min", m).Set("ch", c).Set("from", T(a.Start)).Set("to", T(b.Start));
    }

    public Jo Week(DateTime A, int n, bool soFar) {
        var B = A.AddDays(n); var week = read.FindAll(s => s.Start >= A && s.Start < B); var vns = Vn(A.AddDays(-1), B.AddDays(1)); var vn = vns.FindAll(s => s.Start >= A && s.Start < B); var all = new List<Sess>(week); all.AddRange(vn); all.Sort((x, y) => x.Start.CompareTo(y.Start));
        var o = new Jo().Set("v", Form).Set("start", Dt.Day(A)).Set("days", n).Set("built", Dt.Iso(DateTime.Now)); if (soFar) o["soFar"] = true; var kinds = ByKind(all); var kj = new Jo(); foreach (var k in Kinds) kj[k] = kinds[k].ToJo(); o["kinds"] = kj; double most = 0; foreach (var s in all) most = Math.Max(most, s.Min); o.Set("sessions", all.Count).Set("longest", Math.Round(most, 1));
        var tl = new List<object>(); foreach (var g in ByTitle(all)) { var t = Sum(g); var ks = ByKind(g); var kl = new List<object>(); foreach (var k in Kinds) if (ks[k].N > 0) kl.Add(k); tl.Add(new Jo().Set("t", g[0].Title).Set("key", g[0].Key).Set("name", Name(g[0].Title)).Set("kind", Main(g)).Set("kinds", kl).Set("min", Math.Round(t.Min, 1)).Set("ch", t.Ch)); } o["titles"] = tl;
        var el = new List<object>(); foreach (var s in week) if (s.Kind == "eyes") el.Add(new Jo().Set("book", s.Title).Set("start", T(s.Start)).Set("min", Math.Round(s.Min, 2)).Set("ch", s.Chars)); o["eyes"] = el;
        var dl = new List<object>(); for (int i = 0; i < n; i++) { var d = A.AddDays(i); var ks = ByKind(all.FindAll(s => s.Start.Date == d)); var j = new Jo().Set("d", Dt.Day(d)); foreach (var k in Kinds) j[k] = Math.Round(ks[k].Min, 1); j["eyesCh"] = ks["eyes"].Ch; dl.Add(j); } o["perday"] = dl;

        // ---- your own words ----
        var nl = new List<object>(); foreach (var l in Logs) if (l.At >= A && l.At < B) { var tg = new List<object>(); foreach (var x in l.Tags) tg.Add(x); nl.Add(new Jo().Set("at", T(l.At)).Set("title", l.Title == "" ? "" : Name(l.Title)).Set("type", l.Type.Replace('-', ' ')).Set("min", l.Min).Set("ch", l.Chars).Set("eps", l.Eps).Set("tags", tg).Set("text", l.Text.Trim())); } o["notes"] = nl;

        // ---- getting started: each wake-up, and the first reading before the next one, within a day ----
        // Before the wake-up screen, days began by themselves. Those count too, except right after the watcher started, when it was only a restart.
        var woke = new List<DateTime>(); var up = DateTime.MinValue; foreach (var l in glog) { if (l[1].StartsWith("watcher started")) up = At(l[0]); else if (l[1].StartsWith("new gate-day") && (l[1].StartsWith("new gate-day: started from the wake-up screen") || (At(l[0]) - up).TotalSeconds > 30)) woke.Add(At(l[0])); }
        var both = new List<Sess>(read); both.AddRange(vns); both.Sort((x, y) => x.Start.CompareTo(y.Start)); var sl = new List<object>(); for (int i = 0; i < woke.Count; i++) { if (woke[i] < A || woke[i] >= B) continue; var next = woke[i].AddDays(1); if (i + 1 < woke.Count && woke[i + 1] < next) next = woke[i + 1]; var f = both.Find(s => s.Start >= woke[i] && s.Start < next); sl.Add(new Jo().Set("woke", T(woke[i])).Set("first", f == null ? null : T(f.Start)).Set("kind", f == null ? null : f.Kind)); } o["starts"] = sl;

        // ---- the bank: each gate-day's target, its breaks, and good night ----
        var bl = new List<object>(); var begin = glog.FindAll(l => l[1].StartsWith("new gate-day")); for (int i = 0; i < begin.Count; i++) {
            DateTime st = At(begin[i][0]), nx = i + 1 < begin.Count ? At(begin[i + 1][0]) : DateTime.MaxValue; if (st < A || st >= B) continue; string tgt = ""; DateTime? hit = null, bed = null, br = null; bool auto = false, marathon = false, novels = false; int breaks = 0; double brk = 0;
            foreach (var l in glog) {
                var t = At(l[0]); if (t < st) continue; if (t >= nx) break; string m = l[1]; var x = Regex.Match(m, @"^target (?:for today|raised to):? (.+)$"); if (x.Success) { tgt = x.Groups[1].Value; if (m.StartsWith("target raised")) hit = null; }   // a raised target has to be reached again
                else if (m.StartsWith("open (target met")) { if (hit == null) hit = t; } else if (m.StartsWith("day ended")) { if (bed == null) bed = t; } else if (m.StartsWith("day closed: ") && bed == null) { x = Regex.Match(m, @"last active (\d{4}-\d\d-\d\d \d\d:\d\d:\d\d)"); if (x.Success) { bed = At(x.Groups[1].Value); auto = true; } } else if (m.StartsWith("readathon on")) marathon = true; else if (m.StartsWith("novels only")) novels = true;
                if (m == "break started") { breaks++; br = t; } else if (br != null && (m.StartsWith("break ended") || m.StartsWith("break over") || m.StartsWith("day ended") || m.StartsWith("open (target met") || m.StartsWith("watcher started"))) { brk += (t - br.Value).TotalMinutes; br = null; }
            }
            if (tgt == "" && breaks == 0 && bed == null) continue; double rd = 0; foreach (var s in both) if (s.End > st && s.Start < nx) rd += s.Min; bl.Add(new Jo().Set("woke", T(st)).Set("target", tgt).Set("read", Math.Round(rd, 1)).Set("reached", hit == null ? null : T(hit.Value)).Set("breaks", breaks).Set("breakMin", Math.Round(brk, 1)).Set("night", bed == null ? null : T(bed.Value)).Set("auto", auto).Set("modes", (marathon ? "Readathon" : "") + (marathon && novels ? ", " : "") + (novels ? "novels only" : "")));
        } o["bank"] = bl;

        var prev = Sum(read.FindAll(s => s.Kind == "eyes" && s.Start >= A.AddDays(-7) && s.Start < A)); o["base"] = Base(B); o["before"] = Math.Round(prev.Pace); int rq = 0, rp = 0; var jl = new List<object>(); for (int i = 0; i < n; i++) { int[] a; if (!Jiten.TryGetValue(Dt.Day(A.AddDays(i)), out a)) continue; rq += a[2]; rp += a[3]; jl.Add(new Jo().Set("d", Dt.Day(A.AddDays(i))).Set("n", a[0]).Set("first", a[2]).Set("right", a[3])); }
        return o.Set("jiten", new Jo().Set("days", jl).Set("first", rq).Set("right", rp).Set("target", Target()));
    }

    // A week that has ended: its numbers, what the check-in shows about it, and a line in the baseline's history.
    public void Save(DateTime A) {
        Directory.CreateDirectory(Path.Combine(Gate.Reports, "data")); var o = Week(A, 7, false); string f = Engine.WeekFile(Dt.Day(A)); var was = Gate.ReadJo(f);
        // GSM may let go of old lines one day. What was saved while it still had them is worth more than an emptier week.
        if (was != null && was.O("kinds") != null) { double a = 0, b = 0; foreach (var k in Kinds) { a += was.O("kinds").O(k) == null ? 0 : was.O("kinds").O(k).N("min"); b += o.O("kinds").O(k).N("min"); } if (a > b * 1.05 + 2) { if (was.I("v") >= Form) { Gate.Log("report for the week of " + Dt.Day(A) + ": kept as it was (" + Hr(a) + "), because less of it can be seen now (" + Hr(b) + ")"); return; } o["less"] = Math.Round(a, 1); } if (was.I("v") < Form) Gate.Log("report for the week of " + Dt.Day(A) + ": " + Hr(b) + " now, " + Hr(a) + " in the one before"); }
        if (!Gate.Write(f, J.Write(o, false))) throw new Exception("couldn't save it"); CheckIn(A, o); var bs = o.O("base"); if (bs == null) return;
        string bf = Path.Combine(Gate.Reports, "eyes-only-baseline.tsv"); var keep = new SortedDictionary<string, string>(StringComparer.Ordinal); foreach (var l in Gate.Lines(bf)) if (l.Length > 11 && Dt.IsDay(l.Substring(0, 10))) keep[l.Substring(0, 10)] = l;
        keep[Dt.Day(A)] = string.Join("\t", new[] { Dt.Day(A), J.Str(Math.Round(bs.N("pace"))), J.Str(Math.Round(bs.N("min"))), J.Str(bs.N("ch")), bs.S("from").Substring(0, 10), bs.S("to").Substring(0, 10) }); Gate.Write(bf, "week\tbaseline_per_hour\tminutes\tchars\tfrom\tto\r\n" + string.Join("\r\n", new List<string>(keep.Values).ToArray()) + "\r\n");
    }

    // ---- for the weekly check-in: what stood out, picked by fixed rules. Facts, never a grade ----
    static Jo KindOf(Jo w, string k) { var o = w == null || w.O("kinds") == null ? null : w.O("kinds").O(k); return o ?? new Jo(); }
    static List<double> Gaps(Jo w) { var l = new List<double>(); if (w != null) foreach (var s in w.Os("starts")) if (s.Has("first")) { double g = (s.T("first").Value - s.T("woke").Value).TotalMinutes; if (g >= 0) l.Add(g); } return l; }
    public void CheckInOnly(DateTime A) { Directory.CreateDirectory(Path.Combine(Gate.Reports, "data")); CheckIn(A, Week(A, 7, false)); }   // for a check-in that isn't on a Wednesday
    void CheckIn(DateTime A, Jo o) {
        var B = A.AddDays(7); var obs = new List<object>(); Action<string, string> ob = (t, s) => obs.Add(new Jo().Set("text", t).Set("small", s)); var week = read.FindAll(s => s.Start >= A && s.Start < B); var bs = o.O("base"); double bp = bs == null ? 0 : bs.N("pace"); string against = bp > 0 ? ", against your " + N(bp) + "/hr baseline" : "";
        bool own = A.DayOfWeek != DayOfWeek.Wednesday; Func<int, Jo> back = n => own ? Week(A.AddDays(-n), 7, false) : Gate.ReadJo(Engine.WeekFile(Dt.Day(A.AddDays(-n)))); Jo p1 = back(7), p2 = back(14); Func<string, Sess> last = t => read.FindLast(s => s.Title == t && s.Start < B); Func<string, double> pct = t => { double v = -1; foreach (var b in K.Books) if (b.Title == t) v = Math.Max(v, b.Pct); return v; };
        // Finished
        var seen = new HashSet<string>(); foreach (var b in K.Books) { if (b.Pct < 0.99 || !seen.Add(b.Title)) continue; var s = last(b.Title); if (s != null && s.Start >= A) ob(s.As == "read" ? "Read " + b.Title + " through, as ゆる読み." : "Finished " + b.Title + ".", ""); }
        // Picked back up after two weeks or more
        double picked = 0; foreach (var g in ByTitle(week)) {
            if (!Sess.Titled(g[0].Key)) continue;
            g.Sort((x, y) => x.Start.CompareTo(y.Start)); var before = read.FindLast(s => s.Title == g[0].Title && s.Start < g[0].Start); if (before == null || (g[0].Start - before.Start).TotalDays < 14) continue; var t = Sum(g); string k = Main(g), w = k == "eyes" ? " eyes-only" : k == "audio" ? " with audio" : ""; string small = k == "loose" ? Hr(t.Min) + " of ゆる読み" : Hr(t.Min) + w + " at " + N(Sum(g.FindAll(s => s.Kind != "loose")).Pace) + "/hr"; if (k == "eyes" && bp > 0) { small += against; picked += ByKind(g)["eyes"].Min; }
            ob("Picked " + g[0].Title + " back up, for the first time since " + Dt.Short(before.Start) + ".", small);
        }
        // Gone quiet: an hour or more in each of the two weeks before, and nothing in this one
        if (p1 != null && p2 != null) foreach (var x in p1.Os("titles")) { string t = x.S("t"); if (x.S("key") != "" && !Sess.Titled(x.S("key"))) continue; bool was = false, now = false; foreach (var y in p2.Os("titles")) if (y.S("t") == t && y.N("min") >= 60) was = true; foreach (var y in o.Os("titles")) if (y.S("t") == t) now = true; if (x.N("min") < 60 || !was || now || pct(t) >= 0.99) continue; var s = last(t); ob(Words.NoPlatform(t).Trim() + " went quiet this week.", s != null ? "Last read " + Dt.Short(s.Start) : Hr(x.N("min")) + " the week before"); }
        // Paces that moved by 5% or more, with an hour or more in both weeks
        foreach (var x in new[] { "vn|VN pace", "audio|Pace with audio" }) { var y = x.Split('|'); Jo c = KindOf(o, y[0]), q = KindOf(p1, y[0]); if (c.N("min") < 60 || q.N("min") < 60) continue; double a1 = Pace(c.N("min"), c.N("ch")), a0 = Pace(q.N("min"), q.N("ch")); if (a0 <= 0 || Math.Abs(a1 - a0) / a0 < 0.05) continue; Jo top = null; foreach (var t in o.Os("titles")) if (t.S("kind") == y[0] && (top == null || t.N("min") > top.N("min"))) top = t; ob(y[1] + (a1 > a0 ? " rose" : " dipped") + " to " + N(a1) + "/hr, from " + N(a0) + " the week before.", top == null ? "" : Words.NoPlatform(top.S("t")).Trim() + ", " + Hr(top.N("min")) + " this week"); }
        // By eye, against the baseline, unless a book that was picked back up already said it
        var e = ByKind(week)["eyes"]; if (e.Min >= 10 && e.Min - picked >= 1) { var l = new List<string>(); foreach (var g in ByTitle(week.FindAll(s => s.Kind == "eyes"))) if (l.Count < 3) l.Add(g[0].Title); ob("Eyes-only: " + Hr(e.Min) + " at " + N(e.Pace) + "/hr" + against + ".", string.Join(" · ", l.ToArray())); }
        // The target
        int td = 0, hit = 0, bd = 0; var tg = new HashSet<string>(); foreach (var d in o.Os("bank")) { if (d.S("target") == "") continue; td++; tg.Add(d.S("target")); if (d.Has("reached")) hit++; if (d.I("breaks") > 0) bd++; } if (td > 0) { string only = ""; foreach (var x in tg) only = x; ob("Reached your " + (tg.Count == 1 ? only + " " : "") + "target on " + (hit == td ? td == 1 ? "the one day" : td == 2 ? "both days" : "all " + td + " days" : hit + " of " + td + " days") + ".", bd > 0 ? "Breaks on " + Words.S(bd, "day", "days") : "No breaks"); }
        // Waking to the first reading, with four days or more
        var gp = Gaps(o); if (gp.Count >= 4) { var was = Gaps(p1); double m = Median(gp); ob("First reading came a median " + Hr(m) + " after waking" + (was.Count >= 4 ? ", from " + Hr(Median(was)) + " the week before" : "") + ".", "From " + Hr(gp[0]) + " to " + Hr(gp[gp.Count - 1])); }
        var ji = o.O("jiten"); if (ji.N("first") >= 20) ob("Jiten: " + Math.Round(100 * ji.N("right") / ji.N("first")) + "% retention over " + N(ji.N("first")) + " first tries" + (ji.N("target") > 0 ? ", against your " + Math.Round(100 * ji.N("target")) + "% target" : "") + ".", "");
        // This week's own notes on reading, newest first
        var notes = new List<object>(); for (int i = Logs.Count - 1; i >= 0 && notes.Count < 4; i--) { var l = Logs[i]; if (l.At < A || l.At >= B || l.Text == "" || l.Type == "anime" || l.Type == "video") continue; string t = Regex.Replace(l.Text, @"\s*[\r\n]+\s*", " / ").Trim(); notes.Add(new Jo().Set("date", Dt.Head(l.At)).Set("title", l.Title == "" ? "" : Name(l.Title)).Set("text", t.Length > 240 ? t.Substring(0, 240) + "…" : t)); }
        Gate.Write(Path.Combine(Gate.Reports, "data", "checkin-" + Dt.Day(A) + ".json"), J.Write(new Jo().Set("week", Dt.Day(A)).Set("span", Dt.Short(A) + " – " + Dt.Short(A.AddDays(6))).Set("obs", obs.GetRange(0, Math.Min(6, obs.Count))).Set("notes", notes)));
    }

}
