// Reading Gate: days that end where a reader would stop anyway. In a book, the day's reading isn't a number of minutes but a way through it:
// to the end of a chapter or a scene, whichever is closest to where the amount would have ended, up to 10m sooner or later. The place is
// picked before any of it is read, and it doesn't move, so the day is as long as it says from the start. Nothing on screen says where it is.
//   Breaks finds the places, when Ends.cs looks into a book. A Leg is one book's way to its stop. Along keeps up with it, and DayGot adds up the day.
//   Whatever has no stops goes by time, like it always has: games, tasting, a loose read, a book that can't be looked into, and a long stretch
//   with no break in it.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

// Where the breaks are. A new file inside the book starts on a new page, so what came before it has ended. Inside of one, it's a heading, a line
// with nothing but a mark or a number on it, a rule, a small picture that keeps coming back, a blank line, or a paragraph set apart by its
// style. The last two only count when they're rare, because some books have them between any two paragraphs. A line that's only silence,
// or an arrow, isn't a mark: someone is saying nothing, or a message goes on.
public static class Breaks {
    const double Near = 150, Apart = 6000; const int Little = 400;   // Near: closer than this to the one before, or to either end of its file, it isn't a break of its own. Apart: with a big space at least this often, the small ones are only pauses. Little: a file shorter than this is a title page
    class Hit { public double At, Size; public char Kind; public string Pic; }   // Kind: h a heading, l a line with a mark, i a line with only a picture (Pic), g a gap of so many blank lines, s space above it, in letters
    static readonly Regex Tag = new Regex(@"<(/?)(?:\w+:)?(\w*)([^>]*)>"), Gap = new Regex(@"[\s\u3000]+"), Src = new Regex(@"(?:src|href)\s*=\s*[""']([^""']+)"), Rule = new Regex(@"([^{}]+)\{([^{}]*)\}"), Cls = new Regex(@"\.([\w-]+)\s*$"),
        Mark = new Regex(@"^(?=.*[^・･…‥.．])[〇＊*✽✻❋◆◇●○◎◯■□▼▽▲△★☆†‡§※♦♢♠♣♥♡❖✿❀~～〜＝=#＃+＋×✕\u2042\u2234\u2235\u222b\u2600-\u26ff\u2701-\u275a\u2761-\u2767\u2794\u25a0-\u25ff・･…‥.．]{1,16}$|^[・･]{1,3}$|^[─―—‐\-]{3,12}$"), Number = new Regex(@"^(?:[◆◇■□●○＊*★☆※#＃]{0,3}[0-9０-９一二三四五六七八九十]{1,3}|[（(〈《【［\[＜<\-－―─]{0,2}[0-9０-９一二三四五六七八九十\u2160-\u217f\u2460-\u2473]{1,3}[）)〉》】］\]＞>.．\-－―─]{0,2})$"), Block = new Regex(@"^(p|h[1-6]|div|li|blockquote|section|article|table|tr|td|dt|dd|body|hr)$");
    static double Em(string style, string side) {
        var m = Regex.Match(style, @"margin-" + side + @"\s*:\s*([\d.]+)(r?em|px)"); string v = "", u = "";
        if (m.Success) { v = m.Groups[1].Value; u = m.Groups[2].Value; } else { m = Regex.Match(style, @"(?<![\w-])margin\s*:\s*([^;]+)"); if (!m.Success) return 0; var a = m.Groups[1].Value.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); if (a.Length == 0) return 0; int at = side == "right" ? 1 : side == "bottom" ? 2 : side == "left" ? 3 : 0; if (at >= a.Length) at = at == 2 || a.Length == 1 ? 0 : 1; string x = a[at]; m = Regex.Match(x, @"^([\d.]+)(r?em|px)$"); if (!m.Success) return 0; v = m.Groups[1].Value; u = m.Groups[2].Value; }
        double n; return double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out n) ? u == "px" ? n / 16 : n : 0;
    }
    // Walks through one file, a paragraph at a time.
    class Walk {
        public double At; public int Paras; public readonly List<Hit> Hits; readonly Dictionary<string, double> css, under; readonly string side, far; readonly StringBuilder sb = new StringBuilder(); bool seen, text, pic, head; int blanks, lines; double space, below; string lone;
        public Walk(Ending.Part p, Dictionary<string, double> styles, Dictionary<string, double> after, string up, List<Hit> hits) {
            At = p.At; Hits = hits; css = styles; under = after; side = up; far = up == "right" ? "left" : "bottom"; int i = 0;
            foreach (Match m in Tag.Matches(p.Raw)) {
                sb.Append(p.Raw, i, m.Index - i); i = m.Index + m.Length; string n = m.Groups[2].Value.ToLowerInvariant(), a = m.Groups[3].Value; bool shut = m.Groups[1].Value != "";
                if (n == "img" || n == "image" || n == "svg") { pic = true; var f = Src.Match(a); if (f.Success && lone == null) lone = f.Groups[1].Value.Substring(f.Groups[1].Value.LastIndexOf('/') + 1); } else if (n == "br") { if (sb.ToString().Trim() != "") Flush(); else lines++; }
                else if (Block.IsMatch(n)) {
                    Flush(); if (n == "hr") { if (seen) Hits.Add(new Hit { At = At, Kind = 'l' }); continue; } bool empty = !shut && a.TrimEnd().EndsWith("/");
                    if (!shut) { space = Math.Max(space, Set(a, css, side)); if (n == "p") below = Set(a, under, far); if (n == "p" || n[0] == 'h') { text = pic = false; blanks += lines; lines = 0; } if (n[0] == 'h') head = true; } else if (n[0] == 'h') head = false;
                    if ((shut || empty) && n == "p") { if (!text && !pic) blanks += Math.Max(1, lines); lines = 0; if (shut) { space = Math.Max(space, below); below = 0; } }
                }
            } sb.Append(p.Raw, i, p.Raw.Length - i); Flush();
        }
        double Set(string a, Dictionary<string, double> css, string side) {
            double v = 0, w; var m = Regex.Match(a, @"class\s*=\s*[""']([^""']*)"); if (m.Success) foreach (var c in m.Groups[1].Value.Split(' ')) if (css.TryGetValue(c, out w)) v = Math.Max(v, w); m = Regex.Match(a, @"style\s*=\s*[""']([^""']*)"); return m.Success ? Math.Max(v, Em(m.Groups[1].Value, side)) : v;
        }
        void Flush() {
            string s = Gap.Replace(WebUtility.HtmlDecode(sb.ToString()), ""); sb.Length = 0; if (s == "") { if (lone != null && seen) Hits.Add(new Hit { At = At, Kind = 'i', Pic = lone }); lone = null; return; } lone = null; bool mark = Mark.IsMatch(s); text = true; Paras++;
            if (seen) {
                if (head) Hits.Add(new Hit { At = At, Kind = 'h' }); else if (mark || Number.IsMatch(s)) Hits.Add(new Hit { At = At, Kind = 'l' });
                else { if (blanks + lines > 0) Hits.Add(new Hit { At = At, Kind = 'g', Size = blanks + lines }); if (space >= 0.9) Hits.Add(new Hit { At = At, Kind = 's', Size = space }); }
            }
            At += Ending.Count(s); if (!mark) seen = true; blanks = lines = 0; space = 0; head = false;
        }
    }
    // Puts "ends" (chapters) and "scenes" in o, by Hoshi's count. per: Hoshi's characters for each one counted here, and end: where the main text ends.
    public static void Find(List<Ending.Part> parts, string style, double per, double end, Jo o) {
        bool tall = style.Contains("vertical-rl"); var up = new Dictionary<string, double>(); var flat = new Dictionary<string, double>(); var left = new Dictionary<string, double>(); var foot = new Dictionary<string, double>();   // in a book set from top to bottom, the space before a paragraph is on its right
        foreach (Match m in Rule.Matches(style)) foreach (var sel in m.Groups[1].Value.Split(',')) { var c = Cls.Match(sel); if (!c.Success) continue; string k = c.Groups[1].Value; double v; if (!sel.Contains("hltr") && (v = Em(m.Groups[2].Value, "right")) > 0) up[k] = v; if (!sel.Contains("hltr") && (v = Em(m.Groups[2].Value, "left")) > 0) left[k] = v; if (!sel.Contains("vrtl") && (v = Em(m.Groups[2].Value, "top")) > 0) flat[k] = v; if (!sel.Contains("vrtl") && (v = Em(m.Groups[2].Value, "bottom")) > 0) foot[k] = v; }
        var hits = new List<Hit>(); var ends = new List<double>(); var scenes = new List<double>(); double paras = 0; var span = new List<double[]>();
        foreach (var p in parts) { if (p.N == 0) continue; bool down = tall && !Regex.IsMatch(p.Raw, @"class\s*=\s*[""'][^""']*\bhltr\b"); var w = new Walk(p, down ? up : flat, down ? left : foot, down ? "right" : "top", hits); paras += w.Paras; if (p.N >= Little) { ends.Add(p.At + p.N); span.Add(new[] { p.At, p.At + p.N }); } }
        double few = Math.Max(3, paras / 8); int least = 1; while (least < 4 && hits.FindAll(h => h.Kind == 'g' && h.Size >= least).Count > few) least++; Predicate<Hit> within = h => span.Exists(x => h.At - x[0] >= Near && x[1] - h.At >= Near); double big = hits.FindAll(h => h.Kind == 's' && h.Size >= 1.8 && within(h)).Count, wide = hits.FindAll(h => h.Kind == 's').Count > few || (big >= 3 && big * Apart >= end) ? 1.8 : 0.9; bool set = hits.FindAll(h => h.Kind == 's' && h.Size >= wide).Count <= few;   // where there are two sizes, the bigger one is for scenes, but only when there's enough of it in the story itself, and not just on a title page
        // A picture is a mark when it comes back, and there's something to read between one time and the next. A face beside each message in a chat isn't.
        var pics = new Dictionary<string, List<double>>(); foreach (var h in hits) if (h.Kind == 'i') { List<double> l; if (!pics.TryGetValue(h.Pic, out l)) pics[h.Pic] = l = new List<double>(); l.Add(h.At); }
        Func<string, bool> sign = k => { var l = pics[k]; int close = 0; for (int i = 1; i < l.Count; i++) if (l[i] - l[i - 1] < Near) close++; return l.Count >= 3 && close * 4 <= l.Count; };
        hits.Sort((a, b) => a.At != b.At ? a.At.CompareTo(b.At) : (a.Kind == 'h' ? 0 : 1).CompareTo(b.Kind == 'h' ? 0 : 1)); double last = -Near; foreach (var h in hits) {
            if ((h.Kind == 'g' && (least > 3 || h.Size < least)) || (h.Kind == 's' && (!set || h.Size < wide)) || (h.Kind == 'i' && !sign(h.Pic)) || h.At - last < Near || !within(h)) continue; last = h.At; (h.Kind == 'h' ? ends : scenes).Add(h.At);
        }
        Func<List<double>, List<object>> say = l => { l.Sort(); var r = new List<object>(); foreach (var x in l) { double v = Math.Round(x * per); if (v < end - Near) r.Add(v); } return r; }; var e = say(ends); e.Add(end); o.Set("ends", e).Set("scenes", say(scenes));   // the last line of the main text is always one
    }
}

