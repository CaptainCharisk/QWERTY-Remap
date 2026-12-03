using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace QwertyRemap.Core;

public enum NotationStyle { Extended, Standard }

public sealed class ConvertOptions
{
    public HashSet<int> Tracks { get; set; } = new();
    public int Transpose { get; set; }
    /// <summary>1 = melody only ... 5 = every note.</summary>
    public int Level { get; set; } = 4;
    public NotationStyle Style { get; set; } = NotationStyle.Extended;
    public bool BarLines { get; set; }
    public bool NoteNames { get; set; }
}

public sealed class SheetGroup
{
    public double Sec { get; init; }
    public long Tick { get; init; }
    public long EndTick { get; set; }
    public List<int> Notes { get; init; } = new();
    public double Span { get; set; }
    public int Grade { get; set; }          // 0 ok, 1 strained, 2 impossible
    public double Duration { get; set; }
}

public sealed class ConvertStats
{
    public int RawNotes, Kept, Folded, Unmapped, Chords, Strained, Infeasible;
    public double Score, Duration;
}

public sealed class ConvertResult
{
    public List<SheetGroup> Groups { get; init; } = new();
    public ConvertStats Stats { get; init; } = new();
}

/// <summary>
/// MIDI -> sheet for a custom key layout. Reach is measured on the real key positions of the keys the user chose:
/// two hands share the keyboard, a chord is split at the best pitch split, more than 5 key units is strained, more than 7 impossible.
/// </summary>
public sealed class Converter
{
    private const double ChordWindow = 0.05;
    private readonly Layout _layout;
    private readonly Dictionary<int, KeyDef> _key = new();

    public Converter(Layout layout)
    {
        _layout = layout;
        foreach (var (n, id) in layout.Notes) if (KeyTable.Get(id) is { } k) _key[n] = k;
    }

    private static readonly (int MaxNotes, double MaxSpan, double MinGap)[] Levels =
    {
        (1, 5, 0.15), (2, 5, 0.11), (4, 5, 0.07), (6, 7, 0.04), (99, double.PositiveInfinity, 0),
    };

    private double Dist(int a, int b) => Math.Sqrt(Math.Pow(_key[a].CenterX - _key[b].CenterX, 2) + Math.Pow(_key[a].CenterY - _key[b].CenterY, 2));

    private double Span(IReadOnlyList<int> ns)
    {
        double m = 0;
        for (int i = 0; i < ns.Count; i++) for (int j = i + 1; j < ns.Count; j++) m = Math.Max(m, Dist(ns[i], ns[j]));
        return m;
    }

    private double ChordSpan(IReadOnlyList<int> ns)
    {
        if (ns.Count < 2) return 0;
        double best = double.PositiveInfinity;
        for (int k = 0; k <= ns.Count; k++)
        {
            var l = ns.Take(k).ToList(); var r = ns.Skip(k).ToList();
            if (l.Count > 5 || r.Count > 5) continue;
            double s = Math.Max(Span(l), Span(r));
            if (l.Count > 0 && r.Count > 0 && l.Max(n => _key[n].CenterX) > r.Min(n => _key[n].CenterX) + 1.5) s = Math.Max(s, 5.1);
            best = Math.Min(best, s);
        }
        return best;
    }

    private static int GradeOf(double span) => span > 7 ? 2 : span > 5 ? 1 : 0;

    private void DropInner(List<int> ns)
    {
        int bi = 1; double bs = double.PositiveInfinity;
        for (int i = 1; i < ns.Count - 1; i++)
        {
            var t = ns.Where((_, idx) => idx != i).ToList();
            double s = ChordSpan(t);
            if (s < bs) { bs = s; bi = i; }
        }
        ns.RemoveAt(bi);
    }

    private List<int> Shrink(List<int> ns, (int MaxNotes, double MaxSpan, double MinGap) lv)
    {
        ns = ns.ToList();
        if (lv.MaxNotes == 1) return new List<int> { ns[^1] };
        while (ns.Count > lv.MaxNotes && ns.Count > 2) DropInner(ns);
        if (ns.Count > lv.MaxNotes) ns = lv.MaxNotes == 2 ? new List<int> { ns[0], ns[^1] } : ns.Skip(ns.Count - lv.MaxNotes).ToList();
        while (ns.Count > 2 && ChordSpan(ns) > lv.MaxSpan) DropInner(ns);
        if (ns.Count == 2 && ChordSpan(ns) > lv.MaxSpan) ns = new List<int> { ns[1] };
        return ns;
    }

