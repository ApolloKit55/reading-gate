// Reading Gate: programs to keep shut while the Gate is locked. Nothing here needs Cold Turkey, or an administrator.
// Apps finds what's installed, and knows what's never to be closed. Shut does the closing. One that was open when the lock began is
// left alone for its time to finish up, and one that's opened later isn't. Either way it's asked first, the way pressing a program's X
// does, and only closed for real if it's still there 30s after that.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

public static class Apps {
    public class Found { public string Name, Path, Key; public bool Open, Extra; }   // Extra: a shortcut that starts it in some special way
    // ---- which program is which ----
    // Many programs move to a new folder with every update (app-1.0.9175, say), so version numbers in folder names don't count.
    static readonly Regex Ver = new Regex(@"\d+(\.\d+)+");
    public static string Key(string path) { string p = (path ?? "").Trim().Trim('"').ToLowerInvariant().Replace('/', '\\'); int i = p.LastIndexOf('\\'); return i < 0 ? p : Ver.Replace(p.Substring(0, i), "*") + p.Substring(i); }
    // Where a program is now, if an update has moved it. "" when it's gone.
    public static string Now(string path) {
        try {
            if (File.Exists(path)) return path; var s = path.Split('\\'); for (int i = 1; i < s.Length - 1; i++) { if (!Ver.IsMatch(s[i])) continue; string up = string.Join("\\", s, 0, i), rest = string.Join("\\", s, i + 1, s.Length - i - 1), want = Ver.Replace(s[i].ToLowerInvariant(), "*"), best = ""; if (!Directory.Exists(up)) return ""; DateTime at = DateTime.MinValue; foreach (var d in Directory.GetDirectories(up)) { string f = Path.Combine(d, rest); if (Ver.Replace(Path.GetFileName(d).ToLowerInvariant(), "*") != want || !File.Exists(f)) continue; var w = File.GetLastWriteTimeUtc(f); if (w > at) { at = w; best = f; } } return best; }
        } catch { } return "";
    }
    // Why the Gate won't close this one, or "" if it can. It's asked again right before anything is closed.
    public static string Refuse(string path) {
        string p; try { p = Path.GetFullPath(path).ToLowerInvariant(); } catch { return "That isn't a program."; } string f = Path.GetFileName(p), me = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).ToLowerInvariant() + "\\", q = p.StartsWith(me) ? p.Substring(me.Length - 1) : p, win = Environment.GetFolderPath(Environment.SpecialFolder.Windows).ToLowerInvariant().TrimEnd('\\') + "\\";
        if (!p.EndsWith(".exe")) return "That isn't a program."; if (p.StartsWith(win) || p.Contains("\\windows defender") || p.Contains("\\edgewebview\\")) return "That's part of Windows, so it can't go on the list.";
        if (p.StartsWith(Gate.Root.ToLowerInvariant().TrimEnd('\\') + "\\") || p.StartsWith(Home.Dir.ToLowerInvariant() + "\\") || f.StartsWith("readinggate")) return "That's the Gate."; if (q.Contains("\\cold turkey")) return "That's Cold Turkey, which the Gate works with.";
        if (Regex.IsMatch(q, @"hoshi|gamesentenceminer|game sentence miner|\\gsm\b|\\obs-studio\\") || Regex.IsMatch(f, @"^obs(32|64)?\.exe$")) return "That's one of the programs you read with, so it can't go on the list.";
        if (Regex.IsMatch(q, @"\\nvda\\|\\jaws\\|\\freedom scientific\\|\\zoomtext|\\supernova|\\dolphin\\snova") || f == "jfw.exe" || f == "nvda.exe") return "That helps people use their computer, so it can't go on the list."; return "";
    }

    // ---- what's installed: the Start menu, and whatever is open right now ----
    static List<Found> had; static DateTime hadAt;
    public static void Look(Action<List<Found>> done) { var th = new Thread(() => { List<Found> l; try { l = All(); } catch (Exception e) { Gate.LogOnce("apps", "couldn't look for programs: " + e.Message); l = new List<Found>(); } done(l); }) { IsBackground = true, Name = "apps" }; th.SetApartmentState(ApartmentState.STA); th.Start(); }
    static List<Found> All() {
        if (had == null || (DateTime.UtcNow - hadAt).TotalMinutes >= 10) {
            var m = new List<Found>(); foreach (var r in new[] { Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.CommonStartMenu }) foreach (var f in Links(Environment.GetFolderPath(r))) { string n = Path.GetFileNameWithoutExtension(f); if (Regex.IsMatch(n, @"uninstall|readme|release notes|アンインストール", RegexOptions.IgnoreCase)) continue; bool extra; string x = Target(f, out extra); if (x != "" && !Regex.IsMatch(Path.GetFileName(x), @"^(unins|setup|install)", RegexOptions.IgnoreCase)) Add(m, n, x, false, extra); } had = m; hadAt = DateTime.UtcNow;
        }
        var l = new List<Found>(); foreach (var x in had) Add(l, x.Name, x.Path, false);
        foreach (var p in Wins.Programs()) { string k = Key(p); var o = l.Find(x => x.Key == k); if (o != null) { o.Open = true; continue; } Add(l, NameOf(p), p, true); }
        l.Sort((a, b) => a.Open != b.Open ? (a.Open ? -1 : 1) : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase)); return l;
    }
    // Some programs have several shortcuts ("VLC media player - reset preferences"), so the plainest one gives the name.
    static void Add(List<Found> l, string name, string path, bool open, bool extra = false) { string k = Key(path); name = Words.OneLine(name, 60); var o = l.Find(x => x.Key == k); if (o != null) { if (o.Extra == extra ? name.Length < o.Name.Length : o.Extra) { o.Name = name; o.Extra = extra; } return; } if (Refuse(path) != "" || !File.Exists(path)) return; l.Add(new Found { Name = name, Path = path, Key = k, Open = open, Extra = extra }); }
    static List<string> Links(string dir) { var l = new List<string>(); try { l.AddRange(Directory.GetFiles(dir, "*.lnk")); foreach (var d in Directory.GetDirectories(dir)) l.AddRange(Links(d)); } catch { } return l; }   // a folder Windows keeps to itself is passed over
    public static string NameOf(string path) { try { string d = FileVersionInfo.GetVersionInfo(path).FileDescription; if (!string.IsNullOrEmpty(d) && d.Trim() != "") return Words.OneLine(d.Trim(), 60); } catch { } return Path.GetFileNameWithoutExtension(path); }
    // The program a shortcut opens. Discord and others like it go through an updater, which says what it starts.
    public static string Target(string lnk) { bool extra; return Target(lnk, out extra); }
    static string Target(string lnk, out bool extra) {
        extra = false; try {
            var o = new ShellLink(); try { ((System.Runtime.InteropServices.ComTypes.IPersistFile)o).Load(lnk, 0); var s = (IShellLinkW)o; var p = new StringBuilder(1024); var a = new StringBuilder(1024); s.GetPath(p, p.Capacity, IntPtr.Zero, 0); s.GetArguments(a, a.Capacity); extra = a.ToString().Trim() != ""; return Real(Environment.ExpandEnvironmentVariables(p.ToString()), a.ToString()); } finally { Marshal.ReleaseComObject(o); }
        } catch { return ""; }
    }
    public static string Real(string path, string args) {
        var m = Regex.Match(args ?? "", @"--processStart[= ]+""?([^""]+?\.exe)", RegexOptions.IgnoreCase); if (!m.Success || !string.Equals(Path.GetFileName(path), "Update.exe", StringComparison.OrdinalIgnoreCase)) return path; return Now(Path.Combine(Path.GetDirectoryName(path), "app-0.0", m.Groups[1].Value));
    }
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")] interface IShellLinkW {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder f, int n, IntPtr data, uint flags); void GetIDList(out IntPtr l); void SetIDList(IntPtr l); void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s); void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n);
    }
}

