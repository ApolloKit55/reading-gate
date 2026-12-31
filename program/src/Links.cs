// Reading Gate: what the Gate is connected to. The keys, Cold Turkey's list of blocks, and where Hoshi Reader and Game Sentence Miner
// are. How it's shown is in PageLinks.cs, for both the welcome screens and Options > Connections.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

// ================= the keys =================
// Encrypted with Windows' own protection, in keys.dat next to the data, so they can only be read on this computer, by you.
// They're never in a back-up, or in the file for another computer.
public static class Keys {
    public static readonly string[] All = { "Jiten", "NihongoTracker" };
    static string F { get { return Path.Combine(Gate.Root, "keys.dat"); } }
    static readonly object one = new object(); static DateTime at; static long len = -1; static readonly Dictionary<string, string> have = new Dictionary<string, string>(), stuck = new Dictionary<string, string>();
    static void Look() {
        var i = new FileInfo(F); if (!i.Exists) { len = -1; have.Clear(); stuck.Clear(); return; } if (i.Length == len && i.LastWriteTimeUtc == at) return; var j = Gate.ReadJo(F); if (j == null) return; len = i.Length; at = i.LastWriteTimeUtc; have.Clear(); stuck.Clear();
        foreach (var n in All) if (j.S(n) != "") try { have[n] = Encoding.UTF8.GetString(Sealed.Open(Convert.FromBase64String(j.S(n)))); } catch (Exception e) { stuck[n] = e.Message; }
    }
    public static string Of(string name) {
        lock (one) { try { Look(); } catch { } string v; if (have.TryGetValue(name, out v)) return v; }
        return "";
    }
    public static bool Has(string name) { return Of(name) != ""; }
    // There is one, but it was locked away on another computer, or before the Windows password was reset from outside.
    public static bool Stuck(string name) { lock (one) { try { Look(); } catch { } return stuck.ContainsKey(name); } }
    public static void Set(string name, string key) {
        lock (one) {
            var j = Gate.ReadJo(F) ?? new Jo(); if (key == "") j.Remove(name); else j[name] = Convert.ToBase64String(Sealed.Shut(Encoding.UTF8.GetBytes(key))); if (!Gate.Write(F, J.Write(j))) throw new Exception("Windows wouldn’t let the Gate save it in " + Gate.Root + "."); len = -1;
        }
    }
    // Asks the site itself whether a key works. "" when it does, and otherwise what to tell whoever pasted it.
    public static string Try(string name, string key) {
        if (key == "") return "There’s nothing in the box yet."; if (Regex.IsMatch(key, @"\s") || key.Length < 8) return "That doesn’t look like a whole key. Copy it again, and paste it by itself.";
        foreach (char c in key) if (c < 33 || c > 126) return "There’s a character in it that a key can’t have. Copy it again, and paste it by itself.";
        var r = name == "Jiten" ? Web.JitenWith(key, "/srs/due-summary") : Web.NtWith(key, "/users/me"); if (r.Ok) return ""; if (r.Status == 401 || r.Status == 403) return name + " says that isn’t one of its keys. Make a new one there, and paste it here.";
        return r.Status > 0 ? name + " isn’t working right now (" + r.Status + "), so the key wasn’t saved. Try again in a while." : "Couldn’t reach " + name + " to check it, so it wasn’t saved. Is the internet on?";
    }
}

