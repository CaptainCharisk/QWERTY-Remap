using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace QwertyRemap.Core;

/// <summary>
/// Small software piano used for the converter preview. It is a port of the sound of the web converter:
/// every note is its own voice (triangle + sine one octave up) with a 8 ms attack and an exponential decay of
/// min(2.2, 0.35 + length) seconds. Voices never get a "note off", so repeating the same note (i-i-i) always sounds.
/// Output goes straight to the default audio device through winmm waveOut, no extra libraries.
/// </summary>
public sealed class ToneSynth : IDisposable
{
    private const int Rate = 44100, BufSamples = 1024, BufCount = 4;
    private const double Floor = 0.0001, Attack = 0.008;

    private sealed class Voice
    {
        public double Freq, Peak, Total, Pos, P1, P2;
    }

    private readonly List<Voice> _voices = new();
    private readonly object _lock = new();
    private Thread? _thread;
    private volatile bool _run;
    private IntPtr _h;

    public bool Open()
    {
        if (_run) return true;
        var fmt = new WaveFormat { wFormatTag = 1, nChannels = 1, nSamplesPerSec = Rate, nAvgBytesPerSec = Rate * 2, nBlockAlign = 2, wBitsPerSample = 16, cbSize = 0 };
        if (waveOutOpen(out _h, -1, ref fmt, IntPtr.Zero, IntPtr.Zero, 0) != 0) { _h = IntPtr.Zero; return false; }
        _run = true;
        _thread = new Thread(Pump) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "ToneSynth" };
        _thread.Start();
        return true;
    }

    /// <summary>Starts a note. <paramref name="seconds"/> is the written length of the note (the sound fades by itself).</summary>
    public void NoteOn(int note, double seconds)
    {
        if (!_run) return;
        double total = Math.Min(2.2, 0.35 + Math.Max(0, seconds));
        var v = new Voice
        {
            Freq = 440 * Math.Pow(2, (note - 69) / 12.0),
            Peak = 0.16 * Math.Pow(0.985, Math.Max(0, note - 60)),
            Total = total,
        };
        lock (_lock)
        {
            if (_voices.Count >= 96) _voices.RemoveAt(0);
            _voices.Add(v);
        }
    }

    public void AllOff() { lock (_lock) _voices.Clear(); }

    private void Pump()
    {
        var bufs = new IntPtr[BufCount];
        var hdrs = new IntPtr[BufCount];
        int hdrSize = Marshal.SizeOf<WaveHdr>();
        for (int i = 0; i < BufCount; i++)
        {
            bufs[i] = Marshal.AllocHGlobal(BufSamples * 2);
            hdrs[i] = Marshal.AllocHGlobal(hdrSize);
            var h = new WaveHdr { lpData = bufs[i], dwBufferLength = BufSamples * 2 };
            Marshal.StructureToPtr(h, hdrs[i], false);
            waveOutPrepareHeader(_h, hdrs[i], hdrSize);
        }
        var samples = new short[BufSamples];
        var mix = new double[BufSamples];
        bool first = true;
        int idx = 0;
        try
        {
            while (_run)
            {
                var hdr = Marshal.PtrToStructure<WaveHdr>(hdrs[idx]);
                if (!first && (hdr.dwFlags & 1) == 0) { Thread.Sleep(3); continue; }   // WHDR_DONE not set yet: still playing
                Render(mix);
                for (int i = 0; i < BufSamples; i++) samples[i] = (short)(Math.Clamp(mix[i], -1, 1) * 32000);
                Marshal.Copy(samples, 0, bufs[idx], BufSamples);
                hdr.dwFlags &= ~1u;
                Marshal.StructureToPtr(hdr, hdrs[idx], false);
                waveOutWrite(_h, hdrs[idx], hdrSize);
                idx = (idx + 1) % BufCount;
                if (idx == 0) first = false;
            }
        }
        finally
        {
            waveOutReset(_h);
            for (int i = 0; i < BufCount; i++)
            {
                waveOutUnprepareHeader(_h, hdrs[i], hdrSize);
                Marshal.FreeHGlobal(bufs[i]); Marshal.FreeHGlobal(hdrs[i]);
            }
            waveOutClose(_h);
            _h = IntPtr.Zero;
        }
    }

    private void Render(double[] mix)
    {
        Array.Clear(mix);
        lock (_lock)
        {
            for (int vi = _voices.Count - 1; vi >= 0; vi--)
            {
                var v = _voices[vi];
                double dt = 1.0 / Rate;
                double growA = Math.Pow(v.Peak / Floor, dt / Attack);
                double decayLen = v.Total - Attack;
                double decayMul = Math.Pow(Floor / v.Peak, dt / decayLen);
                double f1 = v.Freq / Rate, f2 = v.Freq * 2 / Rate;
                double pos = v.Pos;
                double gain = pos < Attack ? Floor * Math.Pow(v.Peak / Floor, pos / Attack) : v.Peak * Math.Pow(Floor / v.Peak, (pos - Attack) / decayLen);
                int n = 0;
                for (; n < BufSamples; n++)
                {
                    if (pos >= v.Total) break;
                    double tri = 4 * Math.Abs(v.P1 - Math.Floor(v.P1 + 0.5)) - 1;
                    double sin = Math.Sin(2 * Math.PI * v.P2);
                    mix[n] += (tri + sin) * gain;
                    v.P1 += f1; if (v.P1 >= 1) v.P1 -= 1;
                    v.P2 += f2; if (v.P2 >= 1) v.P2 -= 1;
                    gain *= pos < Attack ? growA : decayMul;
                    pos += dt;
                }
                v.Pos = pos;
                if (pos >= v.Total) _voices.RemoveAt(vi);
            }
        }
    }

    public void Dispose()
    {
        if (!_run) return;
        _run = false;
        _thread?.Join(500);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveFormat
    {
        public ushort wFormatTag, nChannels; public uint nSamplesPerSec, nAvgBytesPerSec; public ushort nBlockAlign, wBitsPerSample, cbSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHdr
    {
        public IntPtr lpData; public uint dwBufferLength, dwBytesRecorded; public IntPtr dwUser; public uint dwFlags, dwLoops; public IntPtr lpNext, reserved;
    }

    [DllImport("winmm.dll")] private static extern int waveOutOpen(out IntPtr h, int device, ref WaveFormat fmt, IntPtr cb, IntPtr inst, int flags);
    [DllImport("winmm.dll")] private static extern int waveOutClose(IntPtr h);
    [DllImport("winmm.dll")] private static extern int waveOutReset(IntPtr h);
    [DllImport("winmm.dll")] private static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] private static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] private static extern int waveOutWrite(IntPtr h, IntPtr hdr, int size);
}
