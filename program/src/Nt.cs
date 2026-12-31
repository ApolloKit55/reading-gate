// Reading Gate: logging to NihongoTracker. What you've read, grouped for logging, and what's already logged.
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Windows.Threading;

public class RGroup {   // one title on one date, read one way
    public string Id, Date, Key, Title, Src, Tag, Loose = ""; public double Min, Chars, Raw; public DateTime First; public bool Unclear; public Jo Last; public Jo Carry;   // Loose: "day" when only this date is tagged, "read" when its whole book is
    public bool Titled { get { return Sess.Titled(Key); } }   // whether there's a title to match. Without one, it's logged by itself, as plain reading
}
public class LogStat { public double Min, Chars, LeftMin, LeftChars; public bool Marked; public string State; }

public static class Nt {
    public static Jo S; public static Dispatcher D; public static Action Changed;
    public static string User = "", Err = ""; public static List<Jo> Tags = new List<Jo>(), Logs = new List<Jo>(), Recent = new List<Jo>(); public static bool Ok, Busy; public static DateTime At = DateTime.MinValue; public static DateTime? BadSince;
    public static bool Key { get { return S != null && S.B("ntKey"); } }
    static Jo titles; public static Jo Titles { get { if (titles == null) titles = Gate.ReadJo(Gate.D("nt-titles.json")) ?? new Jo(); return titles; } } public static void SaveTitles() { Gate.Write(Gate.D("nt-titles.json"), J.Write(Titles)); }
    public static void Ask(string method, string path, string body, string idem, Action<Web.Reply> then) { ThreadPool.QueueUserWorkItem(_ => { Web.Reply r; try { r = Web.Nt(method, path, body, idem); } catch (Exception e) { r = new Web.Reply { Status = 0, Text = e.Message }; } D.BeginInvoke(new Action(() => then(r))); }); }
    static string Q(string s) { return Uri.EscapeDataString(s); }
    static List<Jo> Jos(object o) { var l = new List<Jo>(); foreach (var x in Web.List(o)) if (x is Jo) l.Add((Jo)x); return l; }
    public static string Title(Jo m) { var t = m == null ? null : m.O("title"); if (t == null) return ""; foreach (var k in new[] { "contentTitleNative", "contentTitleRomaji", "contentTitleEnglish" }) if (t.S(k) != "") return t.S(k); return ""; }
    public static IEnumerable<string> Titled(Jo m) { var t = m == null ? null : m.O("title"); if (t != null) foreach (var k in new[] { "contentTitleNative", "contentTitleRomaji", "contentTitleEnglish" }) { string n = Words.Fold(t.S(k)); if (n.Length > 1) yield return n; } }

    public static void Forget() { User = ""; Err = ""; Ok = false; BadSince = null; At = DateTime.MinValue; }   // the key changed
    public static void Refresh(bool force = false) {
        if (!Key || Busy || S.T("countFrom") == null || (!force && (DateTime.Now - At).TotalSeconds < 60)) return; Busy = true; var from = S.T("countFrom").Value.Date;
        ThreadPool.QueueUserWorkItem(_ => {
            string user = User, err = ""; List<Jo> tags = null, recent = null, logs = null;
            try {
                if (user == "") {
                    var me = Web.Nt("GET", "/users/me").Json() as Jo; user = me == null ? "" : me.S("username") != "" ? me.S("username") : me.O("user") != null ? me.O("user").S("username") : "";
                    if (user == "") err = "Couldn't reach NihongoTracker.";
                    else { tags = Jos(Web.Nt("GET", "/tags/user/" + Q(user)).Json()); recent = new List<Jo>(); var seen = new HashSet<string>(); foreach (var l in Jos(Web.Nt("GET", "/users/" + Q(user) + "/logs?limit=100&sortBy=date&sortDirection=desc").Json())) { var m = l.O("media"); if (m == null || l.S("mediaId") == "" || !seen.Add(l.S("mediaId"))) continue; var c = new Jo(); foreach (var kv in m) c[kv.Key] = kv.Value; c["contentId"] = l.S("mediaId"); if (m.S("type") == "") c["type"] = l.S("type"); recent.Add(c); } }
                }
                if (err == "") { var r = Web.Nt("GET", "/users/" + Q(user) + "/logs?limit=100&start=" + Q(Dt.UtcIso(from)) + "&end=" + Q(Dt.UtcIso(DateTime.Now.AddMinutes(1)))); if (r.Ok) logs = Jos(r.Json()); else err = "NihongoTracker didn't answer (" + (r.Status > 0 ? r.Status.ToString() : "offline") + ")."; }
            } catch (Exception e) { err = "Couldn't reach NihongoTracker (" + e.Message + ")."; }
            D.BeginInvoke(new Action(() => { Busy = false; if (tags != null) { Tags = tags; Recent = recent; User = user; } if (logs != null) { Logs = logs; Ok = true; Err = ""; At = DateTime.Now; BadSince = null; Learn(); } else { Err = err; if (BadSince == null) BadSince = DateTime.Now; At = DateTime.Now.AddSeconds(-40); } if (Changed != null) Changed(); }));
        });
    }
    public static string TagId(string name) { foreach (var t in Tags) if (t.S("name") == name) return t.S("_id"); return ""; }
    public static string TagName(string k) { return k == "raw" ? "Raw Reading" : k == "audio" ? "With Audiobook" : ""; }
    // The tag for a loose read. Any of its names will do.
    public static bool IsLoose(string name) {
        string n = (name ?? "").Trim().ToLowerInvariant();
        return n == "ゆる読み" || n == "loose read";
    }

