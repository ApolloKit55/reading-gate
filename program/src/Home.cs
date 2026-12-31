// Reading Gate: where the program lives, and looking after it. The program is one file in a folder of its own, and everything it knows
// about you is in another, so either one can change without touching the other.
//   %LOCALAPPDATA%\Programs\Reading Gate   the program, and what it unpacks: its fonts, its icon, and setup.json, which says where your data is
//   %APPDATA%\Reading Gate                 your data
// Nothing here needs an administrator.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;

public static class Home {
    public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Reading Gate");
    public static string Exe { get { return Path.Combine(Dir, "ReadingGate.exe"); } }
    public static string Before { get { return Path.Combine(Dir, "ReadingGate-previous.exe"); } }
    public static string Fresh { get { return Path.Combine(Dir, "ReadingGate.new.exe"); } }
    public static string Me { get { return Assembly.GetExecutingAssembly().Location; } }
    static bool Same(string a, string b) { try { return string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); } catch { return false; } }
    public static bool Here { get { return Same(Path.GetDirectoryName(Me), Dir); } }   // whether this is the one that's set up, and not a copy that was opened from somewhere else

    // ---- where your data is ----
    static string NoteFile { get { return Path.Combine(Dir, "setup.json"); } }
    public static string Note(string k) { var j = Gate.ReadJo(NoteFile); return j == null ? "" : j.S(k); }
    public static void Note(string k, string v) { var j = Gate.ReadJo(NoteFile) ?? new Jo(); j[k] = v; Directory.CreateDirectory(Dir); if (!Gate.Write(NoteFile, J.Write(j))) throw new Exception("Windows wouldn’t let the Gate write to " + Dir + "."); }
    static string Usual() {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Reading Gate");
    }
    // ---- whether it starts with Windows ----
    // Why it does: "yes" (it was asked for), or "day" (the Gate locks every day, so it has to). Or "no", and then it only runs while it's open.
    static string boot; public static string BootFor { get { if (boot == null) { boot = Note("boot"); if (boot == "") boot = "yes"; } return boot; } }   // v1.0 always did, and didn't write it down
    public static bool Boot { get { return BootFor != "no"; } }
    public static void SetBoot(string why) { if (why == BootFor) return; if (Here) { if (why == "no") Tasks.Delete(); else Tasks.Add(); Note("boot", why); } boot = why; Gate.Log(why == "no" ? "it doesn't start with Windows any more" : "it starts with Windows from now on" + (why == "day" ? ", because it locks every day" : "")); }

    public static string Root() { string r = Note("root"); return r != "" ? r : Usual(); }
    // The folder that was written down is gone. The Gate never starts over without asking, because that would look like everything was lost.
    public static bool Lost(string root) { return Note("root") != "" && !Directory.Exists(root); }
    public static string Find(string was) {
        if (MessageBox.Show("The Gate can’t find your data. It was in " + was + ".\n\nIf you moved that folder, press OK and show it where the folder is now.", "Reading Gate", MessageBoxButton.OKCancel) != MessageBoxResult.OK) return "";
        using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "The Reading Gate folder with your data in it", ShowNewFolderButton = false }) {
            if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return ""; if (!Directory.Exists(Path.Combine(d.SelectedPath, "data"))) { MessageBox.Show("There’s no data folder in that one, so nothing was changed.", "Reading Gate"); return ""; }
            Note("root", d.SelectedPath); return d.SelectedPath;
        }
    }

    // ---- opened from somewhere else: a download, say. It puts itself where it belongs, or shows the window if the Gate is already running ----
    public static int SetUp(bool quiet) {
        if (Running()) { if (!quiet) Knock(10); return 0; } bool first = !File.Exists(Exe); if (first && quiet) return 0;
        string up = Path.GetDirectoryName(Path.GetDirectoryName(Me)), root = Note("root"); if (root == "" || !Directory.Exists(root)) root = up != null && Path.GetFileName(Path.GetDirectoryName(Me)).ToLowerInvariant() == "program" && Directory.Exists(Path.Combine(up, "data")) ? up : Usual();
        var had = Gate.ReadJo(Path.Combine(root, "data", "settings.json")); bool every = had != null && had.S("when") == "day";
        if (first && MessageBox.Show("Set up the Reading Gate on this computer?\n\n" + (Engine.Newcomer(Path.Combine(root, "data")) ? "Nothing gets locked yet. " : "Your data from before is still here, so the Gate picks up where it left off. ") + (every ? "It goes with your other programs, gets a shortcut in the Start menu, and starts with Windows. " : "It goes with your other programs, and gets a shortcut in the Start menu. It only runs when you open it. ") + "You can remove it from its Options.", "Reading Gate", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return 0;
        try {
            Put(Me); Directory.CreateDirectory(Path.Combine(root, "data")); Note("root", root);
            if (first) { Note("boot", every ? "day" : "no"); boot = null; }
            if (Boot) Tasks.Add(); Link(); Start(); if (quiet) return 0; if (!Knock(60)) throw new Exception("It was set up, but it hasn’t started yet. " + (Boot ? "Windows tries again every minute." : "Try opening it from the Start menu.")); return 0;
        } catch (Exception e) { if (!quiet) MessageBox.Show(e.Message, "Reading Gate"); return 1; }
    }
    public static bool Running() { try { Mutex.OpenExisting("ReadingGateDashboard").Dispose(); return true; } catch { return false; } }
    // Asks the one that's running to show its window.
    public static bool Knock(int seconds) { for (int i = 0; i < seconds * 4; i++) { try { using (var e = EventWaitHandle.OpenExisting("ReadingGate.Show")) e.Set(); return true; } catch { Thread.Sleep(250); } } return false; }
    static Version Of(string exe) { try { return new Version(FileVersionInfo.GetVersionInfo(exe).FileVersion); } catch { return new Version(0, 0); } }
    static void Put(string from) {
        Directory.CreateDirectory(Dir); if (File.Exists(Exe) && (Of(Exe) > Of(from) || Sum(Exe) == Sum(from))) return; string t = Exe + ".tmp"; File.Copy(from, t, true);
        for (int i = 0; ; i++) try { if (File.Exists(Exe)) File.Delete(Exe); File.Move(t, Exe); return; } catch (Exception e) { if (i >= 20) throw new Exception("Windows wouldn’t let go of the old program (" + e.Message.TrimEnd('.') + "). Try again in a minute."); Thread.Sleep(400); }
    }
    public static string Sum(string f) { try { using (var m = MD5.Create()) using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) return BitConverter.ToString(m.ComputeHash(s)); } catch { return ""; } }
    // Windows' scheduler starts it, so it's the one that keeps it running. If that doesn't work, or it doesn't start with Windows, it's started directly.
    public static void Start() { for (int i = 0; i < 4 && Boot; i++) { if (Tasks.Run()) return; Thread.Sleep(700); } Process.Start(new ProcessStartInfo(Exe, "--watch") { UseShellExecute = false, WorkingDirectory = Dir }); }

    // ---- what comes inside the program: its fonts and its icon ----
    // Written out next to it, because Windows draws with a font from a file. Returns how many had to be.
    public static int Unpack() {
        int n = 0; var a = Assembly.GetExecutingAssembly(); foreach (var r in a.GetManifestResourceNames()) {
            if (r != "gate.ico" && !r.StartsWith("fonts/")) continue; string f = Path.Combine(Gate.Prog, r.Replace('/', '\\'));
            using (var s = a.GetManifestResourceStream(r)) { var i = new FileInfo(f); if (i.Exists && i.Length == s.Length) continue; Directory.CreateDirectory(Path.GetDirectoryName(f)); using (var o = new FileStream(f, FileMode.Create, FileAccess.Write, FileShare.Read)) s.CopyTo(o); n++; }
        } return n;
    }

    // ---- the Start menu ----
    static string LinkFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Reading Gate.lnk"); } }
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")] interface ILink {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder f, int n, IntPtr data, uint flags); void GetIDList(out IntPtr l); void SetIDList(IntPtr l); void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s); void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetHotkey(out short k); void SetHotkey(short k); void GetShowCmd(out int c); void SetShowCmd(int c); void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, out int i); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i); void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, uint r); void Resolve(IntPtr h, uint flags); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
    }
    public static bool LinkOk() { try { return File.Exists(LinkFile) && Same(Apps.Target(LinkFile), Exe); } catch { return false; } }
    public static void Link() {
        var o = new ShellLink(); try { var l = (ILink)o; l.SetPath(Exe); l.SetWorkingDirectory(Dir); l.SetIconLocation(Exe, 0); l.SetDescription("Reading Gate"); Directory.CreateDirectory(Path.GetDirectoryName(LinkFile)); ((System.Runtime.InteropServices.ComTypes.IPersistFile)o).Save(LinkFile, true); } finally { Marshal.ReleaseComObject(o); }
    }

    // ---- "Check and repair". Every step looks before it changes anything. Says what it found, one line for each ----
    // A line starts with "ok|", "did|", or "bad|".
    public static List<string> Repair() {
        var l = new List<string>(); Action<string, Func<string>> step = (what, a) => { try { l.Add(a()); } catch (Exception e) { l.Add("bad|" + what + " couldn’t be fixed. " + Words.OneLine(e.Message, 200)); } };
        if (Here) {
            step("Its fonts and icon", () => { int n = Unpack(); return n == 0 ? "ok|The program and its fonts are all there." : "did|" + (n == 1 ? "A missing file was" : n + " missing files were") + " put back. Restart the Gate to see the difference."; });
            step("Starting with Windows", () => {
                if (!Boot) { if (Tasks.Wrong() == "The task is missing.") return "ok|It only runs when you open it."; Tasks.Delete(); return "did|It was still set to start with Windows. Now it only runs when you open it."; }
                string why = Tasks.Wrong(); if (why == "") return "ok|It starts with Windows, and starts again by itself if it’s ever closed."; Tasks.Add(); why = Tasks.Wrong(); if (why != "") throw new Exception(why); return "did|It wasn’t set to start with Windows any more. Now it is."; });
            step("The Start menu shortcut", () => { if (LinkOk()) return "ok|The Start menu shortcut works."; Link(); return "did|The Start menu shortcut was made again."; });
        }
        step("Your data", () => {
            foreach (var d in new[] { Gate.Data, Gate.Reports, Gate.Inbox }) Directory.CreateDirectory(d); string t = Path.Combine(Gate.Data, "can-write.tmp"); File.WriteAllText(t, "yes"); File.Delete(t); var bad = new List<string>(); foreach (var f in Gate.Kept()) if (File.Exists(f)) try { J.Obj(Gate.Read(f)); } catch (FormatException) { bad.Add(Path.GetFileName(f)); }
            return bad.Count == 0 ? "ok|Your data can be read and saved." : "bad|" + Words.List(bad) + (bad.Count == 1 ? " is" : " are") + " damaged. Put back a back-up from before that happened, under Back-ups.";
        });
        foreach (var x in l) if (!x.StartsWith("ok|")) Gate.Log("repair: " + x.Substring(x.IndexOf('|') + 1)); return l;
    }

    // ---- swapping in a new version ----
    // Windows lets a running program be renamed, though not replaced. So this one steps aside, the new one takes its name, and this one
    // comes back as a guard (below) that sees the new one start. What goes in has to have been tried out first.
    public static void Swap(string fresh, string stamp, bool open) {
        string was = Note("source"); if (File.Exists(Before)) File.Delete(Before); File.Move(Exe, Before);
        try { File.Move(fresh, Exe); Note("source", stamp); Note("wasSource", was); Process.Start(new ProcessStartInfo(Before, "--guard " + Process.GetCurrentProcess().Id + (open ? " --open" : "")) { UseShellExecute = false, WorkingDirectory = Dir }); }
        catch { try { if (File.Exists(Exe)) File.Delete(Exe); } catch { } if (!File.Exists(Exe)) File.Move(Before, Exe); Note("source", was); throw; }
    }
    public const int StartWait = 120;   // seconds. On a computer that's busy, starting can take a minute or more
    public static int Guard(string[] a) {
        Gate.Init(Root()); int pid = int.Parse(a[Array.IndexOf(a, "--guard") + 1]); bool open = Array.IndexOf(a, "--open") >= 0; Gone(pid);
        using (var up = new EventWaitHandle(false, EventResetMode.ManualReset, "ReadingGate.Up")) {
            string why = "it didn’t start within 2m"; bool ok = false; 
            // One that has closed is given up on after 30s, well before the lock runs out. One that's only slow gets all of its 2m.
            try { Start(); int none = 0; for (int i = 0; i < StartWait && !ok; i++) { ok = up.WaitOne(1000); var ps = Process.GetProcessesByName("ReadingGate"); none = ps.Length == 0 ? none + 1 : 0; foreach (var p in ps) p.Dispose(); if (!ok && none >= 30) { why = "it closed by itself right after starting"; break; } } } catch (Exception e) { why = e.Message; }
            if (ok) { if (open) Knock(20); return 0; }
            Gate.Log("update: the new version was taken out again (" + why + ")"); Kill(Exe); string bad = Path.Combine(Dir, "ReadingGate-failed.exe");
            for (int i = 0; i < 40; i++) try { if (File.Exists(Exe)) { if (File.Exists(bad)) File.Delete(bad); File.Move(Exe, bad); } File.Move(Before, Exe); break; } catch { Kill(Exe); Thread.Sleep(250); }
            Note("source", Note("wasSource")); Job.Keep("update", false, "The new version didn’t start, so this one is back. Nothing was lost."); up.Reset(); Start(); if (open) Knock(StartWait); return 1;
        }
    }
    // A restart. The scheduler does the starting, so its End still stops the Gate, and it doesn't try to start a second one every minute.
    public static int Relay(string[] a) { Gate.Init(Root()); Gone(int.Parse(a[Array.IndexOf(a, "--relay") + 1])); Start(); if (Array.IndexOf(a, "--open") >= 0) Knock(60); return 0; }
    // Called once the first check is through, which is as far as "it works" can be told from here.
    public static void Up() { try { using (var e = EventWaitHandle.OpenExisting("ReadingGate.Up")) e.Set(); } catch { } }
    static void Gone(int pid) { try { using (var p = Process.GetProcessById(pid)) if (!p.WaitForExit(20000)) { p.Kill(); p.WaitForExit(5000); } } catch { } }
    static void Kill(string exe) { foreach (var p in Process.GetProcesses()) try { if (p.Id != Process.GetCurrentProcess().Id && Same(p.MainModule.FileName, exe)) { p.Kill(); p.WaitForExit(5000); } } catch { } finally { p.Dispose(); } }

    // ---- removing it ----
    // The task goes first, or Windows would start the Gate again a minute later. The rest is done by a copy in the temporary folder,
    // because a program can't delete itself. Your data stays, unless you said otherwise, and then it goes to the Recycle Bin.
    public static void Remove(bool data) {
        if (!Here) throw new Exception("This copy isn’t the one that’s set up on this computer."); string t = Path.Combine(Path.GetTempPath(), "ReadingGate-removing.exe"); File.Copy(Me, t, true); Tasks.Delete(); Gate.Log("the Gate is being removed, as asked" + (data ? ", and its data with it" : ""));
        Process.Start(new ProcessStartInfo(t, "--gone " + Process.GetCurrentProcess().Id + (data ? " --data" : "")) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
    }
    // What "delete my data" means, and nothing else in that folder.
    static readonly string[] Mine = { "data", "Reports", "Back-ups", "keys.dat",
        };
    public static int Leave(string[] a) {
        string root = Root(); Gone(int.Parse(a[Array.IndexOf(a, "--gone") + 1])); Kill(Exe); Kill(Before); bool data = Array.IndexOf(a, "--data") >= 0, binned = true; try { File.Delete(LinkFile); } catch { }
        for (int i = 0; i < 20 && Directory.Exists(Dir); i++) try { Directory.Delete(Dir, true); } catch { Thread.Sleep(500); }
        if (data) foreach (var x in Mine) { string f = Path.Combine(root, x); if ((File.Exists(f) || Directory.Exists(f)) && !Bin(f)) binned = false; }
        if (data) try { Directory.Delete(root); } catch { }   // only when there's nothing left in it
        string say = "The Reading Gate has been removed from this computer." + (Directory.Exists(Dir) ? " Windows wouldn’t let go of one of its files, though. You can delete this folder yourself: " + Dir : "") + "\n\n" + (!data ? "Your data is still in " + root + ", in case you want it back." : binned ? "Your data is in the Recycle Bin." : "Some of your data couldn’t be moved to the Recycle Bin. It’s still in " + root + ".");
        MessageBox.Show(say + "\n\nIf something is still blocked, it opens by itself in 2m.", "Reading Gate"); return 0;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct FILEOP { public IntPtr hwnd; public uint func; [MarshalAs(UnmanagedType.LPWStr)] public string from, to; public ushort flags; [MarshalAs(UnmanagedType.Bool)] public bool aborted; public IntPtr maps; [MarshalAs(UnmanagedType.LPWStr)] public string title; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHFileOperationW")] static extern int SHFileOperation(ref FILEOP o);
    // To the Recycle Bin, with no questions. False when it's still there afterward.
    public static bool Bin(string path) { try { path = Path.GetFullPath(path); var o = new FILEOP { func = 3, from = path + "\0\0", flags = 0x40 | 0x10 | 0x4 | 0x400 }; SHFileOperation(ref o); } catch { } return !File.Exists(path) && !Directory.Exists(path); }

}

// The "Reading Gate" task in Windows' Task Scheduler. It starts the Gate when you sign in, and every minute it makes sure that it's still
// running: while it is, that does nothing. This talks to the scheduler itself, so no other program has to be started for it.
public static class Tasks {
    const string Name = "Reading Gate";
    [ComImport, Guid("0f87369f-a4e5-4cfc-bd3e-73e6154572dd")] class Scheduler { }
    // The order is Windows' own (taskschd.h), up to the last one that's needed.
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsDual), Guid("2faba4c7-4da9-4013-9697-20cc3fd40f85")] interface IService {
        [return: MarshalAs(UnmanagedType.Interface)] IFolder GetFolder([MarshalAs(UnmanagedType.BStr)] string path); [return: MarshalAs(UnmanagedType.IUnknown)] object GetRunningTasks(int flags); [return: MarshalAs(UnmanagedType.IUnknown)] object NewTask(uint flags);
        void Connect([MarshalAs(UnmanagedType.Struct)] object server, [MarshalAs(UnmanagedType.Struct)] object user, [MarshalAs(UnmanagedType.Struct)] object domain, [MarshalAs(UnmanagedType.Struct)] object password);
    }
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsDual), Guid("8cfac062-a080-4c15-9a88-aa7c2af80dfc")] interface IFolder {
        [return: MarshalAs(UnmanagedType.BStr)] string GetName(); [return: MarshalAs(UnmanagedType.BStr)] string GetPath(); [return: MarshalAs(UnmanagedType.IUnknown)] object GetFolder([MarshalAs(UnmanagedType.BStr)] string path); [return: MarshalAs(UnmanagedType.IUnknown)] object GetFolders(int flags);
        [return: MarshalAs(UnmanagedType.IUnknown)] object CreateFolder([MarshalAs(UnmanagedType.BStr)] string name, [MarshalAs(UnmanagedType.Struct)] object sddl); void DeleteFolder([MarshalAs(UnmanagedType.BStr)] string name, int flags); [return: MarshalAs(UnmanagedType.Interface)] ITask GetTask([MarshalAs(UnmanagedType.BStr)] string path); [return: MarshalAs(UnmanagedType.IUnknown)] object GetTasks(int flags); void DeleteTask([MarshalAs(UnmanagedType.BStr)] string name, int flags);
        [return: MarshalAs(UnmanagedType.Interface)] ITask RegisterTask([MarshalAs(UnmanagedType.BStr)] string path, [MarshalAs(UnmanagedType.BStr)] string xml, int flags, [MarshalAs(UnmanagedType.Struct)] object user, [MarshalAs(UnmanagedType.Struct)] object password, int logon, [MarshalAs(UnmanagedType.Struct)] object sddl);
    }
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsDual), Guid("9c86f320-dee3-4dd1-b972-a303f26b061e")] interface ITask {
        [return: MarshalAs(UnmanagedType.BStr)] string GetName(); [return: MarshalAs(UnmanagedType.BStr)] string GetPath(); int GetState(); [return: MarshalAs(UnmanagedType.VariantBool)] bool GetEnabled(); void SetEnabled([MarshalAs(UnmanagedType.VariantBool)] bool on); [return: MarshalAs(UnmanagedType.IUnknown)] object Run([MarshalAs(UnmanagedType.Struct)] object p);
        [return: MarshalAs(UnmanagedType.IUnknown)] object RunEx([MarshalAs(UnmanagedType.Struct)] object p, int flags, int session, [MarshalAs(UnmanagedType.BStr)] string user); [return: MarshalAs(UnmanagedType.IUnknown)] object GetInstances(int flags); double GetLastRunTime(); int GetLastTaskResult(); int GetNumberOfMissedRuns(); double GetNextRunTime(); [return: MarshalAs(UnmanagedType.IUnknown)] object GetDefinition(); [return: MarshalAs(UnmanagedType.BStr)] string GetXml();
    }
    static T With<T>(Func<IFolder, T> a) { var s = (IService)new Scheduler(); try { s.Connect(null, null, null, null); var f = s.GetFolder("\\"); try { return a(f); } finally { Marshal.ReleaseComObject(f); } } finally { Marshal.ReleaseComObject(s); } }
    static ITask Find(IFolder f) { try { return f.GetTask(Name); } catch (FileNotFoundException) { return null; } catch (COMException e) { if (e.ErrorCode == unchecked((int)0x80070002)) return null; throw; } }
    // Everything the task has to say. Kept in the order that Windows writes it in.
    public static string Xml(string exe, string dir, string user) {
        Func<string, string> e = SecurityElement.Escape; return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n"
            + "  <RegistrationInfo><Description>Starts the Reading Gate when you sign in, and makes sure that it keeps running.</Description></RegistrationInfo>\r\n"
            + "  <Triggers>\r\n    <LogonTrigger><Enabled>true</Enabled><UserId>" + e(user) + "</UserId></LogonTrigger>\r\n    <TimeTrigger><Repetition><Interval>PT1M</Interval><StopAtDurationEnd>false</StopAtDurationEnd></Repetition><StartBoundary>" + DateTime.Today.ToString("yyyy-MM-dd'T'HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) + "</StartBoundary><Enabled>true</Enabled></TimeTrigger>\r\n  </Triggers>\r\n"
            + "  <Principals><Principal id=\"Author\"><UserId>" + e(user) + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>\r\n"
            + "  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><AllowHardTerminate>true</AllowHardTerminate><StartWhenAvailable>true</StartWhenAvailable><RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable><IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings><AllowStartOnDemand>true</AllowStartOnDemand><Enabled>true</Enabled><Hidden>false</Hidden><RunOnlyIfIdle>false</RunOnlyIfIdle><WakeToRun>false</WakeToRun><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>5</Priority></Settings>\r\n"
            + "  <Actions Context=\"Author\"><Exec><Command>" + e(exe) + "</Command><Arguments>--watch</Arguments><WorkingDirectory>" + e(dir) + "</WorkingDirectory></Exec></Actions>\r\n</Task>";
    }
    static string User { get { return Environment.UserDomainName + "\\" + Environment.UserName; } }
    public static void Add() {
        try { With(f => { Marshal.ReleaseComObject(f.RegisterTask(Name, Xml(Home.Exe, Home.Dir, User), 6, null, null, 3, null)); return 0; }); }   // 6: make it, or change the one that's there. 3: as you, while you're signed in
        catch (Exception e) { throw new Exception("Windows wouldn’t let the Gate add itself to what starts with Windows (" + Words.OneLine(e.Message, 160).TrimEnd('.') + ")."); }
    }
    // What's wrong with the task, or "" when it's fine.
    public static string Wrong() {
        try { return With(f => { var t = Find(f); if (t == null) return "The task is missing."; try { return !t.GetEnabled() ? "The task is turned off." : Wrong(t.GetXml(), Home.Exe); } finally { Marshal.ReleaseComObject(t); } }); }
        catch (Exception e) { return "Windows’ Task Scheduler didn’t answer (" + Words.OneLine(e.Message, 160).TrimEnd('.') + ")."; }
    }
    public static string Wrong(string xml, string exe) {
        Func<string, string> get = tag => { var m = Regex.Match(xml, "<" + tag + ">([^<]*)</" + tag + ">"); return m.Success ? m.Groups[1].Value.Replace("&amp;", "&").Replace("&apos;", "'").Replace("&quot;", "\"").Trim('"', ' ') : ""; };
        return !string.Equals(get("Command"), exe, StringComparison.OrdinalIgnoreCase) || !get("Arguments").Contains("--watch") ? "The task starts something else." : !xml.Contains("<LogonTrigger") || get("Interval") != "PT1M" ? "The task doesn’t start when it should." : "";
    }
#if TESTING
    public static string Peek() { return With(f => Find(f).GetXml()); }
#endif
    public static bool Run() { try { return With(f => { var t = Find(f); if (t == null) return false; try { if (!t.GetEnabled()) t.SetEnabled(true); if (t.GetState() == 4) return false; t.Run(null); return true; } finally { Marshal.ReleaseComObject(t); } }); } catch { return false; } }
    public static void Delete() {
        try { With(f => { var t = Find(f); if (t == null) return 0; Marshal.ReleaseComObject(t); f.DeleteTask(Name, 0); return 0; }); }
        catch (Exception e) { throw new Exception("Windows wouldn’t let the Gate take itself off what starts with Windows (" + Words.OneLine(e.Message, 160).TrimEnd('.') + "), so nothing was removed."); }
    }
}

