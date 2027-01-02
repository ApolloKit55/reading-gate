// Reading Gate: small shared pieces. JSON, dates, words, files, and the log.
// Everything here compiles with the C# compiler that ships with Windows (C# 5), so nothing has to be installed.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

// A JSON object. Keys keep their order. The short getters never throw: a missing or odd value reads as empty.
public class Jo : Dictionary<string, object> {
    public object G(string k) { object v; return TryGetValue(k, out v) ? v : null; }
    public string S(string k) { return J.Str(G(k)); }
    public double N(string k) { return J.Num(G(k)); }
    public int I(string k) { return (int)Math.Round(J.Num(G(k))); }
    public bool B(string k) { var v = G(k); return v is bool ? (bool)v : v is string ? (string)v != "" && (string)v != "false" : v != null && J.Num(v) != 0; }
    public bool Has(string k) { return G(k) != null; }
    public Jo O(string k) { return G(k) as Jo; }
    public List<object> A(string k) { var v = G(k); var l = v as List<object>; if (l != null) return l; l = new List<object>(); if (v != null) l.Add(v); return l; }
    public IEnumerable<Jo> Os(string k) { foreach (var x in A(k)) { var o = x as Jo; if (o != null) yield return o; } }
    public DateTime? T(string k) { return Dt.Parse(S(k)); }
    public Jo Set(string k, object v) { this[k] = v; return this; }
}
public static class J {
    public static string Str(object v) {
        if (v == null) return "";
        if (v is string) return (string)v;
        if (v is bool) return (bool)v ? "true" : "false";
        if (v is double) return ((double)v).ToString("R", CultureInfo.InvariantCulture);
        return Convert.ToString(v, CultureInfo.InvariantCulture);
    }
    public static double Num(object v) {
        if (v == null) return 0;
        if (v is double) return (double)v;
        if (v is int) return (int)v;
        if (v is long) return (long)v;
        if (v is bool) return (bool)v ? 1 : 0;
        double d; return double.TryParse(Str(v), NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : 0;
    }
    public static object Parse(string s) { int i = 0; if (s.Length > 0 && s[0] == '\uFEFF') i = 1; var v = Val(s, ref i); Ws(s, ref i); if (i < s.Length) throw new FormatException("extra text after the JSON at " + i); return v; }
    public static Jo Obj(string s) { var o = Parse(s) as Jo; if (o == null) throw new FormatException("not a JSON object"); return o; }
    static void Ws(string s, ref int i) { while (i < s.Length && (s[i] == ' ' || s[i] == '\n' || s[i] == '\r' || s[i] == '\t')) i++; }
    static object Val(string s, ref int i) {
        Ws(s, ref i); if (i >= s.Length) throw new FormatException("the JSON ends early");
        char c = s[i];
        if (c == '{') {
            var o = new Jo(); i++; Ws(s, ref i); if (i < s.Length && s[i] == '}') { i++; return o; }
            while (true) {
                Ws(s, ref i); string k = Text(s, ref i); Ws(s, ref i); if (i >= s.Length || s[i] != ':') throw new FormatException("a colon is missing at " + i); i++;
                o[k] = Val(s, ref i); Ws(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == '}') { i++; return o; }
                throw new FormatException("the object breaks off at " + i);
            }
        }
        if (c == '[') {
            var l = new List<object>(); i++; Ws(s, ref i); if (i < s.Length && s[i] == ']') { i++; return l; }
            while (true) {
                l.Add(Val(s, ref i)); Ws(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == ']') { i++; return l; }
                throw new FormatException("the list breaks off at " + i);
            }
        }
        if (c == '"') return Text(s, ref i);
        if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
        if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
        if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
        int b = i; while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
        double d; if (i == b || !double.TryParse(s.Substring(b, i - b), NumberStyles.Float, CultureInfo.InvariantCulture, out d)) throw new FormatException("unexpected character at " + b);
        return d;
    }
    static string Text(string s, ref int i) {
        if (i >= s.Length || s[i] != '"') throw new FormatException("a quote is missing at " + i);
        i++; int b = i; while (i < s.Length && s[i] != '"' && s[i] != '\\') i++;
        if (i < s.Length && s[i] == '"') return s.Substring(b, i++ - b);
        var sb = new StringBuilder(s, b, i - b, Math.Max(16, i - b + 32));
        while (i < s.Length) {
            char c = s[i++];
            if (c == '"') return sb.ToString();
            if (c != '\\') { sb.Append(c); continue; }
            if (i >= s.Length) break;
            c = s[i++];
            if (c == 'n') sb.Append('\n'); else if (c == 'r') sb.Append('\r'); else if (c == 't') sb.Append('\t'); else if (c == 'b') sb.Append('\b'); else if (c == 'f') sb.Append('\f');
            else if (c == 'u') { sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber)); i += 4; }
            else sb.Append(c);
        }
        throw new FormatException("the text breaks off");
    }
    public static string Write(object v, bool pretty = true) { var sb = new StringBuilder(); W(sb, v, pretty ? 0 : -1); return sb.ToString(); }
    static void Nl(StringBuilder sb, int ind) { if (ind >= 0) { sb.Append("\r\n"); sb.Append(' ', ind * 2); } }
    static void W(StringBuilder sb, object v, int ind) {
        if (v == null) { sb.Append("null"); return; }
        if (v is string) { Q(sb, (string)v); return; }
        if (v is bool) { sb.Append((bool)v ? "true" : "false"); return; }
        if (v is double) { double d = (double)v; sb.Append(double.IsNaN(d) || double.IsInfinity(d) ? "0" : d == Math.Floor(d) && Math.Abs(d) < 1e15 ? ((long)d).ToString(CultureInfo.InvariantCulture) : d.ToString("R", CultureInfo.InvariantCulture)); return; }
        if (v is int || v is long) { sb.Append(Convert.ToString(v, CultureInfo.InvariantCulture)); return; }
        if (v is DateTime) { Q(sb, Dt.Iso((DateTime)v)); return; }
        int n = ind >= 0 ? ind + 1 : -1; bool first = true;
        var o = v as Dictionary<string, object>;
        if (o != null) {
            if (o.Count == 0) { sb.Append("{}"); return; }
            sb.Append('{'); foreach (var kv in o) { if (!first) sb.Append(','); first = false; Nl(sb, n); Q(sb, kv.Key); sb.Append(ind >= 0 ? ": " : ":"); W(sb, kv.Value, n); } Nl(sb, ind); sb.Append('}'); return;
        }
        var e = v as System.Collections.IEnumerable;
        if (e != null) { sb.Append('['); foreach (var x in e) { if (!first) sb.Append(','); first = false; Nl(sb, n); W(sb, x, n); } if (!first) Nl(sb, ind); sb.Append(']'); return; }
        Q(sb, v.ToString());
    }
    static void Q(StringBuilder sb, string s) {
        sb.Append('"');
        foreach (char c in s) {
            if (c == '"' || c == '\\') sb.Append('\\').Append(c); else if (c == '\n') sb.Append("\\n"); else if (c == '\r') sb.Append("\\r"); else if (c == '\t') sb.Append("\\t");
            else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c);
        }
        sb.Append('"');
    }
}

