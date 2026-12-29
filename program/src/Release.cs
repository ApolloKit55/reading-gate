// Reading Gate: new versions, from the page this program lives on. The Gate asks GitHub once a day whether there's a newer one, and
// says so in Options > Upkeep, and nowhere else. Nothing is downloaded until someone presses Update. What comes down has to match the
// fingerprint GitHub has for it, and it's tried out before it's swapped in (Home.Swap), which puts the old one back if it doesn't start.
//   data\release.json   what GitHub said last, and whether to ask at all
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

public static class Release {
    const string Place = "github.com/ApolloKit55/reading-gate", File0 = "ReadingGate.exe"; const long Most = 200000000;
    public static string Page { get { return "https://" + Place; } }
    static string Api { get { return "https://api.github.com/repos/" + Place.Substring(11) + "/releases/latest"; } }
    static string F { get { return Gate.D("release.json"); } } static readonly object one = new object();
    static Jo Known() { return Gate.ReadJo(F) ?? new Jo(); }
    static void Save(Action<Jo> a) { lock (one) { var j = Known(); a(j); Gate.Write(F, J.Write(j)); } }
    public static bool Off { get { return Known().B("off"); } set { Save(j => j["off"] = value); } }

    // "v1.2" and "1.2.0" are the same version. Anything that isn't a version is 0.
    public static Version Num(string s) { var m = Regex.Match(s ?? "", @"^v?(\d{1,5})(?:\.(\d{1,5}))?(?:\.(\d{1,5}))?$"); Func<int, int> n = i => m.Groups[i].Success ? int.Parse(m.Groups[i].Value) : 0; return m.Success ? new Version(n(1), n(2), n(3)) : new Version(0, 0, 0); }
    public static bool Newer(string a, string b) { return Num(a) > Num(b); }
    // The version that can be had, or "" when this is the newest one.
    public static string Ready() { var j = Known(); return !j.B("off") && Newer(j.S("tag"), Gate.Version) ? "v" + j.S("tag").TrimStart('v') : ""; }
    public static string Notes { get { return Page + "/releases/latest"; } }

    // What GitHub's answer comes to: a version, and where its program is. A release without the program in it doesn't count.
    public static Jo Read(Jo r) {
        var o = new Jo().Set("tag", ""); if (r == null || r.B("draft") || r.B("prerelease") || Num(r.S("tag_name")) == new Version(0, 0, 0)) return o;
        foreach (var a in r.Os("assets")) if (string.Equals(a.S("name"), File0, StringComparison.OrdinalIgnoreCase)) { var m = Regex.Match(a.S("digest"), "^sha256:([0-9a-fA-F]{64})$"); if (!m.Success || a.N("size") <= 0 || a.N("size") > Most) return o; return o.Set("tag", r.S("tag_name")).Set("url", a.S("browser_download_url")).Set("size", a.N("size")).Set("sum", m.Groups[1].Value.ToLowerInvariant()); }
        return o;
    }
    // Asks. 404 means that nothing has been released, which isn't a problem.
    public static void Look() {
        var r = Web.Call(Api, "GET", "", ""); var j = r.Ok ? r.Json() as Jo : null; if (!r.Ok && r.Status != 404 || r.Ok && j == null) throw new Exception("GitHub didn’t answer (" + (r.Status > 0 ? r.Status.ToString() : Words.OneLine(r.Text, 120).TrimEnd('.')) + "). Try again later.");
        var n = Read(j); Save(k => { foreach (var x in new[] { "tag", "url", "size", "sum" }) if (n.Has(x)) k[x] = n[x]; else k.Remove(x); k["at"] = Dt.Iso(DateTime.Now); });
    }
    // Part of the nightly round. If it doesn't work, there's another night.
    public static void Nightly() { if (Off) return; try { Look(); } catch (Exception e) { Gate.Log("new versions: " + e.Message); } }
    public static string Ask() { Look(); string v = Ready(); return v == "" ? "GitHub has nothing newer." : v + " is ready."; }