// ================= Cold Turkey's blocks =================
// Listing them, and making one, takes Cold Turkey 4.9 or later. It has two kinds. A device block locks the whole computer, or turns it
// off, so the Gate never offers one of those, and never holds one.
public static class Turkey {
    public const string Usual = "Reading Gate";
    public static string Exe = ""; public static volatile string State = "";   // "": not asked yet. "asking", "ok", "old" (it can't list them), or "quiet" (it didn't answer)
    static volatile List<string> names = new List<string>(); public static List<string> Names { get { return names; } } public static DateTime At;
    public static readonly string[] Open0 =   // what the block that the Gate makes leaves open
        { "file://*.*", "getcoldturkey.com", "jisho.org", "jiten.moe", "localhost:55000", "reader.ttsu.app",
        "nihongotracker.app"
        };
    public static bool Knows(string name) { return names.Exists(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase)); }
    public static bool Gone(string name) { return State == "ok" && !Knows(name); }   // it answered, and that one isn't there
    // Why a name can't be handed to it on its command line, or "".
    public static string Bad(string name) { return name == "" ? "Type the block’s name first." : name.IndexOf('"') >= 0 || name.StartsWith("-") || name.EndsWith("\\") || Regex.IsMatch(name, @"[\r\n\t]") ? "The Gate can’t use a block with that name. Rename it in Cold Turkey first." : string.Equals(name, "Frozen Turkey", StringComparison.OrdinalIgnoreCase) ? "Frozen Turkey locks the whole computer, so the Gate won’t use it." : ""; }

    static string Text(byte[] b) {
        if (b == null || b.Length == 0) return ""; bool wide = b.Length > 1 && b[0] == 0xFF && b[1] == 0xFE; if (!wide) { int z = 0, n = 0; for (int i = 1; i < b.Length && i < 256; i += 2) { n++; if (b[i] == 0) z++; } wide = n > 1 && z >= n * 0.3; }
        string s = wide ? Encoding.Unicode.GetString(b) : Encoding.UTF8.GetString(b); return Regex.Replace(s, @"\x1b\[[0-9;?]*[A-Za-z]", "").Replace("\uFEFF", "").Replace("\0", "").Replace("\r\n", "\n").Replace('\r', '\n').Trim();
    }
    static string Line(string l) { return Regex.Replace(l, @"^\s*=>\s?", "").Trim(); }
    // The names in what it says, without the device blocks. Null when it isn't a list: an older one answers with its help.
    public static List<string> Parse(string s) {
        if (s == "" || Regex.IsMatch(s, "-start\\s+\"?block name", RegexOptions.IgnoreCase) || s.IndexOf("-lock", StringComparison.OrdinalIgnoreCase) >= 0) return null; var l = new List<string>(); bool device = false, any = false;
        foreach (var x in s.Split('\n')) {
            string t = Line(x); if (t == "") continue; if (Regex.IsMatch(t, @"^error\s*:", RegexOptions.IgnoreCase)) return null;
            if (Regex.IsMatch(t, @"^website\s*(&|and)\s*app\s+blocks?\s*:?$|^website\s+blocks?\s*:?$", RegexOptions.IgnoreCase)) { device = false; any = true; continue; } if (Regex.IsMatch(t, @"^device\s+blocks?\s*:?$", RegexOptions.IgnoreCase)) { device = true; any = true; continue; }
            if (Regex.IsMatch(t, @"^no blocks( found)?\.?$", RegexOptions.IgnoreCase)) { any = true; continue; } if (!device && Bad(t) == "" && !l.Contains(t)) l.Add(t);
        }
        return any ? l : null;   // without its two headings, there's no telling which kind a block is
    }
    static string Q(string a) { return a.IndexOfAny(new[] { ' ', '&', '*', '\'' }) >= 0 ? "\"" + a + "\"" : a; }
    static string Ask(params string[] a) {
        bool late; var b = HiddenRun.Ask(Exe, string.Join(" ", Array.ConvertAll(a, Q)), 12000, out late); string s = Text(b); if (late) throw new TimeoutException("Cold Turkey didn’t answer. Its own window may be in the way: close it, quit it from its icon near the clock, and try again.");
        foreach (var x in s.Split('\n')) { var m = Regex.Match(Line(x), @"^error\s*:\s*(.*)$", RegexOptions.IgnoreCase); if (m.Success) throw new Exception("Cold Turkey said: " + Words.OneLine(m.Groups[1].Value, 160)); } return s;
    }
    static bool List() {
        if (!File.Exists(Exe)) { State = ""; return false; }
        try { var l = Parse(Ask("-list-blocks")); if (l == null) { State = "old"; return false; }
            names = l; State = "ok"; return true; } catch (Exception e) { Gate.LogOnce("ct list", "couldn't list Cold Turkey's blocks: " + e.Message, 1440); State = "quiet"; return false; } finally { At = DateTime.Now; }
    }
    static int busy;
    public static void Look() { if (Gate.Dry || Interlocked.Exchange(ref busy, 1) == 1) return; if (State != "ok") State = "asking"; ThreadPool.QueueUserWorkItem(_ => { try { List(); } finally { Interlocked.Exchange(ref busy, 0); Job.Tell(); } }); }

    // Makes the block that keeps every website shut but a few. One that's already there by that name is left the way it is.
    public static string Make() {
        if (!List()) throw new Exception(State == "old" ? "This version of Cold Turkey can’t do that. Update it, or bring the block in as a file." : "Cold Turkey didn’t answer. Its own window may be in the way: close it, quit it from its icon near the clock, and try again.");
        bool had = Knows(Usual); if (!had) New(Usual, new[] { "*.*" }, Open0);
        for (int i = 0; i < 6 && !Knows(Usual); i++) { Thread.Sleep(300); List(); } if (!Knows(Usual)) throw new Exception("Cold Turkey took the block, but doesn’t show it. Bring it in as a file, below."); Gate.Log("Cold Turkey: " + (had ? "the block was already there" : "the block was made"));
        return had ? "Cold Turkey already had a block called “" + Usual + "”, so the Gate uses that one, just as it is." : "Made, and it turns on the next time the Gate is locked.";
    }
    static void New(string name, string[] shut, string[] open) { Ask("-add-block", name); Thread.Sleep(200); foreach (var x in shut) Ask("-add", name, "-web", x); foreach (var x in open) Ask("-add", name, "-exception", x); }
    // The same block as a file, for a Cold Turkey that can't be told to make one. Its own Import takes it.
    public static string AsFile() {
        var no = new List<object>(); var b = new Jo().Set("enabled", "false").Set("autostart", "none").Set("type", "continuous").Set("timer", "").Set("startTime", DateTime.Now.ToString("yyyy,M,d,H,m", System.Globalization.CultureInfo.InvariantCulture)).Set("pomodoroTime", "").Set("lock", "none").Set("lockUnblock", "true").Set("restartUnblock", "true").Set("break", "none").Set("password", "")
            .Set("randomTextLength", "").Set("window", "").Set("users", "all").Set("schedule", no).Set("customUsers", no).Set("web", new List<object> { "*.*" }).Set("exceptions", new List<object>(Open0)).Set("apps", no);
        string f = Path.Combine(Gate.Prog, Usual + " block.ctbbl"); File.WriteAllText(f, J.Write(new Jo().Set(Usual, b), false), new UTF8Encoding(false)); return f;
    }
}

