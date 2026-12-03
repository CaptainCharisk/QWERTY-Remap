using System;
using System.Runtime.InteropServices;

namespace QwertyRemap.Core;

/// <summary>A key press or release seen by the low-level hook (never an event we injected ourselves).</summary>
public readonly record struct KeyEvent(int Vk, int ScanCode, bool Extended, bool Down)
{
    public string? Id => KeyTable.IdFromHook(Vk, ScanCode, Extended);
    public bool IsPause => Vk == 0x13;
}

/// <summary>
/// Global low-level keyboard hook. The handler runs inside the hook callback, so keep it fast:
/// return true to swallow the key (the rest of Windows and Roblox never see it).
/// </summary>
public sealed class KeyboardHook : IDisposable
{
    private readonly Native.LowLevelKeyboardProc _proc;   // keep a reference so it is not garbage collected
    private IntPtr _hook = IntPtr.Zero;
    private Func<KeyEvent, bool>? _handler;

    public KeyboardHook() { _proc = Callback; }

    public bool IsInstalled => _hook != IntPtr.Zero;

    public void Install(Func<KeyEvent, bool> handler)
    {
        Uninstall();
        _handler = handler;
        _hook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _proc, Native.GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero)
            throw new InvalidOperationException("Windows refused to install the keyboard hook (error " + Marshal.GetLastWin32Error() + ").");
    }

    public void Uninstall()
    {
        if (_hook != IntPtr.Zero) { Native.UnhookWindowsHookEx(_hook); _hook = IntPtr.Zero; }
        _handler = null;
    }

    private IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _handler != null)
        {
            var k = Marshal.PtrToStructure<Native.KBDLLHOOKSTRUCT>(lParam);
            if ((k.flags & Native.LLKHF_INJECTED) == 0)    // ignore keys sent by SendInput (ours or anyone's)
            {
                int msg = wParam.ToInt32();
                bool down = msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN;
                var ev = new KeyEvent(k.vkCode, k.scanCode, (k.flags & Native.LLKHF_EXTENDED) != 0, down);
                bool swallow = false;
                try { swallow = _handler(ev); } catch { /* never let an exception escape into Windows */ }
                if (swallow) return (IntPtr)1;
            }
        }
        return Native.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    public void Dispose() => Uninstall();
}
