// Reading Gate: achievements. A long view that lives on its own screen, so looking is always a choice.
// Every year is a season of its own: its counts and goals start from nothing on January 1, except that a title still set for a
// goal comes along. What isn't about one year lives under "All time": lifetime totals, words, the grammar map, and every finish.
// The boss is the exception. It keeps its wounds from one year to the next.
// What's been earned stays earned. Only three bars can go down: books waiting, words, and grammar, which say where things stand.
// The goals about particular books go by the titles you set for them, and they're earned when those are finished.
// Reading from before BossFrom comes from NihongoTracker's own logs; after that, from Hoshi and GSM directly.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

// Something counted, with a tier never far off. They start very small.
public class Fam {
    public string Id, Kind, Name, Kana, One, Many, Hint; public double[] At; public double On;   // On: past the last tier, one more every so often. 0 stops there.
    public Fam(string id, string kind, string name, string kana, string one, string many, double[] at, double on, string hint) { Id = id; Kind = kind; Name = name; Kana = kana; One = one; Many = many; At = at; On = on; Hint = hint; }
    public double Top { get { return On > 0 ? double.MaxValue : At[At.Length - 1]; } }
    public double Next(double v) { foreach (double r in At) if (v < r) return r; return On > 0 ? (Math.Floor(v / On) + 1) * On : 0; }
    // The line under the name, for the tier that's being worked toward: "Finish three novels or volumes."
    public string Goal(double n) {
        string w = Words.Count(n), c = Words.N0(n); switch (Id) {
            case "bugs": return "Read " + c + " characters in books."; case "ears": return "Read " + c + " characters along with audiobooks."; case "seen": return "Read " + c + " characters in visual novels.";
            case "authors": return "Finish books by " + w + " different authors."; case "genres": return "Finish books in " + w + " different genres."; case "words": return "Know " + c + " words well enough to call them mature.";
            case "loose": return "Read for " + Num(n) + " without stopping to look at a dictionary; skimming and skipping around are encouraged. Counts any book marked as ゆる読み.";
        } if (n <= 1) return Hint; switch (Id) {
            case "novels": return "Finish " + w + " novels or volumes."; case "aloud": return "Finish " + w + " audiobooks."; case "game": return "Finish " + w + " visual novels.";
            case "hooked": return "Get 20% into " + w + " books and leave them waiting for you. Finish one, and it comes off the count, because now you know what happens.";
            case "sits": case "onemore": return Hint.TrimEnd('.') + ", " + w + " times.";
        } return Hint;
    }
    public string Num(double n) { return Id == "loose" ? Words.HmPlain(n) : Words.N0(n); }
    public string Unit(double n) { return n == 1 ? One : Many; }
    public string Won(double n) { switch (Id) { case "bugs": case "ears": case "seen": return Words.N0(n) + " characters"; case "authors": return "Books by " + Words.N0(n) + " authors"; case "genres": return "Books in " + Words.N0(n) + " genres"; case "loose": return Num(n) + " of ゆる読み"; case "words": return Words.N0(n) + " words"; case "boss": return "All " + Words.N0(n) + " HP"; default: return Words.N0(n) + " " + Unit(n); } }
}
// Something done once. Places: how many titles it's set with, or none when the gate can see it by itself.
public class Aim { public string Id, Kind, Name, Kana, Hint; public string[] Places; public Aim(string id, string kind, string name, string kana, string[] places, string hint) { Id = id; Kind = kind; Name = name; Kana = kana; Places = places; Hint = hint; } }

// The terms of the battle with the Tsundoku: "chars:2000000", "hours:1000", or "books:50".
public static class Battle {
    public static string Unit(string g) { var p = (g ?? "").Split(':'); return p.Length == 2 && Array.IndexOf(new[] { "chars", "hours", "books" }, p[0]) >= 0 && J.Num(p[1]) >= 1 && J.Num(p[1]) <= 1e9 && J.Num(p[1]) == Math.Floor(J.Num(p[1])) ? p[0] : ""; }
    public static double Size(string g) { return J.Num(g.Split(':')[1]); }
    public static string Say(string g) { double n = Size(g); string u = Unit(g); return u == "hours" ? Words.S(n, "hour", "hours") : u == "books" ? Words.S(n, "finished title", "finished titles") : Words.S(n, "character", "characters"); }
    public static double Done(Jo done, string by, string unit) { double n = 0; var o = done == null ? null : done.O(unit); if (o != null) foreach (var k in by.Split(',')) n += o.N(k); return n; }
    public static bool Past(Jo done, string by, string g) { return Done(done, by, Unit(g)) >= Size(g); }   // it would be over on the spot
    public static string Hp(string unit, double left) { return unit == "hours" && left > 0 ? Words.HmPlain(Math.Ceiling(left * 60 - 0.001)) : Words.N0(Math.Ceiling(left)); }
}