public partial class Engine {
    // ---- the first run: nothing is locked until the welcome screens are done ----
    bool Welcoming { get { return Set.B("welcome"); } }
    // Nothing of yours is here yet. A settings file that was lost on its own doesn't count, or losing it would be a way out.
    static bool Newcomer() { return Newcomer(Gate.Data); }
    public static bool Newcomer(string data) { foreach (var f in new[] { "settings.json", "settings.json.bak", "gate-today.json", "gate-day.json", "days.json", "projects.json" }) if (File.Exists(Path.Combine(data, f))) return false; return true; }
    void WelcomeDo(Jo c) {
        if (!Welcoming) return; localAt = DateTime.MinValue;
        if (c.S("cmd") == "welcomeDaily") { int v = c.I("value"); if (v < Floor || v > 720 || v % AmountStep != 0) return; Set["daily"] = v; Set["dailyNext"] = null; Set["dailySince"] = calToday; t.Target = v; t.TargetFor = ""; SaveSettings(); return; }
        if (c.S("cmd") == "welcomeWhen") { string w = c.S("value"); Set["when"] = w == "hand" || w == "never" ? w : "day"; Project.Soft = Never; SaveSettings(); return; }
        // Whatever wasn't found by now isn't used. It can be connected later.
        var p = Gate.ReadJo(PathFile) ?? new Jo(); bool ch = false; if (!hoshi.Off && !Directory.Exists(hoshi.Dir)) { p["hoshiBooks"] = "none"; ch = true; } if (!gsm.Off && !File.Exists(gsm.Db)) { p["gsm"] = "none"; ch = true; } if (ch) { Gate.Write(PathFile, J.Write(p)); FindApps(); }
        if (!Web.HasKey("Jiten")) Set["jiten"] = false;   // it's asked about once there's a key
        Set.Remove("welcome"); Set["whenSince"] = Auto ? "" : calToday; Set["dailySince"] = calToday; Set["tripFrom"] = calToday; SaveSettings(); Gate.Log("the welcome screens are done: " + Words.HmPlain(Daily) + (Hand ? " each time the button is pressed" : " a day") + (Never ? ", and it never locks" : "") + (hoshi.Off ? "" : ", Hoshi Reader") + (gsm.Off ? "" : ", Game Sentence Miner") + (File.Exists(ct) ? ", Cold Turkey (" + Block + ")" : ""));
    }