    // ---- reading, grouped for logging: date, then title, then how it was read ----
    public static List<RGroup> Groups() {
        var l = new List<RGroup>(); if (S == null) return l;
        foreach (var s in S.Os("sessions")) {
            string tk = s.S("src") != "hoshi" ? "" : s.S("kind") == "eyes" ? "raw" : "audio", id = s.S("date") + "|" + s.S("key") + "|" + tk; var g = l.Find(x => x.Id == id);
            if (g == null) { g = new RGroup { Id = id, Date = s.S("date"), Key = s.S("key"), Title = s.S("title"), Src = s.S("src"), Tag = tk, Loose = s.S("loose"), First = s.T("start").Value }; l.Add(g); }
            g.Min += s.N("min"); g.Chars += s.N("chars"); g.Raw += s.N("raw"); if (s.S("kind") == "unclear") g.Unclear = true; if (g.Last == null || string.CompareOrdinal(s.S("end"), g.Last.S("end")) > 0) g.Last = s;
        }
        l.RemoveAll(g => g.Min < 1 && g.Chars <= 0); return l;   // a few seconds with nothing read isn't a session
    }
    // The session going on right now: its last page turn or VN line was within 5 minutes.
    public static Jo Live() { Jo b = null; if (S == null) return null; foreach (var s in S.Os("sessions")) if (b == null || string.CompareOrdinal(s.S("end"), b.S("end")) > 0) b = s; return b != null && (DateTime.Now - b.T("end").Value).TotalMinutes < 5 ? b : null; }
    static void Learn() {   // which entry a title belongs to, from logs made elsewhere
        bool ch = false; foreach (var g in Groups()) { if (!g.Titled || Titles.O(g.Key) != null) continue; string t = Words.Fold(Words.CleanTitle(g.Title)); if (t.Length < 2) continue; foreach (var l in Logs) { bool hit = false; foreach (var n in Titled(l.O("media"))) if (n.Contains(t) || t.Contains(n)) hit = true; if (!hit) continue; Titles[g.Key] = new Jo().Set("mediaId", l.S("mediaId")).Set("type", l.O("media").S("type") != "" ? l.O("media").S("type") : l.S("type")).Set("title", Title(l.O("media"))).Set("learned", true); ch = true; break; } } if (ch) SaveTitles();
    }
    public static LogStat Status(RGroup g) {
        double lm = 0, lc = 0; var map = Titles.O(g.Key); var cf = S.T("countFrom");
        if (map != null && map.S("mediaId") != "") foreach (var l in Logs) {
            var d = l.T("date"); if (l.S("mediaId") != map.S("mediaId") || d == null || Dt.Day(d.Value) != g.Date) continue;
            // A log from before this gate-day began belongs to the day before, even on the same date. One with no time of day still counts.
            if (cf != null && d < cf && d.Value.TimeOfDay.TotalSeconds >= 1) continue; var ids = new List<string>(); foreach (var t in l.A("tags")) { var o = t as Jo; string id = o != null ? (o.S("_id") != "" ? o.S("_id") : o.S("id")) : J.Str(t); if (id != "") ids.Add(id); }
            string want = g.Tag != "" ? TagId(TagName(g.Tag)) : ""; if (g.Tag == "audio" && want == "") want = TagId("Audiobook"); if (g.Tag != "" && ids.Count > 0 && want != "" && !ids.Contains(want)) continue; lm += l.N("time"); lc += l.N("chars");
        }
        // Sent from here (their list may not have caught up yet), or marked as logged by hand, during this gate-day.
        var sent = Store.O("sent"); var loc = sent.O(g.Id); bool marked = false; if (loc != null && cf != null && (loc.T("at") == null || loc.T("at") < cf)) { sent.Remove(g.Id); loc = null; } if (loc != null && loc.N("min") >= lm) { lm = loc.N("min"); lc = loc.N("chars"); marked = loc.B("marked"); }
        double rem = g.Min - lm; return new LogStat { Min = lm, Chars = lc, LeftMin = rem, LeftChars = Math.Max(0, g.Chars - lc), Marked = marked && rem < 2, State = lm <= 0 ? "none" : rem >= 2 ? "more" : "logged" };
    }
    public static void MarkLogged(RGroup g) { if (g.Carry != null) { CarryDrop(g.Carry); return; } Store.O("sent")[g.Id] = new Jo().Set("min", g.Min).Set("chars", g.Chars).Set("marked", true).Set("at", Dt.Iso(DateTime.Now)); Store.Save(); }
    public static void Unmark(RGroup g) { Store.O("sent").Remove(g.Id); Store.Save(); }
    public static List<RGroup> Unlogged() { var l = Groups(); l.RemoveAll(g => g.Min <= 0 || Status(g).State == "logged"); return l; }
    public static bool HasLog(string date) { foreach (var l in Logs) { var d = l.T("date"); if (d != null && Dt.Day(d.Value) == date) return true; } return false; }