public partial class Engine {
    // The day the first battle with the Tsundoku begins, and where NihongoTracker's logs hand over to what's counted here.
    string BossFrom { get { return Set.S("since"); } }   // the day the Gate was first opened
    public volatile Jo Achievements; DateTime achieveAt = DateTime.MinValue; Jo ach, sea; bool achQuiet; string AchFile { get { return Gate.D("achievements.json"); } }
    class Done { public string Key, Title, Name, Src, How, Author = "", Series = "", Cover = "", Note = "", Plain = ""; public DateTime? At, Began; public double Chars, Whole; public bool Eyes, Quiet; public string Kind { get { return Src == "gsm" && !Quiet ? "vn" : Eyes || Quiet ? "book" : "audio"; } } }   // Quiet: a VN with no voices, which counts with books
    class Ev { public DateTime At; public double N; }
    static readonly double[] Chars = { 1000, 5000, 10000, 30000, 50000, 100000, 250000, 500000, 1000000, 2000000 };
    public static readonly Fam[] Fams = {
        new Fam("bugs", "book", "文字虫", "もじむし", "", "", Chars, 1000000, "Every character you read in a book."),
        new Fam("novels", "book", "一冊、二冊、三冊…", "いっさつ、にさつ、さんさつ", "book", "books", new double[] { 1, 3, 6, 12, 20 }, 0, "Finish one novel or volume."),
        new Fam("hooked", "book", "続きが気になる", "つづきがきになる", "book waiting", "books waiting", new double[] { 1, 3, 5 }, 0, "Get 20% into a book and leave it waiting for you. Finish it, and it comes off the count, because now you know what happens."),
        new Fam("authors", "book", "いろんな作家", "いろんなさっか", "author", "authors", new double[] { 2, 3, 5, 10, 15, 20 }, 0, "Finish books by different authors."),
        new Fam("genres", "book", "いろいろ", "", "genre", "genres", new double[] { 3, 5, 8 }, 0, "Finish books in different genres."),
        new Fam("ears", "audio", "耳も目も", "みみもめも", "", "", Chars, 1000000, "Every character you read along with an audiobook."),
        new Fam("aloud", "audio", "朗読完走", "ろうどくかんそう", "audiobook", "audiobooks", new double[] { 1, 3, 6, 12, 20 }, 0, "Finish one audiobook."),
        new Fam("seen", "vn", "既読", "きどく", "", "", Chars, 1000000, "Every character you read in a visual novel."),
        new Fam("game", "vn", "ゲームクリア", "", "visual novel", "visual novels", new double[] { 1, 3, 5 }, 0, "Finish one visual novel."),
        new Fam("loose", "any", "まあいっか", "", "", "", new double[] { 15, 30, 60, 120, 300, 600, 1200 }, 0, "Read without stopping to look at a dictionary; skimming and skipping around are encouraged. Counts any book marked as ゆる読み."),
        new Fam("sits", "any", "コツコツ", "", "time", "times", new double[] { 1, 5, 10, 25, 50, 100 }, 50, "Sit down and read for at least 5m."),
        new Fam("onemore", "any", "あと一ページ", "あといちページ", "time", "times", new double[] { 1, 5, 10, 25, 50 }, 0, "Keep reading for 10m once you’ve read enough for the day."),
        new Fam("words", "words", "言葉の貯金", "ことばのちょきん", "word", "words", new double[] { 500 }, 500, "Words you know well enough to call mature."),
        new Fam("boss", "book", "積読", "つんどく", "", "", new double[] { 1 }, 1, "Tsundoku, the Unread")
    };
    static readonly string[] One = { "0" };
    public static readonly Aim[] Aims = {
        new Aim("series", "book", "三度の飯", "さんどのめし", new[] { "0", "1", "2" }, "Finish three books in one series."),
        new Aim("covers", "book", "色とりどり", "いろとりどり", new[] { "warm", "cool", "dark", "light" }, "Finish books with a warm, a cool, a dark, and a light cover."),
        new Aim("bold", "book", "乗り越えた！", "のりこえた", One, "Finish a book you thought would be too hard for you."),
        new Aim("blind", "book", "何の話？", "なんのはなし", One, "Finish a book without knowing what it’s about."),
        new Aim("bookbook", "book", "本の本", "ほんのほん", One, "Finish a book about books."),
        new Aim("seconds", "book", "おかわり", "", One, "Seconds, please: finish another series or standalone by the same author."),
        new Aim("welcome", "book", "おかえり", "", One, "Welcome back: finish a book you’d set aside."),
        new Aim("easy", "book", "楽勝", "らくしょう", One, "Finish the easiest book in your pile."),
        new Aim("best", "book", "自己ベスト", "じこベスト", One, "Finish a book longer or harder than any you’ve ever finished."),
        new Aim("longtitle", "book", "タイトルが長い！", "タイトルがながい", One, "Finish a book with a title of 50 or more characters. Subtitles count, but not punctuation."),
        new Aim("reunion", "any", "再会", "さいかい", One, "Finish a book or VN in Japanese that you first met in English."),
        new Aim("back", "any", "ただいま", "", null, "Read again after a few days away."),
        new Aim("map", "gram", "地図を広げる", "ちずをひろげる", null, "Widen the map: go through every grammar point, and say how well you know it."),
        new Aim("crossed", "gram", "踏破", "とうは", null, "Cross the whole map: every grammar point proven."),
    };
    public static readonly string[] Genres = { "Fantasy", "Romance", "Mystery", "Slice of life", "Horror", "Historical", "Science fiction", "School", "Thriller", "Literary", "Comedy", "Nonfiction" };
    // How long a title is: subtitles are part of it, and only kana, kanji, and other letters count, not spaces,
    // punctuation, or digits. What isn't part of it: anything in brackets (publishers, editions, illustrations), a note about
    // extras or an edition that has no brackets, and the volume number at the end.
    public const int LongTitle = 50;
    static readonly Regex Label = new Regex(@"【[^】]*】|［[^］]*］|\[[^\]]*\]|〈[^〉]*〉|（[^）]*）|\([^)]*\)"), Breaks = new Regex(@"[~〜～―—–|｜\s]+"), LastVolume = new Regex(@"^([全第]?[0-9０-９]+巻?|[全第]?[一二三四五六七八九十]+巻|[上中下]巻?)$"), Digits = new Regex(@"(?<=\D)[0-9０-９]+巻?$");
    static readonly Regex Extra = new Regex(@"電子(限定|書籍|特典|特装|版)|特典|(イラスト|挿絵|SS|小冊子|おまけ)(付|つき|入|あり|有)|ショートストーリー|(書|描)き(下|お)ろし|(特別|限定|完全|合本|新装|愛蔵|通常|特装|分冊|文庫|決定)版|短編集|(文庫|ノベルス?|ブックス)$");
    public static string TitleItself(string t) {
        var l = new List<string>(); foreach (var x in Breaks.Split(Label.Replace(t ?? "", " "))) if (x != "" && (l.Count == 0 || !Extra.IsMatch(x))) l.Add(x);
        if (l.Count > 1 && LastVolume.IsMatch(l[l.Count - 1])) l.RemoveAt(l.Count - 1); if (l.Count > 0) l[l.Count - 1] = Digits.Replace(l[l.Count - 1], ""); return string.Join(" ", l.ToArray());
    }
    public static int TitleLength(string t) { int n = 0; foreach (char c in TitleItself(t)) if (char.IsLetter(c)) n++; return n; }
    public static string HintOf(Aim g, int year) {
        return g.Hint;
    }
    public static Fam FamOf(string id) { return Array.Find(Fams, f => f.Id == id); } public static Aim AimOf(string id) { return Array.Find(Aims, g => g.Id == id); }
    static readonly Regex Tier = new Regex(@"^([a-z]+?)(\d+)$");
    static Jo In(Jo o, string k) { var v = o.O(k); if (v == null) { v = new Jo(); o[k] = v; } return v; }
    Jo Sub(string k) { return In(ach, k); }
    static double Keep(Jo h, string k, double v) { v = Math.Max(v, h.N(k)); h[k] = Math.Round(v); return v; }
    static string SeriesOf(string t) { t = Regex.Replace(Words.CleanTitle(t).Normalize(NormalizationForm.FormKC), @"[【〔\[].*?[】〕\]]", " ").Trim(); var m = Regex.Match(t, @"^(.+?)(\s|~|〜|―|-|:|\d|$)"); string s = m.Success ? m.Groups[1].Value : t; s = Regex.Replace(s, @"[一二三四五六七八九十]+$", ""); return s.Length >= 2 ? s : t; }

    // ---- earning ----
    void Put(Jo into, string id, DateTime? at, string with, bool quiet = false) { if (into.O(id) != null) return; into[id] = new Jo().Set("at", Dt.IsoOr(at ?? now)).Set("with", with); if (achQuiet || quiet) return; Sub("fresh")[id] = calToday; if (ach.B("begun")) Gate.Log("achievement: " + id + (with != "" ? " (" + with + ")" : "")); }
    void Earn(string id, DateTime? at, string with) { Put(In(sea, "earned"), id, at, with); }
    void EarnLife(string id, DateTime? at, string with) { Put(Sub("earned"), id, at, with); }   // the boss, words, and the grammar map: once, not once a year
    // A knowledge trophy keeps its place for good, but its date goes away after 7 days in a row under the mark, and comes back when you do.
    void EarnHeld(string id, bool met, string with) { var e = Sub("earned"); var o = e.O(id); if (o == null) { if (met) EarnLife(id, now, with); return; } if (met) { o["under"] = null; if (!o.Has("at")) { o["at"] = Dt.Iso(now); o["with"] = with; } return; } if (!o.Has("under")) o["under"] = calToday; else if (Dt.Between(o.S("under"), calToday) >= 7) o["at"] = null; }
    static double TopOf(Jo earned, string fam) { double t = 0; foreach (var k in earned.Keys) { var m = Tier.Match(k); if (m.Success && m.Groups[1].Value == fam) t = Math.Max(t, double.Parse(m.Groups[2].Value)); } return t; }
    // Every tier reached and not noted yet, each with the date it was really reached. One below a tier already earned is only filled in.
    void Climb(string fam, double have, Func<double, DateTime?> when, Func<double, string> with = null) { var f = FamOf(fam); var e = In(sea, "earned"); double top = TopOf(e, fam); for (double r = f.Next(0); r > 0 && r <= have; r = f.Next(r)) if (e.O(fam + r) == null) Put(e, fam + r, when(r), with == null ? "" : with(r), r < top); }
    // Taken back: tiers that only stood on something that turned out not to count.
    void Unclimb(string fam, double have, DateTime since) { var e = In(sea, "earned"); foreach (var k in new List<string>(e.Keys)) { var m = Tier.Match(k); if (!m.Success || m.Groups[1].Value != fam || double.Parse(m.Groups[2].Value) <= have) continue; var at = e.O(k).T("at"); if (at == null || at < since) continue; e.Remove(k); Sub("fresh").Remove(k); } }
    static DateTime? Cross(List<Ev> l, double r) { double n = 0; foreach (var e in l) { n += e.N; if (n >= r) return e.At; } return null; }

