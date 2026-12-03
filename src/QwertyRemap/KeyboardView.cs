using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using QwertyRemap.Core;

namespace QwertyRemap;

/// <summary>Draws the keyboard (EK398-style, with numpad). Each key shows the note it plays.</summary>
public sealed class KeyboardView : Canvas
{
    public const double Unit = 34;
    private sealed record Tile(KeyDef Def, Border Box, TextBlock Note, TextBlock Key);
    private readonly Dictionary<string, Tile> _tiles = new();
    private readonly HashSet<string> _pressed = new();
    private Layout _layout = Layout.Default();
    private string? _selected;

    public event Action<string>? KeyClicked;

    private static readonly Brush Unassigned = new SolidColorBrush(Color.FromRgb(0xE4, 0xE4, 0xE4));
    private static readonly Brush White = new SolidColorBrush(Color.FromRgb(0xDC, 0xEB, 0xFF));
    private static readonly Brush Sharp = new SolidColorBrush(Color.FromRgb(0x3A, 0x4A, 0x66));
    private static readonly Brush Disabled = new SolidColorBrush(Color.FromRgb(0xF1, 0xF1, 0xF1));
    private static readonly Brush Pressed = new SolidColorBrush(Color.FromRgb(0x3D, 0xDC, 0x84));
    private static readonly Brush Dark = new SolidColorBrush(Color.FromRgb(0x22, 0x22, 0x22));
    private static readonly Brush Faint = new SolidColorBrush(Color.FromRgb(0x99, 0x99, 0x99));

    public KeyboardView()
    {
        double maxX = 0, maxY = 0;
        foreach (var k in KeyTable.All)
        {
            var note = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center };
            var key = new TextBlock { FontSize = 9, TextAlignment = TextAlignment.Center };
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(note); sp.Children.Add(key);
            var box = new Border
            {
                Width = k.W * Unit - 3, Height = k.H * Unit - 3, CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromRgb(0xA8, 0xA8, 0xA8)), Child = sp,
                Cursor = k.Assignable ? Cursors.Hand : Cursors.Arrow, ToolTip = k.Label,
            };
            SetLeft(box, k.X * Unit); SetTop(box, k.Y * Unit);
            string id = k.Id;
            box.MouseLeftButtonDown += (_, _) => { if (k.Assignable) KeyClicked?.Invoke(id); };
            Children.Add(box);
            _tiles[k.Id] = new Tile(k, box, note, key);
            maxX = Math.Max(maxX, (k.X + k.W) * Unit); maxY = Math.Max(maxY, (k.Y + k.H) * Unit);
        }
        Width = maxX + 4; Height = maxY + 4;
        Refresh();
    }

    public void SetLayout(Layout l) { _layout = l; Refresh(); }

    public string? Selected
    {
        get => _selected;
        set { _selected = value; Refresh(); }
    }

    public void SetPressed(string keyId, bool down)
    {
        if (down) _pressed.Add(keyId); else _pressed.Remove(keyId);
        if (_tiles.TryGetValue(keyId, out var t)) Paint(t, KeyToNote());
    }

    public void ClearPressed() { _pressed.Clear(); Refresh(); }

    private Dictionary<string, int> KeyToNote() => _layout.KeyToNote();

    private void Refresh()
    {
        var map = KeyToNote();
        foreach (var t in _tiles.Values) Paint(t, map);
    }

    private void Paint(Tile t, Dictionary<string, int> map)
    {
        bool has = map.TryGetValue(t.Def.Id, out int note);
        t.Key.Text = t.Def.Label;
        t.Note.Text = has ? Piano.Name(note) : "";
        Brush bg, fg;
        if (_pressed.Contains(t.Def.Id)) { bg = Pressed; fg = Dark; }
        else if (!t.Def.Assignable) { bg = Disabled; fg = Faint; }
        else if (!has) { bg = Unassigned; fg = Dark; }
        else if (Piano.IsBlack(note)) { bg = Sharp; fg = Brushes.White; }
        else { bg = White; fg = Dark; }
        t.Box.Background = bg; t.Note.Foreground = fg; t.Key.Foreground = fg;
        bool sel = _selected == t.Def.Id;
        t.Box.BorderBrush = sel ? Brushes.DarkOrange : new SolidColorBrush(Color.FromRgb(0xA8, 0xA8, 0xA8));
        t.Box.BorderThickness = new Thickness(sel ? 3 : 1);
    }
}