// Windows' own lists of what's running and which windows are open.
public static class Wins {
    public delegate bool Each(IntPtr h, IntPtr x);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct PROCESSENTRY32 { public uint dwSize, cntUsage, th32ProcessID; public IntPtr th32DefaultHeapID; public uint th32ModuleID, cntThreads, th32ParentProcessID; public int pcPriClassBase; public uint dwFlags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile; }
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint f, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] static extern bool Process32First(IntPtr s, ref PROCESSENTRY32 e);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] static extern bool Process32Next(IntPtr s, ref PROCESSENTRY32 e);
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool QueryFullProcessImageName(IntPtr h, uint flags, StringBuilder s, ref uint n);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool TerminateProcess(IntPtr h, uint code);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool ProcessIdToSessionId(uint pid, out uint s);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each f, IntPtr x);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, Each f, IntPtr x);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll", SetLastError = true)] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);

    public static string PathOf(uint pid) { IntPtr h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return ""; try { var s = new StringBuilder(1024); uint n = 1024; return QueryFullProcessImageName(h, 0, s, ref n) ? s.ToString() : ""; } finally { CloseHandle(h); } }
    // The running copies of the programs asked for, by key. Only this person's own: someone else signed in to the same computer is left alone.
    public static Dictionary<string, List<uint>> Running(IEnumerable<string> keys) {
        var o = new Dictionary<string, List<uint>>(); var names = new HashSet<string>(); foreach (var k in keys) { o[k] = new List<uint>(); names.Add(k.Substring(k.LastIndexOf('\\') + 1)); } if (o.Count == 0) return o;
        uint me; ProcessIdToSessionId((uint)Process.GetCurrentProcess().Id, out me); IntPtr snap = CreateToolhelp32Snapshot(2, 0); if (snap == new IntPtr(-1)) return o;
        try { var e = new PROCESSENTRY32(); e.dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32)); for (bool ok = Process32First(snap, ref e); ok; ok = Process32Next(snap, ref e)) { if (!names.Contains((e.szExeFile ?? "").ToLowerInvariant())) continue; uint s; if (!ProcessIdToSessionId(e.th32ProcessID, out s) || s != me) continue; List<uint> l; if (o.TryGetValue(Apps.Key(PathOf(e.th32ProcessID)), out l)) l.Add(e.th32ProcessID); } } finally { CloseHandle(snap); } return o;
    }
    static string ClassOf(IntPtr h) { var s = new StringBuilder(128); GetClassName(h, s, 128); return s.ToString(); }
    // Whose window it is. Programs from the Microsoft Store sit inside a frame that belongs to Windows.
    static uint Owner(IntPtr h) { uint p; GetWindowThreadProcessId(h, out p); if (ClassOf(h) != "ApplicationFrameWindow") return p; uint inside = p; EnumChildWindows(h, (c, x) => { uint q; GetWindowThreadProcessId(c, out q); if (q == p || q == 0) return true; inside = q; return false; }, IntPtr.Zero); return inside; }
    static bool Shown(IntPtr h) { if (!IsWindowVisible(h)) return false; int v; try { if (DwmGetWindowAttribute(h, 14, out v, 4) == 0 && v != 0) return false; } catch { } return true; }
    // A program's own windows: not the dialogs that belong to them.
    public static List<IntPtr> Of(List<uint> pids) { var l = new List<IntPtr>(); EnumWindows((h, x) => { if (Shown(h) && GetWindow(h, 4) == IntPtr.Zero && pids.Contains(Owner(h))) l.Add(h); return true; }, IntPtr.Zero); return l; }
    public static List<string> Programs() { var l = new List<string>(); EnumWindows((h, x) => { if (!Shown(h) || GetWindow(h, 4) != IntPtr.Zero || GetWindowTextLength(h) == 0) return true; string p = PathOf(Owner(h)); if (p != "" && !l.Contains(p)) l.Add(p); return true; }, IntPtr.Zero); return l; }
    // The same as pressing its X. A window that's waiting on a dialog of its own (Save changes?) is left to it.
    public static bool Ask(IntPtr h) { return IsWindowEnabled(h) && PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); }
    public static int End(uint pid) { IntPtr h = OpenProcess(1, false, pid); if (h == IntPtr.Zero) { int e = Marshal.GetLastWin32Error(); return e == 87 ? 0 : e; } try { return TerminateProcess(h, 1) ? 0 : PathOf(pid) == "" ? 0 : Marshal.GetLastWin32Error(); } finally { CloseHandle(h); } }
}

