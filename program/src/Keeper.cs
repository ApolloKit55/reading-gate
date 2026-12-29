// Reading Gate: the housekeeping. What can become a project, covers, names, the reading shelf, reports, and check-ins.
// It runs in small pieces on the engine's own thread. The reports have threads of their own (Reports.cs).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

public partial class Engine {
    // ================= what can become a project =================
    public volatile List<Jo> Choices = new List<Jo>(); DateTime choicesAt = DateTime.MinValue; Jo lookup, repCovers = new Jo(); string namesJson = "";
    void BuildChoices() {
        choicesAt = now; var l = new List<Jo>(); if (Gate.Dry) return;
        foreach (var b in hoshi.Books.Values) {
            if (b.Archived || !b.HasMeta || b.Total <= 0) continue; string shelf = "Other"; var m = b.Meta.Get(); var sh = m == null ? null : m.O("shelves");
            if (sh != null) foreach (var n in new[] { "Reading", "Here", "Near", "Far" }) if (sh.O(n) != null && sh.O(n).B("value")) { shelf = n; break; }
            bool fin = (b.Pos >= b.Total * 0.99 || b.Completed) && !Active().Exists(p => p.Key == b.Key);
            l.Add(new Jo().Set("key", b.Key).Set("title", b.Name).Set("author", b.Author).Set("src", "hoshi").Set("pos", Math.Round(b.Pos)).Set("total", Math.Round(b.Total)).Set("last", b.Rows.Count > 0 ? (object)Dt.Iso(b.Last) : null).Set("shelf", shelf).Set("cover", CoverFor(b.Key)).Set("fin", fin).Set("pace", fin ? 0 : Pace(b.Key)).Set("backAt", Dt.IsoOr(BackAt(b.Key))));
        }
        l.Sort((a, b) => { int c = string.CompareOrdinal(b.S("last"), a.S("last")); return c != 0 ? c : string.CompareOrdinal(a.S("title"), b.S("title")); });
        var g = new List<Gsm.Game>(gsm.Games.Values); g.Sort((a, b) => b.Last.CompareTo(a.Last));
        foreach (var x in g) {
            if (!x.HasRecord && x.Last * 1000 < Dt.ToMs(now.AddDays(-90))) continue; string key = "gsm:" + x.Name;
            l.Add(new Jo().Set("key", key).Set("title", x.Title != "" ? x.Title : x.Name).Set("author", "").Set("scene", x.Name).Set("src", "gsm").Set("pos", x.Chars + gsm.Extra(x.Name)).Set("total", x.Total).Set("deck", x.Deck).Set("last", x.Last > 0 ? (object)Dt.Iso(Dt.FromMs(x.Last * 1000)) : null).Set("shelf", "Games").Set("cover", CoverFor(key)).Set("fin", false).Set("pace", Pace(key)).Set("backAt", Dt.IsoOr(BackAt(key))));
        }
        Choices = l; try { Names(l); ReportCovers(l); } catch (Exception e) { Gate.LogOnce("names", "names: " + e.Message, 1440); }
    }
    // data\names.json: one name per title, for the reports.
    void Names(List<Jo> l) {
        var keys = new Jo(); var titles = new Jo(); Action<string, string[], string> put = (k, ts, n) => { if (n == "") return; keys[k] = n; foreach (var x in ts) { string tk = Words.NameKey(x); if (tk != "") titles[tk] = n; } };
        foreach (var c in l) put(c.S("key"), new[] { c.S("title"), c.S("scene"), c.S("src") == "hoshi" ? Words.CleanTitle(c.S("key").Substring(6)) : "" }, Words.ShortTitle(c.S("title")));
        Func<string, string> bare = k => k.StartsWith("gsm:") ? k.Substring(4) : Words.CleanTitle(k.Substring(6));
        foreach (var h in History) if (h.S("key").Length > 6) put(h.S("key"), new[] { h.S("title"), bare(h.S("key")) }, h.S("name")); foreach (var w in WaitList) put(w.Key, new[] { w.Title, bare(w.Key) }, w.Name); foreach (var p in Projects) put(p.Key, new[] { p.Title, bare(p.Key) }, p.Name);
        string js = J.Write(new Jo().Set("keys", keys).Set("titles", titles), false); if (js != namesJson) { namesJson = js; Gate.Write(Gate.D("names.json"), js); }
    }
    // The covers of what each finished week was spent reading, most-read first. And every title's own, by the names the reports have for it.
    public volatile Dictionary<string, string> TitleCovers = new Dictionary<string, string>();
    void ReportCovers(List<Jo> l) {
        string dir = Path.Combine(Gate.Reports, "data"); if (!Directory.Exists(dir)) return; var by = new Dictionary<string, string>();
        foreach (var c in l) { if (c.S("cover") == "") continue; by[c.S("title")] = c.S("cover"); if (c.S("src") == "hoshi") { by[c.S("key").Substring(6)] = c.S("cover"); by[Words.CleanTitle(c.S("key").Substring(6))] = c.S("cover"); } else by[c.S("scene")] = c.S("cover"); }
        var o = new Jo(); var fs = Directory.GetFiles(dir, "week-*.json"); Array.Sort(fs);
        foreach (var f in fs) { var j = Gate.ReadJo(f); if (j == null || j.S("start") == "") continue; var m = new Dictionary<string, double>(); foreach (var x in j.Os("titles")) { double w; m.TryGetValue(x.S("t"), out w); m[x.S("t")] = w + x.N("min"); } var ks = new List<string>(m.Keys); ks.Sort((a, b) => m[b].CompareTo(m[a])); var cs = new List<object>(); foreach (var k in ks) if (by.ContainsKey(k) && !cs.Contains(by[k])) cs.Add(by[k]); o[j.S("start")] = new Jo().Set("c", cs.GetRange(0, Math.Min(3, cs.Count))).Set("n", cs.Count); }
        repCovers = o; TitleCovers = by;
    }

