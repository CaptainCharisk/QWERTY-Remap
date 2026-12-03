using System;
using System.Linq;

namespace QwertyRemap.Core;

public enum Mod { None, Shift, Ctrl }

/// <summary>
/// The key the Roblox virtual piano expects for each note (decoded from the game's on-screen keyboard):
///   C2..C7  (MIDI 36..96):  white = plain key from "1234567890qwertyuiopasdfghjklzxcvbnm",
///                           black = Shift + the key of the white note just below
///   A0..B1  (MIDI 21..35):  Ctrl + "1234567890qwert"
///   C#7..C8 (MIDI 97..108): Ctrl + "yuiopasdfghj"
/// </summary>
public static class RobloxMap
{
    private const string Whites61 = "1234567890qwertyuiopasdfghjklzxcvbnm";
    private const string Low = "1234567890qwert";
    private const string High = "yuiopasdfghj";

    public static (Mod Mod, char Key) For(int note)
    {
        if (note is >= 21 and <= 35) return (Mod.Ctrl, Low[note - 21]);
        if (note is >= 97 and <= 108) return (Mod.Ctrl, High[note - 97]);
        if (note is < 36 or > 96) throw new ArgumentOutOfRangeException(nameof(note));
        if (!Piano.IsBlack(note)) return (Mod.None, Whites61[WhiteIndex(note)]);
        return (Mod.Shift, Whites61[WhiteIndex(note - 1)]);
    }

    private static int WhiteIndex(int white) => Enumerable.Range(36, white - 36).Count(m => !Piano.IsBlack(m));

    public static string Describe(int note)
    {
        var (m, k) = For(note);
        return (m == Mod.None ? "" : m + " + ") + k;
    }
}