    // ---- where everything is ----
    string PathFile { get { return Gate.D("paths.json"); } }
    static string UsualHoshi { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "hoshi-reader", "Books"); } }
    static string UsualGsm { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GameSentenceMiner"); } }
    const string UsualCt = @"C:\Program Files\Cold Turkey\Cold Turkey Blocker.exe";
    void FindApps() {
        var p = Gate.ReadJo(PathFile) ?? new Jo(); string h = p.S("hoshiBooks"), g = p.S("gsm"), c = p.S("coldTurkey"); library = p.S("library"); ct = c == "" ? UsualCt : c; Turkey.Exe = ct;
        string hd = h == "" || h == "none" ? UsualHoshi : h, gd = Path.Combine(g == "" || g == "none" ? UsualGsm : g, "gsm.db"); bool ho = h == "none", go = g == "none";
        if (hoshi == null || hoshi.Dir != hd || hoshi.Off != ho) { var was = hoshi; hoshi = new Hoshi(hd) { Off = ho, LooseAs = LooseAs, EndOf = EndOf }; if (was != null) hoshi.AudioSince = was.AudioSince; }
        if (gsm == null || gsm.Db != gd || gsm.Off != go) gsm = new Gsm(gd) { Off = go };
    }
    bool HoshiOk { get { return !hoshi.Off && hoshi.BadSince == null && Directory.Exists(hoshi.Dir); } } bool GsmOk { get { return !gsm.Off && !gsm.Missing && gsm.BadSince == null && File.Exists(gsm.Db); } }
    // Something that works can only be changed once the day is open, because pointing the Gate somewhere else would be a way out.
    // Something that doesn't work, or isn't used, can be fixed at any time.
    bool Free(string what) { return CanFree || Fresh || what == "library" || (what == "hoshi" ? !HoshiOk : what == "gsm" ? !GsmOk : what == "ct" ? !File.Exists(ct) : what == "block" && (!File.Exists(ct) || Turkey.Gone(Block))); }
    // With nothing left to see reading in, the Gate would stay open for good. So the last one that works can't be let go.
    bool Last(string what) { return !Welcoming && (what == "hoshi" ? HoshiOk && !GsmOk : what == "gsm" && GsmOk && !HoshiOk); }
    void LinkDo(Jo c) {
        string w = c.S("what"), v = c.S("path"); if (w == "") return; if (!Free(w)) { Gate.Log("connections: " + w + " can only be changed once the day's reading is done"); return; } if (v == "none" && Last(w)) { Gate.Log("connections: " + w + " is the only one that works, so it stays"); return; } localAt = DateTime.MinValue;
        if (w == "block") { if (Turkey.Bad(v) != "" || v == Block) return; formerly.Add(Block); Set["block"] = v; SaveSettings(); lastRenew = DateTime.MinValue; Gate.Log("connections: the block is " + v + " now"); return; }
        string k = w == "hoshi" ? "hoshiBooks" : w == "gsm" ? "gsm" : w == "ct" ? "coldTurkey" : w == "library" ? "library" : ""; if (k == "") return;
        var p = Gate.ReadJo(PathFile) ?? new Jo(); if (v == "" && w != "library") p.Remove(k); else p[k] = v; Gate.Write(PathFile, J.Write(p)); FindApps(); fresh = true; choicesAt = DateTime.MinValue; achieveAt = DateTime.MinValue; if (w == "ct") Turkey.Look(); Gate.Log("connections: " + w + " is " + (v == "" ? "in its usual place" : v == "none" ? "not used" : "at " + v));
    }
    Jo LinkState() {
        return new Jo().Set("hoshi", new Jo().Set("dir", hoshi.Dir).Set("off", hoshi.Off).Set("ok", HoshiOk).Set("there", Directory.Exists(UsualHoshi)).Set("free", Free("hoshi")).Set("last", Last("hoshi"))).Set("gsm", new Jo().Set("dir", Path.GetDirectoryName(gsm.Db)).Set("off", gsm.Off).Set("ok", GsmOk).Set("there", File.Exists(Path.Combine(UsualGsm, "gsm.db"))).Set("free", Free("gsm")).Set("last", Last("gsm")))
            .Set("ct", new Jo().Set("ok", File.Exists(ct)).Set("dir", ct).Set("block", Block).Set("gone", Turkey.Gone(Block)).Set("free", Free("ct")).Set("freeBlock", Free("block")));
    }

    // ---- the block that the Gate holds ----
    string Block { get { string b = Set.S("block"); return b == "" ? Turkey.Usual : b; } }
    readonly HashSet<string> formerly = new HashSet<string>();   // ones it held before today's change, which still have to be let go
    List<string> AllBlocks { get { var l = new List<string>(); l.Add(Block);
        foreach (var b in formerly) if (!l.Contains(b)) l.Add(b); return l; } }
    // Once a day: is the block still there? Cold Turkey takes a command for one that isn't without a word.
    void LookAtBlocks() { if (!ctHere || Welcoming || (now - startedAt).TotalMinutes < 3 || (now - Turkey.At).TotalHours < 24) return; Turkey.Look(); }
}
