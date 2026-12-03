using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace QwertyRemap.Core;

/// <summary>Which physical key plays which piano note (MIDI 21 = A0 ... 108 = C8).</summary>
public sealed class Layout
{
    public const int LowNote = 21, HighNote = 108;

    public string Name { get; set; } = "Untitled";
    /// <summary>MIDI note -> key id (see <see cref="KeyTable"/>). Unassigned notes are simply missing.</summary>
    public Dictionary<int, string> Notes { get; set; } = new();

    public static Layout Default()
    {
        var l = new Layout { Name = DefaultName };
        foreach (var (note, key) in DefaultLayout.Ek398) l.Notes[note] = key;
        return l;
    }
    public const string DefaultName = "EK398 (default)";
    public const string PianoFlowName = "Piano flow (preset)";

    /// <summary>Built-in layouts that cannot be overwritten or deleted.</summary>
    public static readonly string[] BuiltInNames = { DefaultName, PianoFlowName };
    public static bool IsBuiltIn(string name) => Array.IndexOf(BuiltInNames, name) >= 0;

    /// <summary>White notes run low-to-high along the number, A and Z rows; sharps sit on the rows above (see tools/gen_pianoflow.py).</summary>
    public static Layout PianoFlow()
    {
        var l = new Layout { Name = PianoFlowName };
        foreach (var (note, key) in PianoFlowLayout.Notes) l.Notes[note] = key;
        return l;
    }

    public Layout Clone() => new() { Name = Name, Notes = new Dictionary<int, string>(Notes) };

    public Dictionary<string, int> KeyToNote()
    {
        var d = new Dictionary<string, int>();
        foreach (var (n, k) in Notes) d[k] = n;
        return d;
    }

    /// <summary>Give <paramref name="note"/> the key. If another note owned that key the two notes swap keys.</summary>
    public string Assign(int note, string keyId)
    {
        string? oldKey = Notes.TryGetValue(note, out var ok) ? ok : null;
        int? other = Notes.Where(p => p.Value == keyId && p.Key != note).Select(p => (int?)p.Key).FirstOrDefault();
        string msg = "";
        if (other is int o)
        {
            if (oldKey != null) { Notes[o] = oldKey; msg = $"{Piano.Name(o)} took over {KeyTable.LabelOf(oldKey)}."; }
            else { Notes.Remove(o); msg = $"{Piano.Name(o)} lost its key."; }
        }
        Notes[note] = keyId;
        return msg;
    }

    // ---- JSON (portable, human readable) ------------------------------------------------------------
    private sealed class FileModel
    {
        public string Name { get; set; } = "";
        public int Version { get; set; } = 1;
        /// <summary>"C#4": "E0-48" style: note name -> key id, plus the readable key label in <see cref="Labels"/>.</summary>
        public Dictionary<string, string> Notes { get; set; } = new();
        public Dictionary<string, string> Labels { get; set; } = new();
    }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public string ToJson()
    {
        var m = new FileModel { Name = Name };
        foreach (var (n, k) in Notes.OrderBy(p => p.Key)) { m.Notes[Piano.Name(n)] = k; m.Labels[Piano.Name(n)] = KeyTable.LabelOf(k); }
        return JsonSerializer.Serialize(m, Json);
    }

    public static Layout FromJson(string json)
    {
        var m = JsonSerializer.Deserialize<FileModel>(json) ?? throw new InvalidDataException("empty file");
        var l = new Layout { Name = string.IsNullOrWhiteSpace(m.Name) ? "Imported" : m.Name };
        foreach (var (name, key) in m.Notes)
        {
            int n = Piano.Parse(name) ?? throw new InvalidDataException($"unknown note '{name}'");
            if (KeyTable.Get(key) == null) throw new InvalidDataException($"unknown key id '{key}' for {name}");
            l.Notes[n] = key;
        }
        if (l.Notes.Values.Distinct().Count() != l.Notes.Count) throw new InvalidDataException("a key is used by two notes");
        return l;
    }
}

public static class Piano
{
    private static readonly string[] Names = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
    public static string Name(int midi) => Names[midi % 12] + (midi / 12 - 1);
    public static bool IsBlack(int midi) { int pc = midi % 12; return pc is 1 or 3 or 6 or 8 or 10; }

    public static int? Parse(string name)
    {
        for (int m = Layout.LowNote; m <= Layout.HighNote; m++)
            if (string.Equals(Name(m), name, StringComparison.OrdinalIgnoreCase)) return m;
        return null;
    }
}
