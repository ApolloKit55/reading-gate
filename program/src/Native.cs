// Reading Gate: the Windows calls. Cold Turkey on a hidden desktop, idle time, and read-only SQLite.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public static class HiddenRun {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct STARTUPINFO {
        public int cb; public string lpReserved, lpDesktop, lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
    }
    [StructLayout(LayoutKind.Sequential)] struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateDesktop(string name, IntPtr dev, IntPtr mode, uint flags, uint access, IntPtr sa);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcess(string app, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string cwd, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr h, uint code);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    static IntPtr desk = IntPtr.Zero;   // kept open for as long as the gate runs
    // Cold Turkey's command-line tool fakes an Enter key press after every command. On an invisible
    // desktop it can't reach whatever you're typing in.
    // One at a time: it shares its settings with its own window, and two commands at once can trip over each other.
    static readonly object turn = new object();
    static void Desk() {
        if (desk != IntPtr.Zero) return; desk = CreateDesktop("ReadingGateHidden", IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero);
        if (desk == IntPtr.Zero) throw new Exception("could not create the hidden desktop (" + Marshal.GetLastWin32Error() + ")");
    }
    public static void Run(string exe, string args, uint timeoutMs) { lock (turn) Go(exe, args, timeoutMs); }
    // The same, but it hands back what the command says. Late: it never finished, so it was stopped.
    public static byte[] Ask(string exe, string args, uint timeoutMs, out bool late) {
        lock (turn) {
            Desk(); using (var pipe = new System.IO.Pipes.AnonymousPipeServerStream(System.IO.Pipes.PipeDirection.In, System.IO.HandleInheritability.Inheritable)) {
                IntPtr w = pipe.ClientSafePipeHandle.DangerousGetHandle(); var si = new STARTUPINFO(); si.cb = Marshal.SizeOf(typeof(STARTUPINFO)); si.lpDesktop = "ReadingGateHidden"; si.dwFlags = 0x100; si.hStdOutput = w; si.hStdError = w; PROCESS_INFORMATION pi;
                if (!CreateProcess(null, new StringBuilder("\"" + exe + "\" " + args), IntPtr.Zero, IntPtr.Zero, true, 0x08000000 /* no console window */, IntPtr.Zero, null, ref si, out pi)) throw new Exception("could not start Cold Turkey (" + Marshal.GetLastWin32Error() + ")");
                pipe.DisposeLocalCopyOfClientHandle(); var got = new List<byte>(); var th = new System.Threading.Thread(() => { try { var b = new byte[4096]; int n; while ((n = pipe.Read(b, 0, b.Length)) > 0) lock (got) for (int i = 0; i < n && got.Count < 1000000; i++) got.Add(b[i]); } catch { } }) { IsBackground = true }; th.Start();
                late = WaitForSingleObject(pi.hProcess, timeoutMs) != 0; if (late) TerminateProcess(pi.hProcess, 1); CloseHandle(pi.hThread); CloseHandle(pi.hProcess); th.Join(1000); lock (got) return got.ToArray();
            }
        }
    }
    static void Go(string exe, string args, uint timeoutMs) {
        Desk(); var si = new STARTUPINFO(); si.cb = Marshal.SizeOf(typeof(STARTUPINFO)); si.lpDesktop = "ReadingGateHidden";
        PROCESS_INFORMATION pi;
        if (!CreateProcess(null, new StringBuilder("\"" + exe + "\" " + args), IntPtr.Zero, IntPtr.Zero, false, 0x8 /* detached */, IntPtr.Zero, null, ref si, out pi))
            throw new Exception("could not start Cold Turkey (" + Marshal.GetLastWin32Error() + ")");
        if (WaitForSingleObject(pi.hProcess, timeoutMs) != 0) TerminateProcess(pi.hProcess, 1);
        CloseHandle(pi.hThread); CloseHandle(pi.hProcess);
    }
}

