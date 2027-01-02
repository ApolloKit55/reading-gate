// Reading Gate: one small program. The watcher runs in it all the time, and the window is only there when you want it.
// Started by the "Reading Gate" scheduled task with --watch. Opened again from the shortcut, it just shows the window.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

[assembly: AssemblyTitle("Reading Gate")]
[assembly: AssemblyProduct("Reading Gate")]
[assembly: AssemblyVersion("1.1.1.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.7.2")]   // so Windows gives it today's behavior, not 2010's

public static class App {
    static Engine E; static Win W; static System.Windows.Forms.NotifyIcon tray; static Thread worker; static Application app; static readonly List<Pop> pops = new List<Pop>(); static Mutex one, watcher;
    static string told = "";   // where the data is, when whoever started this said so (--root). Then it runs from where it is, and sets nothing up
    static bool Has(string[] a, string x) { return Array.IndexOf(a, x) >= 0; }
    [STAThread] public static int Main(string[] args) {
        // Windows writes times and decimals the way the country does (18.37, or 0,75), and the midnight check goes by one of them. So they are always written one way here.
        Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
        // Started by the one before it, which is on its way out: wait for that first.
        int af = Array.IndexOf(args, "--after"); if (af >= 0) try { using (var p = Process.GetProcessById(int.Parse(args[af + 1]))) p.WaitForExit(20000); } catch { }
        AppDomain.CurrentDomain.UnhandledException += (s, e) => { try { Gate.Log("error, so the program closed: " + e.ExceptionObject); } catch { } };
        if (Has(args, "--guard")) return Home.Guard(args); if (Has(args, "--relay")) return Home.Relay(args); if (Has(args, "--gone")) return Home.Leave(args);   // the end of an update, of a restart, and of removing the Gate
        int ri = Array.IndexOf(args, "--root"); if (ri >= 0) told = args[ri + 1]; else if (!Home.Here) return Home.SetUp(Has(args, "--watch")); string root = told != "" ? told : Home.Root();
        if (told == "" && Home.Lost(root)) { if (Has(args, "--watch") || Home.Running()) return 3; root = Home.Find(root); if (root == "") return 3; } Gate.Init(root);
        // A look without changing anything, for the update to compare with the old watcher.
        int dr = Array.IndexOf(args, "--dry"); if (dr >= 0) { try { Gate.Dry = true; var e = new Engine(); string t = e.DryRun(); File.WriteAllText(args[dr + 1], t + "\r\n" + J.Write(e.State, false), new System.Text.UTF8Encoding(false)); return 0; } catch (Exception x) { try { File.WriteAllText(args[dr + 1], "ERROR " + x); } catch { } return 1; } }
        bool first; one = new Mutex(true, "ReadingGateDashboard", out first); if (!first) { if (!Has(args, "--watch")) for (int i = 0; i < 40; i++) try { EventWaitHandle.OpenExisting("ReadingGate.Show").Set(); break; } catch { Thread.Sleep(250); } return 0; }
        bool w1; watcher = new Mutex(true, "Global\\ReadingGateWatcher", out w1); if (!w1) { try { w1 = watcher.WaitOne(8000); } catch (AbandonedMutexException) { w1 = true; } } if (!w1) { Gate.Log("the old watcher is still running, so this one didn't start"); return 2; }
        Vault.Apply(); try { Home.Unpack(); } catch (Exception e) { Gate.Log("couldn't unpack the fonts: " + e.Message); }
        app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app.DispatcherUnhandledException += (s, e) => { Gate.LogOnce("ui", "window error: " + e.Exception.Message + " " + Words.OneLine(e.Exception.StackTrace ?? "", 500)); e.Handled = true; };
        E = new Engine(); E.Notify = (a, b) => app.Dispatcher.BeginInvoke(new Action(() => new Pop(a, b, pops))); E.WakeScreen = () => app.Dispatcher.BeginInvoke(new Action(() => Show("", true))); worker = new Thread(E.Run) { IsBackground = true, Name = "watcher", Priority = ThreadPriority.Normal }; worker.SetApartmentState(ApartmentState.STA); Nt.D = app.Dispatcher; E.Leaving = data => app.Dispatcher.BeginInvoke(new Action(() => Leave(data))); Job.Changed += () => app.Dispatcher.BeginInvoke(new Action(() => { if (W != null && W.IsVisible) W.Refresh(); })); bool up = false; E.Changed += () => { if (!up) { up = true; Home.Up(); } }; int tracking = 0; E.Changed += () => { if (Interlocked.Exchange(ref tracking, 1) == 0) app.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { tracking = 0; Nt.Watch(E.State, W != null && W.IsVisible); })); }; worker.Start(); Tray(); Listen("ReadingGate.Show", () => Show("", false)); Listen("ReadingGate.Morning", () => Show("morning", false));
        app.SessionEnding += (s, e) => { Store.Flush(); Notes.Flush(); E.Stop(); worker.Join(2500); }; app.Exit += (s, e) => { Store.Flush(); Notes.Flush(); }; Mind(); if (!Has(args, "--watch")) app.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => Show("", false))); int code = app.Run(); if (tray != null) tray.Dispose(); return code;
    }
    // The watcher and the window share this program, so if the watcher hangs, the window can tell. A lock has 1m 15s or more left on it
    // at any time, so after 1m 15s without a finished check, the program starts itself again, and the block never lapses. Its first few
    // minutes get longer, because a computer that has just come on is slow. If starting again doesn't help, it stops trying and says so.
    static readonly double born = Idle.Awake(); static double Hung { get { return Idle.Awake() - born < 300 ? 150 : 75; } } static bool said;
    static void Mind() {
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) }; t.Tick += (s, e) => {
            double b = Engine.Beat; if (b <= 0 || Idle.Awake() - b < Hung) { said = false; return; } if (said) return; string f = Gate.D("restarts.txt"); var l = new List<string>(); foreach (var x in Gate.Lines(f)) { var d = Dt.Parse(x); if (d != null && (DateTime.Now - d.Value).TotalHours < 6 && d <= DateTime.Now) l.Add(x); }
            if (l.Count >= 3) { said = true; Gate.Log("the watcher stopped again, after 3 restarts in 6h, so it's left alone"); new Pop(E.State != null && Press.Never(E.State) ? "Reading Gate isn't counting." : "Reading Gate isn't locking.", "It keeps getting stuck, even after starting again. Restarting the computer may help. Health, in Options, has more.", pops); return; }
            l.Add(Dt.Iso(DateTime.Now)); Gate.Write(f, string.Join("\r\n", l.ToArray())); Again("the watcher hadn't finished a check in " + Words.HmPlain((Idle.Awake() - b) / 60));
        }; t.Start();
    }
    // Starts another copy, which waits for this one to go, and has Windows' scheduler start the Gate again. If that fails, Windows starts one within a minute. The window comes back if it was open.
    public static void Again(string why) {
        Gate.Log("restarting: " + why); bool open = W != null && W.IsVisible;
        try { string me = Process.GetCurrentProcess().Id.ToString(), a = told == "" ? "--relay " + me + (open ? " --open" : "") : "--after " + me + (open ? "" : " --watch") + " --root \"" + told.TrimEnd('\\') + "\""; Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, a) { UseShellExecute = false }); } catch (Exception e) { Gate.Log("couldn't start the new one: " + e.Message); }
        Quit();
    }
    // Gone at once, with what's typed saved. Only ever with something ready to take its place, or when the Gate is being removed.
    public static void Quit() { try { Store.Flush(); Notes.Flush(); } catch { } if (tray != null) try { tray.Visible = false; } catch { } Process.GetCurrentProcess().Kill(); }
    public static void Leave(bool data) { try { Home.Remove(data); } catch (Exception e) { Gate.Log("removing the Gate didn't work: " + e.Message); new Pop("The Gate is still here.", e.Message, pops); return; } Quit(); }
    static void Listen(string name, Action a) { var ev = new EventWaitHandle(false, EventResetMode.AutoReset, name); ThreadPool.RegisterWaitForSingleObject(ev, (s, t) => app.Dispatcher.BeginInvoke(a), null, -1, false); }
    // Without starting with Windows, the Gate only runs while it's open, so closing the window closes all of it. It never closes on its own:
    // only the X, or its menu by the clock, does that. While something's shut, the X would be a way out, so it only puts the window away.
    static bool told0, bye; static string whenWas = "";
    static bool Open0 { get { var s = E.State; return s == null || s.B("free") && !Press.Of(s).Has("in") && s.S("breakState") == "none"; } }
    public static bool Closes() {
        if (Home.Boot) return false; if (!Open0) { if (!told0) { told0 = true; new Pop("It’s still locked.", "The Gate stays in your system tray, and keeps counting. Once it’s open, you can close it from there, or with the X.", pops); } return false; }
        bye = Job.Busy; if (!bye) Bye(); return true;   // a back-up that's being made gets finished first
    }
    static void Bye() { Gate.Log("closed"); if (W != null) W.Hide(); if (tray != null) try { tray.Visible = false; } catch { } E.Stop(); worker.Join(4000); Quit(); }
    // Locking every day takes starting with Windows, so the one brings the other, and takes it along when it's changed.
    static void Boots() {
        var s = E.State; if (s == null || s.B("welcome")) return; string w = s.O("settings").S("when"); if (w == whenWas) return; whenWas = w; if (w != "day" && Home.BootFor != "day" || w == "day" && Home.Boot) return;
        try { Home.SetBoot(w == "day" ? "day" : "no"); if (W != null && W.IsVisible) W.Refresh(); } catch (Exception e) { Gate.Log("starting with Windows: " + e.Message); new Pop(w == "day" ? "The Gate doesn’t start with Windows yet." : "The Gate still starts with Windows.", e.Message + " Check and repair, under Upkeep in Options, tries again.", pops); }
    }
    // The window is made the first time it's wanted, and only hidden after that.
    static void Show(string view, bool quiet) {
        bye = false;
        if (W == null) { T.Fonts(); T.Load(); W = new Win(E); 
#if TESTING
            Drive.Begin(W);
#endif
        } if (E.State == null) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; t.Tick += (s, e) => { if (E.State == null) return; t.Stop(); W.Up(view); }; t.Start(); return; }
        if (quiet && W.IsVisible && W.IsActive) { W.Go("morning"); return; } W.Up(quiet ? "morning" : view);
    }
    static void Tray() {
        try {
            tray = new System.Windows.Forms.NotifyIcon { Text = "Reading Gate", Visible = true }; string ico = Path.Combine(Gate.Prog, "gate.ico"); tray.Icon = File.Exists(ico) ? new System.Drawing.Icon(ico, 16, 16) : System.Drawing.SystemIcons.Application; tray.MouseClick += (s, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) Show("", false); };
            var m = new System.Windows.Forms.ContextMenuStrip(); m.Items.Add("Open Reading Gate", null, (s, e) => Show("", false)); m.Items.Add("Reports", null, (s, e) => Show("reports", false)); var end = m.Items.Add("End the day", null, (s, e) => Show("bed", false)); m.Opening += (s, e) => { end.Visible = E.State == null || !Press.Auto(E.State); }; m.Items.Add("Restart the Gate", null, (s, e) => Again("asked for from the tray")); tray.ContextMenuStrip = m;   // when it starts with Windows, there's no way to quit from here on purpose
            var close = m.Items.Add("Close Reading Gate", null, (s, e) => { if (Open0 && !Job.Busy) Bye(); }); m.Opening += (s, e) => { close.Visible = !Home.Boot; close.Enabled = Open0 && !Job.Busy; close.Text = "Close Reading Gate" + (Open0 ? "" : " (once it’s open)"); };
            E.Changed += () => app.Dispatcher.BeginInvoke(new Action(() => { Boots(); if (bye && !Job.Busy) Bye(); }));
            string last = ""; E.Changed += () => {
                string x = E.State.S("tray");
                if (x == last) return; last = x; app.Dispatcher.BeginInvoke(new Action(() => { try { tray.Text = x.Length > 63 ? x.Substring(0, 63) : x; } catch { } }));
            };
        } catch (Exception e) { Gate.Log("tray: " + e.Message); }
    }
}

