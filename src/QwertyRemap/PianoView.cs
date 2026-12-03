using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QwertyRemap.Core;

namespace QwertyRemap;

/// <summary>The real piano (A0-C8): white keys in a row, black keys on top. Each key shows the computer key mapped to it.</summary>
public sealed class PianoView : Canvas
{
    private const double WW = 20, WH = 110, BW = 13, BH = 66;
    private sealed record Tile(Border Box, TextBlock Key);
    private readonly Dictionary<int, Tile> _tiles = new();
    private readonly HashSet<int> _pressed = new();
    private Layout _layout = Layout.Default();
    private int? _selected;

    public event Action<int>? NoteClicked;

    private static readonly Brush WhiteBg = Brushes.White;
    private static readonly Brush BlackBg = new SolidColorBrush(Color.FromRgb(0x2A, 0x2F, 0x3A));
    private static readonly Brush Lit = new SolidColorBrush(Color.FromRgb(0x3D, 0xDC, 0x84));
    private static readonly Brush Edge = new SolidColorBrush(Color.FromRgb(0x77, 0x77, 0x77));
    private static readonly Brush Missing = new SolidColorBrush(Color.FromRgb(0xE8, 0xE8, 0xE8));

    public PianoView()
    {
        int white = 0;
        var whiteBoxes = new List<(int Note, Border Box)>();
        var blackBoxes = new List<(int Note, Border Box)>();
        for (int n = Layout.LowNote; n <= Layout.HighNote; n++)
        {
            bool black = Piano.IsBlack(n);
            var key = new TextBlock { FontSize = 8, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 3) };
            var title = new TextBlock { FontSize = 8, TextAlignment = TextAlignment.Center, Foreground = Brushes.Gray, Margin = new Thickness(0, 0, 0, 1) };
            var panel = new DockPanel();
            if (!black && n % 12 == 0) { DockPanel.SetDock(title, Dock.Top); title.Text = Piano.Name(n); panel.Children.Add(title); }
            panel.Children.Add(key);
            var box = new Border { BorderBrush = Edge, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(0, 0, 3, 3), Child = panel, ToolTip = Piano.Name(n) };
            int note = n;
            box.MouseLeftButtonDown += (_, _) => NoteClicked?.Invoke(note);
            if (black)
            {
                box.Width = BW; box.Height = BH; SetLeft(box, white * WW - BW / 2); SetTop(box, 0); SetZIndex(box, 2);
                blackBoxes.Add((n, box));
            }
            else
            {
                box.Width = WW; box.Height = WH; SetLeft(box, white * WW); SetTop(box, 0);
                white++;
                whiteBoxes.Add((n, box));
            }
            Children.Add(box);
            _tiles[n] = new Tile(box, key);
        }
        Width = white * WW + 2; Height = WH + 2;
        Refresh();
    }

    public void SetLayout(Layout l) { _layout = l; Refresh(); }

    public int? Selected { get => _selected; set { _selected = value; Refresh(); } }

    public void SetPressed(int note, bool down)
    {
        if (down) _pressed.Add(note); else _pressed.Remove(note);
        if (_tiles.TryGetValue(note, out var t)) Paint(note, t);
    }

    public void ClearPressed() { _pressed.Clear(); Refresh(); }

    private void Refresh() { foreach (var (n, t) in _tiles) Paint(n, t); }

    private static string Short(string label) => label switch
    {
        "Space" => "Spc", "Enter" => "Ent", "NEnter" => "NEnt", "Bksp" => "Bks", "Caps" => "Cap", "Right" => "Rgt", "Left" => "Lft", "Down" => "Dwn",
        _ => label.Length > 4 ? label[..4] : label,
    };

    private void Paint(int n, Tile t)
    {
        bool black = Piano.IsBlack(n);
        bool has = _layout.Notes.TryGetValue(n, out var id);
        t.Key.Text = has ? Short(KeyTable.LabelOf(id!)) : "";
        bool lit = _pressed.Contains(n);
        t.Box.Background = lit ? Lit : !has ? (black ? Brushes.DimGray : Missing) : black ? BlackBg : WhiteBg;
        t.Key.Foreground = lit ? Brushes.Black : black ? Brushes.White : Brushes.Black;
        bool sel = _selected == n;
        t.Box.BorderBrush = sel ? Brushes.DarkOrange : Edge;
        t.Box.BorderThickness = new Thickness(sel ? 3 : 1);
    }
}