// One book's way through today. Amt is the part of the day's amount it stands for, and Size is how long the way is at the usual pace, both in
// minutes. Got is how far along it is, from 0 to 1. Min0 and Min1 are the minutes read in the book when it began and when it was done.
public class Leg {
    public string Key; public double From, To, Amt, Size, Got, Min0, Min1;
    public bool Done { get { return Got >= 1; } } public bool Timed { get { return To <= 0; } }   // Timed: there was no stop to pick, so its minutes count as minutes
    public int Rounds { get { return Parts(Size); } } public int Passed { get { return (int)Math.Floor(Got * Rounds + 1e-6); } }
    public static int Parts(double min) { return Math.Max(1, (int)Math.Round(min / Engine.Round, MidpointRounding.AwayFromZero)); }   // rounds of about 5m each, so there's never an odd bit left over
    public Jo ToJo() { return new Jo().Set("key", Key).Set("from", From).Set("to", To).Set("amt", Math.Round(Amt, 3)).Set("size", Math.Round(Size, 3)).Set("got", Math.Round(Got, 5)).Set("min0", Math.Round(Min0, 2)).Set("min1", Math.Round(Min1, 2)); }
    public static Leg Of(Jo j) { return new Leg { Key = j.S("key"), From = j.N("from"), To = j.N("to"), Amt = j.N("amt"), Size = j.N("size"), Got = j.N("got"), Min0 = j.N("min0"), Min1 = j.N("min1") }; }
}

