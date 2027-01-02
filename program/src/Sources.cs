// Reading Gate: where the reading comes from. Hoshi Reader's files, Game Sentence Miner's database, Jiten, and NihongoTracker.
// Nothing here is read twice: a file is parsed again only when it changes, and only GSM lines not seen yet are counted.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

public class Sess { public string Key, Title, Src, Kind, As = ""; public DateTime Start, End; public double Min, Chars, Raw; public bool Loose { get { return As != ""; } } public static bool Titled(string key) { return key.StartsWith("hoshi:") || key.StartsWith("gsm:"); } }   // As: how it's tagged as a loose read, whose characters (kept in Raw) don't count. Titled: it goes by a title

// A small file, parsed again only when its time or size changes.
public class CachedJson {
    readonly string path; DateTime t; long len = -1; Jo j;
    public CachedJson(string p) { path = p; }
    public bool Changed; public DateTime Modified { get { return t; } }
    public Jo Get() {
        Changed = false; var f = new FileInfo(path); if (!f.Exists) { if (len != -1) Changed = true; len = -1; j = null; return null; }
        if (f.LastWriteTimeUtc == t && f.Length == len) return j;
        j = J.Obj(Gate.Read(path)); t = f.LastWriteTimeUtc; len = f.Length; Changed = true; return j;
    }
}

public class Book {
    public string Folder, Dir, Key, Title, Name; public bool Archived;
    public CachedJson Stats, Meta, Mark, Audio, Info;
    public List<Sess> Rows = new List<Sess>();       // newest first
    public double Total, Whole, Pos; public bool HasMark, HasMeta, HasAudio, Completed; public DateTime? LastAudio, CompletedAt, MarkAt; public string Author = "", CoverFile = "", Epub = "";
    public DateTime Last { get { return Rows.Count > 0 ? Rows[0].Start : DateTime.MinValue; } }
    // Total is where the main text ends, and Whole is everything in the file (Ends.cs). The end is the last line itself, give or take what fits
    // in a last few words. When the two are the same, nobody knows what's at the back, so the last hundredth is close enough.
    public const double Slack = 30; public bool AtEnd { get { return Total > 0 && Pos >= (Total < Whole ? Total - Slack : Total * 0.99); } }
    public double ReadChars { get { double n = 0; foreach (var r in Rows) n += r.Chars; return n; } }
}

