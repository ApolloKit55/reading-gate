// Reading Gate: Options > Upkeep. The version, back-ups, repairs, moving to another computer, and removing it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;

public partial class OptionsPage {
    bool listOpen, leave; int keepData; Vault.One chosen; string chosenFile = ""; static List<string> found;   // found: what "Check and repair" said last
    void UpkeepOpened() { listOpen = leave = false; keepData = 0; chosen = null; chosenFile = ""; found = null; }
    // Looked at again every few seconds at most, because the page asks every time it might have to be drawn.
    static DateTime sawAt = DateTime.MinValue; static List<Vault.One> saw = new List<Vault.One>(); static string ready = "", busyWas = ""; static bool asks;
    static void See() { string b = Job.Name; if (b == busyWas && (DateTime.Now - sawAt).TotalSeconds < 5 && DateTime.Now >= sawAt) return; busyWas = b; sawAt = DateTime.Now; try { saw = Vault.All(); } catch { saw = new List<Vault.One>(); }
        ready = Home.Here ? Release.Ready() : ""; asks = !Release.Off;
    }
    // An update that hasn't been looked at yet has a dot on the Options tab, and on Upkeep. Looking at Upkeep takes the dots away, whether it goes in or not.
    static string What { get { return ready == "" ? "" :
        ready; } }
    public static bool News() { See(); return What != "" && Store.S("updateSeen") != What; }
    static void Seen() { See(); if (What != "" && Store.S("updateSeen") != What) Store.Set("updateSeen", What); }
    string UpkeepSig() { See(); return ready + asks + Job.Name + "|" + Job.Now + listOpen + leave + keepData + (chosen == null ? "" : chosen.File) + chosenFile + (found == null ? "" : string.Join("", found.ToArray())) + (saw.Count == 0 ? "" : saw[0].File + saw.Count) + S.B("canPut"); }
    static string UpkeepLine() { See(); return ready != "" ? (ready == Gate.Version ? "An update" : ready) + " is ready" : saw.Count == 0 ? "No back-ups yet" : "Backed up " + (saw[0].Day == Dt.Day(DateTime.Now) ? "today" : Dt.Short(saw[0].At)); }

