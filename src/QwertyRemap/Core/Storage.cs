using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace QwertyRemap.Core;

public sealed class AppSettings
{
    public string Profile { get; set; } = Layout.DefaultName;
    public int ModifierHoldMs { get; set; } = 0;
    public bool BlockOtherKeys { get; set; } = true;
}

/// <summary>Profiles and settings live in %AppData%\QWERTY-Remap.</summary>
public static class Storage
{
    public static string Dir { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QWERTY-Remap");
    private static string ProfileDir => Path.Combine(Dir, "profiles");
    private static string SettingsFile => Path.Combine(Dir, "settings.json");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static AppSettings LoadSettings()
    {
        try { return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsFile)) ?? new AppSettings(); }
        catch { return new AppSettings(); }
    }

    public static void SaveSettings(AppSettings s)
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(SettingsFile, JsonSerializer.Serialize(s, Json));
    }

    private static string Safe(string name) => string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
    private static string PathOf(string name) => Path.Combine(ProfileDir, Safe(name) + ".json");

    public static List<string> ProfileNames()
    {
        var names = new List<string>(Layout.BuiltInNames);
        if (Directory.Exists(ProfileDir))
            foreach (var f in Directory.GetFiles(ProfileDir, "*.json").OrderBy(f => f))
                try { var n = Layout.FromJson(File.ReadAllText(f)).Name; if (!Layout.IsBuiltIn(n) && !names.Contains(n)) names.Add(n); } catch { }
        return names;
    }

    public static Layout LoadProfile(string name)
    {
        if (name == Layout.PianoFlowName) return Layout.PianoFlow();
        if (name == Layout.DefaultName || !File.Exists(PathOf(name))) return Layout.Default();
        try { return Layout.FromJson(File.ReadAllText(PathOf(name))); } catch { return Layout.Default(); }
    }

    public static void SaveProfile(Layout l)
    {
        if (Layout.IsBuiltIn(l.Name)) throw new InvalidOperationException("A built-in layout cannot be overwritten - save under another name.");
        Directory.CreateDirectory(ProfileDir);
        File.WriteAllText(PathOf(l.Name), l.ToJson());
    }

    public static void DeleteProfile(string name)
    {
        if (!Layout.IsBuiltIn(name) && File.Exists(PathOf(name))) File.Delete(PathOf(name));
    }
}