public class Hoshi {
    public string Dir; public bool Off, MayBeEmpty; public string Why = "", OldBad = ""; public DateTime? OkAt, BadSince;   // OldBad: a book from a while ago that can't be read, which holds nothing up. MayBeEmpty: there's never been a book in it, and VNs are being counted, so an empty folder isn't trouble
    public Dictionary<string, Book> Books = new Dictionary<string, Book>();
    DateTime listedAt = DateTime.MinValue;
    public DateTime AudioSince = DateTime.MinValue;
    public int AudioBooks; public DateTime? AudioLast; public DateTime? AudioOkAt, AudioBadSince; public string AudioWhy = "";
    readonly Dictionary<string, List<DateTime>> hits = new Dictionary<string, List<DateTime>>(); DateTime hitsAt; readonly Dictionary<string, double> audioSeen = new Dictionary<string, double>();
    public Func<string, DateTime, string> LooseAs = (k, d) => "";   // whether a session is tagged (Loose.cs)
    public Func<Book, double> EndOf = b => b.Whole;   // where a book's main text ends (Ends.cs)
    public Hoshi(string dir) { Dir = dir; }
    void List() {
        listedAt = DateTime.Now; var seen = new HashSet<string>();
        foreach (var root in new[] { Dir, Path.Combine(Dir, "statistics_archive") }) {
            if (!Directory.Exists(root)) continue;
            foreach (var d in Directory.GetDirectories(root)) {
                string n = Path.GetFileName(d); bool arch = root != Dir; if (n == "statistics_archive" || seen.Contains(n)) continue;
                bool meta = File.Exists(Path.Combine(d, "metadata.json")); if (!meta && !File.Exists(Path.Combine(d, "statistics.json"))) continue;
                seen.Add(n); Book b;
                if (!Books.TryGetValue(n, out b) || b.Dir != d) {
                    b = new Book { Folder = n, Dir = d, Key = "hoshi:" + n, Title = Words.CleanTitle(n), Archived = arch };
                    b.Stats = new CachedJson(Path.Combine(d, "statistics.json")); b.Meta = new CachedJson(Path.Combine(d, "metadata.json")); b.Mark = new CachedJson(Path.Combine(d, "bookmark.json")); b.Info = new CachedJson(Path.Combine(d, "bookinfo.json"));
                    b.Audio = new CachedJson(Path.Combine(d, "sasayaki_playback.json")); Books[n] = b;
                }
            }
        }
        foreach (var k in new List<string>(Books.Keys)) if (!seen.Contains(k)) Books.Remove(k);
    }
    // What's in a statistics file: one record for each sitting, newest first.
    public static List<Sess> Sittings(Jo s, string key, string title, string src) {
        var l = new List<Sess>(); if (s != null) foreach (var v in s.Values) {
            var x = v as Jo; x = x == null ? null : x.O("value"); if (x == null) continue;
            l.Add(new Sess { Key = key, Title = title, Src = src, Start = Dt.FromMs(x.N("startedAt")), End = Dt.FromMs(x.N("endedAt")), Min = Math.Round(x.N("readingTime") / 60, 2), Chars = x.N("charactersRead") });
        }
        l.Sort((p, q) => q.Start.CompareTo(p.Start)); return l;
    }
    // Looks at every book's files. Returns whether anything changed. Sets BadSince when the stats can't be read.
    public bool Poll(DateTime now) {
        if (Off) return false;
        if (!Directory.Exists(Dir)) { Why = "Hoshi's Books folder isn't where it used to be"; if (BadSince == null) BadSince = now; return false; }
        bool any = false; int bad = 0, ok = 0; string first = "", old = "";
        if ((now - listedAt).TotalSeconds >= 60) { int n = Books.Count; List(); any = n != Books.Count; }
        LoadHits();
        foreach (var b in Books.Values) {
            try {
                var s = b.Stats.Get(); ok++;
                if (b.Stats.Changed) {
                    any = true; b.Rows = Sittings(s, b.Key, b.Title, "hoshi");
                }
            } catch (Exception e) { if (Lately(b, now)) { bad++; if (first == "") first = e.Message; } else { if (old == "") { old = b.Title; if (old != OldBad) Gate.Log("Hoshi: the stats of " + b.Title + " can't be read, but nobody's reading it now, so nothing waits for them: " + e.Message); } } }
            try {
                // A book's length is always in bookinfo.json. It's only in metadata.json, too, once Hoshi has synced the book with Google Drive.
                var m = b.Meta.Get(); b.HasMeta = m != null; bool look = b.Meta.Changed; double whole = m == null ? 0 : m.N("characterCount"); if (m != null && whole <= 0) { var inf = b.Info.Get(); if (b.Info.Changed) look = true; whole = inf == null ? 0 : inf.N("characterCount"); }
                if (look && m != null) {
                    any = true; b.Whole = whole; b.Total = EndOf(b); b.Author = m.S("author"); b.Epub = m.S("epub") == "" ? "" : Path.Combine(b.Dir, Path.GetFileName(m.S("epub")));
                    b.CoverFile = m.S("cover") == "" ? "" : Path.Combine(b.Dir, Path.GetFileName(m.S("cover").Replace('/', Path.DirectorySeparatorChar)));
                    b.Name = m.S("title") != "" ? m.S("title") : b.Title;
                    var c = m.O("completed"); b.CompletedAt = c != null && c.N("value") > 0 ? (DateTime?)Dt.FromMs(c.N("value")) : null;
                    var sh = m.O("shelves"); b.Completed = b.CompletedAt != null || (sh != null && sh.O("Completed") != null && sh.O("Completed").B("value"));
                }
                var k = b.Mark.Get(); b.HasMark = k != null;
                if (b.Mark.Changed) { any = true; b.Pos = k == null ? 0 : k.N("characterCount"); b.MarkAt = k != null && k.N("lastModified") > 0 ? (DateTime?)Dt.FromMs((k.N("lastModified") + 978307200) * 1000) : null; }   // Hoshi counts seconds from 2001
                if (b.Name == null) b.Name = b.Title;
            } catch { }
            try {
                var a = b.Audio.Get(); b.HasAudio = a != null && a.S("audioPath") != "";
                if (b.HasAudio && a.N("modified") > 0) {
                    b.LastAudio = Dt.FromMs(a.N("modified")); double was;
                    if (audioSeen.TryGetValue(b.Folder, out was) && was != a.N("modified") && !Gate.Dry) File.AppendAllText(Path.Combine(Gate.Reports, "audio-activity.tsv"), b.Folder + "\t" + a.S("modified") + "\r\n", new UTF8Encoding(false));
                    if (b.Audio.Changed) any = true;
                    audioSeen[b.Folder] = a.N("modified");
                }
                AudioOkAt = now; AudioBadSince = null; AudioWhy = "";
            } catch (Exception e) { if (AudioBadSince == null) AudioBadSince = now; AudioWhy = e.Message; }
        }
        OldBad = old; AudioBooks = 0; AudioLast = null; foreach (var b in Books.Values) if (b.HasAudio) { AudioBooks++; if (AudioLast == null || b.LastAudio > AudioLast) AudioLast = b.LastAudio; }
        if (bad > 0) { Why = bad + " of " + (ok + bad) + " books' stats couldn't be read: " + first; if (BadSince == null) BadSince = now; }
        else if (ok == 0 && !(MayBeEmpty && Books.Count == 0)) { Why = "Hoshi's Books folder has no reading stats in it"; if (BadSince == null) BadSince = now; }
        else { Why = ""; BadSince = null; OkAt = now; }
        return any;
    }
    // Whether a book whose stats can't be read could be holding today's reading: it was read in the last week, or its files
    // have changed since then. Any other can wait until it's fixed.
    static bool Lately(Book b, DateTime now) {
        var since = now.AddDays(-7); if (b.Last >= since) return true; foreach (var f in new[] { "statistics.json", "bookmark.json" }) try { string p = Path.Combine(b.Dir, f); if (File.Exists(p) && File.GetLastWriteTime(p) >= since) return true; } catch { return true; } return false;
    }
    void LoadHits() {
        string f = Path.Combine(Gate.Reports, "audio-activity.tsv"); var fi = new FileInfo(f); if (!fi.Exists || fi.LastWriteTimeUtc == hitsAt) return;
        hitsAt = fi.LastWriteTimeUtc; hits.Clear();
        foreach (var l in Gate.Lines(f)) { var p = l.Split('\t'); double ms; if (p.Length < 2 || !double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out ms)) continue; string k = p[0].TrimStart('\uFEFF'); if (!hits.ContainsKey(k)) hits[k] = new List<DateTime>(); hits[k].Add(Dt.FromMs(ms)); }
    }
    // Was the audiobook playing? Its saved position moves about once a minute while it does, so a session
    // with no movement was read by eye (once that was being noted; before then it can't be told).
    public string Kind(Book b, Sess s) {
        if (!b.HasAudio) return "eyes";
        DateTime lo = s.Start.AddMinutes(-1), hi = s.End.AddMinutes(5); List<DateTime> h;
        if (hits.TryGetValue(b.Folder, out h)) foreach (var x in h) if (x >= lo && x <= hi) return "audio";
        if (b.LastAudio >= lo && b.LastAudio <= hi) return "audio";
        return s.Start >= AudioSince ? "eyes" : "unclear";
    }
    // Sessions since a time, with one that started before it if it ran past it.
    public List<Sess> Since(DateTime t) {
        var l = new List<Sess>();
        foreach (var b in Books.Values) foreach (var r in b.Rows) {
            bool before = r.Start < t; if (before && r.End <= t) break;
            string how = LooseAs(r.Key, r.Start); l.Add(new Sess { Key = r.Key, Title = r.Title, Src = r.Src, Start = r.Start, End = r.End, Min = r.Min, Chars = how != "" ? 0 : r.Chars, Raw = r.Chars, As = how, Kind = Kind(b, r) });
            if (before) break;
        }
        return l;
    }
    public Book ByKey(string key) { Book b; return key != null && key.StartsWith("hoshi:") && Books.TryGetValue(key.Substring(6), out b) ? b : null; }
}