    // ---- seasons ----
    void LoadAch() {
        if (ach != null) return; ach = Gate.Load(AchFile) ?? new Jo(); if (ach.O("seasons") == null) { ach["first"] = now.Year.ToString(); ach["v"] = 2; Sub("seasons"); return; } if (ach.I("v") < 2) achQuiet = true;
    }
    int FirstYear { get { return ach.I("first"); } } DateTime FromOf(int yr) { return yr == FirstYear ? DateTime.MinValue : new DateTime(yr, 1, 1); }   // the first year takes in everything before it
    // The year's own record. When one ends, it's counted one last time before the next begins, so its last evening isn't lost. The
    // new one starts from the places books had reached by then, and brings along the titles still set for a goal.
    void Season() {
        LoadAch(); string y = now.Year.ToString(); var ss = Sub("seasons"); var s = ss.O(y); if (s != null && (s.Has("start") || now.Year == FirstYear)) { sea = s; return; } string p = ""; foreach (var k in ss.Keys) if (string.CompareOrdinal(k, y) < 0 && string.CompareOrdinal(k, p) > 0) p = k;
        if (p != "" && listsOk) { bool q = achQuiet; sea = ss.O(p); achQuiet = true; try { Count(int.Parse(p)); } catch (Exception e) { Gate.LogOnce("achieve", "achievements: " + e.Message, 1440); } achQuiet = q; } else if (p != "") { sea = ss.O(p); return; }   // the reading hasn't been looked at yet
        if (s == null) { s = new Jo(); ss[y] = s; } if (now.Year != FirstYear) {
            var st = new Jo(); foreach (var kv in Sub("pos")) st[kv.Key] = kv.Value; s["start"] = st; ach["fresh"] = new Jo();
            if (p != "") foreach (var g in In(ss.O(p), "goals")) { int n = 0; foreach (var kv in (Jo)g.Value) { var e = kv.Value as Jo; if (e == null || e.Has("done")) continue; var c = new Jo(); foreach (var x in e) if (x.Key != "fresh") c[x.Key] = x.Value; In(In(s, "goals"), g.Key)[g.Key == "genres" ? (n++).ToString() : kv.Key] = c; } } Gate.Log("achievements: " + y + " starts fresh");
        } sea = s;
    }
    // Once, for a file from before the goals went by set titles: the places are filled with the books that had earned them, the tiers
    // that aren't there any more come off, and what the titles are set by now isn't worked out any more.
    void Renew(List<Done> fin) {
        if (ach.I("v") >= 2) return; ach["v"] = 2; if (!Gate.Dry) try { File.Copy(AchFile, Gate.D("achievements-old-page.json"), true); } catch { }
        Func<Done, DateTime?, Jo> put = (f, at) => new Jo().Set("key", f.Key).Set("name", f.Name).Set("cover", f.Cover).Set("done", Dt.IsoOr(at ?? f.At));
        foreach (var sv in Sub("seasons").Values) {
            var y1 = (Jo)sv; var e = In(y1, "earned"); var goals = In(y1, "goals");
            foreach (var id in new[] { "seconds", "best", "easy", "welcome", "longtitle" }) { var o = e.O(id); if (o == null) continue; string w = o.S("with"); var f = fin.Find(x => x.Src == "hoshi" && (w == x.Title || w == x.Name || w.StartsWith(x.Name + " · "))); if (f != null) In(goals, id)["0"] = put(f, o.T("at")); }
            if (e.O("series") != null) { string w = e.O("series").S("with").Replace(", three books", ""); e.O("series")["with"] = w; int n = 0; foreach (var f in fin) if (f.Src == "hoshi" && f.Series == w && n < 3) In(goals, "series")[(n++).ToString()] = put(f, null); }
            foreach (var kv in In(y1, "covers")) { var f = fin.Find(x => x.Src == "hoshi" && x.Name == J.Str(kv.Value)); if (f != null) In(goals, "covers")[kv.Key] = put(f, null); }
            foreach (var k in new List<string>(e.Keys)) { if (k.StartsWith("candles") || k.StartsWith("hooked") || k == "ohwell" || k == "onemore") { e.Remove(k); continue; } var o = e.O(k); string w = o.S("with"); o["with"] = k.StartsWith("sits") ? "" : Regex.Replace(w, @" · [\d,]+ characters$", ""); }
            foreach (var k in new[] { "ends", "covers", "genres" }) y1.Remove(k);
        }
        foreach (var k in new[] { "starts", "tones", "difficulty", "logStamp" }) ach.Remove(k); ach["fresh"] = new Jo(); Gate.Log("achievements: moved to the new page. The file from before is data\\achievements-old-page.json");
    }

    // ---- characters: in books, with audio, and in VNs ----
    static double DaysSince(Gsm.Game g, string d) { double n = 0; foreach (var kv in g.ByDay) if (kv.Key[0] != 'a' && string.CompareOrdinal(kv.Key, d) >= 0) n += kv.Value; return n; }
    // What was read from one time up to another, oldest first. Games go by their daily totals, which GSM keeps for good.
    List<Ev>[] Pools(DateTime from, DateTime to) {
        var o = new[] { new List<Ev>(), new List<Ev>(), new List<Ev>() }; foreach (var s in hoshi.Since(DateTime.MinValue)) if (s.Chars > 0 && s.Start >= from && s.Start < to) o[s.Kind == "eyes" ? 0 : 1].Add(new Ev { At = s.End, N = s.Chars });
        var unv = ach.A("unvoiced"); string d0 = Dt.Day(from), d1 = Dt.Day(to); foreach (var g in gsm.Games.Values) { bool u = unv.Contains("gsm:" + g.Name); foreach (var kv in g.ByDay) if (kv.Key[0] != 'a' && Dt.IsDay(kv.Key) && string.CompareOrdinal(kv.Key, d0) >= 0 && string.CompareOrdinal(kv.Key, d1) < 0) o[u && string.CompareOrdinal(kv.Key, BossFrom) >= 0 ? 0 : 2].Add(new Ev { At = kv.Key == calToday ? now : Dt.Of(kv.Key).AddHours(12), N = kv.Value }); }
        foreach (var l in o) l.Sort((a, b) => a.At.CompareTo(b.At)); return o;
    }
    static double Total(List<Ev> l) { double n = 0; foreach (var e in l) n += e.N; return n; }
    // NihongoTracker's logs, read again only when they've changed: the characters from before BossFrom, with the date each tier was
    // reached, and every log tagged as a loose read.
    static readonly string[] BossKeys = { "boss", "bossAudio", "bossVn" }, BossKinds = { "book", "audio", "vn" };
    static readonly string[] PoolIds = { "bugs", "ears", "seen" }, PoolKeys = { "eyes", "audio", "vn" };
    static bool NtLoose(Jo log, HashSet<string> ids) { foreach (var g in log.A("tags")) { var o = g as Jo; if (o != null && Nt.IsLoose(o.S("name"))) return true; if (ids.Contains(o != null ? o.S("_id") : J.Str(g))) return true; } return false; }
    static Jo SlimLog(Jo l) { var m = l.O("media"); return new Jo().Set("id", l.S("_id")).Set("at", Dt.IsoOr(l.T("date"))).Set("min", l.N("time")).Set("type", l.S("type")).Set("media", l.S("mediaId")).Set("title", Nt.Title(m) != "" ? Nt.Title(m) : l.S("description")); }
    void ReadLogs() {
        try {
            string lf = Path.Combine(Gate.Data, "history", "nt-logs.json"), tf = Path.Combine(Gate.Data, "history", "nt-tags.json"); var stamp = File.Exists(lf) ? File.GetLastWriteTimeUtc(lf).Ticks.ToString() : ""; if (stamp == "" || ach.S("logStamp") == stamp) return; var bossFrom = Dt.Of(BossFrom);
            var aud = new HashSet<string>(); var lt = new HashSet<string>(); if (File.Exists(tf)) foreach (var x in Web.List(J.Parse(Gate.Read(tf)))) { var g = x as Jo; if (g == null) continue; if (g.S("name").IndexOf("audio", StringComparison.OrdinalIgnoreCase) >= 0) aud.Add(g.S("_id")); if (Nt.IsLoose(g.S("name"))) lt.Add(g.S("_id")); }
            var ev = new[] { new List<Ev>(), new List<Ev>(), new List<Ev>() }; var ll = new List<object>();
            foreach (var x in Web.List(J.Parse(Gate.Read(lf)))) {
                var l = x as Jo; if (l == null) continue; var d = l.T("date"); double c = l.N("chars"); if (d == null) continue; if (NtLoose(l, lt)) { ll.Add(SlimLog(l)); continue; } if (d >= bossFrom || c <= 0) continue;
                string ty = l.S("type"); bool a = ty == "audio"; foreach (var g in l.A("tags")) { var go = g as Jo; if (aud.Contains(go != null ? go.S("_id") : J.Str(g))) a = true; } ev[ty == "vn" || ty == "game" ? 2 : a ? 1 : 0].Add(new Ev { At = d.Value, N = c });
            }
            var bf = new Jo(); var when = new Jo(); for (int i = 0; i < 3; i++) { ev[i].Sort((a, b) => a.At.CompareTo(b.At)); double n = Total(ev[i]); bf[PoolKeys[i]] = n; var f = FamOf(PoolIds[i]); for (double r = f.Next(0); r <= n; r = f.Next(r)) when[PoolIds[i] + r] = Dt.IsoOr(Cross(ev[i], r)); }
            ach["before"] = bf.Set("when", when); ach["looseLogs"] = ll; ach["logStamp"] = stamp;
            // The first year's last logs can turn up after it has ended.
            if (now.Year == FirstYear + 1 && now.Month == 1 && Sub("seasons").O(FirstYear.ToString()) != null) { var keep = sea; bool q = achQuiet; sea = Sub("seasons").O(FirstYear.ToString()); achQuiet = true; CountChars(FirstYear); sea = keep; achQuiet = q; }
        } catch (Exception e) { Gate.LogOnce("ach-logs", "achievements: couldn't read NihongoTracker's logs: " + e.Message, 1440); }
    }
    double[] CountChars(int yr) {
        bool first = yr == FirstYear; var bf = first ? ach.O("before") : null; var to = new DateTime(yr + 1, 1, 1); var p = Pools(bf != null ? Dt.Of(BossFrom) : FromOf(yr), to); var o = new double[3]; var h = In(sea, "high");
        for (int i = 0; i < 3; i++) { double b = bf == null ? 0 : bf.N(PoolKeys[i]); var l = p[i]; string id = PoolIds[i]; o[i] = Keep(h, PoolKeys[i], b + Total(l)); Climb(id, o[i], r => r <= b ? (bf.O("when") ?? new Jo()).T(id + r) : Cross(l, r - b)); } return o;
    }