// Windows' own protection (DPAPI): what's shut here can only be opened by the same person on the same computer.
public static class Sealed {
    [StructLayout(LayoutKind.Sequential)] struct BLOB { public int cb; public IntPtr pb; }
    [DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CryptProtectData(ref BLOB i, string d, IntPtr e, IntPtr r, IntPtr p, int flags, out BLOB o);
    [DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CryptUnprotectData(ref BLOB i, IntPtr d, IntPtr e, IntPtr r, IntPtr p, int flags, out BLOB o);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
    static byte[] Do(byte[] b, bool shut) {
        var i = new BLOB { cb = b.Length, pb = Marshal.AllocHGlobal(Math.Max(1, b.Length)) }; BLOB o; try {
            Marshal.Copy(b, 0, i.pb, b.Length); if (!(shut ? CryptProtectData(ref i, "Reading Gate", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out o) : CryptUnprotectData(ref i, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out o))) throw new Exception("Windows couldn’t " + (shut ? "encrypt" : "decrypt") + " it (" + Marshal.GetLastWin32Error() + ")");
            var r = new byte[o.cb]; Marshal.Copy(o.pb, r, 0, o.cb); LocalFree(o.pb); return r;
        } finally { Marshal.FreeHGlobal(i.pb); }
    }
    public static byte[] Shut(byte[] b) { return Do(b, true); } public static byte[] Open(byte[] b) { return Do(b, false); }
}

public static class Idle {
    [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize, dwTime; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO p);
    [DllImport("kernel32.dll")] static extern bool QueryUnbiasedInterruptTime(out ulong t);
    public static double Seconds() {
        try { var l = new LASTINPUTINFO(); l.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO)); if (!GetLastInputInfo(ref l)) return -1; return unchecked((uint)Environment.TickCount - l.dwTime) / 1000.0; } catch { return -1; }
    }
    // Seconds the computer has been awake since it started: tells sleep from a stall.
    public static double Awake() { try { ulong t; QueryUnbiasedInterruptTime(out t); return t / 1e7; } catch { return 0; } }
}

// Windows' own SQLite, read-only. One connection per batch of questions, closed straight after.
public sealed class Sqlite : IDisposable {
    const string Dll = "winsqlite3.dll";
    [DllImport(Dll)] static extern int sqlite3_open_v2(byte[] f, out IntPtr db, int flags, IntPtr vfs);
    [DllImport(Dll)] static extern int sqlite3_busy_timeout(IntPtr db, int ms);
    [DllImport(Dll, CharSet = CharSet.Unicode)] static extern int sqlite3_prepare16_v2(IntPtr db, string sql, int n, out IntPtr st, IntPtr tail);
    [DllImport(Dll)] static extern int sqlite3_bind_double(IntPtr st, int i, double v);
    [DllImport(Dll, CharSet = CharSet.Unicode)] static extern int sqlite3_bind_text16(IntPtr st, int i, string v, int n, IntPtr destructor);
    [DllImport(Dll)] static extern int sqlite3_step(IntPtr st);
    [DllImport(Dll)] static extern int sqlite3_column_count(IntPtr st);
    [DllImport(Dll)] static extern double sqlite3_column_double(IntPtr st, int i);
    [DllImport(Dll)] static extern IntPtr sqlite3_column_text16(IntPtr st, int i);
    [DllImport(Dll)] static extern int sqlite3_finalize(IntPtr st);
    [DllImport(Dll)] static extern int sqlite3_close_v2(IntPtr db);
    IntPtr db;
    public Sqlite(string path) {
        if (sqlite3_open_v2(Encoding.UTF8.GetBytes(path + "\0"), out db, 1, IntPtr.Zero) != 0) { sqlite3_close_v2(db); db = IntPtr.Zero; throw new Exception("can't open gsm.db"); }
        sqlite3_busy_timeout(db, 5000);
    }
    public class Row { internal IntPtr St; public double N(int i) { return sqlite3_column_double(St, i); } public string S(int i) { var p = sqlite3_column_text16(St, i); return p == IntPtr.Zero ? "" : Marshal.PtrToStringUni(p); } }
    // Runs a query and hands over each row. Returns false if the query can't run at all (a missing table, say).
    public bool Each(string sql, Action<Row> row, params object[] args) {
        IntPtr st; if (sqlite3_prepare16_v2(db, sql, -1, out st, IntPtr.Zero) != 0) return false;
        try {
            for (int i = 0; i < args.Length; i++) { if (args[i] is string) sqlite3_bind_text16(st, i + 1, (string)args[i], -1, new IntPtr(-1)); else sqlite3_bind_double(st, i + 1, J.Num(args[i])); }
            var r = new Row { St = st }; int rc;
            while ((rc = sqlite3_step(st)) == 100) row(r);
            if (rc != 101) throw new Exception("gsm.db was busy (code " + rc + ")");
            return true;
        } finally { sqlite3_finalize(st); }
    }
    public void Dispose() { if (db != IntPtr.Zero) { sqlite3_close_v2(db); db = IntPtr.Zero; } }
}
