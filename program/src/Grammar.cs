// Reading Gate: the week's grammar. You pick the points yourself, from your own map, so the panel never goes stale.
// The map is data\grammar-pool.json (its points, and how each was marked); everything since then is in data\grammar.json.
using System;
using System.Collections.Generic;
using System.IO;

// Mark is what you said about it: new, shaky, or solid. Those are the words in the files. What's on screen comes from Words.
public class GPoint {
    public string Id, Name, Means, Level, Mark; public int Lesson; public bool Parked, Confirmed;
    public string Stand { get { return Parked ? "skip" : Confirmed ? "proven" : Mark == "solid" || Mark == "shaky" ? Mark : "new"; } }
    public static string Words(string stand) { return stand == "skip" ? "Skipped" : stand == "proven" ? "Proven" : stand == "solid" ? "I know it" : stand == "shaky" ? "Kinda" : "New to me"; }
}

public partial class Engine {
    public volatile List<GPoint> Grammar = new List<GPoint>(); Jo gram; string gramWhy = ""; DateTime? gramBad; DateTime gramAt = DateTime.MinValue;
    string GramFile { get { return Gate.D("grammar.json"); } }
    void LoadGrammar() {
        if (gram != null) return; gram = Gate.Load(GramFile) ?? new Jo(); string f = Gate.D("grammar-pool.json"); if (!File.Exists(f)) return;
        try {
            var l = new List<GPoint>(); foreach (var x in (List<object>)J.Parse(Gate.Read(f))) { var a = (List<object>)x; string id = J.Str(a[0]); var p = id.Split('-'); l.Add(new GPoint { Id = id, Name = J.Str(a[1]), Means = J.Str(a[2]), Mark = J.Str(a[3]), Level = p[0], Lesson = int.Parse(p[1]) }); }
            var by = new Dictionary<string, GPoint>(); foreach (var g in l) by[g.Id] = g; GPoint q;
            foreach (var kv in gram.O("marks") ?? new Jo()) if (by.TryGetValue(kv.Key, out q)) q.Mark = J.Str(kv.Value); foreach (var x in gram.A("parked")) if (by.TryGetValue(J.Str(x), out q)) q.Parked = true; foreach (var x in gram.A("confirmed")) if (by.TryGetValue(J.Str(x), out q)) q.Confirmed = true; Grammar = l;
        } catch (Exception e) { gramWhy = e.Message; gramBad = now; Gate.LogOnce("grammar", "grammar: " + e.Message, 1440); }
    }
    GPoint GP(string id) { return Grammar.Find(x => x.Id == id); }
    void SaveGrammar() {
        var parked = new List<object>(); var conf = new List<object>(); foreach (var g in Grammar) { if (g.Parked) parked.Add(g.Id); if (g.Confirmed) conf.Add(g.Id); } gram["parked"] = parked; gram["confirmed"] = conf; Gate.Write(GramFile, J.Write(gram)); achieveAt = DateTime.MinValue;
    }
    static readonly string[] First = { };
    // Next in line: any order set out above first, then shaky points before new ones, easiest level first.
    List<GPoint> NextInLine(int n) {
        var l = new List<GPoint>(); var on = new HashSet<string>(); foreach (var x in gram.A("points")) on.Add(J.Str(x)); Func<GPoint, bool> ok = g => g.Mark != "solid" && !g.Parked && !on.Contains(g.Id) && !l.Contains(g);
        foreach (var nm in First) { var g = Grammar.Find(x => x.Name == nm && ok(x)); if (g != null) l.Add(g); } foreach (var mk in new[] { "shaky", "new" }) foreach (var g in Grammar) { if (l.Count >= n) break; if (g.Mark == mk && ok(g)) l.Add(g); } return l.Count > n ? l.GetRange(0, n) : l;
    }
    Jo GrammarState() {
        LoadGrammar(); string wk = Dt.Day(Dt.Wed(now)); var pts = new List<object>(); bool own = gram.S("week") != "";
        if (Grammar.Count == 0) return null;
        foreach (var x in gram.A("points")) { var g = GP(J.Str(x)); if (g != null) pts.Add(new Jo().Set("id", g.Id).Set("name", g.Name).Set("means", g.Means).Set("at", g.Level + ", lesson " + g.Lesson).Set("mark", g.Mark)); }
        int solid = 0, conf = 0; foreach (var g in Grammar) { if (g.Confirmed) conf++; else if (g.Mark == "solid") solid++; }
        var nx = new List<object>(); foreach (var g in NextInLine(1)) nx.Add(new Jo().Set("id", g.Id).Set("name", g.Name)); var gl = new List<object>(); foreach (var x in gram.Os("got")) gl.Add(x.S("id")); var st = new Jo().Set("points", pts).Set("fresh", gram.S("week") == wk).Set("own", own).Set("pool", true).Set("next", nx).Set("got", gl).Set("solid", solid).Set("confirmed", conf).Set("total", Grammar.Count);
        return st;
    }
    void Mark(GPoint g, string mark) { var m = gram.O("marks") ?? new Jo(); m[g.Id] = mark; gram["marks"] = m; g.Mark = mark; }
    void GrammarDo(Jo c) {
        LoadGrammar(); string id = c.S("id"); var g = GP(id); string wk = Dt.Day(Dt.Wed(now));
        switch (c.S("cmd")) {
            case "grammarPick": { var l = new List<object>(); foreach (var x in c.A("ids")) if (GP(J.Str(x)) != null && l.Count < 3 && !l.Contains(x)) l.Add(x); if (l.Count == 0) return; gram["points"] = l; gram["week"] = wk; var n = new List<string>(); foreach (var x in l) n.Add(GP(J.Str(x)).Name); Gate.Log("grammar for the week of " + wk + ": " + string.Join(", ", n.ToArray())); break; }
            case "grammarUngot": {   // setting back a point that an older version marked solid from the card
                if (g == null) return; var h = gram.A("got"); var o = h.Find(x => x is Jo && ((Jo)x).S("id") == id) as Jo; if (o == null) return; h.Remove(o); gram["got"] = h; Mark(g, o.S("was") == "" || o.S("was") == "solid" ? "shaky" : o.S("was")); Gate.Log("grammar: " + g.Name + " set back to " + g.Mark); break;
            }
            case "grammarKeep": gram["week"] = wk; break;   // the same points stay for the new week
            case "grammarPark": if (g == null) return; g.Parked = c.B("on"); break;
            // The labels on the page of all of them: one point, or a whole lesson. Any of the three takes a point out of Skipped, and only "I know it" leaves a proven one proven.
            case "grammarLabel": {
                int n = 0; string one = ""; foreach (var kv in c.O("set") ?? new Jo()) { var x = GP(kv.Key); string to = J.Str(kv.Value); if (x == null || (to != "skip" && to != "new" && to != "shaky" && to != "solid")) continue; if (to == "skip") x.Parked = true; else { x.Parked = false; if (to != "solid") x.Confirmed = false; if (x.Mark != to) Mark(x, to); } n++; one = x.Name + ": " + GPoint.Words(x.Stand); }
                if (n == 0) return; Gate.Log("grammar: " + (n == 1 ? one : n + " points relabeled")); break;
            }
        }
        SaveGrammar();
    }
}

// The explanation of each point, from your own grammar book: data\grammar-notes.jsonl, one point to a line (its id, a tab,
// and the rest). It's a big file, so only the line that's wanted is ever kept. It stays on this computer.
public static class GrammarNotes {
    static string F { get { return Gate.D("grammar-notes.jsonl"); } }
    public static bool Any { get { return File.Exists(F); } }
    static string last = ""; static Jo kept;
    public static Jo Of(string id) {
        if (id == "" || !Any) return null; if (last == id) return kept; Jo j = null; string k = id + "\t";
        try { using (var r = new StreamReader(new FileStream(F, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), System.Text.Encoding.UTF8)) { string l; while ((l = r.ReadLine()) != null) if (l.StartsWith(k, StringComparison.Ordinal)) { j = J.Obj(l.Substring(k.Length)); break; } } } catch (Exception e) { Gate.LogOnce("notes", "grammar notes: " + e.Message, 1440); return null; }
        last = id; kept = j; return j;
    }
}