    // ---- sittings, and time read loosely ----
    // Each day's VN sittings and minutes, noted while GSM's lines are recent, because the lines themselves are let go after 45 days.
    void NoteVnDays(List<Sess> vns) {
        var d = Sub("vnDays"); string safe = Dt.Day(now.AddDays(-43)); var by = Reading.ByDay(vns); var n = new Dictionary<string, int>(); foreach (var s in vns) if (s.Min >= 5) { string k = Dt.Day(s.Start); int w; n.TryGetValue(k, out w); n[k] = w + 1; }
        if (gsm.BadSince != null || gsm.Missing) return; foreach (var k in new List<string>(d.Keys)) if (string.CompareOrdinal(k, safe) >= 0) d.Remove(k); foreach (var kv in by) if (string.CompareOrdinal(kv.Key, safe) >= 0) { int w; n.TryGetValue(kv.Key, out w); d[kv.Key] = new Jo().Set("n", w).Set("m", Math.Round(kv.Value, 1)); }
    }
    List<DateTime> Sittings(DateTime from, DateTime to) { var l = new List<DateTime>(); foreach (var s in hoshi.Since(DateTime.MinValue)) if (!s.Loose && s.Min >= 5 && s.Start >= from && s.Start < to) l.Add(s.Start); string a = Dt.Day(from), b = Dt.Day(to); foreach (var kv in Sub("vnDays")) if (Dt.IsDay(kv.Key) && string.CompareOrdinal(kv.Key, a) >= 0 && string.CompareOrdinal(kv.Key, b) < 0) for (int i = ((Jo)kv.Value).I("n"); i > 0; i--) l.Add(Dt.Of(kv.Key).AddHours(12)); l.Sort(); return l; }
    // Tagged sessions here, and logs with that tag that weren't counted here, so a paper book gets in as well.
    static readonly string[] NotBooks = { "anime", "video", "movie", "tv show", "vn", "game" };
    List<Ev> LooseTime(DateTime from, DateTime to) {
        var l = new List<Ev>(); var days = new Dictionary<string, HashSet<string>>(); foreach (var s in hoshi.Since(DateTime.MinValue)) if (s.Loose) { string d = Dt.Day(s.Start); if (!days.ContainsKey(d)) days[d] = new HashSet<string>(); days[d].Add(s.Key); if (s.Start >= from && s.Start < to) l.Add(new Ev { At = s.End, N = s.Min }); }
        var logs = new List<Jo>(ach.Os("looseLogs")); try { var ids = new HashSet<string>(); foreach (var g in Nt.Tags.ToArray()) if (Nt.IsLoose(g.S("name"))) ids.Add(g.S("_id")); foreach (var x in Nt.Logs.ToArray()) if (NtLoose(x, ids) && !logs.Exists(y => y.S("id") == x.S("_id"))) logs.Add(SlimLog(x)); } catch { }   // today's, before the nightly copy has them
        var sent = LooseAll.A("sent"); Jo map = null; foreach (var x in logs) {
            var at = x.T("at"); if (at == null || at < from || at >= to || Array.IndexOf(NotBooks, x.S("type")) >= 0 || x.N("min") <= 0 || (x.S("id") != "" && sent.Contains(x.S("id")))) continue; if (map == null) map = Gate.ReadJo(Gate.D("nt-titles.json")) ?? new Jo(); bool had = false; string t = Words.Fold(x.S("title"));
            foreach (var d in new[] { Dt.Day(at.Value), Dt.Day(at.Value.AddHours(-12)) }) { HashSet<string> ks; if (days.TryGetValue(d, out ks)) foreach (var k in ks) { string bt = Words.Fold(Words.CleanTitle(k.Substring(6))); var m = map.O(k); if ((x.S("media") != "" && m != null && m.S("mediaId") == x.S("media")) || (t.Length > 1 && (t.Contains(bt) || bt.Contains(t)))) had = true; } } if (!had) l.Add(new Ev { At = at.Value, N = x.N("min") });
        }
        l.Sort((a, b) => a.At.CompareTo(b.At)); return l;
    }
    // A tag changes what a book's reading counted for, so the kept high marks and the tiers standing on it move along.
    double[] Measure() { var a = Pools(Dt.Of(BossFrom), DateTime.MaxValue.Date); var bf = now.Year == FirstYear && ach.O("before") != null; var s = bf ? a : Pools(FromOf(now.Year), DateTime.MaxValue.Date); return new[] { Total(a[0]), Total(a[1]), Total(s[0]), Total(s[1]), Sittings(FromOf(now.Year), DateTime.MaxValue.Date).Count }; }
    void Moved(string key, Action change) {
        Season(); OldWeeks(key); var b = Measure(); double t0 = Total(LooseTime(FromOf(now.Year), DateTime.MaxValue.Date)); change(); var a = Measure(); OldWeeks(key); Action<Jo, string, double> mv = (h, k, n) => { if (h.Has(k)) h[k] = Math.Max(0, Math.Round(h.N(k) + n)); }; var hi = Sub("high"); var sh = In(sea, "high");
        mv(hi, "eyes", a[0] - b[0]); mv(hi, "audio", a[1] - b[1]); mv(hi, "life", a[0] - b[0] + a[1] - b[1]); foreach (var k in BossKeys) hi.Remove(k); mv(sh, "eyes", a[2] - b[2]); mv(sh, "audio", a[3] - b[3]); mv(sh, "sits", a[4] - b[4]); In(sea, "reach").Remove(key); In(sea, "hooked").Remove(key);
        var bk = hoshi.ByKey(key); DateTime since = now.Date; if (bk != null) foreach (var r in bk.Rows) if (LooseAs(key, r.Start) != "" && r.Start.Date < since) since = r.Start.Date; if (a[2] < b[2]) Unclimb("bugs", sh.N("eyes"), since); if (a[3] < b[3]) Unclimb("ears", sh.N("audio"), since); if (a[4] < b[4]) Unclimb("sits", sh.N("sits"), since);
        double t1 = Total(LooseTime(FromOf(now.Year), DateTime.MaxValue.Date)); if (t1 < t0) Unclimb("loose", t1, DateTime.MinValue); Gate.Write(AchFile, J.Write(ach));
    }