    public static string Go(Engine E, bool open) {
        if (!Home.Here) throw new Exception("This copy isn’t the one that’s set up on this computer."); Look(); var j = Known(); string v = Ready(); if (v == "") return "This is the newest one.";   // looked at again, so it's never an old one
        string f = Trial.Free(); try {
            Job.Say("Downloading " + v); Fetch(j.S("url"), f, (long)j.N("size"));
            string sum; using (var h = SHA256.Create()) using (var s = File.OpenRead(f)) sum = BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant(); if (sum != j.S("sum")) throw new Exception("The download didn’t come out whole, so nothing was changed. Try again.");
            string inside = FileVersionInfo.GetVersionInfo(f).FileVersion ?? ""; if (Num(Regex.Replace(inside, @"^(\d+\.\d+\.\d+)\.\d+$", "$1")) != Num(v)) throw new Exception("What’s on GitHub as " + v + " says it’s " + (inside == "" ? "something else" : inside) + ", so it was left out.");
            Job.Say("Trying it out, which changes nothing"); string why = Trial.Try(f, E.State); if (why != "") throw new Exception(why);
        } catch { try { File.Delete(f); } catch { } throw; }
        Trial.In(E, f, v, v, open); went = true; return "";
    }
    // Whoever asked for an update calls this when it’s over. This one only leaves if there’s another to take its place.
    static bool went; public static void Gone() { if (went) App.Quit(); }
    static void Fetch(string url, string to, long size) {
        if (!url.StartsWith("https://" + Place + "/releases/download/", StringComparison.OrdinalIgnoreCase)) throw new Exception("The download isn’t where it should be, so it was left out.");
        try {
            var q = (HttpWebRequest)WebRequest.Create(url); q.UserAgent = "ReadingGate"; q.Timeout = q.ReadWriteTimeout = 30000; long n = 0; int said = -1;
            using (var r = q.GetResponse()) using (var s = r.GetResponseStream()) using (var o = new FileStream(to, FileMode.Create, FileAccess.Write)) { var b = new byte[65536]; int k; while ((k = s.Read(b, 0, b.Length)) > 0) { n += k; if (n > size) break; o.Write(b, 0, k); int p = (int)(n * 100 / size) / 10 * 10; if (p != said) { said = p; Job.Say("Downloading, " + p + "%"); } } }
        } catch (WebException e) { throw new Exception("It couldn’t be downloaded (" + Words.OneLine(e.Message, 120).TrimEnd('.') + "). Nothing was changed."); }
    }
}

// Trying a new version out before it goes in, wherever it came from.
public static class Trial {
    // Returns the new program's path. One that's still open from an update that was stopped halfway is closed first: a test run changes nothing.
    public static string Free() {
        for (int n = 1; n <= 9; n++) {
            string f = n == 1 ? Home.Fresh : Home.Fresh.Replace(".exe", "-" + n + ".exe"); foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(f))) try { p.Kill(); p.WaitForExit(5000); } catch { } finally { p.Dispose(); }
            for (int i = 0; i < 8; i++) try { if (File.Exists(f)) File.Delete(f); return f; } catch { System.Threading.Thread.Sleep(300); }
        } throw new Exception("Windows won’t let go of the last build. Restarting the computer clears that up.");
    }
    // Runs the new one once without letting it change anything. "" when it sees the same reading as this one.
    public static string Try(string f, Jo was) {
        string t = Path.Combine(Path.GetTempPath(), "reading-gate-dry.txt"); try { File.Delete(t); } catch { }
        using (var p = Process.Start(new ProcessStartInfo(f, "--root \"" + Gate.Root.TrimEnd('\\') + "\" --dry \"" + t + "\"") { UseShellExecute = false })) if (!p.WaitForExit(120000)) { try { p.Kill(); } catch { } return "The new version took more than 2m to look around once, so it was left out."; }
        string x = File.Exists(t) ? Gate.Read(t) : ""; int i = x.IndexOf("\r\n{"); if (x.StartsWith("ERROR") || i < 0 || !Regex.IsMatch(x, "(?m)^(LOCKED|OPEN)")) { Gate.Log("update: the test run said: " + Words.OneLine(x, 600)); return "The new version stumbled on its test run, so it was left out."; }
        return Off(was, J.Obj(x.Substring(i).Trim()));
    }
    // The lock is made as long as it gets first, so it lasts until the new one is up. stamp is what it was built from, or its version.
    public static void In(Engine E, string f, string stamp, string v, bool open) {
        Job.Say("Swapping it in"); var was = E.State; E.Send(new Jo().Set("cmd", "renew")); for (int i = 0; i < 40 && E.State == was; i++) System.Threading.Thread.Sleep(250);
        Gate.Log("updating from " + Gate.Version + " to " + v); Job.Keep("update", true, "Updated from " + Gate.Version + " to " + v + "."); Home.Swap(f, stamp, open);
    }
    public static string Off(Jo a, Jo b) {
        var l = new List<string>(); if (a.S("calDate") == b.S("calDate") && Math.Abs(a.N("dateMin") - b.N("dateMin")) > 3) l.Add("read today, " + Words.HmPlain(a.N("dateMin")) + " against " + Words.HmPlain(b.N("dateMin")));
        var pa = a.O("projects"); var pb = b.O("projects"); if (pa != null) foreach (var o in pa.Os("list")) {
            Jo n = null; if (pb != null) foreach (var y in pb.Os("list")) if (y.S("key") == o.S("key")) n = y; if (n == null) { if (!o.Has("done")) l.Add(o.S("name") + " is missing"); }
            else if (o.Has("pos") && n.Has("pos") && Math.Abs(o.N("pos") - n.N("pos")) > Math.Max(3000, 0.01 * o.N("pos"))) l.Add(o.S("name") + ", at " + Words.N0(o.N("pos")) + " against " + Words.N0(n.N("pos")));
        }
        return l.Count == 0 ? "" : "The new version counts differently from this one (" + string.Join("; ", l.ToArray()) + "), so it was left out.";
    }
}
