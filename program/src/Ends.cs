// Reading Gate: where a book ends. An afterword, a page about the author, and the small print aren't part of the story, so a book is as
// long as its main text, and finishing it, its shares, and its dates all go by that. Reading the rest still counts as reading.
//   The book's own table of contents says what each part of the file is. A part that isn't in there goes by its first words, and otherwise
//   it's more of whatever came before it. A bonus story after the afterword is still the story. If nothing's found, it's the whole file.
//   It's looked up once for each book, on a thread of its own, along with where its chapters and scenes end (Stops.cs), and kept in
//   data\book-ends.json.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

public static class Ending {
    public const int Rules = 3; const double Late = 0.85;   // Rules: raise it when what's below changes, and every book is looked at again. Late: nothing before this far in is taken for the end
    static Regex R(string s) { return new Regex(s, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); }
    // All of these look at text with its spaces taken out.
    static readonly Regex
        Name = R(@"^\W*(あとがき|アトガキ|後書|後記|跋文|解説|プロフィール|執筆者|著者紹介|著者略歴|作者紹介|訳者紹介|筆者紹介|作家紹介|参考文献|引用文献|参考資料|初出|奥付|奥附|底本|作品リスト|著作リスト|著作一覧|作品一覧|既刊|新刊|colophon|copyright|afterword|aboutthe|コピーライト|著作権|広告|ファンレター|ご意見|ご感想|お断り|ご注意|注意事項|謝辞|スペシャルサンクス|specialthanks|裏表紙|発行)|(あとがき|アトガキ|後書き|解説|奥付|プロフィール|参考文献|(著者|作者|訳者|作品|シリーズ|書籍|既刊)紹介|著者略歴)\W*$"),
        Plain = R(@"^\W*(第?[0-9０-９ivxlc]+[頁p]?|目次|もくじ|本文|扉|カバー|表紙|cover|挿絵|挿画|口絵|イラスト|illustrations?)\W*[0-9]*$"),   // names that say nothing about what's there, such as a page number
        First = R(@"^\W*(あとがき|アトガキ|後書き|解説|(主要|主な)?(参考|引用)文献|初出|奥付|底本|(著者|作者|訳者)?(紹介|プロフィール|略歴)|執筆者|(この|本)(物語|作品|作|小説|書)は.{0,6}(フィクション|平成|令和|昭和|[0-9０-９二])|本書は|本書の|本作品の全部|(この|本)?電子書籍|ご注意|この本を読んで|ご意見|作品のご感想|発行日|書名|tableofcontents|copyright|©|\(c\))"),
        Note = R(@"^\W*(あとがき|解説)"), Said = R(@"^(本書は|この作品は)"), Bonus = R(@"(書き?下ろし|書下ろし|番外|特典|限定|ショート|ss|おまけ|後日談|後日譚|エピローグ|終章|epilogue|閑話|幕間|掌編|短編|短篇)"), NotBonus = R(@"(あとがき|プロフィール|初出|奥付)"), Pics = R(@"(イラスト|サイン|メッセージ|カバー|漫画|マンガ|コミック|レシピ|ギャラリー)"),
        Born = R(@"(年|県|府|都|道|日|市)(生まれ|出身|生。|生、)"), Writes = R(@"(デビュー|受賞|作家|著書|代表作|小説)"), Print = R(@"(発行|発売|copyright|©|isbn|無断|複製|転載|電子書籍|著者|編集部|株式会社|出版)");