    // ================= covers =================
    // Shrunk to 320 pixels wide into data\covers, a few at a time.
    class CoverJob { public string Src, Data, Dst; } readonly List<CoverJob> covers = new List<CoverJob>(); readonly HashSet<string> coverBad = new HashSet<string>();
    public static string Hash(string s) { using (var m = MD5.Create()) { var h = m.ComputeHash(Encoding.UTF8.GetBytes(s)); var sb = new StringBuilder(); for (int i = 0; i < 8; i++) sb.Append(h[i].ToString("x2")); return sb.ToString(); } }
    string Cover(string name, string src, string data) {
        string dst = Path.Combine(Gate.D("covers"), name + ".jpg"); bool have = File.Exists(dst), fresh = have && (data != "" || src == "" || !File.Exists(src) || File.GetLastWriteTimeUtc(dst) >= File.GetLastWriteTimeUtc(src));
        if (!fresh && !coverBad.Contains(dst) && (data != "" || (src != "" && File.Exists(src))) && !covers.Exists(c => c.Dst == dst)) covers.Add(new CoverJob { Src = src, Data = data, Dst = dst }); return have ? name + ".jpg" : "";
    }
    void MakeCovers() {
        if (Gate.Dry || covers.Count == 0) return; Directory.CreateDirectory(Gate.D("covers")); var sw = Stopwatch.StartNew();
        while (covers.Count > 0 && sw.ElapsedMilliseconds < 800) {
            var j = covers[0]; covers.RemoveAt(0);
            try {
                var bytes = j.Data != "" ? Convert.FromBase64String(j.Data.Substring(j.Data.IndexOf(',') + 1)) : File.ReadAllBytes(j.Src);
                using (var ms = new MemoryStream(bytes)) using (var img = Image.FromStream(ms)) {
                    int w = Math.Min(320, img.Width), h = (int)Math.Round(img.Height * w / (double)img.Width); if (h > 480) { h = 480; w = (int)Math.Round(img.Width * 480.0 / img.Height); }
                    using (var bmp = new Bitmap(w, h)) { using (var g = Graphics.FromImage(bmp)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(img, 0, 0, w, h); } ImageCodecInfo enc = null; foreach (var e in ImageCodecInfo.GetImageEncoders()) if (e.MimeType == "image/jpeg") enc = e; var ep = new EncoderParameters(1); ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 82L); bmp.Save(j.Dst + ".tmp", enc, ep); }
                }
                if (File.Exists(j.Dst)) File.Delete(j.Dst); File.Move(j.Dst + ".tmp", j.Dst);
            } catch (Exception e) { coverBad.Add(j.Dst); Gate.Log("cover not made for " + (j.Src != "" ? j.Src : j.Dst) + ": " + e.Message); }
        }
        if (covers.Count == 0) choicesAt = DateTime.MinValue;
    }

    // ================= how long a game is: GSM's own record, or Jiten =================
    Jo Lookup(Jo c) {
        string key = c.S("key"); var o = new Jo().Set("key", key).Set("asked", c.S("deck")).Set("err", ""); var found = new List<object>(); if (!key.StartsWith("gsm:")) return o; var g = gsm.Find(key); o["pos"] = (g == null ? 0 : g.Chars) + gsm.Extra(key.Substring(4));
        try {
            if (c.S("deck") != "") { var m = Regex.Match(c.S("deck"), @"(\d{2,9})\D*$"); var d = m.Success ? Deck(m.Groups[1].Value) : null; if (d != null) found.Add(d); else o["err"] = "Jiten doesn't have an entry at that link"; }
            else if (g != null && g.Total > 0) found.Add(new Jo().Set("deck", g.Deck).Set("title", g.Title).Set("chars", g.Total).Set("from", "gsm")); else if (g != null && g.Deck > 0) { var d = Deck(g.Deck.ToString()); if (d != null) found.Add(d); }
            if (found.Count == 0 && c.S("deck") == "") foreach (var x in Web.List(Web.Jiten("/media-deck/get-media-decks?titleFilter=" + Uri.EscapeDataString(Words.NoPlatform(key.Substring(4)).Trim()) + "&mediaType=7&limit=3", 8000).Json())) { var d = x as Jo; if (d != null && d.N("characterCount") > 0) found.Add(new Jo().Set("deck", d.I("deckId")).Set("title", d.S("originalTitle")).Set("chars", d.N("characterCount")).Set("from", "jiten")); }
        } catch (Exception e) { o["err"] = "Couldn't reach Jiten: " + e.Message; }
        return o.Set("found", found);
    }
    static Jo Deck(string id) { var r = Web.Jiten("/media-deck/" + id + "/detail", 8000).Json() as Jo; if (r == null) return null; var d = r.O("data") ?? r; var m = d.O("mainDeck") ?? d; return m.N("characterCount") > 0 ? new Jo().Set("deck", J.Num(id)).Set("title", m.S("originalTitle")).Set("chars", m.N("characterCount")).Set("from", "jiten") : null; }

    // ================= book files =================
    Dictionary<string, List<string>> lib; DateTime libAt;
    static string BookKey(string x, bool digits) { x = x.Normalize(NormalizationForm.FormKC); x = Regex.Replace(x, @"\.(epub|txt|azw3|mobi|kepub)$", "", RegexOptions.IgnoreCase); x = Regex.Replace(x, @"\[[^\]]*\]|【[^】]*】|\([^)]*\)", ""); if (!digits) { x = Regex.Replace(x, @"(^|\s)[一二三四五六七八九十]+(?=\s|$)", " "); x = Regex.Replace(x, @"\d", ""); } return Regex.Replace(x, @"[\s\p{P}\p{S}]", "").ToLowerInvariant(); }
    static string ShelfKey(string x) { x = Regex.Replace(x, @"\.(epub|txt)$", "", RegexOptions.IgnoreCase); x = Regex.Replace(x, @"^switch - ", "", RegexOptions.IgnoreCase); return BookKey(Regex.Replace(x, @" script$", "", RegexOptions.IgnoreCase), false); }
    static string Vols(string x) { x = " " + Regex.Replace(Regex.Replace(x.Normalize(NormalizationForm.FormKC), @"\.(epub|txt|azw3|mobi|kepub)$", "", RegexOptions.IgnoreCase), @"\[[^\]]*\]|【[^】]*】", "") + " "; const string k = "一二三四五六七八九十"; for (int i = 0; i < k.Length; i++) x = Regex.Replace(x, @"(?<=\s)" + k[i] + @"(?=\s)", " " + (i + 1) + " "); var l = new List<string>(); foreach (Match m in Regex.Matches(x, @"\d+")) l.Add(m.Value.TrimStart('0')); return string.Join(",", l.ToArray()); }
    static bool SameVol(string a, string b) { string x = Vols(a), y = Vols(b); return x == "" || y == "" || x == y; }
    string FromLibrary(string title, string folder) {
        if (library == "" || !Directory.Exists(library)) return ""; if (lib == null || (now - libAt).TotalMinutes >= 60) { libAt = now; lib = new Dictionary<string, List<string>>(); foreach (var f in Directory.GetFiles(library, "*.epub", SearchOption.AllDirectories)) { string k = BookKey(Path.GetFileName(f), false); if (k.Length < 3) continue; if (!lib.ContainsKey(k)) lib[k] = new List<string>(); lib[k].Add(f); } }
        foreach (var x in new[] { title, folder }) { List<string> c; if (!lib.TryGetValue(BookKey(x, false), out c)) continue; var m = c.FindAll(f => f.IndexOf("Housekeeping", StringComparison.OrdinalIgnoreCase) < 0); if (m.Count > 0) c = m; if (c.Count == 1) return c[0]; string kd = BookKey(x, true); foreach (var f in c) if (BookKey(Path.GetFileName(f), true) == kd) return f; foreach (var f in c) if (SameVol(Path.GetFileName(f), x)) return f; } return "";
    }

    // The covers of what's on the go and what's been read today, for Today and the wake-up screen.
    Jo coversNow = new Jo(); string coversFor = "";
    Jo Covers() {
        var ks = new List<string>(); foreach (var p in Projects) ks.Add(p.Key); foreach (Jo x in readToday) if (!ks.Contains(x.S("key"))) ks.Add(x.S("key")); string k = string.Join("|", ks.ToArray()) + choicesAt.Ticks; if (k == coversFor) return coversNow;
        var o = new Jo(); foreach (var x in ks) { string c = CoverFor(x); if (c != "") o[x] = c; } coversFor = k; coversNow = o; return o;
    }


    // ================= reports, and the nightly round =================
    // A day that ran past its week's end changes that week, once it's over.
    void RebuildWeek() { if (day.ClosedAt == null) return; var w = Dt.Wed(day.Start); if (Dt.Wed(day.ClosedAt.Value) <= w || w < firstReportWeek) return; MakeWeeks(night, new List<DateTime> { w }, false, false); Gate.Log("the week of " + Dt.Day(w) + " is worked out again, now that its last day has ended"); }
    DateTime backAt = DateTime.MinValue; string backFor = "";
    void Background(bool closed) {
        if (Gate.Dry) return;
        if ((now - reportsAt).TotalMinutes >= 60 && soFarOn == calToday && listsOk) { reportsAt = now; MakeWeeks(night, WeeksDue(), false, false); }
        // Every day's back-up, on a thread of its own: at midnight, or a minute after the computer comes on. If it doesn't work, it's tried again in 2h.
        if ((now - startedAt).TotalSeconds > 60 && listsOk && (backAt == DateTime.MinValue || backFor != calToday || (now - backAt).TotalHours >= 2) && !Vault.Has(calToday)) { backAt = now; backFor = calToday; night.Add(() => { try { Vault.Make("day"); } catch (Exception e) { Gate.Log("back-up: " + e.Message); } }); }
        // Once a night, or a minute after the computer comes on: what's new on Jiten and NihongoTracker, and then the weeks that need it.
        if (soFarOn != calToday && (now - startedAt).TotalSeconds > 60 && listsOk) {
            soFarOn = calToday; nightlyAt = now; var weeks = WeeksDue();
            if (LooseAll.B("rebuild")) { bool all = LooseAll.B("rebuildAll"); LooseAll.Remove("rebuild"); LooseAll.Remove("rebuildAll"); SaveLoose(); for (var w = Dt.Wed(now).AddDays(-7); w >= firstReportWeek && (all || w >= now.AddDays(-91)); w = w.AddDays(-7)) if (!weeks.Contains(w)) weeks.Add(w); }
            MakeWeeks(night, weeks, true, true);
            night.Add(Release.Nightly);
        }
        MakeCheckin();
        if ((now - achieveAt).TotalMinutes >= (WindowOpen ? 5 : 120) && listsOk) { achieveAt = now; try { Achieve(); } catch (Exception e) { Gate.LogOnce("achieve", "achievements: " + e.Message, 1440); } }
    }

    // ================= the weekly check-in =================
    // On its day, or the next time the computer's on, about the seven days before that. The reports go by Wednesdays, so on any other
    // day the check-in has its own week worked out. Its log is Reports\check-ins.md, newest entry first.
    static string CheckinFile(string day) { return Path.Combine(Gate.Reports, "data", "checkin-" + day + ".json"); }
    string checkinMade = "";
    void MakeCheckin() {
        var a = Dt.Last(now, Set.I("weeklyDay")).AddDays(-7); string d = Dt.Day(a); if (!Set.B("weekly") || (a.DayOfWeek == DayOfWeek.Wednesday && !HasWeek(a)) || a < firstReportWeek || !listsOk || soFarOn != calToday || checkinMade == d + calToday || File.Exists(CheckinFile(d))) return;
        checkinMade = d + calToday; var k = TakeGlimpse(); night.Add(() => { new WeekMaker(k).CheckInOnly(a); queue.Enqueue(new Jo().Set("cmd", "_checkin")); bell.Set(); });
    }
    Jo CheckinDue() {
        if (!Set.B("weekly")) return null; string wk = Dt.Day(Dt.Last(now, Set.I("weeklyDay"))); var ci = Gate.ReadJo(Path.Combine(Gate.Reports, "check-in.json")); if (ci != null && ci.S("done") != "" && Dt.IsDay(ci.S("week")) && Dt.Between(ci.S("week"), wk) < 5) return null;   // this week's is done. A new day that comes right after it waits for the next one
        var pr = Gate.ReadJo(CheckinFile(Dt.Add(wk, -7))); if (pr == null) return null; Jo last = null, cur = null;
        foreach (var l in Gate.Lines(Path.Combine(Gate.Reports, "check-ins.md"))) { var m = Regex.Match(l, @"^## (\d{4}-\d\d-\d\d)"); if (m.Success) { cur = new Jo().Set("date", m.Groups[1].Value); if (last == null || string.CompareOrdinal(cur.S("date"), last.S("date")) > 0) last = cur; continue; } if (cur == null) continue; if (l.StartsWith("Plan:")) cur["plan"] = l.Substring(5).Trim(); else if (l.StartsWith("Check next week:")) cur["check"] = l.Substring(16).Trim(); else if (l.StartsWith("Asked:")) { int q = l.IndexOf('?'); if (q > 0) cur["asked"] = l.Substring(6, q - 5).Trim(); } }
        return new Jo().Set("week", wk).Set("span", pr.S("span")).Set("obs", pr.A("obs")).Set("notes", pr.A("notes")).Set("last", last);
    }
    void SaveCheckin(Jo c) {
        string wk = c.S("week"); if (!Dt.IsDay(wk)) return; var l = new List<string> { "## " + wk + " (week of " + Dt.Short(Dt.Of(wk).AddDays(-7)) + " to " + Dt.Short(Dt.Of(wk).AddDays(-1)) + ")" }; var n = new List<string>(); foreach (var x in c.A("noticed")) n.Add(Words.OneLine(J.Str(x))); if (n.Count > 0) l.Add("Noticed: " + string.Join(" ", n.ToArray()));
        string q = Words.OneLine(c.S("question")), a = Words.OneLine(c.S("answer")), p = Words.OneLine(c.S("plan")), k = Words.OneLine(c.S("check")); if (q != "" && a != "") l.Add("Asked: " + q + " " + a); if (p != "") l.Add("Plan: " + p); if (k != "") l.Add("Check next week: " + k);
        string f = Path.Combine(Gate.Reports, "check-ins.md"), tx = File.Exists(f) ? Gate.Read(f) : "", nl = tx.Contains("\r\n") || tx == "" ? "\r\n" : "\n"; if (tx.Trim() == "") tx = "# Reading check-ins" + nl; string blk = string.Join(nl, l.ToArray()) + nl; var m = Regex.Match(tx, "(?m)^## "); tx = m.Success ? tx.Substring(0, m.Index) + blk + nl + tx.Substring(m.Index) : tx.TrimEnd() + nl + nl + blk;
        Gate.Write(f, tx); Gate.Write(Path.Combine(Gate.Reports, "check-in.json"), J.Write(new Jo().Set("week", wk).Set("posted", Dt.Iso(now)).Set("done", Dt.Iso(now)))); Gate.Log("weekly check-in saved"); localAt = DateTime.MinValue;
    }
}
