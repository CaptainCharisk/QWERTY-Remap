using System;
using System.Collections.Generic;
using System.Linq;

namespace QwertyRemap.Core;

/// <summary>One physical key. <see cref="Id"/> is the hex scan code, prefixed "E0-" for extended keys.</summary>
public sealed record KeyDef(string Id, string Label, double X, double Y, double W, double H, bool Assignable)
{
    public double CenterX => X + W / 2;
    public double CenterY => Y + H / 2;
}

public static partial class KeyTable
{
    public static IReadOnlyList<KeyDef> All => AllKeys;

    // Built lazily: static initializers of a partial class run in file order, so AllKeys (other file) may not exist yet.
    private static Dictionary<string, KeyDef>? _byId, _byLabel;
    private static Dictionary<string, KeyDef> ById => _byId ??= AllKeys.ToDictionary(k => k.Id);
    private static Dictionary<string, KeyDef> ByLabel => _byLabel ??= AllKeys.ToDictionary(k => k.Label);

    public static KeyDef? Get(string id) => ById.TryGetValue(id, out var k) ? k : null;
    public static KeyDef? FromLabel(string label) => ByLabel.TryGetValue(label, out var k) ? k : null;
    public static string LabelOf(string id) => Get(id)?.Label ?? id;

    private const int VkNumLock = 0x90;
    private const int VkPause = 0x13;

    /// <summary>Physical key id from a low-level keyboard hook event. Returns null for keys we never map.</summary>
    public static string IdFromHook(int vk, int scanCode, bool extended)
    {
        if (vk == VkNumLock) return "45";                 // NumLock is reported as E0-45 on many systems
        if (vk == VkPause) return null!;                  // Pause/Break is the stop key
        return (extended ? "E0-" : "") + scanCode.ToString("X2");
    }
}