    public class Part { public double At; public int N; public string First = "", Name = "", Raw = ""; }
    // How many characters a book's main text has, out of how many Hoshi counts in all of it. 0 when nothing after it was found, or when this isn't the same text.
    public static double Of(string epub, double whole) { return Look(epub, whole).N("end"); }
    // The same, with where it can be put down along the way: "ends" and "scenes". They're left out when this isn't the same text.
    public static Jo Look(string epub, double whole) {
        double all; string css; var l = Parts(epub, out all, out css); if (whole <= 0 || Math.Abs(all - whole) > Math.Max(60, whole * 0.005)) return new Jo().Set("end", 0); double cut = Cut(l, all * Late), end = cut < 0 ? 0 : Math.Round(whole - (all - cut)); var o = new Jo().Set("end", end); Breaks.Find(l, css, whole / all, end > 0 ? end : whole, o); return o;
    }
    // The first part of the back matter that has none of the story after it.
    static double Cut(List<Part> l, double late) {
        double cut = -1, before = 0, run = 0; foreach (var p in l) {
            string k = Kind(p); if (k == "") continue; bool back = cut >= 0; run = k == "?" ? run + p.N : 0;
            if (k == "?") k = back && (run < 1500 || before < 100) ? "back" : "story"; else if (k == "named") k = back && p.N < 600 ? "back" : "story";   // what follows a page with only a heading on it goes with the heading
            if (k != "back" || p.At < late) { cut = -1; continue; } if (cut < 0) cut = p.At; before = p.N;
        } return cut;
    }
    // back, story (for sure), named (it has a name, and it isn't one of those), "?" (nothing says), or "" (nothing to read in it)
    static string Kind(Part p) {
        string n = p.Name, f = p.First; if (n != "") {
            if ((First.IsMatch(n) && !Bonus.IsMatch(n)) || Said.IsMatch(n)) return "back"; if (Bonus.IsMatch(n) && !NotBonus.IsMatch(n)) return Pics.IsMatch(n) && p.N < 600 ? "" : "story"; return Name.IsMatch(n) ? "back" : p.N > 0 ? "named" : "";
        }
        if (p.N == 0) return ""; if ((First.IsMatch(f) && p.N < 3000) || Note.IsMatch(f)) return "back"; if (p.N < 1200 && Born.IsMatch(f) && Writes.IsMatch(f)) return "back";
        if (p.N < 600) { var had = new HashSet<string>(); foreach (Match m in Print.Matches(f)) had.Add(m.Value.ToLowerInvariant()); if (had.Count >= 2) return "back"; } return "?";
    }