public class Gsm {
    public string Db; public bool Off, Missing; public string Why = ""; public DateTime? OkAt, BadSince; public double SessionGap = 3600;
    public class Line { public double T; public int Len, Ch; public string Game; }
    public class Game { public string Name, Id = "", Title = ""; public double Chars, Total; public int Deck; public double Last; public string Cover = ""; public bool HasRecord; public Dictionary<string, double> ByDay = new Dictionary<string, double>(); }
    public Dictionary<string, Game> Games = new Dictionary<string, Game>();   // by the name its lines go by
    readonly List<Line> lines = new List<Line>();                              // the last 45 days, in order
    double lastRow, count; DateTime dbT, walT, gamesAt; long dbL, walL; bool loaded;
    static readonly Regex Punct = new Regex(@"[\s\W_]", RegexOptions.Compiled);
    public Dictionary<string, List<string[]>> Tail = new Dictionary<string, List<string[]>>();   // each game's most recent lines { time, text }
    public Gsm(string db) { Db = db; try { var c = Gate.ReadJo(Path.Combine(Path.GetDirectoryName(db), "config.json")); if (c != null && c.O("stats") != null && c.O("stats").N("session_gap_seconds") > 0) SessionGap = c.O("stats").N("session_gap_seconds"); } catch { } }
    static string DayOf(double unix) { return Dt.Day(Dt.FromMs(unix * 1000)); }
    // Counts lines that weren't there last time. Anything else (lines removed or changed in GSM) starts the count over.
    public bool Poll(DateTime now) {
        if (Off) return false;
        var f = new FileInfo(Db); if (!f.Exists) { Missing = true; BadSince = null; return false; }
        Missing = false; var w = new FileInfo(Db + "-wal"); long wl = w.Exists ? w.Length : 0; var wt = w.Exists ? w.LastWriteTimeUtc : DateTime.MinValue;
        if (loaded && f.LastWriteTimeUtc == dbT && f.Length == dbL && wl == walL && wt == walT) { OkAt = now; return false; }
        try {
            using (var db = new Sqlite(Db)) {
                double n = 0; if (!db.Each("SELECT COUNT(*) FROM game_lines WHERE rowid <= ?1", r => n = r.N(0), lastRow)) throw new Exception("gsm.db query failed (its format may have changed)");
                if (!loaded || n != count) { Games.Clear(); lines.Clear(); Tail.Clear(); lastRow = 0; count = 0; }
                double keep = Dt.ToMs(now.AddDays(-45)) / 1000; bool any = false;
                bool ok = db.Each("SELECT rowid, timestamp, game_name, game_id, line_text FROM game_lines WHERE rowid > ?1 ORDER BY timestamp", r => {
                    any = true; count++; lastRow = Math.Max(lastRow, r.N(0)); double t = r.N(1); string name = r.S(2).Trim(), id = r.S(3), tx = r.S(4);
                    int ch = Punct.Replace(tx, "").Length; var g = Of(name == "" ? "VN" : name); if (id != "") g.Id = id;
                    g.Chars += ch; string d = DayOf(t); double was; g.ByDay.TryGetValue(d, out was); g.ByDay[d] = was + ch; if (t > g.Last) g.Last = t;
                    if (t >= keep) lines.Add(new Line { T = t, Len = tx.Length, Ch = ch, Game = g.Name });
                    List<string[]> tl; if (!Tail.TryGetValue(g.Name, out tl)) Tail[g.Name] = tl = new List<string[]>(); tl.Add(new[] { J.Str(t), tx }); if (tl.Count > 30) tl.RemoveAt(0);
                }, lastRow);
                if (!ok) throw new Exception("gsm.db query failed (its format may have changed)");
                if (any) lines.Sort((a, b) => a.T.CompareTo(b.T));
                lines.RemoveAll(x => x.T < keep);
                if ((now - gamesAt).TotalMinutes >= 30 || !loaded) { gamesAt = now; Records(db); }
                loaded = true; dbT = f.LastWriteTimeUtc; dbL = f.Length; walT = wt; walL = wl; OkAt = now; BadSince = null; Why = "";
                return any || true;
            }
        } catch (Exception e) { Gate.LogOnce("gsm", "GSM read problem: " + e.Message); Why = e.Message; if (BadSince == null) BadSince = now; return false; }
    }
    Game Of(string name) { Game g; if (!Games.TryGetValue(name, out g)) Games[name] = g = new Game { Name = name }; return g; }
    // GSM's own game records: the Japanese title, the length (from Jiten), and the cover.
    void Records(Sqlite db) {
        db.Each("SELECT id, obs_scene_name, title_original, character_count, deck_id, image FROM games", r => {
            string id = r.S(0), scene = r.S(1); Game g = null; foreach (var x in Games.Values) if (x.Id == id) g = x;
            if (g == null) { if (scene == "") return; g = Of(scene); g.Id = id; }
            g.HasRecord = true; g.Title = r.S(2); g.Total = J.Num(r.S(3)); var m = Regex.Match(r.S(4), @"(\d{2,9})\D*$"); g.Deck = m.Success ? int.Parse(m.Groups[1].Value) : 0; g.Cover = r.S(5);
        });
        // Days GSM has archived count too.
        db.Each("SELECT game_name, game_id, date, character_count FROM archived_game_days", r => {
            Game g = null; foreach (var x in Games.Values) if (x.Name == r.S(0) || (r.S(1) != "" && x.Id == r.S(1))) g = x; if (g == null) return;
            string d = "a" + r.S(2); if (g.ByDay.ContainsKey(d)) return; g.ByDay[d] = 0; g.Chars += r.N(3); string dd = r.S(2); double was; g.ByDay.TryGetValue(dd, out was); g.ByDay[dd] = was + r.N(3);
        });
    }
    public Game Find(string key) { Game g; return key != null && key.StartsWith("gsm:") && Games.TryGetValue(key.Substring(4), out g) ? g : null; }
    // A game's characters logged before a date began.
    public double Before(Game g, string day) { double n = g.Chars; foreach (var kv in g.ByDay) if (string.CompareOrdinal(kv.Key, day) >= 0 && kv.Key[0] != 'a') n -= kv.Value; return n; }
    // Characters read before GSM was counting them: data\gsm-before.txt, one game per line (its name, a tab, the characters).
    readonly Dictionary<string, double> before = new Dictionary<string, double>(); DateTime beforeAt;
    public double Extra(string game) {
        var fi = new FileInfo(Gate.D("gsm-before.txt")); var at = fi.Exists ? fi.LastWriteTimeUtc : DateTime.MinValue;
        if (at != beforeAt) { beforeAt = at; before.Clear(); foreach (var l in Gate.Lines(fi.FullName)) { var p = l.TrimStart('\uFEFF').Split('\t'); double n; if (p.Length < 2 || p[0].StartsWith("#")) continue; if (double.TryParse(p[1].Replace(",", "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out n)) before[p[0].Trim()] = n; } }
        double v; return before.TryGetValue(game, out v) ? v : 0;
    }
    // Reading time the way GSM works it out: each session's median pace, and no line longer than 2.5 times what it should take.
    static double Median(List<double> v) { if (v.Count == 0) return 0; v.Sort(); int m = v.Count / 2; return v.Count % 2 == 1 ? v[m] : (v[m - 1] + v[m]) / 2; }
    static double Active(IList<Line> l, int a, int b) {
        var sp = new List<double>(); for (int i = a; i + 1 < b; i++) { double g = l[i + 1].T - l[i].T; if (l[i].Len >= 5 && g >= 1 && g <= 300) sp.Add(l[i].Len / g); }
        double cps = Median(sp), t = 0;
        for (int i = a; i + 1 < b; i++) { double c = l[i].Len <= 0 ? 0 : Math.Min(300, Math.Max(2, cps > 0 ? l[i].Len / cps * 2.5 : l[i].Len * 3.0)); t += Math.Min(l[i + 1].T - l[i].T, c); }
        return t;
    }
    public List<Sess> Since(DateTime t) { double from = Dt.ToMs(t) / 1000; int s = 0; while (s < lines.Count && lines[s].T < from) s++; return Split(lines, s, SessionGap, 30); }
    // Lines split into sittings: a long gap or another game starts a new one. Ones shorter than so many seconds are left out.
    static List<Sess> Split(List<Line> lines, int s, double gap, double least) {
        var res = new List<Sess>(); int s0 = s;
        for (int i = s + 1; i <= lines.Count; i++) {
            if (i < lines.Count && lines[i].T - lines[i - 1].T <= gap && lines[i].Game == lines[i - 1].Game) continue;
            double act = Active(lines, s0, i), ch = 0; for (int k = s0; k < i; k++) ch += lines[k].Ch;
            if (act >= least) res.Add(new Sess { Key = "gsm:" + lines[s0].Game, Title = lines[s0].Game, Src = "gsm", Kind = "vn", Start = Dt.FromMs(lines[s0].T * 1000), End = Dt.FromMs(lines[i - 1].T * 1000), Min = Math.Round(act / 60, 2), Chars = ch });
            s0 = i;
        }
        return res;
    }
    // A stretch of the database, however old, for the reports.
    public static List<Sess> Window(string path, DateTime a, DateTime b, double gap) {
        var l = new List<Line>(); using (var db = new Sqlite(path)) if (!db.Each("SELECT timestamp, game_name, line_text FROM game_lines WHERE timestamp >= ?1 AND timestamp < ?2 ORDER BY timestamp", r => { string n = r.S(1).Trim(), tx = r.S(2); l.Add(new Line { T = r.N(0), Len = tx.Length, Ch = Punct.Replace(tx, "").Length, Game = n == "" ? "VN" : n }); }, Dt.ToMs(a) / 1000, Dt.ToMs(b) / 1000)) throw new Exception("gsm.db query failed (its format may have changed)"); return Split(l, 0, gap, 60);
    }
}

public static class Reading {
    // Minutes (or one title's characters) since a time. A session that started before it counts for the part after it.
    public static double Min(IEnumerable<Sess> l, DateTime since) { double m = 0; foreach (var x in l) m += x.Min * Part(x, since); return m; }
    public static double Chars(IEnumerable<Sess> l, string key, DateTime since) { double c = 0; foreach (var x in l) if (x.Key == key) c += x.Chars * Part(x, since); return c; }
    public static double Part(Sess x, DateTime since) { if (x.Start >= since) return 1; if (x.End <= since) return 0; double span = (x.End - x.Start).TotalSeconds; return span > 0 ? (x.End - since).TotalSeconds / span : 0; }
    // Minutes per calendar date, sessions split where they cross midnight.
    public static Dictionary<string, double> ByDay(IEnumerable<Sess> l) {
        var d = new Dictionary<string, double>();
        foreach (var x in l) {
            var a = x.Start.Date; double span = (x.End - x.Start).TotalSeconds;
            if (x.End.Date <= a || span <= 0) { Add(d, Dt.Day(a), x.Min); continue; }
            var t = x.Start; while (t < x.End) { var n = t.Date.AddDays(1); if (n > x.End) n = x.End; Add(d, Dt.Day(t), x.Min * (n - t).TotalSeconds / span); t = n; }
        }
        return d;
    }
    static void Add(Dictionary<string, double> d, string k, double v) { double w; d.TryGetValue(k, out w); d[k] = w + v; }
}

// The web: Jiten and NihongoTracker, each with its own key file. Keys never leave this class.
public static class Web {
    static Web() { try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; ServicePointManager.DefaultConnectionLimit = 6; ServicePointManager.Expect100Continue = false; } catch { } }
    public class Reply { public int Status; public string Text = ""; public bool Ok { get { return Status >= 200 && Status < 300; } } public object Json() { try { return J.Parse(Text); } catch { return null; } } }
    public static string KeyOf(string name) { return Keys.Of(name); } public static bool HasKey(string name) { return Keys.Has(name); }
    public static Reply JitenWith(string key, string path) { return Call("https://api.jiten.moe/api" + path, "GET", "X-Api-Key", key); } public static Reply NtWith(string key, string path) { return Call("https://nihongotracker.app/api" + path, "GET", "X-API-Key", key); }
    public static Reply Call(string url, string method, string header, string key, string body = null, string idem = null, int timeout = 20000) {
        var o = new Reply();
        try {
            var q = (HttpWebRequest)WebRequest.Create(url); q.Method = method; q.Timeout = timeout; q.ReadWriteTimeout = timeout; q.Accept = "application/json"; q.UserAgent = "ReadingGate";
            if (!string.IsNullOrEmpty(key)) q.Headers[header] = key; if (!string.IsNullOrEmpty(idem)) q.Headers["Idempotency-Key"] = idem;
            if (body != null) { var b = Encoding.UTF8.GetBytes(body); q.ContentType = "application/json"; q.ContentLength = b.Length; using (var s = q.GetRequestStream()) s.Write(b, 0, b.Length); }
            using (var r = (HttpWebResponse)q.GetResponse()) { o.Status = (int)r.StatusCode; using (var sr = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) o.Text = sr.ReadToEnd(); }
        } catch (WebException e) {
            var r = e.Response as HttpWebResponse; if (r == null) { o.Text = e.Message; return o; }
            o.Status = (int)r.StatusCode; try { using (var sr = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) o.Text = sr.ReadToEnd(); } catch { }
        } catch (Exception e) { o.Text = e.Message; }
        return o;
    }
    public static Reply Jiten(string path, int timeout = 20000) { return Call("https://api.jiten.moe/api" + path, "GET", "X-Api-Key", KeyOf("Jiten"), null, null, timeout); }
    public static Reply Nt(string method, string path, string body = null, string idem = null) {
        if (!HasKey("NihongoTracker")) return new Reply { Status = -1, Text = "There’s no NihongoTracker key" };
        return Call("https://nihongotracker.app/api" + path, method, "X-API-Key", KeyOf("NihongoTracker"), body, idem, 30000);
    }
    public static List<object> List(object o) {
        var l = o as List<object>; if (l != null) return l; var j = o as Jo; if (j == null) return new List<object>();
        foreach (var k in new[] { "logs", "data", "docs", "items", "results" }) { l = j.G(k) as List<object>; if (l != null) return l; }
        foreach (var v in j.Values) { l = v as List<object>; if (l != null) return l; } return new List<object>();
    }
}
