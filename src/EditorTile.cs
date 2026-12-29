// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// A page in the document, including the gap before it
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

public partial class Editor
{
    // Gap before page i: split and rescan
    UIElement Gap(Doc d, int i, double height)
    {
        var raster = new Grid
        {
            Width = 28,
            Height = height,
            VerticalAlignment = VerticalAlignment.Top,
        };
        raster.RowDefinitions.Add(new RowDefinition());
        raster.RowDefinitions.Add(new RowDefinition { Height = new GridLength(34) });
        Func<string, string, int, Border> field = (t, tip, line) =>
        {
            var x = new TextBlock
            {
                Text = t,
                FontSize = 17,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = Hue("#A9B1BD"),
            };
            var f = new Border
            {
                Background = Brushes.Transparent,
                CornerRadius = new CornerRadius(4),
                Child = x,
                Cursor = Cursors.Hand,
                ToolTip = tip,
            };
            Grid.SetRow(f, line);
            raster.Children.Add(f);
            f.MouseEnter += (o, e) =>
            {
                f.Background = Hue("#FFE2C9");
                x.Foreground = Hue("#C4651B");
            };
            f.MouseLeave += (o, e) =>
            {
                f.Background = Brushes.Transparent;
                x.Foreground = Hue("#A9B1BD");
            };
            return f;
        };
        if (i < d.Pages.Count && Splittable(d, d.Pages[i]))
        {
            var s = d.Pages[i];
            field(
                "✂",
                Lang.T("Split here: a new document starts with the next page (Ctrl+T on the page)"),
                0
            ).MouseLeftButtonUp += (o, e) => Split(s);
        }
        var previous = i > 0 ? d.Pages[i - 1] : null;
        var plus = field("＋", Lang.T("Rescan or insert a PDF here"), 1);
        plus.MouseLeftButtonUp += (o, e) => ScanMenuOf(plus, d, previous, null);
        return raster;
    }

    // Menu on a page (insteadOf = replace it) or on a gap (target = page before it)
    void ScanMenuOf(UIElement where, Doc d, Page target, Page insteadOf)
    {
        if (IsScanning || busy)
            return;
        var menu = Menu(where);
        if (insteadOf != null)
        {
            string text = insteadOf.Before != null ? Lang.T("Undo straightening") : Lang.T("Straighten");
            MenuEntry(menu, text, () => StraightenSelection(new[] { insteadOf }, null));
            MenuEntry(menu, Lang.T("Turn upside down"), () => Rotate(insteadOf, 180, null));
            MenuEntry(menu, Lang.T("Rotate right"), () => Rotate(insteadOf, 90, null));
            MenuEntry(menu, Lang.T("Rotate left"), () => Rotate(insteadOf, 270, null));
            if (!insteadOf.IsSeparator || !insteadOf.Omitted)
                MenuEntry(menu, Lang.T("Use as separator sheet"), async () => await UseAsSeparator(new[] { insteadOf }));
            menu.Items.Add(new Separator());
        }
        if (!NoFeeder)
            MenuEntry(
                menu,
                insteadOf == null ? Lang.T("Insert here: scan from the feeder") : Lang.T("Replace page: scan from the feeder"),
                async () => await Rescan(d, target, insteadOf, false)
            );
        if (!NoFlatbed)
            MenuEntry(
                menu,
                insteadOf == null ? Lang.T("Insert here: scan from the glass") : Lang.T("Replace page: scan from the glass"),
                async () => await Rescan(d, target, insteadOf, true)
            );
        if (insteadOf == null)
            MenuEntry(menu, Lang.T("Insert here: from a PDF file"), async () => await Append(d, target, ChoosePdf()));
        menu.IsOpen = true;
    }

    // First finish dragging, then rebuild
    void FileNow(Action run)
    {
        InWindow(() =>
        {
            dragging = false;
            run();
        });
    }

    class DrawnTile
    {
        public object[] From;
        public StackPanel Tile;
    }

    readonly Dictionary<Page, DrawnTile> tiles = new Dictionary<Page, DrawnTile>();

    // Tile of page i. If it looks like last time, the same one is used again; this saves almost all the time
    UIElement Tile(Doc d, int i)
    {
        var s = d.Pages[i];
        var previous = i > 0 ? d.Pages[i - 1] : null;
        // everything the look depends on
        var from = new object[]
        {
            d,
            previous,
            Splittable(d, s),
            s.Image,
            s.Omitted,
            s.IsSeparator,
            size.Value,
            IsScanning,
            s == newest,
            selected.Contains(s),
            Chip(s),
            s.Origin,
            Duplicate(s),
            WholeHintHere(d, s),
            Caption(d, s),
        };
        DrawnTile old;
        if (!tiles.TryGetValue(s, out old) || !old.From.SequenceEqual(from))
            tiles[s] = old = new DrawnTile { From = from, Tile = BuildTile(d, i) };
        else if (old.Tile.Parent != null)
            ((Panel)old.Tile.Parent).Children.Remove(old.Tile);
        if (s == newest)
            newTile = old.Tile;
        return old.Tile;
    }

