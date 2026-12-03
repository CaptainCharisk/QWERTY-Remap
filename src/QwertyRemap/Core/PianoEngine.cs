using System;
using System.Collections.Generic;

namespace QwertyRemap.Core;

/// <summary>Turns physical key presses into Roblox piano keystrokes using the active <see cref="Layout"/>.</summary>
public sealed class PianoEngine : IDisposable
{
    private readonly KeyboardHook _hook = new();
    private readonly KeySender _sender = new();
    private readonly Action<Action> _post;               // runs an action on the UI thread
    private Dictionary<string, int> _keyToNote = new();
    private readonly HashSet<string> _down = new();

    public PianoEngine(Action<Action> postToUi) { _post = postToUi; }

    public bool Running { get; private set; }
    public bool Capturing { get; private set; }
    public bool BlockOtherKeys { get; set; } = true;
    public int ModifierHoldMs { get => _sender.ModifierHoldMs; set => _sender.ModifierHoldMs = value; }

    /// <summary>(note, key id, isDown) - raised on the UI thread.</summary>
    public event Action<int, string, bool>? NoteChanged;
    /// <summary>The Pause key was pressed while running - raised on the UI thread.</summary>
    public event Action? StopRequested;

    public void Start(Layout layout)
    {
        if (Running) return;
        if (Capturing) CancelCapture();
        _keyToNote = layout.KeyToNote();
        _down.Clear();
        _hook.Install(OnKey);
        Running = true;
    }

    public void Stop()
    {
        if (!Running) return;
        _hook.Uninstall();
        Running = false;
        _sender.ReleaseAll();
        foreach (var id in _down)
            if (_keyToNote.TryGetValue(id, out int n)) { int note = n; string key = id; _post(() => NoteChanged?.Invoke(note, key, false)); }
        _down.Clear();
    }

    private bool OnKey(KeyEvent e)
    {
        if (e.IsPause) { if (e.Down) _post(() => StopRequested?.Invoke()); return true; }
        string? id = e.Id;
        if (id != null && _keyToNote.TryGetValue(id, out int note))
        {
            if (e.Down)
            {
                if (!_down.Add(id)) return true;              // auto-repeat of a note that is already down
                _sender.NoteDown(note);
            }
            else if (_down.Remove(id)) _sender.NoteUp(note);
            bool down = e.Down;
            _post(() => NoteChanged?.Invoke(note, id, down));
            return true;
        }
        return BlockOtherKeys;
    }

    /// <summary>Wait for the next assignable physical key, swallowing every key meanwhile. Call <see cref="CancelCapture"/> to abort.</summary>
    public void BeginCapture(Action<string> onKey)
    {
        if (Running) throw new InvalidOperationException("Stop the piano before assigning keys.");
        CancelCapture();
        Capturing = true;
        _hook.Install(e =>
        {
            if (e.IsPause) return true;
            string? id = e.Id;
            if (e.Down && id != null && KeyTable.Get(id) is { Assignable: true })
            {
                Capturing = false;
                _post(() => { _hook.Uninstall(); onKey(id); });
            }
            return true;
        });
    }

    public void CancelCapture()
    {
        if (!Capturing) return;
        Capturing = false;
        _hook.Uninstall();
    }

    public void Dispose() { Stop(); CancelCapture(); _hook.Dispose(); _sender.Dispose(); }
}
