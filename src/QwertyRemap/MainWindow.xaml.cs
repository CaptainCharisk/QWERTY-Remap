using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using QwertyRemap.Core;

namespace QwertyRemap;

public sealed class NoteRow : INotifyPropertyChanged
{
    public int Midi { get; init; }
    public string Name => Piano.Name(Midi);
    public string Roblox => RobloxMap.Describe(Midi);
    private string _keyText = "-";
    public string KeyText { get => _keyText; set { _keyText = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(KeyText))); } }
    public event PropertyChangedEventHandler? PropertyChanged;
}

public sealed class TrackItem
{
    public int Index { get; init; }
    public string Text { get; init; } = "";
    public bool Use { get; set; }
}

public partial class MainWindow : Window
{
    private const int HotkeyId = 0x5152;
    private readonly PianoEngine _engine;
    private readonly AppSettings _settings = Storage.LoadSettings();
    private readonly ObservableCollection<NoteRow> _rows = new();
    private readonly ObservableCollection<TrackItem> _tracks = new();
    private Layout _layout = Layout.Default();
    private bool _dirty, _loading = true, _capturing;
    private MidiSong? _song;
    private string _songName = "song";
    private ConvertResult? _result;
    private string _sheet = "";

    // preview player
    private readonly MidiOut _midi = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(8) };
    private readonly Stopwatch _clock = new();
    private int _nextGroup;
    private double _offset, _speed = 1;
    private List<SheetToken> _tokens = new();
    private int[] _groupToken = Array.Empty<int>();
    private readonly Dictionary<int, Run> _tokenRuns = new();
    private Run? _curRun;
    private static readonly Brush CurBg = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x3D, 0xDC, 0x84));
    private static readonly Brush WarnFg = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xC9, 0x86, 0x00));
    private static readonly Brush BadFg = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xD3, 0x33, 0x33));
    private static readonly Brush BarFg = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x1F, 0x6F, 0xD0));
    private static readonly Brush SlotFg = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xAA, 0xAA, 0xAA));
    private readonly List<(double Until, int Note)> _lit = new();

    public MainWindow()
    {
        InitializeComponent();
        var ver = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        if (ver != null) Title = $"QWERTY-Remap v{ver.Major}.{ver.Minor}.{ver.Build}";
        _engine = new PianoEngine(a => Dispatcher.BeginInvoke(a));
        _engine.NoteChanged += OnNoteChanged;
        _engine.StopRequested += () => { if (_engine.Running) StopPlaying(); };

        NotesList.ItemsSource = _rows;
        TrackList.ItemsSource = _tracks;
        for (int m = Layout.LowNote; m <= Layout.HighNote; m++) _rows.Add(new NoteRow { Midi = m });
        EditKeys.KeyClicked += OnEditKeyClicked;
        EditPiano.NoteClicked += OnPianoNoteClicked;
        _timer.Tick += PreviewTick;

        BlockCheck.IsChecked = _settings.BlockOtherKeys;
        HoldBox.Text = _settings.ModifierHoldMs.ToString();
        HelpText.Text =
            "1. Layout tab: every note (A0 to C8) is on one key. The default is the EK398 layout. Click a note, press 'Assign key', then press the key you want. Layouts can be saved, imported and exported.\n\n" +
            "2. Play tab: click Start, click into the Roblox window (the piano), and press your keys. Every other key is disabled while it runs so nothing types into chat. Press Pause or click Stop to get your keyboard back (Alt+F4 and Windows keys are disabled while running - use the mouse).\n\n" +
            "3. MIDI converter tab: open a .mid file, choose a difficulty and tracks, and the sheet is written with YOUR keys. Use Play preview to hear it and see which keys to press.\n\n" +
            "Notation: one token = one note, [ ] = a chord. Extended: one slot per 16th note, '-' = an empty slot. Keys named with more than one character (or the characters [ ] - | { }) are written in braces, e.g. {Enter} {N7}.\n\n" +
            "Roblox key scheme: C2-C7 plain keys, sharps = Shift + the key below, A0-B1 and C#7-C8 = Ctrl + key.";

        LoadProfileList(_settings.Profile);
        _loading = false;
        Closing += (_, _) => { SaveSettings(); _timer.Stop(); _midi.Dispose(); _engine.Dispose(); };
        SourceInitialized += (_, _) =>
        {
            var src = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            src?.AddHook(WndProc);
            Native.RegisterHotKey(new WindowInteropHelper(this).Handle, HotkeyId, Native.MOD_NOREPEAT, 0x13);   // Pause starts/stops from anywhere
        };
        UpdateStatus();
        var args = Environment.GetCommandLineArgs();
        if (args.Length > 1 && File.Exists(args[1])) Loaded += (_, _) => { Tabs.SelectedIndex = 2; LoadMidi(args[1]); };
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Native.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            if (!_engine.Running) StartPlaying();   // while running the keyboard hook handles Pause itself
        }
        return IntPtr.Zero;
    }

    // ------------------------------------------------------------------ play
    private void StartBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_engine.Running) StopPlaying(); else StartPlaying();
    }

    private void StartPlaying()
    {
        if (_capturing) CancelAssign();
        StopPreview();
        try
        {
            ApplySettingsToEngine();
            _engine.Start(_layout);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "QWERTY-Remap", MessageBoxButton.OK, MessageBoxImage.Error); return; }
        PlayKeys.ClearPressed(); PlayPiano.ClearPressed();
        StartBtn.Content = "Stop";
        UpdateStatus();
    }

    private void StopPlaying()
    {
        _engine.Stop();
        StartBtn.Content = "Start";
        PlayKeys.ClearPressed(); PlayPiano.ClearPressed();
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        if (_engine.Running)
        {
            StatusText.Text = _engine.BlockOtherKeys ? "RUNNING - every other key is disabled" : "RUNNING";
            StatusText.Foreground = System.Windows.Media.Brushes.SeaGreen;
        }
        else { StatusText.Text = "Stopped - keys act normally"; StatusText.Foreground = System.Windows.Media.Brushes.Gray; }
        LayoutText.Text = "Layout: " + _layout.Name + (_dirty ? " (unsaved changes)" : "") + "   -   Pause key starts and stops";
    }

    private void OnNoteChanged(int note, string keyId, bool down)
    {
        PlayKeys.SetPressed(keyId, down);
        PlayPiano.SetPressed(note, down);
        if (down) LastNoteText.Text = $"{Piano.Name(note)} (MIDI {note})   ->   Roblox: {RobloxMap.Describe(note)}";
    }

    private void Setting_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        ApplySettingsToEngine();
        UpdateStatus();
    }

    private void ApplySettingsToEngine()
    {
        _engine.BlockOtherKeys = BlockCheck.IsChecked == true;
        _engine.ModifierHoldMs = int.TryParse(HoldBox.Text, out int ms) ? Math.Clamp(ms, 0, 200) : 0;
    }

    private void SaveSettings()
    {
        _settings.Profile = _layout.Name;
        _settings.BlockOtherKeys = BlockCheck.IsChecked == true;
        _settings.ModifierHoldMs = int.TryParse(HoldBox.Text, out int ms) ? ms : 0;
        try { Storage.SaveSettings(_settings); } catch { }
    }

    private void Tabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source != Tabs) return;
        if (_capturing) CancelAssign();
        if (Tabs.SelectedIndex != 2) StopPreview();
    }

    // ------------------------------------------------------------------ layout editor
    private void LoadProfileList(string select)
    {
        _loading = true;
        var names = Storage.ProfileNames();
        ProfileBox.ItemsSource = names;
        if (!names.Contains(select)) select = Layout.DefaultName;
        ProfileBox.SelectedItem = select;
        _layout = Storage.LoadProfile(select);
        _dirty = false;
        _loading = false;
        RefreshLayoutViews();
    }

    private void RefreshLayoutViews()
    {
        var map = _layout.Notes;
        foreach (var r in _rows) r.KeyText = map.TryGetValue(r.Midi, out var k) ? KeyTable.LabelOf(k) : "-";
        EditKeys.SetLayout(_layout);
        PlayKeys.SetLayout(_layout);
        PreviewKeys.SetLayout(_layout);
        EditPiano.SetLayout(_layout); PlayPiano.SetLayout(_layout); PreviewPiano.SetLayout(_layout);
        int missing = 88 - map.Count;
        LayoutInfo.Text = missing == 0 ? $"All 88 notes have a key.   Layout: {_layout.Name}{(_dirty ? "  (unsaved)" : "")}"
                                       : $"{missing} note(s) have no key yet.   Layout: {_layout.Name}{(_dirty ? "  (unsaved)" : "")}";
        UpdateStatus();
        if (_song != null) Reconvert();
    }

    private bool ConfirmDiscard() =>
        !_dirty || MessageBox.Show(this, "You have unsaved changes to this layout. Discard them?", "QWERTY-Remap", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    private void ProfileBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ProfileBox.SelectedItem is not string name) return;
        if (!ConfirmDiscard()) { _loading = true; ProfileBox.SelectedItem = _layout.Name; _loading = false; return; }
        _layout = Storage.LoadProfile(name);
        _dirty = false;
        RefreshLayoutViews();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_layout.Name == Layout.DefaultName) { SaveAs_Click(sender, e); return; }
        try { Storage.SaveProfile(_layout); _dirty = false; RefreshLayoutViews(); AssignMsg.Text = "Saved."; }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "QWERTY-Remap"); }
    }

    private void SaveAs_Click(object sender, RoutedEventArgs e)
    {
        string? name = Prompt.Ask(this, "Name for this layout:", _layout.Name == Layout.DefaultName ? "My layout" : _layout.Name);
        if (string.IsNullOrWhiteSpace(name)) return;
        name = name.Trim();
        if (name == Layout.DefaultName) { MessageBox.Show(this, "That name is reserved for the built-in layout."); return; }
        _layout.Name = name;
        try { Storage.SaveProfile(_layout); } catch (Exception ex) { MessageBox.Show(this, ex.Message, "QWERTY-Remap"); return; }
        _dirty = false;
        LoadProfileList(name);
        AssignMsg.Text = "Saved as '" + name + "'.";
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_layout.Name == Layout.DefaultName) { MessageBox.Show(this, "The built-in default cannot be deleted."); return; }
        if (MessageBox.Show(this, $"Delete the saved layout '{_layout.Name}'?", "QWERTY-Remap", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        Storage.DeleteProfile(_layout.Name);
        LoadProfileList(Layout.DefaultName);
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Layout (*.json)|*.json", Title = "Import a layout" };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            var l = Layout.FromJson(File.ReadAllText(dlg.FileName));
            if (l.Name == Layout.DefaultName) l.Name = "Imported";
            Storage.SaveProfile(l);
            LoadProfileList(l.Name);
            AssignMsg.Text = $"Imported '{l.Name}' ({l.Notes.Count} notes).";
        }
        catch (Exception ex) { MessageBox.Show(this, "Could not import that file: " + ex.Message, "QWERTY-Remap"); }
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "Layout (*.json)|*.json", FileName = _layout.Name.Replace(' ', '-') + ".json", Title = "Export this layout" };
        if (dlg.ShowDialog(this) != true) return;
        File.WriteAllText(dlg.FileName, _layout.ToJson());
        AssignMsg.Text = "Exported.";
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmDiscard()) return;
        _layout = Layout.Default();
        _dirty = false;
        _loading = true; ProfileBox.SelectedItem = Layout.DefaultName; _loading = false;
        RefreshLayoutViews();
    }

    private void NotesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (NotesList.SelectedItem is NoteRow r && _layout.Notes.TryGetValue(r.Midi, out var k)) EditKeys.Selected = k;
        else EditKeys.Selected = null;
        EditPiano.Selected = (NotesList.SelectedItem as NoteRow)?.Midi;
    }

    private void OnEditKeyClicked(string keyId)
    {
        if (_capturing) return;
        var hit = _layout.Notes.Where(p => p.Value == keyId).Select(p => (int?)p.Key).FirstOrDefault();
        if (hit is int n)
        {
            var row = _rows.First(r => r.Midi == n);
            NotesList.SelectedItem = row; NotesList.ScrollIntoView(row);
            AssignMsg.Text = $"{KeyTable.LabelOf(keyId)} plays {Piano.Name(n)}.";
        }
        else { NotesList.SelectedItem = null; EditKeys.Selected = keyId; AssignMsg.Text = $"{KeyTable.LabelOf(keyId)} has no note. Select a note and use 'Assign key' to put one here."; }
    }

    private void OnPianoNoteClicked(int note)
    {
        if (_capturing) return;
        var row = _rows.First(r => r.Midi == note);
        NotesList.SelectedItem = row; NotesList.ScrollIntoView(row);
        AssignMsg.Text = _layout.Notes.TryGetValue(note, out var k) ? $"{Piano.Name(note)} is on {KeyTable.LabelOf(k)}." : $"{Piano.Name(note)} has no key yet - click 'Assign key'.";
    }

    private void Assign_Click(object sender, RoutedEventArgs e)
    {
        if (_capturing) { CancelAssign(); return; }
        if (NotesList.SelectedItem is not NoteRow row) { AssignMsg.Text = "Select a note in the list first."; return; }
        if (_engine.Running) { AssignMsg.Text = "Stop the piano first (Play tab)."; return; }
        _capturing = true;
        AssignBtn.Content = "Cancel";
        AssignMsg.Text = $"Press the key you want for {row.Name} ...  (click Cancel to abort)";
        _engine.BeginCapture(id =>
        {
            _capturing = false;
            AssignBtn.Content = "Assign key";
            string swap = _layout.Assign(row.Midi, id);
            _dirty = true;
            RefreshLayoutViews();
            EditKeys.Selected = id;
            AssignMsg.Text = $"{row.Name} is now on {KeyTable.LabelOf(id)}. {swap}";
            Activate();
        });
    }

    private void CancelAssign()
    {
        _engine.CancelCapture();
        _capturing = false;
        AssignBtn.Content = "Assign key";
        AssignMsg.Text = "";
    }

    private void ClearKey_Click(object sender, RoutedEventArgs e)
    {
        if (NotesList.SelectedItem is not NoteRow row) return;
        if (_layout.Notes.Remove(row.Midi)) { _dirty = true; RefreshLayoutViews(); AssignMsg.Text = $"{row.Name} no longer has a key."; }
    }

    // ------------------------------------------------------------------ converter
    private ConvertOptions BuildOptions() => new()
    {
        Tracks = _tracks.Where(t => t.Use).Select(t => t.Index).ToHashSet(),
        Transpose = int.TryParse(TransposeBox.Text, out int t) ? t : 0,
        Level = LevelBox.SelectedIndex + 1,
        Style = StyleBox.SelectedIndex == 0 ? NotationStyle.Extended : NotationStyle.Standard,
        BarLines = BarsCheck.IsChecked == true,
        NoteNames = LabelBox.SelectedIndex == 1,
    };

    private void OpenMidi_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "MIDI files (*.mid;*.midi)|*.mid;*.midi", Title = "Open a MIDI file" };
        if (dlg.ShowDialog(this) != true) return;
        LoadMidi(dlg.FileName);
    }

    private void LoadMidi(string path)
    {
        try { _song = MidiSong.Load(path); }
        catch (Exception ex) { MessageBox.Show(this, "Could not read that file: " + ex.Message, "QWERTY-Remap"); return; }
        StopPreview();
        _songName = Path.GetFileNameWithoutExtension(path);
        MidiName.Text = Path.GetFileName(path);
        _loading = true;
        _tracks.Clear();
        for (int i = 0; i < _song.Tracks.Count; i++)
        {
            var t = _song.Tracks[i];
            if (t.Notes.Count == 0) continue;
            _tracks.Add(new TrackItem { Index = i, Use = !t.IsDrums, Text = $"{t.Name}  ({t.Notes.Count} notes, {Piano.Name(t.Lowest)}-{Piano.Name(t.Highest)}){(t.IsDrums ? " drums" : "")}" });
        }
        TransposeBox.Text = Converter.AutoTranspose(_song, _tracks.Where(t => t.Use).Select(t => t.Index).ToHashSet()).ToString();
        _loading = false;
        Reconvert();
    }

    private void ConvOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading || _song == null) return;
        Reconvert();
    }

    private void AutoTranspose_Click(object sender, RoutedEventArgs e)
    {
        if (_song == null) return;
        TransposeBox.Text = Converter.AutoTranspose(_song, _tracks.Where(t => t.Use).Select(t => t.Index).ToHashSet()).ToString();
    }

    private void Reconvert()
    {
        if (_song == null || _loading) return;
        StopPreview();
        var o = BuildOptions();
        var conv = new Converter(_layout);
        _result = conv.Convert(_song, o);
        _sheet = conv.Notation(_song, _result, o);
        _tokens = conv.Tokens(_song, _result, o);
        RenderSheet(o.Style == NotationStyle.Standard);
        var s = _result.Stats;
        var dur = TimeSpan.FromSeconds(s.Duration);
        double ch = Math.Max(s.Chords, 1);
        StatsText.Text = $"Notes kept {s.Kept} of {s.RawNotes}   |   outside A0-C8 (folded) {s.Folded}   |   no key in your layout {s.Unmapped}   |   " +
                         $"strained chords {100 * s.Strained / ch:0.0}%   impossible chords {100 * s.Infeasible / ch:0.0}%   |   difficulty {s.Score:0} per 1000 notes   |   length {dur.Minutes}:{dur.Seconds:00}";
    }

    private void CopySheet_Click(object sender, RoutedEventArgs e)
    {
        if (_sheet.Length == 0) return;
        try { Clipboard.SetText(_sheet); StatsText.Text = "Copied the sheet (" + _sheet.Length + " characters) as one line."; }
        catch (Exception ex) { MessageBox.Show(this, "Clipboard error: " + ex.Message); }
    }

    private void SaveSheet_Click(object sender, RoutedEventArgs e)
    {
        if (_sheet.Length == 0) return;
        var dlg = new SaveFileDialog { Filter = "Text (*.txt)|*.txt", FileName = _songName + "_sheet.txt" };
        if (dlg.ShowDialog(this) == true) File.WriteAllText(dlg.FileName, _sheet + Environment.NewLine);
    }

    // ---- sheet tokens ---------------------------------------------------------------------------------
    private void RenderSheet(bool spaced)
    {
        var para = new Paragraph();
        _tokenRuns.Clear(); _curRun = null;
        _groupToken = new int[_result?.Groups.Count ?? 0];
        var slots = new System.Text.StringBuilder();
        void FlushSlots() { if (slots.Length > 0) { para.Inlines.Add(new Run(slots.ToString()) { Foreground = SlotFg }); slots.Clear(); } }
        for (int i = 0; i < _tokens.Count; i++)
        {
            var t = _tokens[i];
            if (t.Kind == TokenKind.Slot) { slots.Append(t.Text); continue; }
            FlushSlots();
            if (t.Kind == TokenKind.Bar) { para.Inlines.Add(new Run(spaced ? " | " : "|") { Foreground = BarFg, FontWeight = FontWeights.Bold }); continue; }
            var run = new Run(t.Text) { Tag = i };
            if (t.Grade == 2) run.Foreground = BadFg; else if (t.Grade == 1) run.Foreground = WarnFg;
            run.ToolTip = string.Join(" ", t.Notes.Select(Piano.Name)) + (t.Notes.Count > 1 ? $"   reach {t.Span:0.0}" : "");
            _tokenRuns[i] = run;
            para.Inlines.Add(run);
            if (spaced) para.Inlines.Add(new Run(" "));
            for (int g = Math.Max(0, t.Group); g <= t.LastGroup && g < _groupToken.Length; g++) _groupToken[g] = i;
        }
        FlushSlots();
        SheetView.Document.Blocks.Clear();
        SheetView.Document.Blocks.Add(para);
    }

    private void SetCurrent(int group)
    {
        if (_curRun != null) _curRun.Background = null;
        _curRun = null;
        if (group < 0 || group >= _groupToken.Length) return;
        if (_tokenRuns.TryGetValue(_groupToken[group], out var run))
        {
            run.Background = CurBg; _curRun = run;
            run.BringIntoView();
        }
    }

    private void SheetView_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (!SheetView.Selection.IsEmpty) return;
        var pos = SheetView.GetPositionFromPoint(e.GetPosition(SheetView), false);
        if (pos?.Parent is Run r && r.Tag is int ti && _tokens[ti].Group >= 0) StartPreview(_tokens[ti].Group);
    }

    // ---- preview (Windows MIDI synth + key highlighting) ------------------------------------------------
    private void Preview_Click(object sender, RoutedEventArgs e)
    {
        if (_timer.IsEnabled) { StopPreview(); return; }
        StartPreview(0);
    }

    private void StartPreview(int fromGroup)
    {
        if (_result == null || _result.Groups.Count == 0) return;
        if (_engine.Running) StopPlaying();
        StopPreview();
        if (!_midi.Open()) { MessageBox.Show(this, "No MIDI output device is available - the keys will still light up."); }
        _speed = SpeedBox.SelectedItem is ComboBoxItem it && double.TryParse(((string)it.Content).TrimEnd('%'), out var pct) ? pct / 100 : 1;
        _nextGroup = Math.Clamp(fromGroup, 0, _result.Groups.Count - 1); _lit.Clear();
        _offset = _result.Groups[_nextGroup].Sec - 0.4;
        _clock.Restart(); _timer.Start();
        PreviewBtn.Content = "Stop preview";
    }

    private void StopPreview()
    {
        if (!_timer.IsEnabled && _lit.Count == 0) return;
        _timer.Stop(); _midi.AllOff(); _lit.Clear(); PreviewKeys.ClearPressed(); PreviewPiano.ClearPressed();
        SetCurrent(-1);
        PreviewBtn.Content = "Play preview";
    }

    private void SetLit(int n, bool on)
    {
        PreviewPiano.SetPressed(n, on);
        if (_layout.Notes.TryGetValue(n, out var key)) PreviewKeys.SetPressed(key, on);
    }

    private void PreviewTick(object? sender, EventArgs e)
    {
        if (_result == null) { StopPreview(); return; }
        double t = _offset + _clock.Elapsed.TotalSeconds * _speed;
        var g = _result.Groups;
        while (_nextGroup < g.Count && g[_nextGroup].Sec <= t)
        {
            int gi = _nextGroup++;
            var grp = g[gi];
            SetCurrent(gi);
            foreach (int n in grp.Notes)
            {
                SetLit(n, true);
                _midi.NoteOn(n);
                _lit.Add((grp.Sec + Math.Max(0.12, Math.Min(grp.Duration, 1.5)), n));
            }
        }
        for (int i = _lit.Count - 1; i >= 0; i--)
        {
            if (_lit[i].Until > t) continue;
            int n = _lit[i].Note; _lit.RemoveAt(i);
            _midi.NoteOff(n);
            if (!_lit.Any(l => l.Note == n)) SetLit(n, false);
        }
        if (_nextGroup >= g.Count && _lit.Count == 0) StopPreview();
    }
}