// Keeps the listed programs shut. The watcher says so with every check, for the next 2m at a time, so if the watcher ever
// stops, this does too.
public sealed class Shut {
    // In seconds: how long a program that's been asked has to close, and how long one that was open when the lock began has before it's asked.
    // After a break that's shorter, because the break was the time to finish up.
    public static double Answer = 30, Already = 120, AfterBreak = 30;
    public class Item { public string Key, Name; internal double Since = -1, Till, Wait = Already; internal bool Fresh = true, Told, Failed; internal readonly HashSet<IntPtr> Asked = new HashSet<IntPtr>(); }
    readonly object gate = new object(); List<Item> items = new List<Item>(); double until; readonly AutoResetEvent bell = new AutoResetEvent(false); Thread th; public Action<string, string> Say;
    public string Bad = "", BadWhy = ""; public DateTime? BadSince;
    public int Count { get { lock (gate) return items.Count; } }
    public void Set(IEnumerable<Jo> list) { lock (gate) { var l = new List<Item>(); foreach (var x in list) { string k = Apps.Key(x.S("path")); if (Apps.Refuse(x.S("path")) != "" || l.Exists(y => y.Key == k)) continue; l.Add(items.Find(y => y.Key == k) ?? new Item { Key = k, Name = x.S("name") }); } items = l; if (Bad != "" && !l.Exists(x => x.Name == Bad)) { Bad = ""; BadSince = null; } } bell.Set(); }
    // wait: what a program that's already open gets, if this is where the lock begins.
    public void Keep(bool on, double wait) {
        bool was; lock (gate) { double n = Idle.Awake(); was = until > n; until = on ? n + 120 : 0; if (on && !was) foreach (var i in items) { i.Fresh = true; i.Told = false; i.Since = -1; i.Till = 0; i.Wait = wait; i.Asked.Clear(); } } if (on == was) return; if (on && th == null && !Gate.Dry) { th = new Thread(Run) { IsBackground = true, Name = "programs" }; th.Start(); } bell.Set();
    }
    static string Secs(double s) { return s < 60 ? s + "s" : Words.HmPlain(s / 60); }
    void Run() { while (true) { bool on = false; try { on = Look(); } catch (Exception e) { Gate.LogOnce("shut", "programs: " + e.Message); on = true; } bell.WaitOne(on ? 2000 : Timeout.Infinite); } }
    bool Look() {
        List<Item> l; double n = Idle.Awake(); lock (gate) { l = items; if (until <= n || l.Count == 0) return false; }
        var run = Wins.Running(l.ConvertAll(i => i.Key)); var tell = new List<Item>(); var soon = new List<Item>();
        foreach (var i in l) {
            var ids = run[i.Key]; bool first = i.Fresh; i.Fresh = false; if (ids.Count == 0) { i.Since = -1; i.Till = 0; i.Asked.Clear(); continue; }   // once it's gone, its time to finish up is over
            if (first && i.Wait > 0) { i.Till = n + i.Wait; soon.Add(i); } if (n < i.Till) continue; if (i.Since < 0) i.Since = n;
            var w = Wins.Of(ids); i.Asked.RemoveWhere(h => !w.Contains(h)); foreach (var h in w) if (!i.Asked.Contains(h) && Wins.Ask(h)) i.Asked.Add(h); if (w.Count > 0 && i.Till == 0 && !i.Told) { i.Told = true; tell.Add(i); }   // said once a lock. One that comes back from beside the clock is asked again
            if (n - i.Since < Answer) continue; int err = 0; foreach (var id in ids) { int e = Wins.End(id); if (e != 0) err = e; }
            if (err == 0) { Gate.Log("programs: closed " + i.Name + ", which was still open " + Math.Round(Answer) + "s after it was asked"); i.Since = -1; i.Asked.Clear(); if (Bad == i.Name) { Bad = ""; BadSince = null; } i.Failed = false; }
            else { if (!i.Failed) Gate.Log("programs: couldn't close " + i.Name + " (" + err + ")"); i.Failed = true; if (Bad != i.Name) { Bad = i.Name; BadSince = DateTime.Now; } BadWhy = err == 5 ? "It's running as an administrator, and the Gate isn't." : "Windows wouldn't close it (" + err + ")."; }
        }
        if (Bad != "" && l.Exists(i => i.Name == Bad && run[i.Key].Count == 0)) { Bad = ""; BadSince = null; }
        if (soon.Count > 0) { var nm = soon.ConvertAll(i => i.Name); string t = Secs(soon[0].Wait); Gate.Log("programs: " + Words.List(nm) + " open when the lock began, so " + (nm.Count == 1 ? "it has " : "they have ") + t); if (Say != null) Say(Words.List(nm) + (nm.Count == 1 ? " closes" : " close") + " in " + t + ".", "The Gate is locked now. Save anything you want to keep first."); }
        if (tell.Count > 0) { var nm = tell.ConvertAll(i => i.Name); Gate.Log("programs: " + Words.List(nm) + " opened while locked, so asked to close"); if (Say != null) Say(Words.List(nm) + (nm.Count == 1 ? " stays" : " stay") + " closed for now.", (nm.Count == 1 ? "It’s" : "They’re") + " on your list, and the Gate is locked."); }
        return true;
    }
}