    // ---- reading that never got logged carries over into the next log ----
    public static List<Jo> Carry() { var l = new List<Jo>(); foreach (var x in Store.All.Os("carry")) l.Add(x); return l; }
    // The ones whose title hasn't been read again since, so there's no log for them to go along with.
    public static List<RGroup> LoneCarry() { var o = new List<RGroup>(); if (!Key) return o; var gs = Groups(); foreach (var c in Carry()) if (!gs.Exists(g => Same(c, g.Key, g.Tag, g.Loose != "") && Status(g).State != "logged")) o.Add(CarryGroup(c)); return o; }
    static void CarrySave(List<Jo> l) { var o = new List<object>(); foreach (var x in l) o.Add(x); Store.Set("carry", o); }
    static bool Same(Jo a, string key, string tag, bool loose) { return a.S("key") == key && a.S("tag") == tag && a.B("loose") == loose; }
    public static Jo CarryFor(RGroup g) { return g.Carry != null ? null : Carry().Find(c => Same(c, g.Key, g.Tag, g.Loose != "")); }
    public static void CarryDrop(Jo c) { var l = Carry(); l.RemoveAll(x => Same(x, c.S("key"), c.S("tag"), c.B("loose"))); CarrySave(l); }
    public static string CarryFrom(Jo c) { var l = new List<string>(); foreach (var d in c.A("dates")) l.Add(Dt.Head(Dt.Of(J.Str(d)))); return "from " + Words.List(l); }
    public static RGroup CarryGroup(Jo c) { return new RGroup { Id = "carry:" + c.S("key") + "|" + c.S("tag") + (c.B("loose") ? "|loose" : ""), Carry = c, Date = Dt.Day(DateTime.Now), Key = c.S("key"), Title = c.S("title"), Src = c.S("src"), Tag = c.S("tag"), Min = c.N("min"), Chars = c.N("chars"), Raw = c.N("chars"), Loose = !c.B("loose") ? "" : Sess.Titled(c.S("key")) ? "day" : "read", First = DateTime.Now }; }
    // Called after every check, whether or not the window is open, so reading that never got logged is noted even if Today
    // is never looked at, and what's left when a day ends carries over. With the window closed, NihongoTracker is asked
    // every 10m at most, and only while there's something to log.
    static readonly DateTime upSince = DateTime.Now;
    public static void Watch(Jo s, bool open) { if (s == null) return; S = s; if (!Key) return; if (!open && (DateTime.Now - At).TotalMinutes >= 10 && Unlogged().Count > 0) Refresh(true); CarryTrack(); }
    static string lastSnap = "";
    static void CarryTrack() {
        if (!Key || S.S("dayId") == "") return; var snap = Store.All.O("daySnap");
        if (snap != null && snap.S("dayId") != S.S("dayId")) {
            var l = Carry(); foreach (var x in snap.Os("groups")) { if (x.N("min") < 1) continue; var c = l.Find(y => Same(y, x.S("key"), x.S("tag"), x.B("loose"))); if (c != null) { c["min"] = c.N("min") + x.N("min"); c["chars"] = c.N("chars") + x.N("chars"); var ds = c.A("dates"); if (!ds.Contains(x.S("date"))) ds.Add(x.S("date")); } else l.Add(new Jo().Set("key", x.S("key")).Set("title", x.S("title")).Set("src", x.S("src")).Set("tag", x.S("tag")).Set("loose", x.B("loose")).Set("min", x.N("min")).Set("chars", x.N("chars")).Set("dates", new List<object> { x.S("date") })); }
            Store.All.Remove("daySnap"); lastSnap = ""; CarrySave(l);
        }
        // Just started and not answered yet: what was noted before still stands. After that, an answer that won't come doesn't stop the noting.
        if (!Ok && (DateTime.Now - upSince).TotalMinutes < 3) return; var gs = new List<object>(); foreach (var g in Groups()) { var st = Status(g); if (st.State == "logged") continue; gs.Add(new Jo().Set("key", g.Key).Set("title", g.Title).Set("src", g.Src).Set("tag", g.Tag).Set("loose", g.Loose != "").Set("date", g.Date).Set("min", Math.Max(0, Math.Round(st.LeftMin))).Set("chars", Math.Max(0, Math.Round(st.LeftChars)))); }
        var o = new Jo().Set("dayId", S.S("dayId")).Set("groups", gs); string js = J.Write(o, false); if (js != lastSnap) { lastSnap = js; Store.Set("daySnap", o); }
    }

