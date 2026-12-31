// Reading Gate: back-ups. One a day, in the Back-ups folder next to your data, and the last two weeks are kept. A back-up is a zip with
// everything that can't be made again. The file for another computer is the same thing with more in it: what Hoshi Reader and Game
// Sentence Miner have saved about your reading, because the reports go by that, and the program itself.
//   gate.json       what this is, and when it was made
//   data\, Reports\ your data
//   apps\           Hoshi Reader's books and Game Sentence Miner's database   (only in the file for another computer)
// Your keys are never in one.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

public static class Vault {
    public static string Dir { get { return Path.Combine(Gate.Root, "Back-ups"); } }
    static string Waiting { get { return Path.Combine(Gate.Root, "put-back.json"); } }
    const int Form = 1, Days = 14, Extra = 5;   // how a back-up is laid out, and how many are kept: one for each of the last 14 days, and the last 5 of each other kind

    // ---- the list ----
    public class One { public string File, Day, Kind, Name; public DateTime At; public long Size; }   // Kind: "day", "hand", or "before"
    static readonly Regex Named = new Regex(@"^(\d{4}-\d\d-\d\d)(?: (\d{6}))?(?: (by hand|before putting one back))?\.zip$");
    public static List<One> All() {
        var l = new List<One>(); if (!Directory.Exists(Dir)) return l;
        foreach (var f in Directory.GetFiles(Dir, "*.zip")) {
            var m = Named.Match(Path.GetFileName(f)); if (!m.Success || !Dt.IsDay(m.Groups[1].Value)) continue; string hm = m.Groups[2].Value, k = m.Groups[3].Value; var d = Dt.Of(m.Groups[1].Value); int h = 0, mi = 0; if (hm != "") { h = int.Parse(hm.Substring(0, 2)); mi = int.Parse(hm.Substring(2, 2)); if (h > 23 || mi > 59) continue; }
            string kind = k == "by hand" ? "hand" : k != "" ? "before" : "day"; d = d.AddHours(h).AddMinutes(mi); if (hm != "") d = d.AddSeconds(int.Parse(hm.Substring(4))); l.Add(new One { File = f, Day = m.Groups[1].Value, Kind = kind, At = d, Size = new FileInfo(f).Length, Name = Dt.Head(d) + (hm != "" ? " at " + Dt.Time(d) : "") });
        }
        l.Sort((a, b) => { int c = string.CompareOrdinal(b.Day, a.Day); return c != 0 ? c : b.At != a.At ? b.At.CompareTo(a.At) : string.CompareOrdinal(a.File, b.File); }); return l;
    }
    public static bool Has(string day) { return File.Exists(Path.Combine(Dir, day + ".zip")); }
    public static string Kb(double n) { return n >= 1e9 ? (n / 1e9).ToString("0.0", CultureInfo.InvariantCulture) + " GB" : n >= 1e7 ? Math.Round(n / 1e6) + " MB" : n >= 1e5 ? (n / 1e6).ToString("0.0", CultureInfo.InvariantCulture) + " MB" : Math.Max(1, Math.Round(n / 1e3)) + " KB"; }
    static void Prune(string keep) { var n = new Dictionary<string, int> { { "day", 0 }, { "hand", 0 }, { "before", 0 } }; foreach (var x in All()) if (++n[x.Kind] > (x.Kind == "day" ? Days : Extra) && x.File != keep) try { File.Delete(x.File); } catch { } }