    // ---- the file itself ----
    static readonly Regex Drop = new Regex(@"<(head|rt|rp|script|style)\b.*?</\1\s*>", RegexOptions.Singleline | RegexOptions.IgnoreCase), Tag = new Regex(@"<[^>]+>"), Gap = new Regex(@"[\s\u3000]+");
    static string Text(string x) { return WebUtility.HtmlDecode(Tag.Replace(Drop.Replace(x, ""), "")); } public static int Count(string s) { int n = 0; foreach (char c in s) if (Counts(c)) n++; return n; }
    // What Hoshi counts: kana, kanji, letters, and digits. No readings, marks, or spaces.
    static bool Counts(char c) { return (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '\u3040' && c <= '\u309f') || (c >= '\u30a0' && c <= '\u30ff' && c != '\u30fb') || (c >= '\u3005' && c <= '\u3007') || (c >= '\u3400' && c <= '\u4dbf') || (c >= '\u4e00' && c <= '\u9fff') || (c >= '\uf900' && c <= '\ufaff') || (c >= '\uff10' && c <= '\uff19') || (c >= '\uff21' && c <= '\uff3a') || (c >= '\uff41' && c <= '\uff5a') || (c >= '\uff66' && c <= '\uff9f') || c == '\u25cb' || c == '\u25ef'; }
    static string Attr(string tag, string k) { var m = Regex.Match(tag, @"(?<![\w:-])" + k + @"\s*=\s*([""'])(.*?)\1", RegexOptions.Singleline); return m.Success ? WebUtility.HtmlDecode(m.Groups[2].Value) : ""; }
    static string Dir(string f) { int i = f.LastIndexOf('/'); return i < 0 ? "" : f.Substring(0, i); }
    static string Path0(string dir, string href) { int i = href.IndexOf('#'); if (i >= 0) href = href.Substring(0, i); var l = new List<string>(); foreach (var x in (dir + "/" + Uri.UnescapeDataString(href)).Split('/')) if (x == "..") { if (l.Count > 0) l.RemoveAt(l.Count - 1); } else if (x != "" && x != ".") l.Add(x); return string.Join("/", l.ToArray()); }
    static List<Part> Parts(string epub, out double all, out string css) {
        var o = new List<Part>(); all = 0; var looks = new StringBuilder(); using (var fs = new FileStream(epub, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var z = new ZipArchive(fs, ZipArchiveMode.Read, false, Encoding.UTF8)) {
            var files = new Dictionary<string, ZipArchiveEntry>(); foreach (var e in z.Entries) files[e.FullName] = e; Func<string, string> read = f => { ZipArchiveEntry e; if (!files.TryGetValue(f, out e)) return ""; using (var r = new StreamReader(e.Open(), Encoding.UTF8)) return r.ReadToEnd(); }; foreach (var k in files.Keys) if (k.EndsWith(".css", StringComparison.OrdinalIgnoreCase)) looks.Append(read(k)).Append('\n');
            string opf = Attr(Regex.Match(read("META-INF/container.xml"), @"<(\w+:)?rootfile\b[^>]*>").Value, "full-path"), book = read(opf), at = Dir(opf); var items = new Dictionary<string, string>(); string nav = "", ncx = "";
            foreach (Match m in Regex.Matches(book, @"<(\w+:)?item\b[^>]*>")) { string f = Path0(at, Attr(m.Value, "href")); items[Attr(m.Value, "id")] = f; if (nav == "" && Array.IndexOf(Attr(m.Value, "properties").Split(' '), "nav") >= 0) nav = f; if (ncx == "" && Attr(m.Value, "media-type").Contains("ncx")) ncx = f; }
            // The first name that the table of contents has for each file, apart from the ones that say nothing. The older kind is only asked when the newer one isn't there.
            var names = new Dictionary<string, string>(); Action<string, string, string> name = (from, href, s) => { s = Gap.Replace(s, ""); if (s == "" || Plain.IsMatch(s)) return; string k = href.StartsWith("#") ? from : Path0(Dir(from), href); if (!names.ContainsKey(k)) names[k] = s; };
            if (nav != "") { string t = read(nav); var toc = Regex.Match(t, @"<nav\b[^>]*epub:type\s*=\s*[""']toc[""'].*?</nav>", RegexOptions.Singleline); if (toc.Success) t = toc.Value; foreach (Match m in Regex.Matches(t, @"<a\b([^>]*)>(.*?)</a>", RegexOptions.Singleline)) name(nav, Attr(m.Groups[1].Value, "href"), Text(m.Groups[2].Value)); }
            if (names.Count == 0 && ncx != "") foreach (Match m in Regex.Matches(read(ncx), @"<(?:\w+:)?navLabel>\s*<(?:\w+:)?text>(.*?)</(?:\w+:)?text>\s*</(?:\w+:)?navLabel>\s*<(?:\w+:)?content\b([^>]*)>", RegexOptions.Singleline)) name(ncx, Attr(m.Groups[2].Value, "src"), Text(m.Groups[1].Value));
            foreach (Match m in Regex.Matches(book, @"<(\w+:)?itemref\b[^>]*>")) { string f, n; if (!items.TryGetValue(Attr(m.Value, "idref"), out f)) continue; string raw = Drop.Replace(read(f), ""), t = Text(raw); int c = Count(t); t = Gap.Replace(t.Length > 600 ? t.Substring(0, 600) : t, ""); o.Add(new Part { At = all, N = c, First = t.Length > 160 ? t.Substring(0, 160) : t, Name = names.TryGetValue(f, out n) ? n : "", Raw = raw }); all += c; }
        } css = looks.ToString(); return o;
    }
}

public partial class Engine {
    Jo ends; volatile bool endBusy; readonly HashSet<string> endSkip = new HashSet<string>(); string EndFile { get { return Gate.D("book-ends.json"); } }   // endSkip: no file to look in, or one that couldn't be read. It gets another try the next time the program starts
    Jo EndList { get { if (ends == null) { ends = Gate.ReadJo(EndFile) ?? new Jo(); if (ends.O("books") == null) ends["books"] = new Jo(); } return ends.O("books"); } }
    bool EndKnown(Book b) { var e = EndList.O(b.Folder); return e != null && e.N("whole") == b.Whole && e.I("rules") == Ending.Rules; }   // one that was looked at by older rules still says where the book ends, until it has been looked at again
    double EndOf(Book b) { var e = EndList.O(b.Folder); return e != null && e.N("whole") == b.Whole && e.N("end") > 0 ? e.N("end") : b.Whole; }
    // The books nobody has looked into yet: what's being read first, then what's waiting, and then the rest, a few at a time.
    void LookForEnds() {
        if (endBusy || Gate.Dry || hoshi.Off) return; var l = new List<Book>(); Action<string> add = k => { var b = hoshi.ByKey(k); if (b != null && !b.Archived && b.Whole > 0 && !EndKnown(b) && !endSkip.Contains(b.Folder) && !l.Contains(b)) l.Add(b); };
        foreach (var p in Active()) add(p.Key); if (l.Count == 0) { foreach (var w in WaitList) add(w.Key); foreach (var b in hoshi.Books.Values) add(b.Key); } if (l.Count == 0) return; if (l.Count > 8) l = l.GetRange(0, 8);
        var jobs = new List<Jo>(); foreach (var b in l) { string f = b.Epub != "" && File.Exists(b.Epub) ? b.Epub : ""; if (f == "") try { f = FromLibrary(b.Name, b.Folder); } catch { } if (f == "") endSkip.Add(b.Folder); else jobs.Add(new Jo().Set("folder", b.Folder).Set("whole", b.Whole).Set("file", f)); } if (jobs.Count == 0) return;
        endBusy = true; ThreadPool.QueueUserWorkItem(_ => { foreach (var j in jobs) try { var r = Ending.Look(j.S("file"), j.N("whole")); foreach (var kv in r) j[kv.Key] = kv.Value; } catch (Exception e) { Gate.LogOnce("end " + j.S("folder"), "where " + j.S("folder") + " ends couldn't be looked up: " + e.Message, 1440); } queue.Enqueue(new Jo().Set("cmd", "_ends").Set("books", new List<object>(jobs.ToArray()))); endBusy = false; bell.Set(); });
    }
    void EndAnswer(Jo c) {
        int n = 0, found = 0; foreach (var j in c.Os("books")) { string k = j.S("folder"); if (!j.Has("end")) { endSkip.Add(k); continue; } EndList[k] = new Jo().Set("whole", j.N("whole")).Set("end", j.N("end")).Set("rules", Ending.Rules).Set("ends", j.A("ends")).Set("scenes", j.A("scenes")); n++; if (j.N("end") > 0) found++; Book b; if (hoshi.Books.TryGetValue(k, out b)) b.Total = EndOf(b); }
        if (n == 0) return; foreach (var k in new List<string>(EndList.Keys)) if (!hoshi.Books.ContainsKey(k)) EndList.Remove(k); Gate.Write(EndFile, J.Write(ends)); choicesAt = DateTime.MinValue; Gate.Log("book ends: looked in " + Words.S(n, "book", "books") + ", and " + found + " " + (found == 1 ? "has" : "have") + " something after the main text");
    }
    // A title's length follows its book's. That isn't a change to its goal, so it never waits, and today never asks for more because of it.
    void Lengths() {
        foreach (var p in Active()) {
            var b = p.IsBook ? hoshi.ByKey(p.Key) : null; if (b == null || !EndKnown(b) || Math.Abs(b.Total - p.Total) < 1) continue; double was = p.Total, from = p.FromPos ?? 0; p.Total = b.Total; projDirty = true;
            if (was > from && p.Total > from) p.Base *= (p.Total - from) / (was - from); foreach (var x in p.Pend) if (x.Total == was) x.Total = p.Total;
            if (p.Mode == "date" && p.Snap != null && p.Snap.Day == calToday) { double due = p.Snap.Due; TakeSnap(p, calToday, p.Snap.Start, p.Snap.Pace, true); if (p.Snap.Due > due) { p.Snap.Due = due; p.Snap.Stop = 0; } }
            Gate.Log("project " + p.Name + ": its main text is " + Words.N0(p.Total) + " characters long (it was counted as " + Words.N0(was) + ")" + (p.Mode == "date" && p.Snap != null ? "; " + Words.N0(p.Snap.Due) + " due today" : ""));
        }
        foreach (var w in WaitList) { var b = w.Src == "hoshi" ? hoshi.ByKey(w.Key) : null; if (b == null || !EndKnown(b) || Math.Abs(b.Total - w.Total) < 1) continue; w.Total = b.Total; projDirty = true; }
    }
    // Read to the end. Finishing by itself takes the last line, and "I finished it" is there a little before that.
    static bool Ended(Project p, Book b) { return p.Total > 0 && p.Pos >= (b.Total < b.Whole ? p.Total - Book.Slack : p.Total * 0.99); }
    // The day a title was finished: the sitting that got to its end, however long ago that was, and whatever was read after it.
    DateTime LastDay(Project p) {
        DateTime? d = null; var b = hoshi.ByKey(p.Key); if (b != null) { double at = b.Pos; foreach (var r in b.Rows) { if (d == null) d = r.End; at -= r.Chars; if (at < b.Total - Book.Slack) { d = r.End; break; } } } else d = LastRead(p.Key); return d == null || d > now ? now : d.Value;
    }
}
