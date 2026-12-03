using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace QwertyRemap.Core;

public sealed record MidiNote(long Tick, long End, int Midi, int Vel);

public sealed class MidiTrack
{
    public string Name { get; init; } = "";
    public bool IsDrums { get; init; }
    public List<MidiNote> Notes { get; } = new();
    public int Lowest => Notes.Count == 0 ? 0 : Notes.Min(n => n.Midi);
    public int Highest => Notes.Count == 0 ? 0 : Notes.Max(n => n.Midi);
}

/// <summary>Minimal Standard MIDI File reader: notes, tempo map and time signatures.</summary>
public sealed class MidiSong
{
    private sealed record Tempo(long Tick, int Us, double Sec);
    private sealed record Sig(long Tick, int Num, int Den, int Bar0, double BarTicks);

    public List<MidiTrack> Tracks { get; } = new();
    public int Division { get; private set; }
    private List<Tempo> _tempos = new();
    private List<Sig> _sigs = new();

    public static MidiSong Load(string path) => Parse(File.ReadAllBytes(path));

    public static MidiSong Parse(byte[] data)
    {
        int p = 0;
        string Str(int n) { var s = Encoding.ASCII.GetString(data, p, n); p += n; return s; }
        int U16() { int v = (data[p] << 8) | data[p + 1]; p += 2; return v; }
        long U32() { long v = ((long)data[p] << 24) | ((long)data[p + 1] << 16) | ((long)data[p + 2] << 8) | data[p + 3]; p += 4; return v; }

        if (data.Length < 14 || Str(4) != "MThd") throw new InvalidDataException("Not a MIDI file.");
        p += 4; U16(); int ntr = U16(); int div = U16();
        if ((div & 0x8000) != 0) throw new InvalidDataException("SMPTE time division is not supported.");
        var song = new MidiSong { Division = div };
        var tempos = new List<(long Tick, int Us)>();
        var sigs = new List<(long Tick, int Num, int Den)>();

        for (int t = 0; t < ntr && p < data.Length; t++)
        {
            if (Str(4) != "MTrk") throw new InvalidDataException("Bad track header.");
            long len = U32(); int end = p + (int)len;
            long tick = 0; int run = 0; string name = ""; bool drums = false;
            var open = new Dictionary<int, (long Tick, int Vel)>();
            var notes = new List<MidiNote>();
            long Vlq() { long v = 0; int b; do { b = data[p++]; v = (v << 7) | (uint)(b & 0x7f); } while ((b & 0x80) != 0); return v; }
            while (p < end)
            {
                tick += Vlq(); int s = data[p];
                if (s < 0x80) s = run; else { p++; if (s < 0xF0) run = s; }
                if (s == 0xFF)
                {
                    int type = data[p++]; int l = (int)Vlq();
                    if (type == 0x51 && l >= 3) tempos.Add((tick, (data[p] << 16) | (data[p + 1] << 8) | data[p + 2]));
                    else if (type == 0x58 && l >= 2) sigs.Add((tick, data[p], 1 << data[p + 1]));
                    else if (type == 0x03) name = Encoding.Latin1.GetString(data, p, l);
                    p += l;
                }
                else if (s == 0xF0 || s == 0xF7) p += (int)Vlq();
                else
                {
                    int hi = s & 0xF0, ch = s & 15;
                    int a = data[p++]; int b = (hi == 0xC0 || hi == 0xD0) ? 0 : data[p++];
                    int key = ch * 128 + a;
                    if (hi == 0x90 && b > 0) { open[key] = (tick, b); if (ch == 9) drums = true; }
                    else if (hi == 0x80 || (hi == 0x90 && b == 0))
                    {
                        if (open.TryGetValue(key, out var o)) { notes.Add(new MidiNote(o.Tick, tick, a, o.Vel)); open.Remove(key); }
                    }
                }
            }
            foreach (var (k, o) in open) notes.Add(new MidiNote(o.Tick, tick, k % 128, o.Vel));
            p = end;
            var tr = new MidiTrack { Name = string.IsNullOrWhiteSpace(name) ? "Track " + (t + 1) : name.Trim(), IsDrums = drums };
            tr.Notes.AddRange(notes);
            song.Tracks.Add(tr);
        }

        tempos.Sort((x, y) => x.Tick.CompareTo(y.Tick)); sigs.Sort((x, y) => x.Tick.CompareTo(y.Tick));
        if (tempos.Count == 0 || tempos[0].Tick > 0) tempos.Insert(0, (0, 500000));
        if (sigs.Count == 0 || sigs[0].Tick > 0) sigs.Insert(0, (0, 4, 4));
        double sec = 0;
        for (int i = 0; i < tempos.Count; i++)
        {
            song._tempos.Add(new Tempo(tempos[i].Tick, tempos[i].Us, sec));
            if (i + 1 < tempos.Count) sec += (tempos[i + 1].Tick - tempos[i].Tick) * (double)tempos[i].Us / 1e6 / div;
        }
        int bar = 0;
        for (int i = 0; i < sigs.Count; i++)
        {
            double barTicks = div * 4.0 * sigs[i].Num / sigs[i].Den;
            song._sigs.Add(new Sig(sigs[i].Tick, sigs[i].Num, sigs[i].Den, bar, barTicks));
            if (i + 1 < sigs.Count) bar += (int)Math.Round((sigs[i + 1].Tick - sigs[i].Tick) / barTicks);
        }
        return song;
    }

    public double SecOf(long tick)
    {
        var t = _tempos[0];
        foreach (var x in _tempos) { if (x.Tick <= tick) t = x; else break; }
        return t.Sec + (tick - t.Tick) * (double)t.Us / 1e6 / Division;
    }

    public int BarOf(long tick)
    {
        var s = _sigs[0];
        foreach (var x in _sigs) { if (x.Tick <= tick) s = x; else break; }
        return s.Bar0 + (int)Math.Floor((tick - s.Tick) / s.BarTicks) + 1;
    }
}