public partial class Engine {
    // Bend: how many minutes sooner or later a stop can be. Slow: a day opens at this many times its own length, wherever the reading has got to.
    // Fast: pages turned quicker than this many times the usual pace aren't being read. Crumb: a book isn't left with fewer minutes than this.
    const double Bend = 10, Slow = 1.5, Fast = 2, Crumb = 5;
    bool Bends { get {
        bool on = false;   // the shared copy still goes by minutes
        return on && !Hand;
    } }
    static double Soonest(double min) { return Math.Max(min - Bend, min / 3); } static double Latest(double min) { return Math.Min(min + Bend, min * 3); }   // a little bit of reading doesn't get 10m longer
    double dayGot, dayOther;   // what's done of the day's amount, and the part of it that went by time

    // The stop that's closest to so many minutes from somewhere in a book. The end of a chapter wins over a scene's that's about as close. 0 when there's none in reach.
    double StopNear(Book b, double from, double min, double pace, double least) {
        var e = EndList.O(b.Folder); if (e == null || !EndKnown(b) || pace <= 0 || min <= 0) return 0; double aim = from + min * pace, lo = Math.Max(from + Soonest(min) * pace, least), hi = from + Latest(min) * pace, best = 0, off = double.MaxValue;
        Action<string, double> look = (k, w) => { foreach (var x in e.A(k)) { double v = J.Num(x), d = Math.Abs(v - aim) * w; if (v >= lo - 0.5 && v <= hi + 0.5 && d < off) { off = d; best = v; } } }; look("ends", 0.6); look("scenes", 1);
        return best > 0 && b.Total - best < Crumb * pace && b.Total <= hi ? b.Total : best;
    }
    // A book on the go whose stops are known, and where it began the date.
    bool CanBend(Project p) {
        if (!Bends || !p.IsBook || p.Pos == null || p.Snap == null || p.Snap.Day != calToday || (p.Done == "" ? p.Err != "" : Dt.Day(Dt.Parse(p.Done) ?? DateTime.MinValue) != calToday) || LooseRead(p.Key) != null) return false; var b = hoshi.ByKey(p.Key); return b != null && EndKnown(b);
    }
    double Stand(Project p) { return p.Snap.Start + Progress(p); }
    double MinIn(string key) { double m = 0; foreach (var s in hoshiAll) if (s.Key == key && !s.Loose && s.End > now.Date) m += s.Min * Reading.Part(s, now.Date); return m; }