    /// <summary>Transpose that keeps the most notes inside A0-C8 (ties: the smallest shift).</summary>
    public static int AutoTranspose(MidiSong song, ISet<int> tracks)
    {
        int best = 0, bc = int.MaxValue;
        for (int s = -24; s <= 24; s++)
        {
            int c = 0;
            for (int i = 0; i < song.Tracks.Count; i++)
                if (tracks.Contains(i)) c += song.Tracks[i].Notes.Count(n => n.Midi + s is < 21 or > 108);
            if (c < bc || (c == bc && Math.Abs(s) < Math.Abs(best))) { bc = c; best = s; }
        }
        return best;
    }

    private static int Fold(int n) { while (n > 108) n -= 12; while (n < 21) n += 12; return n; }

    public ConvertResult Convert(MidiSong song, ConvertOptions o)
    {
        var lv = Levels[Math.Clamp(o.Level, 1, 5) - 1];
        var stats = new ConvertStats();
        var raw = new List<(long Tick, long End, int Midi)>();
        for (int i = 0; i < song.Tracks.Count; i++)
        {
            if (!o.Tracks.Contains(i)) continue;
            foreach (var n in song.Tracks[i].Notes)
            {
                int m = n.Midi + o.Transpose, f = Fold(m);
                if (f != m) stats.Folded++;
                if (!_key.ContainsKey(f)) { stats.Unmapped++; continue; }   // the layout has no key for this note
                raw.Add((n.Tick, n.End, f));
            }
        }
        raw.Sort((a, b) => a.Tick != b.Tick ? a.Tick.CompareTo(b.Tick) : a.Midi.CompareTo(b.Midi));

        var groups = new List<SheetGroup>();
        foreach (var n in raw)
        {
            double sec = song.SecOf(n.Tick);
            var g = groups.Count > 0 ? groups[^1] : null;
            if (g != null && sec - g.Sec < ChordWindow) { if (!g.Notes.Contains(n.Midi)) g.Notes.Add(n.Midi); g.EndTick = Math.Max(g.EndTick, n.End); }
            else groups.Add(new SheetGroup { Sec = sec, Tick = n.Tick, EndTick = n.End, Notes = { n.Midi } });
        }
        stats.RawNotes = groups.Sum(g => g.Notes.Count);

        var result = new ConvertResult { Stats = stats };
        double last = -1e9;
        foreach (var g in groups)
        {
            g.Notes.Sort();
            if (g.Sec - last < lv.MinGap) continue;
            var ns = o.Level == 5 ? g.Notes : Shrink(g.Notes, lv);
            var kept = new SheetGroup { Sec = g.Sec, Tick = g.Tick, EndTick = g.EndTick, Notes = ns };
            kept.Duration = Math.Max(0.12, Math.Min(3, song.SecOf(g.EndTick) - g.Sec));
            kept.Span = ChordSpan(ns); kept.Grade = ns.Count >= 2 ? GradeOf(kept.Span) : 0;
            result.Groups.Add(kept);
            last = g.Sec;
        }
        foreach (var g in result.Groups)
        {
            stats.Kept += g.Notes.Count;
            if (g.Notes.Count >= 2) { stats.Chords++; if (g.Grade == 2) stats.Infeasible++; else if (g.Grade == 1) stats.Strained++; }
        }
        stats.Score = stats.Kept > 0 ? 1000.0 * (stats.Strained + 3 * stats.Infeasible) / stats.Kept : 0;
        if (result.Groups.Count > 0) { var l = result.Groups[^1]; stats.Duration = l.Sec + l.Duration; }
        return result;
    }