// A small notice in the corner. It stays until it's clicked, anywhere on it. The words let the mouse through, because text that
// can be selected would keep the click for itself.
public class Pop : Window {
    public Pop(string title, string text, List<Pop> all) {
        T.Fonts(); if (Application.Current.Windows.Count == 0) T.Load(); WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; Background = T.B("card"); ShowInTaskbar = false; ShowActivated = false; Topmost = true; SizeToContent = SizeToContent.Height; Width = 400; FontFamily = T.Font; Title = title; Cursor = System.Windows.Input.Cursors.Hand;
        var words = Ui.V(Ui.Tx(title, 19, "tx", true), Ui.M(Ui.Tx(text, 16, "tx"), 0, 4), Ui.M(Ui.Tx("Click anywhere to close.", 15, "dim"), 0, 8)); words.IsHitTestVisible = false;
        Content = new System.Windows.Controls.Border { Background = T.B("card"), BorderBrush = T.B("acc"), BorderThickness = new Thickness(2), Padding = new Thickness(20, 16, 20, 18), Child = words };
        PreviewMouseLeftButtonUp += (s, e) => { e.Handled = true; Close(); }; Closed += (s, e) => { all.Remove(this); Place(all); }; SizeChanged += (s, e) => Place(all); ContentRendered += (s, e) => Place(all); all.Add(this); Left = SystemParameters.WorkArea.Right - Width - 12; Top = SystemParameters.WorkArea.Bottom - 200; Show();
    }
    static void Place(List<Pop> all) { var a = SystemParameters.WorkArea; double y = a.Bottom - 12; foreach (var p in all) { p.Left = a.Right - p.ActualWidth - 12; y -= p.ActualHeight; p.Top = y; y -= 10; } }
}