// Dates. A "day string" is yyyy-MM-dd: the calendar date, midnight to midnight, which is what every share counts by.
public static class Dt {
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture, En = CultureInfo.GetCultureInfo("en-US");
    static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    public static string Day(DateTime d) { return d.ToString("yyyy-MM-dd", Inv); }
    public static DateTime Of(string s) { return DateTime.ParseExact(s, "yyyy-MM-dd", Inv); }
    public static bool IsDay(string s) { DateTime d; return DateTime.TryParseExact(s ?? "", "yyyy-MM-dd", Inv, DateTimeStyles.None, out d); }
    public static string Add(string s, int n) { return Day(Of(s).AddDays(n)); }
    public static int Between(string a, string b) { return (int)Math.Round((Of(b) - Of(a)).TotalDays); }   // b minus a
    public static string Iso(DateTime d) { return DateTime.SpecifyKind(d, DateTimeKind.Local).ToString("o", Inv); }
    public static object IsoOr(DateTime? d) { return d.HasValue ? (object)Iso(d.Value) : null; }
    public static DateTime? Parse(string s) {
        if (string.IsNullOrEmpty(s)) return null;
        DateTimeOffset o; if (DateTimeOffset.TryParse(s, Inv, DateTimeStyles.AssumeLocal, out o)) return DateTime.SpecifyKind(o.LocalDateTime, DateTimeKind.Unspecified);
        return null;
    }
    public static DateTime FromMs(double ms) { return DateTime.SpecifyKind(Epoch.AddMilliseconds(ms).ToLocalTime(), DateTimeKind.Unspecified); }
    public static double ToMs(DateTime local) { return (DateTime.SpecifyKind(local, DateTimeKind.Local).ToUniversalTime() - Epoch).TotalMilliseconds; }
    public static string UtcIso(DateTime local) { return DateTime.SpecifyKind(local, DateTimeKind.Local).ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", Inv); }
    public static DateTime Wed(DateTime t) { return Last(t, 3); }
    public static DateTime Last(DateTime t, int day) { return t.Date.AddDays(-(((int)t.DayOfWeek - day + 7) % 7)); }   // the latest date on that day of the week, today included (Sunday is 0)
    // For people: "9:05 PM", "Fri, Dec 25", "Dec 25", "Friday".
    public static string Time(DateTime d) { return d.ToString("h:mm tt", En); }
    public static string Head(DateTime d) { return d.ToString("ddd, MMM d", En); }
    public static string Short(DateTime d) { return d.ToString("MMM d", En); }
    public static string Weekday(DateTime d) { return d.ToString("dddd", En); }
    public static string Fmt(DateTime d, string f) { return d.ToString(f, En); }
}

public static class Words {
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    public static string N0(double x) { return Math.Round(x).ToString("N0", Inv); }
    // Minutes as "1h 3m": never a bare total.
    public static string Hm(double m) { int t = (int)Math.Floor(Math.Max(0, m) + 1e-4); return t >= 60 ? (t / 60) + "h" + (t % 60 == 0 ? "" : "\u00a0" + (t % 60) + "m") : t + "m"; }
    public static string HmPlain(double m) { return Hm(m).Replace('\u00a0', ' '); }
    public static string List(IList<string> a) {
        var l = new List<string>(); foreach (var x in a) if (!string.IsNullOrEmpty(x)) l.Add(x);
        if (l.Count == 0) return ""; if (l.Count == 1) return l[0]; if (l.Count == 2) return l[0] + " and " + l[1];
        return string.Join(", ", l.GetRange(0, l.Count - 1).ToArray()) + ", and " + l[l.Count - 1];
    }
    public static string OneLine(string s, int max = 0) { s = Regex.Replace(s ?? "", @"\s*[\r\n]+\s*", " ").Trim(); return max > 0 && s.Length > max ? s.Substring(0, max).Trim() : s; }
    static readonly string[] Ones = { "no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten" };
    public static string Count(double n) { return n >= 0 && n <= 10 && n == Math.Floor(n) ? Ones[(int)n] : N0(n); }
    public static string S(double n, string one, string many) { return N0(n) + " " + (Math.Round(n) == 1 ? one : many); }
    static readonly Regex Platform = new Regex(@"^(Switch|PC|PS4|PS5|PSV|Vita|Steam)\s*-\s*", RegexOptions.IgnoreCase);
    public static string NoPlatform(string t) { return Platform.Replace(t ?? "", ""); }
    // A book folder's name without trailing notes such as a publisher or an author. Volume numbers stay, so volumes don't merge.
    static readonly Regex Tail = new Regex(@"^(.*?\S)\s*[（(【\[]([^（(【\[）)】\]]*)[）)】\]]\s*$"), Vol = new Regex(@"^\s*[0-9０-９上中下前後一二三四五六七八九十]+\s*巻?\s*$");
    public static string CleanTitle(string folder) {
        string t = folder; Match m;
        while ((m = Tail.Match(t)).Success) { if (Vol.IsMatch(m.Groups[2].Value)) break; t = m.Groups[1].Value; }
        t = t.Trim(); return t == "" ? folder.Trim() : t;
    }
    // A title's main part, which is what a name defaults to.
    static readonly Regex Jp = new Regex(@"[\u3040-\u30ff\u3400-\u9fff]"), VolHead = new Regex(@"^([0-9０-９]+|[一二三四五六七八九十]+|[上中下前後]|[IVX]+)(?=[ 　]|$)");
    public static string ShortTitle(string t) {
        string c = NoPlatform(t);
        c = Regex.Replace(c, "【[^】]*】", " "); c = Regex.Replace(c, "^〈[^〉]*〉", ""); c = Regex.Replace(c, @"^\[[^\]]*\]\s*", ""); c = Regex.Replace(c, @"\s*[（(][^（()）]*[)）]\s*$", ""); c = Regex.Replace(c, @"\s+", " ").Trim();
        if (c == "") c = (t ?? "").Trim();
        string s = Regex.Replace(c, @"\s*[~〜～].*$", "").Trim(); if (s != "") c = s;
        if (c.Length > 12) {
            int i = c.IndexOfAny(new[] { ' ', '　' });
            if (i >= 3) {
                string head = c.Substring(0, i), rest = c.Substring(i + 1).Trim();
                if (!Jp.IsMatch(head)) { }                                                       // only Japanese titles split at a space
                else if (Regex.IsMatch(head, "[!！?？]$")) { if (rest.Length >= 3) c = rest; }    // a series label first: the title follows it
                else { var v = VolHead.Match(rest); c = v.Success ? head + " " + v.Value : head; }
            }
        }
        return c;
    }
    public static string NameKey(string t) { return Regex.Replace(NoPlatform(t), @"\s+", "").ToLowerInvariant(); }
    // For search and matching: case, width, spaces, punctuation, and katakana against hiragana all ignored.
    public static string Fold(string t) {
        t = NoPlatform((t ?? "").Normalize(NormalizationForm.FormKC)).ToLowerInvariant(); var sb = new StringBuilder();
        foreach (char ch in t) { char c = ch; if (c >= 'ァ' && c <= 'ヶ') c = (char)(c - 0x60); if (char.IsLetterOrDigit(c)) sb.Append(c); }
        return sb.ToString();
    }
}

// Your data, its files, and the log. Prog is the program's own folder, which is somewhere else (Home.cs).
public static class Gate {
    public static string Root, Data, Reports, Prog, Inbox;
    public static bool Dry;                       // look, but change nothing
    // The number after the point is the batch of changes. The shared copy counts for itself.
    public static string Version = "v1.1.1";
    static readonly object logLock = new object();
    public static void Init(string root) {
        Root = root; Data = Path.Combine(root, "data"); Reports = Path.Combine(root, "Reports"); Prog = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location); Inbox = Path.Combine(Data, "inbox");
        if (!Dry) { Directory.CreateDirectory(Data); Directory.CreateDirectory(Reports); Directory.CreateDirectory(Inbox); }
    }
    public static string D(string f) { return Path.Combine(Data, f); }
    public static List<string> DryLog = new List<string>();
    public static void Log(string msg) {
        string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "  " + msg;
        if (Dry) { DryLog.Add(line); return; }
        lock (logLock) { try { File.AppendAllText(D("gate-log.txt"), line + "\r\n", new UTF8Encoding(false)); } catch { } }
    }
    // For trouble that repeats: the first time, then at most every so often, with how many times it came up in between.
    class Quiet { public string M; public DateTime At; public int N; }
    static readonly Dictionary<string, Quiet> quiet = new Dictionary<string, Quiet>();
    public static void LogOnce(string key, string msg, int everyMin = 30) {
        lock (quiet) {
            Quiet q; var n = DateTime.Now; quiet.TryGetValue(key, out q);
            if (q != null && q.M == msg && (n - q.At).TotalMinutes < everyMin) { q.N++; return; }
            string more = q != null && q.N > 0 ? " (" + (q.M != msg ? "the one before came up " : "") + q.N + " more times since " + q.At.ToString("HH:mm", CultureInfo.InvariantCulture) + ")" : "";
            quiet[key] = new Quiet { M = msg, At = n }; Log(msg + more);
        }
    }
    public static string Read(string path) {
        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var sr = new StreamReader(fs, Encoding.UTF8, true)) return sr.ReadToEnd();
    }
    public static string[] Lines(string path) { try { return File.Exists(path) ? Read(path).Replace("\r", "").Split('\n') : new string[0]; } catch { return new string[0]; } }
    public static Jo ReadJo(string path) { try { return File.Exists(path) ? J.Obj(Read(path)) : null; } catch { return null; } }
    // Files that can't be made again: settings, achievements, notes, and so on. One that can't be read for a moment is tried
    // again, then read from the copy of the save before it (.bak). A broken one is set aside (.broken), never just saved over.
    static readonly HashSet<string> precious = new HashSet<string>(); public static List<string> Kept() { lock (precious) return new List<string>(precious); }
    public static Jo Load(string path) {
        lock (precious) precious.Add(path); string why = "";
        for (int i = 0; i < 6; i++) {
            if (!File.Exists(path)) return null;
            try { return J.Obj(Read(path)); } catch (FormatException e) { why = e.Message; break; } catch (Exception e) { why = e.Message; Thread.Sleep(200); }
        }
        Jo b = null; try { b = J.Obj(Read(path + ".bak")); } catch { }
        Log(Path.GetFileName(path) + " couldn't be read (" + why + ")" + (b != null ? ", so the copy from the save before it is in use" : ", and there's no earlier copy, so it starts over")); if (!Dry) try { File.Copy(path, path + ".broken", true); } catch { }
        return b;
    }
    // Written in one step (a temporary file, then a swap), so nothing ever reads half a file.
    public static bool Write(string path, string text) {
        if (Dry) return true;
        string tmp = path + ".tmp", bak; lock (precious) bak = precious.Contains(path) ? path + ".bak" : null;
        for (int i = 0; i < 3; i++) {
            try {
                File.WriteAllText(tmp, text, new UTF8Encoding(false));
                if (File.Exists(path)) { try { File.Replace(tmp, path, bak); } catch (PlatformNotSupportedException) { if (bak != null) File.Copy(path, bak, true); File.Delete(path); File.Move(tmp, path); } } else File.Move(tmp, path);
                return true;
            } catch { Thread.Sleep(120); }
        }
        LogOnce("write " + path, "couldn't save " + Path.GetFileName(path)); return false;
    }
}
