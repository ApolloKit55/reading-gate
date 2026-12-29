// Reading Gate: a copy of your reading history from Jiten and NihongoTracker, kept in data\history for the reports. It only reads
// from both sites, and never changes anything there. The first time takes everything. After that, only what's new on Jiten.
//   jiten-reviews.tsv            every Jiten review, oldest first
//   jiten-*.json                 Jiten's own summaries: retention, known words over time, and settings
//   nt-logs.json, nt-tags.json   every NihongoTracker log, and your tags
//   target-history.tsv           your retention target, with the date it changed
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

public static class Past {
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    public static string F(string name) { return Path.Combine(Gate.Data, "history", name); }
    // For Health: when something last ran, whether it worked, and since when it hasn't.
    public static void Note(string name, bool ok, string detail, string err) {
        string dir = Gate.D("health"), f = Path.Combine(dir, name + ".json"), at = Dt.Iso(DateTime.Now); var was = Gate.ReadJo(f) ?? new Jo(); if (!Gate.Dry) Directory.CreateDirectory(dir);
        Gate.Write(f, J.Write(new Jo().Set("at", at).Set("ok", ok).Set("lastOk", ok ? at : was.G("lastOk")).Set("badSince", ok ? null : was.Has("badSince") ? was.S("badSince") : at).Set("detail", detail).Set("err", err), false));
    }
    // Asked again a few times, with a longer wait each time, when a site is busy or can't be reached.
    static string Get(Func<Web.Reply> ask) {
        for (int i = 1; ; i++) { var r = ask(); if (r.Ok) return r.Text; if (i >= 4 || !(r.Status == 0 || r.Status == 429 || r.Status >= 500)) throw new Exception(r.Status > 0 ? "(" + r.Status + ") " + Words.OneLine(r.Text, 120) : Words.OneLine(r.Text, 160)); Thread.Sleep(Wait * i); }
    }
    public static int Wait = 20000;

    public static void Refresh() {
        Directory.CreateDirectory(Path.Combine(Gate.Data, "history"));
        if (Web.HasKey("Jiten")) Jiten(); else Note("history-jiten", true, "Jiten isn’t connected", "");
        if (Web.HasKey("NihongoTracker")) NihongoTracker(); else Note("history-nt", true, "NihongoTracker isn’t connected", "");
    }

    static void Jiten() {
        // One summary failing doesn't stop the rest.
        foreach (var x in new[] { "retention|retention", "known-words|knowledge-growth", "settings|settings" }) { var y = x.Split('|'); try { string t = Get(() => Web.Jiten("/srs/" + y[1], 120000)); J.Parse(t); Gate.Write(F("jiten-" + y[0] + ".json"), t); } catch (Exception e) { Gate.Log("history: couldn't get Jiten's " + y[0] + ": " + e.Message); } Thread.Sleep(Math.Min(400, Wait)); }
        Target(); string f = F("jiten-reviews.tsv"); var have = new HashSet<string>(); var rows = new List<string>(); string newest = "";   // each line starts with its time in UTC, always as long, so as text they sort by time
        foreach (var l in Gate.Lines(f)) { if (l == "" || l.StartsWith("utc")) continue; var c = l.Split('\t'); if (c.Length < 7) continue; have.Add(c[0] + "|" + c[1] + "|" + c[2]); rows.Add(l); if (string.CompareOrdinal(c[0], newest) > 0) newest = c[0]; }
        int n = 0; try {
            var fresh = new List<string>(); for (int at = 0; at < 400000; at += 100) {
                int skip = at; var page = J.Parse(Get(() => Web.Jiten("/srs/review-history?offset=" + skip + "&limit=100", 120000))); var o = page as Jo; var items = Web.List(page); if (items.Count == 0) break; bool old = true;
                foreach (var x in items) {
                    var r = x as Jo; if (r == null) continue; DateTimeOffset t; if (!DateTimeOffset.TryParse(r.S("reviewDateTime"), Inv, DateTimeStyles.AssumeUniversal, out t)) continue; string u = t.ToUniversalTime().ToString("o", Inv); if (string.CompareOrdinal(u, newest) > 0) old = false;
                    if (have.Add(u + "|" + r.S("wordId") + "|" + r.S("readingIndex"))) fresh.Add(string.Join("\t", new[] { u, r.S("wordId"), r.S("readingIndex"), r.S("rating"), r.S("reviewDuration"), r.S("cardState"), r.S("wordText").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ') }));
                }
                if (old || items.Count < 100 || (o != null && o.N("totalItems") > 0 && at + 100 >= o.N("totalItems"))) break; Thread.Sleep(Math.Min(300, Wait));
            }
            // Saved only when all of it came in: they come newest first, so stopping halfway would leave a gap that never gets filled.
            n = fresh.Count; if (n > 0) { rows.AddRange(fresh); rows.Sort(string.CompareOrdinal); var sb = new StringBuilder("utc\twordId\treadingIndex\trating\tdurationMs\tcardStateNow\tword\r\n"); foreach (var l in rows) sb.Append(l).Append("\r\n"); if (!Gate.Write(f, sb.ToString())) throw new Exception("couldn't save the reviews"); }
            Note("history-jiten", true, Words.N0(rows.Count) + " reviews on file", "");
        } catch (Exception e) { Gate.Log("history: Jiten's reviews didn't all come in: " + e.Message); Note("history-jiten", false, Words.N0(rows.Count) + " reviews on file", e.Message); }
    }
    static void Target() {
        var s = Gate.ReadJo(F("jiten-settings.json")); double now = s == null ? 0 : s.N("desiredRetention"); if (now <= 0) return; var l = new List<string>(); foreach (var x in Gate.Lines(F("target-history.tsv"))) if (x.Split('\t').Length == 2 && Dt.IsDay(x.Split('\t')[0])) l.Add(x);
        if (l.Count > 0 && Math.Abs(J.Num(l[l.Count - 1].Split('\t')[1]) - now) < 0.0001) return; l.Add(Dt.Day(DateTime.Now) + "\t" + now.ToString(Inv)); Gate.Write(F("target-history.tsv"), string.Join("\r\n", l.ToArray()) + "\r\n");
    }

    static void NihongoTracker() {
        try {
            var me = J.Parse(Get(() => Web.Nt("GET", "/users/me"))) as Jo; string u = me == null ? "" : me.S("username") != "" ? me.S("username") : me.O("user") != null ? me.O("user").S("username") : ""; if (u == "") throw new Exception("couldn't find your username"); u = Uri.EscapeDataString(u);
            string tags = Get(() => Web.Nt("GET", "/tags/user/" + u)); J.Parse(tags); Gate.Write(F("nt-tags.json"), tags);
            // A log can be edited long after it was made, so the whole list comes in fresh each time.
            var all = new List<object>(); for (int p = 1; p <= 400; p++) { int pg = p; var l = Web.List(J.Parse(Get(() => Web.Nt("GET", "/users/" + u + "/logs?limit=100&page=" + pg + "&sortBy=date&sortDirection=asc")))); all.AddRange(l); if (l.Count < 100) break; Thread.Sleep(Math.Min(400, Wait)); }
            if (all.Count == 0 && File.Exists(F("nt-logs.json"))) throw new Exception("the list came back empty, so the one from before stays"); Gate.Write(F("nt-logs.json"), J.Write(all, false)); Note("history-nt", true, Words.S(all.Count, "log", "logs") + " on file", "");
        } catch (Exception e) { Gate.Log("history: couldn't get NihongoTracker's logs: " + e.Message); Note("history-nt", false, "", e.Message); }
    }
}
