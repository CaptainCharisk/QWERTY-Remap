using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace QwertyRemap.Core;

/// <summary>Sends the Roblox piano keystrokes (with Shift / Ctrl for sharps and the outer octaves) on its own thread.</summary>
public sealed class KeySender : IDisposable
{
    private const ushort VkShift = 0xA0, VkCtrl = 0xA2;
    private readonly BlockingCollection<Action> _queue = new();
    private readonly Thread _thread;
    private readonly Dictionary<char, int> _held = new();    // roblox key -> note currently holding it down (sender thread only)

    /// <summary>How long Shift/Ctrl stay down around a key, in milliseconds. Raise it if black keys sound like white ones.</summary>
    public int ModifierHoldMs { get; set; } = 0;

    public KeySender()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "KeySender" };
        _thread.Start();
    }

    private void Run()
    {
        foreach (var a in _queue.GetConsumingEnumerable())
            try { a(); } catch { /* ignore a failed keystroke */ }
    }

    public void NoteDown(int note) => _queue.Add(() =>
    {
        var (mod, key) = RobloxMap.For(note);
        ushort vk = Vk(key);
        if (_held.ContainsKey(key)) Send(vk, false);          // same Roblox key still down (e.g. C2 then C#2): release so it re-triggers
        _held[key] = note;
        if (mod != Mod.None)
        {
            ushort m = mod == Mod.Shift ? VkShift : VkCtrl;
            Send(m, true); Send(vk, true);
            if (ModifierHoldMs > 0) Thread.Sleep(ModifierHoldMs);
            Send(m, false);
        }
        else Send(vk, true);
    });

    public void NoteUp(int note) => _queue.Add(() =>
    {
        var (_, key) = RobloxMap.For(note);
        if (_held.TryGetValue(key, out int n) && n == note) { _held.Remove(key); Send(Vk(key), false); }
    });

    public void ReleaseAll() => _queue.Add(() =>
    {
        foreach (var key in _held.Keys) Send(Vk(key), false);
        _held.Clear();
        Send(VkShift, false); Send(VkCtrl, false);
    });

    private static ushort Vk(char c) => char.IsDigit(c) ? (ushort)c : (ushort)char.ToUpperInvariant(c);

    private static void Send(ushort vk, bool down)
    {
        var input = new Native.INPUT
        {
            type = Native.INPUT_KEYBOARD,
            U = { ki = { wVk = vk, wScan = (ushort)Native.MapVirtualKey(vk, 0), dwFlags = down ? 0u : Native.KEYEVENTF_KEYUP } }
        };
        Native.SendInput(1, new[] { input }, Marshal.SizeOf<Native.INPUT>());
    }

    public void Dispose() { _queue.CompleteAdding(); }
}