// One piece of work at a time, on a thread of its own: an update, a back-up, and so on. The page shows what it's doing, and how it went.
// How the last of each kind went is in data\upkeep.json, because an update and a back-up that's put back both restart the program.
public static class Job {
    public static volatile string Name = "", Now = ""; public static event Action Changed; static readonly object gate = new object();
    static string F { get { return Gate.D("upkeep.json"); } }
    public static bool Busy { get { return Name != ""; } }
    public static void Tell() { var c = Changed; if (c != null) try { c(); } catch { } }
    public static void Say(string s) { Now = s; Tell(); }
    // The work returns the sentence that says how it went. If it can't be done, it throws one that says why.
    public static bool Go(string name, string first, Func<string> work, Action after = null) {
        lock (gate) { if (Busy) return false; Name = name; } Say(first); var th = new Thread(() => { bool ok = false; string s; try { s = work(); ok = true; } catch (Exception e) { s = e.Message; Gate.Log(name + ": " + Words.OneLine(e.Message, 400)); } if (s != "") Keep(name, ok, s); Name = ""; Now = ""; Tell(); if (ok && after != null) after(); }) { IsBackground = true, Name = name, Priority = ThreadPriority.BelowNormal }; th.SetApartmentState(ApartmentState.STA); th.Start(); return true;
    }
    public static void Keep(string name, bool ok, string text) { lock (gate) { var j = Gate.ReadJo(F) ?? new Jo(); j[name] = new Jo().Set("at", Dt.Iso(DateTime.Now)).Set("ok", ok).Set("text", text); Gate.Write(F, J.Write(j)); } }
    public static Jo Last(string name) { var j = Gate.ReadJo(F); return j == null ? null : j.O(name); }
}