    // ================= one year's count =================
    class Tally { public double[] Chars; public double Loose; public int Novels, Aloud, Games, Authors, Hooked, Sits, OneMore, Genres; public List<Done> All, Mine; }
    Tally Count(int yr) {
        bool first = yr == FirstYear; DateTime from = FromOf(yr), to = new DateTime(yr + 1, 1, 1); var o = new Tally(); var all = hoshi.Since(DateTime.MinValue).FindAll(s => s.Start < to); all.Sort((a, b) => a.Start.CompareTo(b.Start));
        o.All = Finished(all).FindAll(f => f.At == null || f.At < to); o.Mine = o.All.FindAll(f => first || (f.At != null && f.At >= from)); var fin = o.All; Renew(fin); ReadLogs();
        // ---- characters, and what's finished ----
        o.Chars = CountChars(yr); var novels = new List<Done>(); var aloud = new List<Done>(); var games = new List<Done>(); var authors = new List<Done>(); var by = new HashSet<string>();
        foreach (var f in o.Mine) {   // oldest first
            if (f.Src == "gsm") { if (f.How != "routes") (f.Quiet ? novels : games).Add(f); continue; } (f.Eyes ? novels : aloud).Add(f); if (f.Author != "" && by.Add(f.Author)) authors.Add(f);
        }
        o.Novels = novels.Count; o.Aloud = aloud.Count; o.Games = games.Count; o.Authors = authors.Count; Func<List<Done>, Func<double, DateTime?>> at = l => r => l[(int)r - 1].At; Func<List<Done>, Func<double, string>> nm = l => r => l[(int)r - 1].Name;
        if (ach.Remove("recount")) { var bf = Dt.Of(BossFrom); Unclimb("novels", o.Novels, bf); Unclimb("game", o.Games, bf); Unclimb("bugs", o.Chars[0], bf); Unclimb("seen", o.Chars[2], bf); }   // a game just went to books, or came back, so tiers that only stood on it go too
        Climb("novels", o.Novels, at(novels), nm(novels)); Climb("aloud", o.Aloud, at(aloud), nm(aloud)); Climb("game", o.Games, at(games), nm(games)); Climb("authors", o.Authors, at(authors), r => "The latest: " + authors[(int)r - 1].Author);

        // ---- the titles you set ----
        foreach (var kv in In(sea, "goals")) {
            var got = new List<Jo>(); foreach (var pv in (Jo)kv.Value) { var e = pv.Value as Jo; if (e == null) continue; if (!e.Has("done")) { var f = o.Mine.Find(x => x.Key == e.S("key") && x.How != "routes"); if (f != null) { e["done"] = Dt.IsoOr(f.At ?? now); e["name"] = f.Name; if (f.Cover != "") e["cover"] = f.Cover; } } if (e.Has("done")) got.Add(e); }
            got.Sort((a, b) => a.T("done").Value.CompareTo(b.T("done").Value)); if (kv.Key == "genres") { o.Genres = got.Count; Climb("genres", got.Count, r => got[(int)r - 1].T("done"), r => { var l = new List<string>(); for (int i = 0; i < (int)r; i++) l.Add(got[i].S("genre")); return Words.List(l); }); continue; }
            var g = AimOf(kv.Key); if (g == null || g.Places == null || got.Count < g.Places.Length) continue; string with = got[0].S("name"); if (kv.Key == "covers") with = ""; else if (kv.Key == "series") { var f = o.All.Find(x => x.Key == got[0].S("key")); if (f != null && f.Series != "") with = f.Series; } Earn(kv.Key, got[got.Count - 1].T("done"), with);
        }

        // ---- books waiting: 20% in this year, and not finished ----
        // How far a book has got: from where it stood on January 1, and never further than what was actually read since, so turning
        // ahead to look at something doesn't count.
        var reach = In(sea, "reach"); var start = In(sea, "start"); var pos = Sub("pos"); var hooked = In(sea, "hooked"); if (first) sea.Remove("start");
        foreach (var b in hoshi.Books.Values) {
            if (b.Total <= 0 || LooseRead(b.Key) != null) continue; var f = fin.Find(x => x.Key == b.Key); bool done = f != null; var thru = LooseThrough(b.Key); double read = 0; foreach (var s in all) if (s.Key == b.Key && s.Start >= from && (thru == null || s.Start >= thru)) read += s.Chars;
            double st = first || thru != null ? 0 : start.Has(b.Key) ? start.N(b.Key) : done && !o.Mine.Contains(f) ? b.Total : b.Rows.Count > 0 && b.Rows[b.Rows.Count - 1].Start < from ? Math.Max(0, b.Pos - read / 0.95) : 0;
            double p = done ? b.Total : Math.Max(reach.N(b.Key), read <= 0 ? st : Math.Max(st, Math.Min(b.Pos, st + read / 0.95 + 200))); if (p > st) reach[b.Key] = Math.Round(p); if (p >= b.Total * 0.2 && st < b.Total * 0.2) hooked[b.Key] = true; p = Math.Max(p, pos.N(b.Key)); if (p > 0) pos[b.Key] = Math.Round(p);
        }
        foreach (var k in hooked.Keys) if (!fin.Exists(f => f.Key == k) && LooseRead(k) == null) o.Hooked++; var since = Waited(hooked, fin, from); int most = 0; foreach (var w in since) most = Math.Max(most, w.Key); Climb("hooked", first ? Math.Max(o.Hooked, most) : o.Hooked, r => { DateTime d; return since.TryGetValue((int)r, out d) ? (DateTime?)d : null; });

        // ---- sitting down, one more page, coming back, and reading loosely ----
        var sat = Sittings(from, to); o.Sits = (int)Keep(In(sea, "high"), "sits", sat.Count); Climb("sits", o.Sits, r => sat.Count >= r ? (DateTime?)sat[(int)r - 1] : null);
        var opened = Sub("opened"); if (t.OpenAt != null && Dt.IsDay(t.OpenDate)) opened[t.OpenDate] = Dt.Iso(t.OpenAt.Value); var more = In(sea, "onemore");
        foreach (var d in new List<string>(opened.Keys)) {   // looked at for a few days, in case the last pages came in late
            if (Dt.Between(d, calToday) > 3) { opened.Remove(d); continue; } var op = opened.T(d); if (op == null || more.Has(d) || op < from || op >= to) continue; var end = Dt.Of(d).AddDays(1); double m = 0;
            foreach (var s in Join(all, vnMonth)) if (!s.Loose && s.End > op && s.Start < end) { double span = (s.End - s.Start).TotalSeconds; m += span <= 0 ? 0 : s.Min * (s.End - (s.Start > op ? s.Start : op.Value)).TotalSeconds / span; } if (m >= 10) more[d] = true;
        }
        o.OneMore = more.Count; var md = new List<string>(more.Keys); md.Sort(string.CompareOrdinal); Climb("onemore", o.OneMore, r => md[(int)r - 1] == calToday ? now : Dt.Of(md[(int)r - 1]).AddHours(12));
        { var dm = Reading.ByDay(all); foreach (var kv in Sub("vnDays")) { double w; dm.TryGetValue(kv.Key, out w); dm[kv.Key] = w + ((Jo)kv.Value).N("m"); } var ds = new List<string>(); foreach (var kv in dm) if (kv.Value >= 1 && string.CompareOrdinal(kv.Key, Dt.Day(to)) < 0) ds.Add(kv.Key); ds.Sort(string.CompareOrdinal); for (int i = 1; i < ds.Count; i++) if (string.CompareOrdinal(ds[i], Dt.Day(from)) >= 0 && Dt.Between(ds[i - 1], ds[i]) >= 4) Earn("back", Dt.Of(ds[i]), ""); }
        var lt = LooseTime(from, to); o.Loose = Math.Floor(Total(lt) + 0.01); Climb("loose", o.Loose, r => Cross(lt, r - 0.01)); return o;
    }
    // When there were first one, two, or more books waiting at once, worked out from the reading itself.
    Dictionary<int, DateTime> Waited(Jo hooked, List<Done> fin, DateTime from) {
        var ev = new List<Ev>(); foreach (var k in hooked.Keys) {
            var b = hoshi.ByKey(k); if (b == null) continue; var f = fin.Find(x => x.Key == k); var rs = new List<Sess>(); double sum = 0; foreach (var r in b.Rows) if (LooseAs(k, r.Start) == "") { rs.Insert(0, r); sum += r.Chars; } double at = Math.Max(0, (f != null ? b.Total : b.Pos) - sum); DateTime? hit = null;
            foreach (var r in rs) { at += r.Chars; if (at >= b.Total * 0.2) { hit = r.End; break; } } if (hit == null) { if (f != null) continue; hit = now; } if (hit < from) hit = from; if (f != null && (f.At == null || f.At <= hit)) continue; ev.Add(new Ev { At = hit.Value, N = 1 }); if (f != null) ev.Add(new Ev { At = f.At.Value, N = -1 });
        }
        ev.Sort((a, b) => a.At != b.At ? a.At.CompareTo(b.At) : a.N.CompareTo(b.N)); var o = new Dictionary<int, DateTime>(); int n = 0; foreach (var e in ev) { n += (int)e.N; if (n > 0 && !o.ContainsKey(n)) o[n] = e.At; } return o;
    }