    // Hoshi keeps the top of the page that's open, so someone who has read to the bottom of it is up to a page further than it says. How much is
    // on a page depends on the window and the size of the text, so it goes by how far each turn has been.
    readonly Dictionary<string, List<double>> turns = new Dictionary<string, List<double>>(); readonly Dictionary<string, double> turnAt = new Dictionary<string, double>();
    void NoteTurn(string key, double pos) { double was; bool had = turnAt.TryGetValue(key, out was); turnAt[key] = pos; double d = pos - was; if (!had || d < 20 || d > 1200) return; List<double> l; if (!turns.TryGetValue(key, out l)) turns[key] = l = new List<double>(); l.Add(d); if (l.Count > 15) l.RemoveAt(0); }
    double PageRoom(string key, double way) { List<double> l; double pg = 250; if (turns.TryGetValue(key, out l) && l.Count >= 5) pg = Math.Min(700, Math.Max(60, 1.3 * Mid(new List<double>(l)))); return Math.Min(pg, way * 0.2); }

    Leg Plan(Project p, Leg last, double amt) {
        double from = last == null ? p.Snap.Start : last.To, pace = PaceOf(p), to = StopNear(hoshi.ByKey(p.Key), from, amt, pace, 0); return new Leg { Key = p.Key, From = from, To = to, Amt = amt, Size = to > 0 ? (to - from) / pace : amt, Min0 = last == null ? 0 : last.Min1 };
    }
    // Keeps up with one that's on its way.
    void Along(Leg w) {
        var p = Projects.Find(x => x.Key == w.Key); if (p == null || p.Snap == null || p.Snap.Day != calToday || p.Pos == null) return; double pace = PaceOf(p);
        if (w.Min0 == 0 && p.Snap.Start > w.From + 1) {   // reading from an earlier date turned up late, so today began further on
            var b = hoshi.ByKey(p.Key); w.From = p.Snap.Start; if (w.To - w.From < Soonest(w.Amt) * pace && b != null) { double to = StopNear(b, w.From, w.Amt, pace, 0); w.To = to > 0 ? to : w.From + w.Amt * pace; } w.Size = (w.To - w.From) / pace;
        }
        double way = Math.Max(1, w.To - w.From), pos = Stand(p), min = Math.Max(0, MinIn(w.Key) - w.Min0), most = w.Size > 0 ? min * Fast / w.Size : 1; double got = pos >= w.To - PageRoom(w.Key, way) ? 1 : Math.Min(0.995, (pos - w.From) / way); got = Math.Max(Math.Min(got, most), min / (w.Size * Slow));
        if (got <= w.Got) return; w.Got = Math.Min(1, got); if (!w.Done) return; w.Min1 = MinIn(w.Key); Gate.Log("today's way through " + p.Name + " is done: " + Words.HmPlain(min) + ", at " + Words.N0(pos) + " of " + Words.N0(w.To) + (pos < w.To - PageRoom(w.Key, way) ? " (a slow day, so it's enough)" : ""));
    }
    double AddUp(double dMin) { double inWays = 0, got = 0; foreach (var w in t.Ways) if (!w.Timed) { inWays += Math.Max(0, (w.Done ? w.Min1 : MinIn(w.Key)) - w.Min0); got += w.Amt * w.Got; } dayOther = Math.Max(0, dMin - inWays); return dayOther + got; }
    // How much of the day's amount is done, in its own minutes. Halfway to a stop is half of what that way stands for, and everything else is
    // minutes read. A way begins with a book's first page, and it stands for all that was left of the day right then. So getting to any stop is a whole day.
    bool DayGot(double dMin, int need) {
        bool ch = false; if (t.WaysFor != calToday) { if (t.Ways.Count > 0) ch = true; t.WaysFor = calToday; t.Ways = new List<Leg>(); } dayGot = dayOther = dMin; if (!Bends) return ch;
        double before = 0; foreach (var w in t.Ways) before += w.Got; foreach (var w in t.Ways) if (!w.Timed && !w.Done) Along(w); dayGot = AddUp(dMin);
        if (!Rough) foreach (var p in Projects.ToArray()) {
            if (dayGot >= need - 0.02) break; if (!CanBend(p)) continue; var last = t.Ways.FindLast(x => x.Key == p.Key); if (last != null && (last.Timed || !last.Done)) continue;
            double min = MinIn(p.Key) - (last == null ? 0 : last.Min1); if (min < 0.05 || (min < 0.5 && Stand(p) <= (last == null ? p.Snap.Start : last.To) + 1)) continue;   // it hasn't been opened yet
            var w = Plan(p, last, Math.Min(need, need - (dayGot - min))); t.Ways.Add(w); ch = true; Gate.Log("today's way through " + p.Name + ": " + (w.Timed ? "no stop close enough, so it goes by time" : "from " + Words.N0(w.From) + " to " + Words.N0(w.To) + ", about " + Words.HmPlain(w.Size)) + " (for " + Words.HmPlain(w.Amt) + " of the day)"); if (!w.Timed) { Along(w); dayGot = AddUp(dMin); }
        }
        if (Rough || (t.OpenDate == calToday && dMin >= need)) dayGot = Math.Max(dayGot, dMin);   // what has opened today stays open
        if (dayGot >= need - 0.02) dayGot = Math.Max(dayGot, need); double after = 0; foreach (var w in t.Ways) after += w.Got; return ch || after > before + 0.001;
    }

