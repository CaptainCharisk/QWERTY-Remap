using System;

namespace QwertyRemap.Core;

/// <summary>Plays notes through the built-in Windows MIDI synthesiser so you can preview a converted song.</summary>
public sealed class MidiOut : IDisposable
{
    private IntPtr _h = IntPtr.Zero;

    public bool Open()
    {
        if (_h != IntPtr.Zero) return true;
        return Native.midiOutOpen(out _h, -1, IntPtr.Zero, IntPtr.Zero, 0) == 0;   // -1 = MIDI mapper (default device)
    }

    public void NoteOn(int note, int vel = 90) => Send(0x90, note, vel);
    public void NoteOff(int note) => Send(0x80, note, 0);
    public void AllOff() { Send(0xB0, 123, 0); }

    private void Send(int status, int d1, int d2)
    {
        if (_h != IntPtr.Zero) Native.midiOutShortMsg(_h, (uint)(status | (d1 << 8) | (d2 << 16)));
    }

    public void Dispose()
    {
        if (_h != IntPtr.Zero) { AllOff(); Native.midiOutClose(_h); _h = IntPtr.Zero; }
    }
}