    // ---- making one ----
    // What isn't worth keeping: what only matters right now, what's made again by itself, and copies of other files.
    static bool Skip(string name) { return name.StartsWith("data/inbox/") || (name.StartsWith("data/covers/") && !name.StartsWith("data/covers/own-") && !name.EndsWith("/")) || name == "data/gate-state.json" || name == "data/status.txt" || Regex.IsMatch(name, @"\.(tmp|bak|broken)$"); }
    static readonly object one = new object();
    // Makes one, and looks at it afterward: every file has to be in it, and the settings have to be readable. Returns its path.
    public static string Make(string kind, string keep = "") {
        lock (one) {
            var n = DateTime.Now; Func<string> name = () => Path.Combine(Dir, Dt.Day(n) + (kind == "day" ? "" : n.ToString(" HHmmss", CultureInfo.InvariantCulture) + (kind == "hand" ? " by hand" : " before putting one back")) + ".zip"); while (kind != "day" && File.Exists(name())) n = n.AddSeconds(1); string f = name();   // never over another one, or undoing right away would lose what it's for
            try { Directory.CreateDirectory(Dir); Write(f, kind, new List<string[]>(), null); Prune(keep); Past.Note("back-ups", true, "", ""); return f; }
            catch (Exception e) { Past.Note("back-ups", false, "", Words.OneLine(e.Message, 160)); throw; }
        }
    }
    static void Tree(string dir, string name, List<string[]> to, Func<string, bool> skip) { if (!Directory.Exists(dir)) return; foreach (var f in Directory.GetFiles(dir)) { string k = name + Path.GetFileName(f); if (!skip(k)) to.Add(new[] { f, k }); } foreach (var d in Directory.GetDirectories(dir)) if (!skip(name + Path.GetFileName(d) + "/")) Tree(d, name + Path.GetFileName(d) + "/", to, skip); }
    static void Write(string to, string kind, List<string[]> more, Action<int, int> at) {
        var l = new List<string[]>(); Tree(Gate.Data, "data/", l, Skip); Tree(Gate.Reports, "Reports/", l, Skip); l.AddRange(more); string t = to + ".tmp"; int n = 0; string lost = "";
        try {
            using (var fs = new FileStream(t, FileMode.Create, FileAccess.ReadWrite)) using (var z = new ZipArchive(fs, ZipArchiveMode.Create, false, Encoding.UTF8)) {
                Text(z, "gate.json", J.Write(new Jo().Set("what", "Reading Gate").Set("form", Form).Set("kind", kind).Set("version", Gate.Version).Set("made", Dt.Iso(DateTime.Now)).Set("computer", Environment.MachineName)));
                foreach (var x in l) { if (at != null) at(n, l.Count); if (Add(z, x[0], x[1])) n++; else if (File.Exists(x[0])) lost = Path.GetFileName(x[0]); }
            }
            if (lost != "") throw new Exception("Couldn’t read " + lost + ", so no back-up was made. Something else may have it open."); int got = 0; bool set = !File.Exists(Gate.D("settings.json"));
            using (var z = ZipFile2.Open(t)) foreach (var e in z.Entries) { got++; if (e.FullName == "data/settings.json") set = Read(e).Length > 0; } if (got != n + 1 || !set) throw new Exception("The back-up didn’t come out whole, so it wasn’t kept.");
            if (File.Exists(to)) File.Delete(to); File.Move(t, to);
        } finally { try { File.Delete(t); } catch { } }
    }
    static void Text(ZipArchive z, string name, string s) { using (var w = z.CreateEntry(name).Open()) { var b = new UTF8Encoding(false).GetBytes(s); w.Write(b, 0, b.Length); } }
    static readonly Regex Packed = new Regex(@"\.(epub|jpe?g|png|webp|gif|zip|m4[ab]|mp3|mp4|aac|ogg|opus|flac|pdf)$", RegexOptions.IgnoreCase);   // already as small as they get
    // False when it couldn't be read. One that's gone by the time its turn comes isn't missed.
    static bool Add(ZipArchive z, string file, string name) {
        FileStream s = null; for (int i = 0; s == null; i++) try { s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); } catch (Exception) { if (!File.Exists(file) || i >= 5) return false; Thread.Sleep(200); }
        using (s) { var e = z.CreateEntry(name, Packed.IsMatch(name) ? CompressionLevel.NoCompression : CompressionLevel.Optimal); try { var w = File.GetLastWriteTime(file); if (w.Year >= 1980 && w.Year < 2100) e.LastWriteTime = w; } catch { } using (var o = e.Open()) s.CopyTo(o); } return true;
    }
    static string Read(ZipArchiveEntry e) { using (var r = new StreamReader(e.Open(), Encoding.UTF8)) return r.ReadToEnd(); }

    // ---- the file for another computer ----
    // Hoshi and GSM have to be closed, so that their files are copied in one piece.
    static string Open() { var l = new List<string>(); foreach (var p in Process.GetProcesses()) try { string n = p.ProcessName; if (Regex.IsMatch(n, "hoshi", RegexOptions.IgnoreCase) && !l.Contains("Hoshi Reader")) l.Add("Hoshi Reader"); if (Regex.IsMatch(n, @"GameSentenceMiner|^gsm$", RegexOptions.IgnoreCase) && !l.Contains("Game Sentence Miner")) l.Add("Game Sentence Miner"); } catch { } finally { p.Dispose(); } return Words.List(l); }
    static void Shut(string why) { string o = Open(); if (o != "") throw new Exception("Close " + o + " first, " + why + "."); }
    public static string Pack(string to, Engine E) {
        Shut("so their files are copied in one piece"); var l = new List<string[]>(); if (!E.hoshi.Off) Tree(E.hoshi.Dir, "apps/hoshi/", l, x => false); string g = Path.GetDirectoryName(E.gsm.Db); if (!E.gsm.Off && Directory.Exists(g)) foreach (var f in Directory.GetFiles(g)) { string n = Path.GetFileName(f); if (n.StartsWith("gsm.db") || n == "config.json") l.Add(new[] { f, "apps/gsm/" + n }); } l.Add(new[] { Home.Me, "ReadingGate.exe" });
        lock (one) Write(to, "move", l, (i, n) => { if (i % 20 == 0) Job.Say("Copying: " + Words.N0(i) + " of " + Words.N0(n) + " files"); }); return "Saved " + Path.GetFileName(to) + " (" + Kb(new FileInfo(to).Length) + "). On the other computer, open ReadingGate.exe, which is inside it. Then come to this page there, and choose From a file.";
    }

    // ---- putting one back ----
    // Two halves. This one runs in the open window: it checks the file, backs up what's here now, and brings in Hoshi's and GSM's
    // files if there are any. Then the Gate restarts, and the other half (Apply) swaps the data before anything reads it.
    public static string PutBack(string file, Engine E) {
        string name = Path.GetFileName(file); Jo m; bool apps = false, more = false; Job.Say("Looking at the back-up");
        try { using (var z = ZipFile2.Open(file)) { var e = z.GetEntry("gate.json"); m = e == null ? null : J.Obj(Read(e)); if (m == null || m.S("what") != "Reading Gate") throw new FormatException(); var s = z.GetEntry("data/settings.json"); if (s != null) J.Obj(Read(s)); foreach (var x in z.Entries) { Safe(x.FullName); if (x.FullName.StartsWith("apps/")) apps = true; if (x.FullName.StartsWith("apps/") || x.FullName.StartsWith("folder/")) more = true; } } }
        catch (Exception e) { throw new Exception(e is IOException && !(e is InvalidDataException) ? "Couldn’t open " + name + ": " + e.Message : name + " isn’t one of the Gate’s back-ups, or it’s damaged. Nothing was changed."); }
        if (m.I("form") > Form) throw new Exception("That was made by a newer version of the Gate (" + m.S("version") + "). Update this one first. Nothing was changed.");
        if (apps) Shut("while their files are being moved in"); Job.Say("Backing up what’s here now"); Make("before", file); if (more) BringIn(file, E);
        if (!Gate.Write(Waiting, J.Write(new Jo().Set("file", file).Set("made", m.S("made")).Set("computer", m.S("computer")).Set("fresh", E.Fresh)))) throw new Exception("Windows wouldn’t let the Gate save anything in " + Gate.Root + ". Nothing was changed."); Job.Say("Restarting"); return "";
    }
    // Every name has to stay inside the folder it's meant for.
    static void Safe(string n) { if (n.Contains("..") || n.Contains(":") || n.StartsWith("/") || n.StartsWith("\\") || !Regex.IsMatch(n, "^(gate\\.json$|ReadingGate\\.exe$|data/|Reports/|apps/hoshi/|apps/gsm/|folder/)")) throw new InvalidDataException(); }
    static void Out(ZipArchiveEntry e, string to) { Directory.CreateDirectory(Path.GetDirectoryName(to)); using (var i = e.Open()) using (var o = new FileStream(to, FileMode.Create, FileAccess.Write)) i.CopyTo(o); try { File.SetLastWriteTime(to, e.LastWriteTime.DateTime); } catch { } }
    static string Under(string root, string name, int cut) { return Path.Combine(root, name.Substring(cut).Replace('/', '\\')); }
    // Only where there's nothing yet: never over a library or a database that's already here.
    static void BringIn(string file, Engine E) {
        bool h = !Directory.Exists(E.hoshi.Dir) || Directory.GetDirectories(E.hoshi.Dir).Length == 0, g = !File.Exists(E.gsm.Db); string gd = Path.GetDirectoryName(E.gsm.Db);
        using (var z = ZipFile2.Open(file)) { int i = 0; foreach (var e in z.Entries) { string n = e.FullName; if (++i % 20 == 0) Job.Say("Moving in: " + Words.N0(i) + " of " + Words.N0(z.Entries.Count) + " files"); if (n.EndsWith("/")) continue; if (h && n.StartsWith("apps/hoshi/")) Out(e, Under(E.hoshi.Dir, n, 11)); if (g && n.StartsWith("apps/gsm/")) { string t = Under(gd, n, 9); if (!File.Exists(t)) Out(e, t); }
        } }
        Gate.Log("moved in from another computer: " + (h ? "Hoshi's books" : "none of Hoshi's books, because there are some here already") + ", and " + (g ? "GSM's database" : "not GSM's database, because there's one here already"));
    }
    // Kept from here, whatever the back-up has: what belongs to today, this computer, or this version of the program, and the covers.
    static readonly string[] Today = { "gate-day.json", "gate-today.json", "jiten-done.txt", "readathon.json", "pop-ups-shown.json", "restarts.txt", "gate-state.json", "status.txt" }, Stay = { "paths.json", "upkeep.json",
        "covers" };
    // The other half, at the start, before anything has read the data. Either all of it changes, or none of it does.
    public static void Apply() {
        var w = Gate.ReadJo(Waiting); if (w == null) return; File.Delete(Waiting); string stage = Path.Combine(Gate.Root, "put-back"), what = Path.GetFileName(w.S("file")); var made = w.T("made"); if (made != null) what = Dt.Head(made.Value) + " at " + Dt.Time(made.Value);
        try {
            if (Directory.Exists(stage)) Directory.Delete(stage, true); string d = Path.Combine(stage, "data"), r = Path.Combine(stage, "Reports"); Directory.CreateDirectory(d); Directory.CreateDirectory(r);
            using (var z = ZipFile2.Open(w.S("file"))) foreach (var e in z.Entries) { Safe(e.FullName); if (!e.FullName.EndsWith("/") && (e.FullName.StartsWith("data/") || e.FullName.StartsWith("Reports/"))) Out(e, Under(stage, e.FullName, 0)); }
            bool fresh = w.B("fresh"), other = w.S("computer") != Environment.MachineName; foreach (var x in Stay) Carry(x, d); if (other && !File.Exists(Gate.D("paths.json"))) File.Delete(Path.Combine(d, "paths.json")); if (!fresh) foreach (var x in Today) Carry(x, d);
            Log(Gate.D("gate-log.txt"), Path.Combine(d, "gate-log.txt")); if (!fresh) Rules(Gate.ReadJo(Gate.D("settings.json")), Path.Combine(d, "settings.json"));
            Swap(new[] { Gate.Data, Gate.Reports }, new[] { d, r }); Directory.CreateDirectory(Gate.Inbox); Gate.Log("put back the back-up from " + what); Job.Keep("back", true, "The back-up from " + what + " is in place." + (other ? " Keys stay behind, so add yours again in Connections." : ""));
        } catch (Exception e) { Gate.Log("couldn't put back the back-up from " + what + ": " + e.Message); Job.Keep("back", false, "Couldn’t put back the one from " + what + " (" + Words.OneLine(e.Message, 160).TrimEnd('.') + "), so nothing was changed."); }
        finally { try { if (Directory.Exists(stage)) Directory.Delete(stage, true); } catch { } }
    }
    static void Carry(string x, string to) { string a = Gate.D(x), b = Path.Combine(to, x); if (File.Exists(a)) File.Copy(a, b, true); else if (Directory.Exists(a)) { Directory.CreateDirectory(b); foreach (var f in Directory.GetFiles(a)) File.Copy(f, Path.Combine(b, Path.GetFileName(f)), true); } }
    // The log only ever grows, so the one that's here has everything the back-up's does, unless it was started over since.
    static void Log(string mine, string theirs) { if (!File.Exists(mine)) return; string a = Gate.Read(mine), b = File.Exists(theirs) ? Gate.Read(theirs) : ""; int n = b.IndexOf('\n'); if (n > 0 && !a.StartsWith(b.Substring(0, n))) a = b.TrimEnd('\r', '\n') + "\r\n" + a; File.WriteAllText(theirs, a, new UTF8Encoding(false)); }
    // An old back-up isn't a way around the 7-day wait, for whoever has one: a rule that has become stricter since then stays that way, and so do the waits.
    static void Rules(Jo mine, string file) {
        var o = Gate.ReadJo(file); if (o == null || mine == null) return;
        if (!mine.B("waits") || mine.S("when") == "never") { o["pending"] = new List<object>(); File.WriteAllText(file, J.Write(o), new UTF8Encoding(false)); return; }   // it's open, or it couldn't be put back, so there's nothing to get around
        foreach (var k in new[] { "when", "waits" }) if (mine.Has(k) && Engine.Easier(k, o.G(k), mine.G(k))) o[k] = mine[k];
        foreach (var k in new[] { "earnRate", "jiten", "check" }) if (mine.Has(k) && Engine.Easier(k, o.G(k), mine.G(k))) o[k] = mine[k]; o["pending"] = mine.A("pending"); File.WriteAllText(file, J.Write(o), new UTF8Encoding(false)); }
    static void Swap(string[] here, string[] with) {
        int done = 0; var old = new string[here.Length]; for (int i = 0; i < here.Length; i++) { old[i] = here[i].TrimEnd('\\') + ".before"; if (Directory.Exists(old[i])) Directory.Delete(old[i], true); }
        try { for (; done < here.Length; done++) { if (Directory.Exists(here[done])) Move(here[done], old[done]); try { Move(with[done], here[done]); } catch { if (Directory.Exists(old[done])) Move(old[done], here[done]); throw; } } }
        catch { for (int i = done - 1; i >= 0; i--) { Move(here[i], with[i]); if (Directory.Exists(old[i])) Move(old[i], here[i]); } throw; }
        foreach (var x in old) try { if (Directory.Exists(x)) Directory.Delete(x, true); } catch { }
    }
    static void Move(string a, string b) { for (int i = 0; ; i++) try { Directory.Move(a, b); return; } catch (Exception) { if (i >= 15) throw new Exception("something else has a file open in " + a); Thread.Sleep(300); } }
}
// ZipFile is in another part of Windows' .NET, and this is all of it that's needed.
static class ZipFile2 { public static ZipArchive Open(string f) { var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); try { return new ZipArchive(s, ZipArchiveMode.Read, false, Encoding.UTF8); } catch { s.Dispose(); throw; } } }