    // ---- what's left, for whichever title it's asked of ----
    // One title's day: what's left and the whole of it, in minutes at its usual pace, and the round it's in. No title is anything at all, which goes by time.
    Jo AskOf(Project p, int need, string lastKey) {
        double rem = Math.Max(0, need - dayGot), left = rem, done = dayOther; int n = (int)Math.Floor((dayOther + 0.02) / Round); foreach (var w in t.Ways) if (!w.Timed) { done += w.Got * w.Size; n += w.Passed; }
        Leg way = null; if (p != null && rem > 0 && CanBend(p) && p.Done == "" && !Rough) { var last = t.Ways.FindLast(x => x.Key == p.Key); way = last != null && (last.Timed || !last.Done) ? last : Plan(p, last, rem); if (way.Timed) way = null; }
        double r, size, togo; bool end, pause;
        if (way != null) {
            int parts = way.Rounds; double each = way.Size / parts, at = way.Got * parts, into = at - Math.Floor(at + 1e-6), rest = Math.Min(1 - way.Got, rem / Math.Max(0.01, way.Amt)) * parts; left = rest * each; into = Math.Max(0, into);
            size = Math.Min(Round, each); togo = size * Math.Min(1 - into, rest); end = rest <= 1 - into + 0.02; pause = way.Passed >= 1 && into * each < 1 && rem > 0;
        } else {
            double o = dayOther + 0.02, all = dayOther + rem; r = Math.Floor(o / Round) * Round; size = Math.Min(Round, all - r); togo = Math.Max(0, Math.Min(size, size - (o - r) + 0.02)); end = rem <= Round + 0.02; pause = r >= Round && o - r < 1 && rem > 0;
        }
        if (lastKey == null || (p == null ? "" : p.Key) != lastKey) pause = false;
        return new Jo().Set("left", Math.Round(left, 2)).Set("all", Math.Round(done + left, 2)).Set("round", new Jo().Set("n", n).Set("left", Math.Round(togo, 2)).Set("size", Math.Round(size, 2)).Set("last", end).Set("pause", pause));
    }
    // The title the rest of the program goes by when it needs one number: the last one read today, or the one Today would ask for first.
    Jo asks; Jo MeasureWays(int need) {
        asks = null; if (!Bends || (t.Ways.TrueForAll(w => w.Timed) && !Active().Exists(CanBend))) return null; Jo last = null; foreach (Jo x in readToday) if (last == null || string.CompareOrdinal(x.S("last"), last.S("last")) > 0) last = x;
        string lk = last == null ? null : last.S("key"); var by = lk == null ? null : Active().Find(x => x.Key == lk && CanBend(x)); if (lk != null && by == null) lk = ""; asks = new Jo(); var any = AskOf(null, need, lk); asks["any"] = any; var lead = by;
        if (lk == null) foreach (var p in Active()) if (lead == null || (p.Mode != "open" && lead.Mode == "open") || (p.Mode == "open" && lead.Mode == "open" && (LastRead(p.Key) ?? DateTime.MinValue) > (LastRead(lead.Key) ?? DateTime.MinValue))) lead = p;
        foreach (var p in Active()) if (CanBend(p)) asks[p.Key] = AskOf(p, need, lk);
        // Having just finished 5m of one title says so, whichever one is asked for next.
        bool rested = false; foreach (var k in new List<string>(asks.Keys)) if (asks.O(k).O("round").B("pause")) rested = true; if (rested) foreach (var k in new List<string>(asks.Keys)) asks.O(k).O("round")["pause"] = true;
        return lead == null ? any : asks.O(lead.Key) ?? any;
    }