    void Achieve() {
        LoadGrammar(); GrammarState(); LoadAch(); bool renew = ach.I("v") < 2; Season(); int yr = now.Year; if (renew && yr != FirstYear) { var cur = sea; sea = Sub("seasons").O(FirstYear.ToString()); achQuiet = true; Count(FirstYear); sea = cur; }
        NoteVnDays(gsm.Since(DateTime.MinValue)); var o = Count(yr); var bossFrom = Dt.Of(BossFrom);
        // ---- over every year: lifetime characters, and the boss ----
        var hi = Sub("high"); var bf = ach.O("before"); var after = Pools(bossFrom, DateTime.MaxValue.Date); var life3 = bf != null ? after : Pools(DateTime.MinValue, DateTime.MaxValue.Date); var life = new double[3]; for (int i = 0; i < 3; i++) life[i] = Keep(hi, PoolKeys[i], Total(life3[i]) + (bf == null ? 0 : bf.N(PoolKeys[i]))); double sum = Keep(hi, "life", life[0] + life[1] + life[2]);
        Jo boss = Fight(bossFrom);
        // ---- what's known: not a yearly thing ----
        AskJiten(); var words = Sub("words"); double mature = words.N("mature"); int wNext = 0;
        if (words.Has("mature")) { if (!words.Has("first")) words["first"] = mature >= 3500 ? 4000 : Math.Ceiling((mature + 200) / 500) * 500; int r = words.I("first"); while (Sub("earned").O("words" + r) != null || mature >= r) { EarnHeld("words" + r, mature >= r, ""); r = r < 4000 ? Math.Min(4000, r + 500) : r + 1000; } wNext = r; }
        int solid = 0, conf = 0; foreach (var g in Grammar) { if (g.Confirmed) conf++; else if (g.Mark == "solid") solid++; } if (Grammar.Count > 0) { EarnLife("map", Dt.Parse(gram.S("mapAt")) ?? now, "50 lessons, " + Words.N0(Grammar.Count) + " points"); EarnHeld("crossed", conf == Grammar.Count, Words.N0(conf) + " points"); }
        ach["begun"] = true; achQuiet = false; Gate.Write(AchFile, J.Write(ach));

        // ---- the screen: this year. Everything keeps its place ----
        var s = new Jo().Set("year", yr); var have = new Jo().Set("bugs", o.Chars[0]).Set("ears", o.Chars[1]).Set("seen", o.Chars[2]).Set("novels", o.Novels).Set("aloud", o.Aloud).Set("game", o.Games).Set("authors", o.Authors).Set("hooked", o.Hooked).Set("sits", o.Sits).Set("onemore", o.OneMore).Set("loose", o.Loose).Set("genres", o.Genres);
        var got = In(sea, "earned"); var cards = new Jo(); foreach (var f in Fams) { if (!have.Has(f.Id)) continue; double h = have.N(f.Id), top = TopOf(got, f.Id), next = f.Next(Math.Max(h, top)); var c = new Jo().Set("have", h).Set("of", next > 0 ? next : f.Top); if (next <= 0) c["at"] = got.O(f.Id + f.Top) == null ? null : got.O(f.Id + f.Top).S("at"); cards[f.Id] = c; } s["fams"] = cards;
        var gs = new Jo(); foreach (var g in Aims) if (g.Places != null) gs[g.Id] = Places(g.Id, g.Places, got); { double n = cards.O("genres").N("of"); int k = 0; foreach (var x in In(In(sea, "goals"), "genres").Keys) k = Math.Max(k, int.Parse(x) + 1); var ps = new string[(int)Math.Max(n, k)]; for (int i = 0; i < ps.Length; i++) ps[i] = i.ToString(); var c = Places("genres", ps, got); if (cards.O("genres").Has("at")) c["at"] = cards.O("genres").S("at"); gs["genres"] = c; } s["goals"] = gs;
        s["boss"] = boss; var lap = Lap(yr); s["earned"] = lap; int news = 0; foreach (Jo x in lap) if (x.B("new")) news++; s["news"] = news;
        Func<List<Done>, List<object>> shelf = l => { var r = new List<object>(); for (int i = l.Count - 1; i >= 0; i--) { var f = l[i]; r.Add(new Jo().Set("key", f.Key).Set("title", f.Name).Set("full", f.Title).Set("author", f.Author).Set("src", f.Src).Set("how", f.How).Set("kind", f.Kind).Set("at", Dt.IsoOr(f.At)).Set("began", Dt.IsoOr(f.Began)).Set("chars", f.Chars).Set("cover", f.Cover).Set("note", f.Note).Set("plain", f.Plain)); } return r; }; s["books"] = shelf(o.Mine);
        // ---- the screen: all time ----
        var past = new List<object>(); var ys = new List<string>(Sub("seasons").Keys); ys.Sort(string.CompareOrdinal); ys.Reverse(); foreach (var y in ys) if (y != yr.ToString()) { var l = Lap(int.Parse(y)); if (l.Count > 0) past.Add(new Jo().Set("year", y).Set("earned", l)); }
        s["all"] = new Jo().Set("life", new Jo().Set("of", (Math.Floor(sum / 1000000) + 1) * 1000000).Set("have", sum).Set("eyes", life[0]).Set("vn", life[2]).Set("audio", life[1])).Set("words", wNext > 0 ? new Jo().Set("of", wNext).Set("have", mature) : null).Set("map", Grammar.Count > 0 ? new Jo().Set("total", Grammar.Count).Set("confirmed", conf).Set("solid", solid) : null).Set("books", shelf(Finished(hoshi.Since(DateTime.MinValue)))).Set("past", past);
        Achievements = s;
    }
    Jo Places(string id, string[] places, Jo got) {
        var g = In(In(sea, "goals"), id); var l = new List<object>(); foreach (var p in places) { var e = g.O(p); var x = new Jo().Set("place", p); if (e != null) { string cv = CoverFor(e.S("key")); x.Set("key", e.S("key")).Set("name", e.Has("done") ? e.S("name") : NameOf(e.S("key"))).Set("cover", cv != "" ? cv : e.S("cover")).Set("done", e.S("done")).Set("fresh", e.B("fresh")).Set("genre", e.S("genre")); } l.Add(x); } return new Jo().Set("places", l).Set("at", got.O(id) == null ? null : got.O(id).S("at"));
    }
    // What a year earned. Of something with tiers, only the highest shows, with which one it is.
    List<object> Lap(int year) {
        bool first = year == FirstYear; var all = new Jo(); foreach (var kv in In(In(Sub("seasons"), year.ToString()), "earned")) all[kv.Key] = kv.Value; foreach (var kv in Sub("earned")) { var e = kv.Value as Jo; var at = e == null ? null : e.T("at"); if (at != null ? at.Value.Year == year || (first && at.Value.Year < year) : year == now.Year && e != null) all[kv.Key] = e; }
        var under = new Dictionary<string, List<double>>(); foreach (var k in all.Keys) { var m = Tier.Match(k); if (!m.Success) continue; string f = m.Groups[1].Value; if (!under.ContainsKey(f)) under[f] = new List<double>(); under[f].Add(double.Parse(m.Groups[2].Value)); } foreach (var u in under.Values) u.Sort(); var l = new List<Jo>();
        foreach (var kv in all) {
            var e = (Jo)kv.Value; string id = kv.Key; var j = new Jo().Set("id", id).Set("at", e.S("at")).Set("with", e.S("with")).Set("new", year == now.Year && Sub("fresh").Has(id)); if (id.StartsWith("boss")) { l.Add(j.Set("kind", "book").Set("name", "積読").Set("kana", "つんどく").Set("hint", "The Tsundoku, beaten.").Set("place", -1)); continue; } var g = AimOf(id); if (g != null) { l.Add(j.Set("kind", g.Kind).Set("name", g.Name).Set("kana", g.Kana).Set("hint", HintOf(g, year)).Set("place", 100 + Array.IndexOf(Aims, g))); continue; }
            var m = Tier.Match(id); var f = m.Success ? FamOf(m.Groups[1].Value) : null; if (f == null) continue; double n = double.Parse(m.Groups[2].Value); var u = under[f.Id]; if (u[u.Count - 1] != n) continue; int tier = 1; for (double r = f.Next(0); r > 0 && r < n; r = f.Next(r)) tier++; l.Add(j.Set("kind", f.Kind).Set("name", f.Name).Set("kana", f.Kana).Set("hint", f.Won(n)).Set("tier", tier).Set("place", Array.IndexOf(Fams, f)));
        }
        l.Sort((x, y) => string.CompareOrdinal(y.S("at"), x.S("at"))); var o = new List<object>(); foreach (var x in l) o.Add(x); return o;
    }
    // ---- the boss: one battle at a time, which goes on for as many years as it takes ----
    // Everything since the battle began, in each way it can be counted, for each kind of reading. A loose read's time goes with what it was
    // read as, a book or an audiobook. Changing the terms only adds these up differently, so nothing is lost by it.
    public volatile Jo BossDone;
    Jo Fight(DateTime bossFrom) {
        var b = Sub("battle"); if (!Dt.IsDay(b.S("from"))) b.Set("from", BossFrom).Set("n", 1);
        // Once it's beaten, it rests for the rest of the day. The next one wakes the day after, on the same terms.
        if (b.Has("won") && string.CompareOrdinal(Dt.Day(b.T("won").Value), calToday) < 0) { b["from"] = Dt.Add(Dt.Day(b.T("won").Value), 1); b["n"] = b.I("n") + 1; b.Remove("won"); foreach (var k in BossKeys) Sub("high").Remove(k); Gate.Log("the Tsundoku: another one wakes"); }
        var from = Dt.Of(b.S("from")); var hi = Sub("high"); var unit = new[] { "chars", "hours", "books" }; var ev = new Dictionary<string, List<Ev>>(); foreach (var u in unit) foreach (var k in BossKinds) ev[u + k] = new List<Ev>();
        var p = Pools(from, DateTime.MaxValue.Date); for (int i = 0; i < 3; i++) ev["chars" + BossKinds[i]] = p[i]; foreach (var x in hoshi.Since(from)) if (x.Start >= from) ev["hours" + (x.Kind == "eyes" ? "book" : "audio")].Add(new Ev { At = x.End, N = x.Min / 60 }); foreach (var kv in Sub("vnDays")) if (string.CompareOrdinal(kv.Key, b.S("from")) >= 0) ev["hoursvn"].Add(new Ev { At = kv.Key == calToday ? now : Dt.Of(kv.Key).AddHours(12), N = ((Jo)kv.Value).N("m") / 60 });
        foreach (var f in Finished(hoshi.Since(DateTime.MinValue))) if (f.How != "routes" && f.At != null && f.At >= from) ev["books" + f.Kind].Add(new Ev { At = f.At.Value, N = 1 });
        var done = new Jo(); foreach (var u in unit) { var o = new Jo(); for (int i = 0; i < 3; i++) o[BossKinds[i]] = u == "chars" ? Keep(hi, BossKeys[i], Total(ev[u + BossKinds[i]])) : Total(ev[u + BossKinds[i]]); done[u] = o; } BossDone = done;
        string goal = Set.S("bossGoal"), by = Set.S("boss"), un = Battle.Unit(goal); double hp = Battle.Size(goal), hurt = Battle.Done(done, by, un); if (b.Has("won")) hurt = hp;
        else if (hurt >= hp) { var l = new List<Ev>(); foreach (var k in BossKinds) if (Array.IndexOf(by.Split(','), k) >= 0) l.AddRange(ev[un + k]); l.Sort((x, y) => x.At.CompareTo(y.At)); EarnLife("boss" + b.I("n"), Cross(l, hp), Battle.Say(goal)); b["won"] = Dt.Iso(now); Gate.Log("the Tsundoku is beaten: " + Battle.Say(goal)); hurt = hp; }
        return new Jo().Set("hp", hp).Set("left", hp - hurt).Set("unit", un).Set("full", hurt <= 0).Set("begun", now >= bossFrom).Set("won", b.Has("won")).Set("from", b.S("from")).Set("by", by).Set("done", done);
    }
    static List<Sess> Join(List<Sess> a, List<Sess> b) { var l = new List<Sess>(a); l.AddRange(b); return l; }