    // Under each row: what it's doing right now, or how the last one went, for a day.
    static void Went(StackPanel c, string name) {
        if (Job.Name == name) { c.Children.Add(Ui.M(Ui.Tx(Job.Now + (Job.Now.EndsWith(".") ? "" : "…"), 15.5, "acc"), 0, 8)); return; } var l = Job.Last(name); var at = l == null ? null : l.T("at"); if (at == null || (DateTime.Now - at.Value).TotalHours >= 24) return;
        c.Children.Add(Ui.M(Ui.Tx(l.S("text") + (l.B("ok") ? "" : " (" + Dt.Time(at.Value) + ")"), 15.5, l.B("ok") ? "acc" : "red"), 0, 8));
    }
    static Btn Idle(Btn b) { b.Enabled = !Job.Busy; return b; }
    UIElement Upkeep() {
        See(); var p = new StackPanel(); p.Children.Add(Head("Upkeep", "Looking after the program, and everything it keeps for you.")); var c = new StackPanel(); Action rule = () => c.Children.Add(Ui.Rule(15, 15));
        // ---- the version ----
        string v = Gate.Version.TrimStart('v'), about = "";
        about = ready != "" ? ready + " is ready. It’s tried out first, and if it doesn’t start, this one comes back by itself." : asks ? "This is the newest one, as far as it knows." : "";
        c.Children.Add(Row("Version " + v, about,
            ready != "" ? Idle(Ui.Ghost("Update to " + ready, () => Job.Go("update", "Downloading it", () => Release.Go(E, true), Release.Gone), 16)) : Idle(Ui.Ghost("Look for a new one", () => Job.Go("update", "Asking GitHub", Release.Ask), 16))
            )); var how = Job.Last("update"); if (ready == "" || Job.Name == "update" || how != null && !how.B("ok")) Went(c, "update"); if (ready != "") c.Children.Add(Ui.M(Ui.Link("See what’s new", () => Win.Open(Release.Notes), 15.5), -4, 9)); rule();
        c.Children.Add(Row("Look for new versions", "Once a day, the Gate asks GitHub whether there’s a new version. If there is, Options has a dot until you’ve looked in here. Nothing is downloaded until you press Update.", Ui.Pick(new[] { "On", "Off" }, asks ? 0 : 1, i => { Release.Off = i == 1; sawAt = DateTime.MinValue; Again(); }))); rule();
        // ---- back-ups ----
        c.Children.Add(Row("Back-ups", "The Gate makes one every day, and keeps the last two weeks. Your keys aren’t in them.", Idle(Ui.Ghost("Back up now", BackUp, 16)))); Went(c, "back-up"); rule();
        bool can = S.B("canPut"); c.Children.Add(Row("Put a back-up back", can ? "For when something was lost or damaged." : "To put one back, " + Press.First(S) + ". A break doesn’t count.", Ui.Ghost(listOpen ? "Hide the list" : "Show the list", () => { listOpen = !listOpen; chosen = null; chosenFile = ""; Again(); }, 16))); Went(c, "put back"); Went(c, "back");
        if (listOpen) {
            if (saw.Count == 0) c.Children.Add(Ui.M(Ui.Tx("There aren’t any yet. The first one is made tonight, or when you press Back up now.", 15.5, "dim"), 0, 10));
            foreach (var x in saw) { var y = x; var off = can ? Idle(Ui.Link("Put this one back", () => { chosen = y; chosenFile = ""; Again(); }, 15.5)) : null; if (off != null) { off.VerticalAlignment = VerticalAlignment.Center; System.Windows.Automation.AutomationProperties.SetName(off, "Put back " + x.Name); } c.Children.Add(Ui.M(Ui.Cols("* auto", Ui.Mixed(16, x.Name, "tx", "   " + (x.Kind == "hand" ? "made by hand, " : x.Kind == "before" ? "made before putting one back, " : "") + Vault.Kb(x.Size), "dim"), off), 0, 7, 0, 7)); if (chosen != null && chosen.File == x.File) Sure(c, x.File, x.Name); }
            if (can) { c.Children.Add(Ui.M(Ui.Cols("* auto", Ui.Tx("From another computer, or anywhere else", 16), Idle(Ui.Link("From a file", FromFile, 15.5))), 0, 7, 0, 0)); if (chosenFile != "") Sure(c, chosenFile, Path.GetFileName(chosenFile)); }
        }
        p.Children.Add(Ui.Card(c, 24, 16)); c = new StackPanel();
        // ---- the way out ----
        if (!Never) { c.Children.Add(Row("In an emergency", "If something urgent comes up, or the Gate has gone wrong, this turns it off.", Ui.Ghost("Show me how", WayOut, 16))); c.Children.Add(Ui.Rule(15, 15)); }
        // ---- repairs ----
        c.Children.Add(Row("Check and repair", "Looks over the program, its shortcut, your data, and whether it starts with Windows, and fixes what it can.", Idle(Ui.Ghost("Check and repair", () => { found = null; Job.Go("repair", "Looking", () => { found = Home.Repair(); return ""; }); }, 16)))); Went(c, "repair");
        if (found != null) foreach (var x in found) { int i = x.IndexOf('|'); string k = x.Substring(0, i); c.Children.Add(Ui.M(Ui.Cols("auto *", Ui.Mark(k == "bad" ? "bad" : "yes", k == "bad" ? "!" : ""), Ui.M(Ui.Tx(x.Substring(i + 1), 15.5, k == "ok" ? "dim" : "tx"), 14, 3)), 0, 9)); }
        c.Children.Add(Ui.M(Ui.Link("Open the log", () => { try { Process.Start("notepad.exe", "\"" + Gate.D("gate-log.txt") + "\""); } catch { } }, 15.5), -4, 9)); c.Children.Add(Ui.Rule(15, 15));
        // ---- another computer ----
        c.Children.Add(Row("Move to another computer", "Saves one file with everything the Gate has, and your reading history from Hoshi Reader and Game Sentence Miner. Your keys aren’t in it.", Idle(Ui.Ghost("Save the file", SaveFile, 16)))); Went(c, "move"); c.Children.Add(Ui.Rule(15, 15));
        // ---- removing it ----
        var pe = Pend("remove"); c.Children.Add(Row("Remove the Gate",
            "Takes it off this computer. You decide what happens to your data.",
            leave ? null : Idle(Ui.Ghost("Remove the Gate", () => { leave = true; Again(); }, 16))));
        if (leave && pe == null) {
            bool del = keepData == 1; c.Children.Add(Ui.M(Ui.Pick(new[] { "Keep my data", "Delete my data" }, keepData, i => { keepData = i; Again(); }), 0, 12)); c.Children.Add(Ui.M(Ui.Tx(!del ? "It stays in " + Gate.Root + ", and it’s all there if you ever set the Gate up again." : "Your settings, notes, reports, achievements, back-ups, and keys go to the Recycle Bin."
                , 15.5, "dim"), 0, 10)); var ask = new StackPanel(); c.Children.Add(ask); Action no = () => { leave = false; Again(); };
            Ui.Ask("Remove the Gate from this computer now?", "Remove it", () => { leave = false; App.Leave(del); }, ask, no);
        }
        p.Children.Add(Ui.M(Ui.Card(c, 24, 16), 0, 16)); return p;
    }
    // The README's "Getting out in an emergency", word for word, whichever of the two ways fits. When one changes, so does the other.
    void WayOut() {
        var c = Ui.V(Ui.Tx("Getting out in an emergency", 25, "tx", true), Ui.M(Ui.Tx("Something urgent came up, or the Gate has gone wrong. You’re not trapped forever.", 17), 0, 10, 0, 6)); int n = 0; Action<object[]> step = x => c.Children.Add(Ui.M(Ui.Cols("30 *", Ui.Tx(++n + ".", 17, "acc", true), Ui.Mixed(17, x)), 0, 8)); Action<object[]> also = x => c.Children.Add(Ui.M(Ui.Mixed(16, x), 0, 14)); bool boot = Home.Boot;
        if (boot) {
            step(new object[] { "Open ", "tx", "Task Scheduler", "tx!", " (press the Windows key, and type its name).", "tx" });
            step(new object[] { "Click ", "tx", "Task Scheduler Library", "tx!", " on the left, find ", "tx", "Reading Gate", "tx!", ", right-click it, and choose ", "tx", "Disable", "tx!", ".", "tx" });
            step(new object[] { "Right-click it again, and choose ", "tx", "End", "tx!", ".", "tx" });
            also(new object[] { "Within 2 minutes, everything’s open. To bring it back, choose ", "dim", "Enable", "tx!", " in the same place, and then ", "dim", "Run", "tx!", ".", "dim" });
        } else {
            step(new object[] { "Open ", "tx", "Task Manager", "tx!", " (press Ctrl, Shift, and Esc together).", "tx" });
            step(new object[] { "Find ", "tx", "Reading Gate", "tx!", ", right-click it, and choose ", "tx", "End task", "tx!", ".", "tx" });
            also(new object[] { "Within 2 minutes, everything’s open. It’s still locked if you open it again before you’ve gone to bed.", "dim" });
        }
        also(new object[] { "To remove it for good,", "tx!", " go to Options > Upkeep > Remove the Gate. It goes right away, and it asks whether to keep your data.", "dim" });
        var go = Ui.Solid(boot ? "Open Task Scheduler" : "Open Task Manager", () => Win.Open(boot ? "taskschd.msc" : "taskmgr.exe"), 17); W.Panel(Ui.Rows("* auto", Ui.More(Ui.Scroll(c)), Ui.M(Ui.Cols("* auto 10 auto", null, go, null, Ui.Ghost("Close", W.Shut, 17)), 0, 22)), 760, null, true);
    }
    public static void BackUp() { Job.Go("back-up", "Making it", () => { string f = Vault.Make("hand"); return "Backed up at " + Dt.Time(DateTime.Now) + " (" + Vault.Kb(new FileInfo(f).Length) + ")."; }); }
    void Sure(StackPanel c, string file, string name) { var ask = new StackPanel(); c.Children.Add(ask); Ui.Ask("Put back " + name + "? The Gate goes back to how it was then, and restarts. What’s here now is backed up first, so you can undo it.", "Put it back", () => { chosen = null; chosenFile = ""; Job.Go("put back", "Looking at the back-up", () => Vault.PutBack(file, E), () => App.Again("putting back a back-up")); }, ask, () => { chosen = null; chosenFile = ""; Again(); }); }
    void FromFile() { var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose a back-up, or the file from another computer", Filter = "Back-ups|*.zip" }; if (d.ShowDialog(W) != true) return; chosen = null; chosenFile = d.FileName; Again(); }
    void SaveFile() { var d = new Microsoft.Win32.SaveFileDialog { Title = "Save the file for the other computer", Filter = "Zip file|*.zip", FileName = "Reading Gate, " + Dt.Short(DateTime.Now) + ".zip", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) }; if (d.ShowDialog(W) != true) return; string to = d.FileName; Job.Go("move", "Getting ready", () => Vault.Pack(to, E)); }
}