    // ---- notation (same rules as zenpiano.art) -------------------------------------------------------
    // One token = one note, [..] = chord (no spaces). Standard: tokens separated by spaces. Extended: one slot per 16th note
    // (4 per beat): a token plays on that slot, "-" is an empty / held slot. "|" divides bars.
    // Keys whose label is longer than one character, or is one of [ ] - | { }, are written {Label}.
    public string Token(int note, bool noteNames)
    {
        string l = noteNames ? Piano.Name(note) : _key[note].Label;
        return (l.Length > 1 || "[]-|{}".Contains(l[0])) ? "{" + l + "}" : l;
    }

    private string GroupText(IReadOnlyList<int> ns, bool names)
    {
        var t = ns.Select(n => Token(n, names)).ToList();
        return ns.Count > 1 ? "[" + string.Concat(t) + "]" : t[0];
    }

    public string Notation(MidiSong song, ConvertResult r, ConvertOptions o)
    {
        // one space between every note/chord/rest for easy reading (both styles)
        return string.Join(" ", Tokens(song, r, o).Select(t => t.Text));
    }

    /// <summary>The sheet as clickable tokens. Kind: Note (a note/chord), Slot (empty slot "-"), Bar ("|").</summary>
    public List<SheetToken> Tokens(MidiSong song, ConvertResult r, ConvertOptions o)
    {
        var list = new List<SheetToken>();
        var g = r.Groups;
        if (g.Count == 0) return list;
        if (o.Style == NotationStyle.Standard)
        {
            int? prevBar = null;
            for (int i = 0; i < g.Count; i++)
            {
                var grp = g[i];
                int bar = song.BarOf(grp.Tick);
                if (o.BarLines && prevBar != null && bar != prevBar) list.Add(new SheetToken("|", TokenKind.Bar));
                list.Add(new SheetToken(GroupText(grp.Notes, o.NoteNames), TokenKind.Note) { Group = i, LastGroup = i, Grade = grp.Grade, Span = grp.Span, Notes = grp.Notes });
                prevBar = bar;
            }
            return list;
        }
        double q = song.Division / 4.0;
        var bySlot = new SortedDictionary<long, (List<int> Notes, long End, int First, int Last)>();
        for (int i = 0; i < g.Count; i++)
        {
            var grp = g[i];
            long sl = (long)Math.Round(grp.Tick / q);
            if (bySlot.TryGetValue(sl, out var e)) bySlot[sl] = (e.Notes.Union(grp.Notes).OrderBy(x => x).ToList(), Math.Max(e.End, grp.EndTick), e.First, i);
            else bySlot[sl] = (grp.Notes.ToList(), grp.EndTick, i, i);
        }
        long s0 = bySlot.Keys.First(), sN = bySlot.Keys.Last();
        int? pb = null;
        for (long sl = s0; sl <= sN; sl++)
        {
            int bar = song.BarOf((long)(sl * q));
            if (o.BarLines && pb != null && bar != pb) list.Add(new SheetToken("|", TokenKind.Bar));
            pb = bar;
            if (bySlot.TryGetValue(sl, out var e))
            {
                double sp = e.Notes.Count >= 2 ? ChordSpan(e.Notes) : 0;
                list.Add(new SheetToken(GroupText(e.Notes, o.NoteNames), TokenKind.Note) { Group = e.First, LastGroup = e.Last, Grade = e.Notes.Count >= 2 ? GradeOf(sp) : 0, Span = sp, Notes = e.Notes });
            }
            else list.Add(new SheetToken("-", TokenKind.Slot));
        }
        long hold = Math.Max(0, Math.Min(16, (long)Math.Round(bySlot[sN].End / q) - sN - 1));
        for (long h = 0; h < hold; h++) list.Add(new SheetToken("-", TokenKind.Slot));
        return list;
    }
}

public enum TokenKind { Note, Slot, Bar }

public sealed class SheetToken
{
    public SheetToken(string text, TokenKind kind) { Text = text; Kind = kind; }
    public string Text { get; }
    public TokenKind Kind { get; }
    public int Group { get; init; } = -1;        // first SheetGroup this token plays
    public int LastGroup { get; init; } = -1;
    public int Grade { get; init; }              // 0 ok, 1 strained, 2 impossible
    public double Span { get; init; }
    public List<int> Notes { get; init; } = new();
}