    // Everything finished, oldest first: Hoshi's own record, games marked finished here, and the ones from before (data\trophies.json).
    // A finish is remembered, so opening a book again to reread it doesn't undo it, and a loose read never counts as one.
    List<Done> Finished(List<Sess> all) {
        var l = new List<Done>(); var noted = new List<Jo>(); try { string f = Gate.D("trophies.json"); if (File.Exists(f)) foreach (var x in (List<object>)J.Parse(Gate.Read(f))) if (x is Jo) noted.Add((Jo)x); } catch (Exception e) { Gate.LogOnce("trophies", "trophies.json: " + e.Message, 1440); }
        var here = Dt.Of(Set.S("since")); var kept = Sub("kept"); Func<string, string> game = k => { var g = gsm.Find(k); return g == null ? "" : CoverFor(k); };
        foreach (var b in hoshi.Books.Values) {
            // Finished: Hoshi says so, or its bookmark is at the end of the main text and at least half of it was counted as read. A book that was
            // already at the end before the gate was here, or that's written down in trophies.json, is taken at its word.
            if (b.Total <= 0) continue; var was = kept.O(b.Key); var h = History.FindLast(x => x.S("key") == b.Key && x.S("how") == "finished"); double read = Counted(b); bool old = b.MarkAt != null && b.MarkAt < here, word = noted.Exists(x => x.S("key") == b.Key), loose = LooseRead(b.Key) != null || LooseThrough(b.Key) != null;
            DateTime? began0 = null; foreach (var r in LooseAll.Os("reads")) if (r.S("key") == b.Key && r.Has("from") && (began0 == null || r.T("from") < began0)) began0 = r.T("from");
            bool hoshiSays = b.Completed && (!loose || read >= b.Total * 0.5 || (began0 != null && b.CompletedAt <= began0)), done = hoshiSays || (b.AtEnd && (read >= b.Total * 0.5 || (!loose && (old || word)))); if (!done && was == null) continue;
            DateTime? at = hoshiSays ? b.CompletedAt : null, began = null, last = null; double eyes = 0, tot = 0; foreach (var s in all) if (s.Key == b.Key && !s.Loose) { if (last == null || s.End > last) last = s.End; if (began == null || s.Start < began) began = s.Start; tot += s.Chars; if (s.Kind == "eyes") eyes += s.Chars; }
            bool ey = !b.HasAudio && tot > 0 || (tot > 0 && eyes >= tot * 0.9);
            if (done) { if (at == null || (last != null && at.Value.Date > last.Value.Date)) at = last ?? at; if (tot <= 0 && b.CompletedAt == null) { if (was == null) continue; done = false; } else if (h != null && h.T("done") != null) at = h.T("done"); }
            if (done && (hoshiSays || read >= b.Total * 0.9 || old || word || h != null) && !(was != null && was.S("at") == Dt.Iso(at ?? now))) kept[b.Key] = new Jo().Set("at", Dt.IsoOr(at)).Set("began", Dt.IsoOr(began)).Set("eyes", ey);
            if (!done) { at = was.T("at"); began = was.T("began"); ey = was.B("eyes"); }
            l.Add(new Done { Key = b.Key, Title = Words.CleanTitle(b.Name), Name = h != null && h.S("name") != "" ? h.S("name") : Words.ShortTitle(b.Name), Src = "hoshi", At = at, Began = began, Chars = b.Total, Whole = b.Whole, Eyes = ey, Author = AuthorOf(b), Series = SeriesOf(b.Name), Cover = CoverFor(b.Key), Note = ey ? "Book" : "Audiobook" });
        }
        foreach (var h in History) if (h.S("how") == "finished" && h.S("src") == "gsm") { var g = gsm.Find(h.S("key")); l.Add(new Done { Key = h.S("key"), Title = h.S("title"), Name = h.S("name"), Src = "gsm", How = "", At = h.T("done") ?? h.T("ended"), Began = h.T("added"), Chars = g != null ? g.Chars : h.N("pos"), Cover = game(h.S("key")), Note = "Visual novel" }); }
        try { foreach (var j in noted) { var had = l.Find(d => d.Key == j.S("key")); if (had != null && j.S("how") != "routes") { if (j.Has("eyes")) { had.Eyes = j.B("eyes"); had.Note = had.Eyes ? "Book" : "Audiobook"; } string nt = j.S("note"); if (nt != "" && nt != "With audiobook") had.Note = nt; continue; } if (j.S("key").StartsWith("hoshi:")) continue; l.Add(new Done { Key = j.S("key"), Title = j.S("title"), Name = j.S("title"), Src = j.S("src"), How = j.S("how"), At = j.T("at"), Chars = j.N("chars"), Author = j.S("author"), Series = SeriesOf(j.S("title")), Eyes = j.B("eyes"), Cover = game(j.S("key")), Note = j.S("note") }); } } catch (Exception e) { Gate.LogOnce("trophies", "trophies.json: " + e.Message, 1440); }
        var unv = ach.A("unvoiced"); foreach (var d in l) { d.Plain = d.Note; string own = OwnLine(d.Key); if (own != "") d.Note = own; if (d.Src != "gsm") continue; string c = OwnCover(d.Key); if (c != "") d.Cover = c; d.Quiet = unv.Contains(d.Key) && d.At != null && d.At >= Dt.Of(BossFrom); }   // your own line and cover come first
        l.Sort((a, b) => (a.At ?? DateTime.MinValue).CompareTo(b.At ?? DateTime.MinValue)); return l;
    }
    // Hoshi often has no author, so the EPUB itself is asked, once.
    string AuthorOf(Book b) {
        if (b.Author != "") return Regex.Replace(b.Author, @"\s", ""); var a = Sub("authors"); if (a.Has(b.Key)) return a.S(b.Key); string v = "", f = b.Epub != "" && File.Exists(b.Epub) ? b.Epub : FromLibrary(b.Name, b.Folder);
        try { if (f != "") using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var z = new ZipArchive(fs, ZipArchiveMode.Read)) foreach (var e in z.Entries) if (e.FullName.EndsWith(".opf")) using (var r = new StreamReader(e.Open(), Encoding.UTF8)) { var m = Regex.Match(r.ReadToEnd(), @"<dc:creator[^>]*>([^<]+)</dc:creator>"); if (m.Success) v = Regex.Replace(System.Net.WebUtility.HtmlDecode(m.Groups[1].Value), @"\s", ""); } } catch { } a[b.Key] = v; return v;
    }
    // Jiten is asked for the count of mature words once a day, in the background.
    volatile bool achBusy; DateTime achAsked = DateTime.MinValue;
    void AskJiten() {
        if (achBusy || Gate.Dry || !Web.HasKey("Jiten") || (now - achAsked).TotalMinutes < 4 || Sub("words").S("on") == calToday) return; achAsked = now; achBusy = true; string day0 = calToday;
        ThreadPool.QueueUserWorkItem(_ => { var res = new Jo().Set("cmd", "_achieve").Set("day", day0); try { var j = Web.Jiten("/srs/card-stats").Json() as Jo; var c = j == null ? null : (j.O("data") ?? j).O("stateCounts"); if (c != null) { res["mature"] = c.N("mature"); res["mastered"] = c.N("mastered"); } } catch { } queue.Enqueue(res); achBusy = false; bell.Set(); });
    }
    void AchieveAnswer(Jo c) { if (ach == null || !c.Has("mature")) return; var w = Sub("words"); w["mature"] = c.N("mature"); w["mastered"] = c.N("mastered"); w["on"] = c.S("day"); achieveAt = DateTime.MinValue; }

    // ---- what you ask for ----
    // The titles set for something and not finished yet.
    List<string> RidingKeys() { var l = new List<string>(); if (sea == null || sea.O("goals") == null) return l; foreach (var g in sea.O("goals").Values) foreach (var e in ((Jo)g).Values) { var x = e as Jo; if (x != null && !x.Has("done") && !l.Contains(x.S("key"))) l.Add(x.S("key")); } return l; }
    bool Riding(string key) { return RidingKeys().Contains(key); }
    // What a game's days hold since BossFrom, for moving it between the VNs and the books.
    double GameSince(string key, DateTime from) { var g = gsm.Find(key); return g == null ? 0 : DaysSince(g, from < Dt.Of(BossFrom) ? BossFrom : Dt.Day(from)); }
    void AchieveDo(Jo c) {
        if (ach == null) { if (c.S("cmd") != "achieveUnvoiced") return; LoadAch(); } Season(); string id = c.S("id"), pl = c.S("place"); var all = In(sea, "goals"); bool goal = id == "genres" ? Regex.IsMatch(pl, @"^\d$") : AimOf(id) != null && AimOf(id).Places != null && Array.IndexOf(AimOf(id).Places, pl) >= 0;
        switch (c.S("cmd")) {
            case "goalSet": {
                string key = c.S("key"); if (!goal || LooseRead(key) != null || !(hoshi.ByKey(key) != null || (id == "reunion" && key.StartsWith("gsm:")))) return; if (id == "genres" && Array.IndexOf(Genres, c.S("genre")) < 0) return; if (id == "longtitle" && now.Year > 2026 && TitleLength(hoshi.ByKey(key).Name) < LongTitle) return; var g = In(all, id); var was = g.O(pl); if (was != null && was.Has("done") && !was.B("fresh")) return;
                g[pl] = new Jo().Set("key", key).Set("name", NameOf(key)).Set("cover", CoverFor(key)).Set("genre", c.S("genre")).Set("set", Dt.Iso(now)).Set("fresh", true); Gate.Log("achievement: " + id + (goal && GoalPlaces(id) > 1 ? " (" + pl + ")" : "") + " is set to " + NameOf(key)); if (was != null && was.Has("done")) Unearn(id); break;
            }
            case "goalClear": { if (!goal) return; var g = In(all, id); var was = g.O(pl); if (was == null || (was.Has("done") && !was.B("fresh"))) return; g.Remove(pl); Unearn(id); Gate.Log("achievement: " + id + " isn't set to " + was.S("name") + " any more"); break; }
            case "goalSettle": { bool any = false; foreach (var g in all.Values) foreach (var e in ((Jo)g).Values) { var x = e as Jo; if (x != null && x.Remove("fresh")) any = true; } if (!any) return; break; }   // the page was left, so a finished title stays
            case "achieveUnvoiced": {
                var g = ach.A("unvoiced"); bool on = c.B("on"); if (!id.StartsWith("gsm:") || g.Contains(id) == on) return; if (on) g.Add(id); else g.Remove(id); ach["unvoiced"] = g; ach["recount"] = true; Gate.Log("achievements: " + NameOf(id) + (on ? " has no voices, so it counts with books" : " counts as a visual novel again"));
                // The kept high marks move with it, so marking the wrong game and unmarking it leaves nothing behind.
                double life = GameSince(id, DateTime.MinValue), yr = GameSince(id, FromOf(now.Year)); Action<Jo, string, double> mv = (h, k, n) => { if (h.Has(k)) h[k] = Math.Max(0, h.N(k) + n); };
                mv(Sub("high"), "eyes", on ? life : -life); mv(Sub("high"), "vn", on ? -life : life); foreach (var k in BossKeys) Sub("high").Remove(k); mv(In(sea, "high"), "eyes", on ? yr : -yr); mv(In(sea, "high"), "vn", on ? -yr : yr); break;
            }
            case "achieveSeen": if (Sub("fresh").Count == 0) return; ach["fresh"] = new Jo(); break;
        }
        Gate.Write(AchFile, J.Write(ach)); achieveAt = DateTime.MinValue;
    }
    static int GoalPlaces(string id) { return id == "genres" ? 8 : AimOf(id).Places.Length; }
    void Unearn(string id) { if (id == "genres") { int n = 0; foreach (var e in In(In(sea, "goals"), id).Values) if (((Jo)e).Has("done")) n++; Unclimb(id, n, DateTime.MinValue); return; } In(sea, "earned").Remove(id); Sub("fresh").Remove(id); }
}