    // ---- when a log counts for ----
    public static string[] Crossing(RGroup g) { if (g.Last == null || g.Last.T("end") == null) return null; string e = Dt.Day(g.Last.T("end").Value); return e != g.Date ? new[] { g.Date, e } : null; }
    public static string Suggest(RGroup g, string[] x) { bool a = HasLog(x[0]), b = HasLog(x[1]); if (a && !b) return x[1]; if (b && !a) return x[0]; DateTime s = g.Last.T("start").Value, e = g.Last.T("end").Value; double after = g.Last.N("min") * Math.Max(0, Math.Min(1, (e - e.Date).TotalSeconds / Math.Max(1, (e - s).TotalSeconds))); return after > g.Min - after ? x[1] : x[0]; }
    public static DateTime When(RGroup g, string day) {
        var now = DateTime.Now; string d = day ?? g.Date; if (Dt.Day(now) == d) return now; var w = g.Last != null ? g.Last.T("end") ?? g.First : g.First; if (Dt.Day(w) != d) w = Dt.Of(d).AddHours(23).AddMinutes(59); return w > now ? now : w;
    }
    // Sent with a key made from what it covers, so a double click or a retry can't make a second log. A loose read (chars under 0)
    // is sent with no characters at all.
    public static void Send(RGroup g, string text, int min, double chars, List<object> tags, string day, Jo carry, Action<Web.Reply> then) {
        var map = Titles.O(g.Key) ?? new Jo(); var when = When(g, day); var st = g.Carry != null ? new LogStat() : Status(g);
        var body = new Jo().Set("type", map.S("type") != "" ? map.S("type") : g.Src == "gsm" ? "vn" : g.Titled ? "light-novel" : "reading").Set("description", text.Trim()).Set("time", min).Set("date", Dt.UtcIso(when)).Set("tags", tags); if (map.S("mediaId") != "") body["mediaId"] = map.S("mediaId"); if (!g.Titled) body["mediaTitle"] = g.Title; if (chars >= 0) body["chars"] = chars; else chars = 0;
        uint h = 0; foreach (char c in g.Id) h = h * 31 + c; string idem = "rg-" + g.Date + "-" + h.ToString("x") + "-" + Math.Round(st.Min);
        Ask("POST", "/logs", J.Write(body, false), idem, r => {
            if (r.Ok) {
                var l = r.Json() as Jo; if (l != null && l.S("_id") != "") { if (l.S("mediaId") == "") l["mediaId"] = body.S("mediaId"); if (l.S("date") == "") l["date"] = body.S("date"); Logs.Add(l); }
                if (g.Carry != null) CarryDrop(g.Carry); else { Store.O("sent")[g.Id] = new Jo().Set("min", st.Min + Math.Max(0, min - (carry != null ? carry.N("min") : 0))).Set("chars", st.Chars + Math.Max(0, chars - (carry != null ? carry.N("chars") : 0))).Set("at", Dt.Iso(DateTime.Now)); if (carry != null) CarryDrop(carry); }
                Store.O("drafts").Remove(g.Id); Store.All.Remove("sendErr"); Store.Set("sentAt", Dt.Iso(DateTime.Now)); At = DateTime.MinValue; Refresh(true);
            } else Store.Set("sendErr", new Jo().Set("at", Dt.Iso(DateTime.Now)).Set("err", r.Status > 0 ? r.Status + (r.Text != "" ? ": " + Words.OneLine(r.Text, 120) : "") : Words.OneLine(r.Text == "" ? "no connection" : r.Text, 120)));
            then(r);
        });
    }
}