    bool zooming; // the field with the caret must not scroll itself into view meanwhile
    double turned; // by the mouse wheel, since it was last drawn

    // Ctrl + mouse wheel: the page under the mouse stays there. Several notches in quick succession are only drawn once
    protected void Zoom(double delta, Page s, double mouse)
    {
        bool waiting = turned != 0;
        turned += delta;
        if (waiting)
            return;
        Dispatcher.BeginInvoke(
            DispatcherPriority.Background,
            new Action(() =>
            {
                double by = turned / 120 * 20;
                turned = 0;
                zooming = true;
                double height = view.ExtentHeight;
                double offset = view.VerticalOffset;
                double part = PartOfTile(s, mouse);
                size.Value += by;
                view.UpdateLayout();
                double now = PartOfTile(s, mouse);
                if (!double.IsNaN(part) && !double.IsNaN(now))
                    offset = view.VerticalOffset + (part - now) * tiles[s].Tile.ActualHeight;
                else if (height > 0)
                    offset *= view.ExtentHeight / height;
                view.ScrollToVerticalOffset(offset);
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => zooming = false));
            })
        );
    }

    // Where the mouse is on a page: 0 = at the top, 1 = at the bottom
    protected double PartOfTile(Page s, double mouse)
    {
        DrawnTile drawn;
        if (s == null || !tiles.TryGetValue(s, out drawn) || drawn.Tile.ActualHeight == 0 || !view.IsAncestorOf(drawn.Tile))
            return double.NaN;
        return (mouse - drawn.Tile.TranslatePoint(new Point(), view).Y) / drawn.Tile.ActualHeight;
    }

    void ForgetOldTiles()
    {
        var present = new HashSet<Page>(workspace.Pages);
        foreach (var s in tiles.Keys.Where(x => !present.Contains(x)).ToArray())
            tiles.Remove(s);
    }

    StackPanel BuildTile(Doc d, int i)
    {
        var s = d.Pages[i];
        double width = size.Value;
        double height = width * s.Image.PixelHeight / s.Image.PixelWidth;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        row.Children.Add(Gap(d, i, height));
        var column = new StackPanel { Width = width };
        row.Children.Add(column);
        var field = new Grid
        {
            Height = height,
            AllowDrop = true,
            Background = Brushes.White,
            Cursor = Cursors.Hand,
            ToolTip =
                s.Origin
                + "\n"
                + Lang.T("Click = view large, drag = move, box or Ctrl+click = select, Shift+click = all up to here"),
        };
        column.Children.Add(field);
        field.Children.Add(
            new Image
            {
                Source = s.Image,
                Stretch = Stretch.Fill,
                Opacity = s.Omitted ? 0.25 : 1,
            }
        );
        var edge = new Border { BorderBrush = Hue("#D0D6DE"), BorderThickness = new Thickness(1) };
        field.Children.Add(edge);
        if (s == newest)
        {
            field.Children.Add(
                new Border
                {
                    BorderBrush = Hue("#2F6FDE"),
                    BorderThickness = new Thickness(4),
                    IsHitTestVisible = false,
                }
            );
        }
        string chip = Chip(s);
        if (chip != "")
        {
            var text = new TextBlock
            {
                Text = chip,
                Foreground = Brushes.White,
                FontSize = 11.5,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            var mark = new Border
            {
                Background = Hue("#E65B6472"),
                CornerRadius = new CornerRadius(4),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(5),
                Padding = new Thickness(6, 2, 6, 2),
                IsHitTestVisible = false,
                Child = text,
            };
            if (s.Source != "")
                ColorImport(mark, text, s.Source);
            field.Children.Add(mark);
        }
        string likeWhich;
        if (!s.Omitted && duplicate.TryGetValue(s, out likeWhich) && likeWhich != null)
        {
            var notice = new Border
            {
                Background = Hue("#C4651B"),
                VerticalAlignment = VerticalAlignment.Top,
                Padding = new Thickness(34, 4, 6, 4),
                MinHeight = 32,
                ToolTip = Lang.T("Compare both pages side by side (Ctrl+D)"),
                Child = new TextBlock
                {
                    Text = likeWhich,
                    Foreground = Brushes.White,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap,
                },
            };
            notice.MouseLeftButtonDown += (o, e) => e.Handled = true; // otherwise dragging starts
            notice.MouseLeftButtonUp += (o, e) =>
            {
                e.Handled = true;
                CompareDuplicates(s);
            };
            field.Children.Add(notice);
        }
        if (WholeHintHere(d, s) != null)
            field.Children.Add(WholeDuplicateHint(d));
        if (s.Omitted)
            field.Children.Add(
                new TextBlock
                {
                    Text =
                        s.IsSeparator ? Lang.T("Separator sheet\nwill be left out")
                        : s.Dark < PageImage.EmptyLimit ? Lang.T("empty\nwill be left out")
                        : Lang.T("will be left out"),
                    TextAlignment = TextAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = Hue("#5B6472"),
                    FontWeight = FontWeights.SemiBold,
                }
            );
        bool selectedYes = selected.Contains(s);
        if (selectedYes)
            field.Children.Add(
                new Border
                {
                    BorderBrush = Hue("#2F6FDE"),
                    BorderThickness = new Thickness(4),
                    Background = Hue("#222F6FDE"),
                    IsHitTestVisible = false,
                }
            );
        var check = new Border
        {
            Width = 22,
            Height = 22,
            CornerRadius = new CornerRadius(4),
            Margin = new Thickness(7),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Background = selectedYes ? Hue("#2F6FDE") : Hue("#E6FFFFFF"),
            BorderBrush = selectedYes ? Hue("#2F6FDE") : Hue("#8A93A1"),
            BorderThickness = new Thickness(1.5),
            ToolTip = Lang.T("Select"),
            Child = selectedYes
                ? new TextBlock
                {
                    Text = "✓",
                    Foreground = Brushes.White,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                }
                : null,
        };
        check.MouseLeftButtonDown += (o, e) =>
        {
            e.Handled = true;
            Choose(s, Keyboard.Modifiers == ModifierKeys.Shift);
        };
        field.Children.Add(check);
        WireDrag(field, edge, d, s);
        var footer = new DockPanel { Margin = new Thickness(0, 3, 0, 0) };
        column.Children.Add(footer);
        var gone = PageButton(
            footer,
            s.Omitted ? Lang.T("Keep") : "✕",
            s.Omitted ? Lang.T("Keep this page after all") : Lang.T("Leave page out")
        );
        gone.Click += (o, e) => Omit(s);
        var fresh = PageButton(footer, "↻", Lang.T("Rotate, straighten or rescan this page"));
        fresh.Margin = new Thickness(0, 0, 4, 0);
        fresh.IsEnabled = !IsScanning;
        fresh.Click += (o, e) => ScanMenuOf(fresh, d, null, s);
        footer.Children.Add(
            new TextBlock
            {
                Text = Caption(d, s),
                FontSize = 12,
                Foreground = Hue("#5B6472"),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            }
        );
        return row;
    }

    static Button PageButton(DockPanel footer, string text, string tip)
    {
        var button = new Button
        {
            Content = text,
            ToolTip = tip,
            FontSize = 12,
            Padding = new Thickness(6, 1, 6, 1),
        };
        Flat(button);
        DockPanel.SetDock(button, Dock.Right);
        footer.Children.Add(button);
        return button;
    }

    // Click, drag and drop before or after another page
    void WireDrag(Grid field, Border edge, Doc d, Page s)
    {
        Point start = new Point();
        bool pressed = false;
        field.MouseEnter += (o, e) => pageUnderMouse = s;
        field.MouseLeave += (o, e) =>
        {
            if (pageUnderMouse == s)
                pageUnderMouse = null;
        };
        field.MouseLeftButtonDown += (o, e) =>
        {
            start = e.GetPosition(null);
            pressed = true;
        };
        field.MouseMove += (o, e) =>
        {
            if (!pressed || e.LeftButton != MouseButtonState.Pressed)
                return;
            var p = e.GetPosition(null) - start;
            if (Math.Abs(p.X) < 6 && Math.Abs(p.Y) < 6)
                return;
            pressed = false;
            dragging = true;
            try
            {
                DragDrop.DoDragDrop(field, new DataObject(typeof(Page), s), DragDropEffects.Move);
            }
            finally
            {
                dragging = false;
            }
        };
        field.MouseLeftButtonUp += (o, e) =>
        {
            if (!pressed)
                return;
            pressed = false;
            if (selected.Count > 0 || Keyboard.Modifiers == ModifierKeys.Control || Keyboard.Modifiers == ModifierKeys.Shift)
                Choose(s, Keyboard.Modifiers == ModifierKeys.Shift);
            else
                OpenPreview(s);
        };
        field.DragOver += (o, e) =>
        {
            if (!e.Data.GetDataPresent(typeof(Page)))
                return;
            e.Handled = true;
            e.Effects = DragDropEffects.Move;
            bool l = e.GetPosition(field).X < field.ActualWidth / 2;
            edge.BorderBrush = Hue("#C4651B");
            edge.BorderThickness = new Thickness(l ? 6 : 1, 1, l ? 1 : 6, 1);
        };
        field.DragLeave += (o, e) =>
        {
            edge.BorderBrush = Hue("#D0D6DE");
            edge.BorderThickness = new Thickness(1);
        };
        field.Drop += (o, e) =>
        {
            var x = e.Data.GetData(typeof(Page)) as Page;
            if (x == null)
                return;
            e.Handled = true;
            if (x == s)
            {
                FileNow(Draw);
                return;
            }
            bool l = e.GetPosition(field).X < field.ActualWidth / 2;
            int k = d.Pages.IndexOf(s);
            var before = l ? s : d.Pages.Skip(k + 1).FirstOrDefault(y => y != x);
            FileNow(() => Move(x, d, before));
        };
    }
}