    // For status.txt, which is only there to look things up in.
    string StopText() { string s = ""; if (t.WaysFor == calToday) foreach (var w in t.Ways) s += "Today's way: " + w.Key.Substring(6) + ", " + (w.Timed ? "by time" : Words.N0(w.From) + " to " + Words.N0(w.To) + ", about " + Words.HmPlain(w.Size) + ", " + Math.Floor(w.Got * 100) + "% of it") + "\r\n"; return s; }

    // ---- a title's own share ----
    // It ends at a stop, too: the one closest to where it should have got to by tonight, so short days and long ones even out and the date
    // stays put. Never so soon that the days after it would have to make up for it.
    void BendShare(Project p) {
        p.Snap.Plain = p.Snap.Due; p.Snap.Stop = 0; if (!Bends || !p.IsBook || p.Mode == "open" || p.Snap.Due <= 0 || (p.Mode == "rate" && p.Mins == 0) || LooseRead(p.Key) != null) return; var b = hoshi.ByKey(p.Key); if (b == null || !EndKnown(b)) return;
        double least = 0; if (p.Mode == "date") { int after = Dt.Between(p.Snap.Day, p.By); if (after <= 0) return; if (p.Base > 0) least = p.Total - p.Base * 1.4 * after; }
        double pace = PaceOf(p), to = StopNear(b, p.Snap.Start, p.Snap.Due / pace, pace, least); if (to <= p.Snap.Start) return; p.Snap.Stop = to; p.Snap.Due = Math.Round(to - p.Snap.Start);
    }
    // Minutes to the stop. A set amount a day goes by minutes, so turning pages isn't enough for one, and a slow day has its limit.
    double ToStop(Project p) {
        double pace = PaceOf(p), size = (p.Snap.Stop - p.Snap.Start) / pace, left = AtStop(p) ? 0 : Math.Max(0, p.Snap.Stop - Stand(p)) / pace; if (p.Mins <= 0) return left; double m = MinToday(p.Key); return m >= size * Slow ? 0 : Math.Max(left, size / Fast - m);
    }
    bool AtStop(Project p) { return p.Snap != null && p.Snap.Stop > 0 && p.Pos != null && Stand(p) >= p.Snap.Stop - PageRoom(p.Key, p.Snap.Stop - p.Snap.Start); }
}
