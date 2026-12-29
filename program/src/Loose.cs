// Reading Gate: ゆる読み, a loose read. For skimming, skipping around, and not stopping to look anything up, so only its time
// counts: toward the day, its floor, and breaks. It adds no characters and no speed anywhere, and it doesn't finish a book.
using System;
using System.Collections.Generic;
using System.IO;

public partial class Engine {
    // data\loose.json, which the reports read too:
    //   days    one title on one date, however many sittings ("2027-02-20|hoshi:...")
    //   reads   a whole read-through of a book: from the end of the one before it, or the very start, until it's been read to the end
    //   sent    logs sent to NihongoTracker for reading already counted here, so their time isn't counted twice
    Jo looseJo; string LooseFile { get { return Gate.D("loose.json"); } } Jo LooseAll { get { if (looseJo == null) looseJo = Gate.Load(LooseFile) ?? new Jo(); return looseJo; } }
    readonly Dictionary<string, DateTime> atEnd = new Dictionary<string, DateTime>(); const double ThroughMin = 15, ThroughWait = 10;
    void SaveLoose() { Gate.Write(LooseFile, J.Write(LooseAll)); achieveAt = DateTime.MinValue; fresh = true; bell.Set(); }   // looked at again right away, with the new tags
    // The read-through that's going on, and when the last one that was read to the end ended.
    Jo LooseRead(string key) { foreach (var r in LooseAll.Os("reads")) if (r.S("key") == key && !r.Has("to")) return r; return null; }
    DateTime? LooseThrough(string key) { DateTime? t = null; foreach (var r in LooseAll.Os("reads")) if (r.S("key") == key && r.Has("to") && (t == null || r.T("to") > t)) t = r.T("to"); return t; }
    // How a session is tagged: "read" with its whole book, "day" by itself, or "" for not at all.
    string LooseAs(string key, DateTime start) {
        if (key == null || !key.StartsWith("hoshi:")) return "";
        foreach (var r in LooseAll.Os("reads")) { if (r.S("key") != key) continue; var a = r.T("from"); var b = r.T("to"); if ((a == null || start >= a) && (b == null || start < b)) return "read"; }
        var d = LooseAll.O("days"); return d != null && d.Count > 0 && d.Has(Dt.Day(start) + "|" + key) ? "day" : "";
    }
    // What Hoshi has counted in a book, without the loose reading. After a loose read-through, only what came after it.
    double Counted(Book b, DateTime? since = null) { if (since == null) since = LooseThrough(b.Key); double n = 0; foreach (var r in b.Rows) if ((since == null || r.Start >= since) && LooseAs(b.Key, r.Start) == "") n += r.Chars; return n; }
    double LooseMin(string key) { var b = hoshi.ByKey(key); var r = LooseRead(key); double m = 0; if (b == null || r == null) return 0; var a = r.T("from"); foreach (var x in b.Rows) if (a == null || x.Start >= a) m += x.Min; return m; }
    // Why a title can't be tagged right now, or "". A date, a daily amount, and a goal all count characters.
    string LooseNo(string key) {
        if (key == null || !key.StartsWith("hoshi:")) return "It's for books."; var p = Active().Find(x => x.Key == key);
        if (p != null && p.Mode != "open") return p.Mode == "rate" ? "Not while it has a daily amount." : "Not while it has a finish date."; return Riding(key) ? "Not while it's set for an achievement." : "";
    }
    Jo LooseState() {
        var no = new Jo(); var on = new List<object>(); foreach (var p in Active()) { string w = p.IsBook ? LooseNo(p.Key) : ""; if (w != "") no[p.Key] = w; } foreach (var k in RidingKeys()) if (k.StartsWith("hoshi:") && !no.Has(k)) no[k] = LooseNo(k);
        foreach (var r in LooseAll.Os("reads")) if (!r.Has("to")) on.Add(r.S("key")); return new Jo().Set("no", no).Set("reads", on);
    }
    void LooseDo(Jo c) {
        string key = c.S("key"); bool on = c.B("on"); Season();
        switch (c.S("cmd")) {
            case "looseDay": {
                string d = c.S("date"), id = d + "|" + key; if (!Dt.IsDay(d) || (on && LooseNo(key) != "")) return; var ds = LooseAll.O("days"); if (ds == null) { ds = new Jo(); LooseAll["days"] = ds; } if (ds.Has(id) == on) return;
                Moved(key, () => { if (on) ds[id] = new Jo().Set("at", Dt.Iso(now)).Set("title", Words.CleanTitle(key.Substring(6))); else ds.Remove(id); }); Gate.Log("loose read: " + NameOf(key) + " on " + d + (on ? ", so only its time counts" : " counts like any other reading again")); break;
            }
            case "looseBook": {
                var open = LooseRead(key); if ((open != null) == on || (on && LooseNo(key) != "")) return; var rs = LooseAll.A("reads"); LooseAll["reads"] = rs; var from = LastEnd(key);
                Moved(key, () => {
                    if (on) { rs.Add(new Jo().Set("key", key).Set("title", Words.CleanTitle(key.Substring(6))).Set("from", Dt.IsoOr(from)).Set("to", null).Set("at", Dt.Iso(now))); return; }
                    rs.Remove(open); var ds = LooseAll.O("days"); if (ds != null) foreach (var k in new List<string>(ds.Keys)) if (k.EndsWith("|" + key) && (from == null || Dt.Of(k.Substring(0, 10)) >= from.Value.Date)) ds.Remove(k);
                }); atEnd.Remove(key); Gate.Log("loose read: " + NameOf(key) + (on ? ", the whole book, so only its time counts" : " counts from start to finish again")); break;
            }
            case "looseSent": { var l = LooseAll.A("sent"); if (c.S("id") == "" || l.Contains(c.S("id"))) return; l.Add(c.S("id")); LooseAll["sent"] = l; break; }
        }
        SaveLoose();
    }
    // When a book's last read-through ended: finished, or read loosely to the end.
    DateTime? LastEnd(string key) { DateTime? t = LooseThrough(key); if (ach != null) { var k = Sub("kept").O(key); var at = k == null ? null : k.T("at"); if (at != null && (t == null || at > t)) t = at.Value.AddSeconds(1); } return t; }
    // A past week's numbers change with a tag on it, so the nightly round works out the ones that have ended again.
    void OldWeeks(string key) { var b = hoshi.ByKey(key); if (b == null) return; var wk = Dt.Wed(now); foreach (var r in b.Rows) if (r.Start < wk && r.Start >= firstReportWeek && LooseAs(key, r.Start) != "") { LooseAll["rebuild"] = true; if (r.Start < wk.AddDays(-84)) LooseAll["rebuildAll"] = true; } }
    // Read to the end: it goes on the shelf with its tag. The bookmark has to stay there a while, so a look at the last page isn't the end.
    bool ReadThrough(Project p, Book b) {
        if (b.Pos < b.Total * 0.99) { atEnd.Remove(p.Key); return false; } DateTime t0; if (!atEnd.TryGetValue(p.Key, out t0)) { atEnd[p.Key] = now; return false; } if ((now - t0).TotalMinutes < ThroughWait || LooseMin(p.Key) < ThroughMin) return false;
        var r = LooseRead(p.Key); r["to"] = Dt.Iso(now); atEnd.Remove(p.Key); Close(p, "shelved", false); var h = History[History.Count - 1]; h["loose"] = true; h["through"] = Dt.Iso(b.Rows.Count > 0 ? b.Rows[0].End : now); SaveLoose(); Gate.Log("loose read: " + p.Name + " was read through, so it's on the shelf, and nothing of it counts as finished"); return true;
    }
    string NameOf(string key) {
        var p = Projects.Find(x => x.Key == key); if (p != null) return p.Name; var w = WaitList.Find(x => x.Key == key); if (w != null) return w.Name; var h = History.FindLast(x => x.S("key") == key); if (h != null && h.S("name") != "") return h.S("name");
        var b = hoshi.ByKey(key); if (b != null) return Words.ShortTitle(b.Name); var g = gsm.Find(key); return Words.ShortTitle(g != null && g.Title != "" ? g.Title : key.Substring(key.IndexOf(':') + 1));
    }
    string CoverFor(string key) { string own = OwnCover(key); if (own != "") return own; var b = hoshi.ByKey(key); if (b != null) return Cover("h" + Hash(b.Folder), b.CoverFile, ""); var g = gsm.Find(key); return g != null && g.Cover.StartsWith("data:image/") ? Cover("g" + System.Text.RegularExpressions.Regex.Replace(g.Id, "[^A-Za-z0-9-]", ""), "", g.Cover) : ""; }
}
