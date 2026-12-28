// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Possibly duplicate pages and whole documents: note and comparison side by side
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

public partial class Editor
{
    // All possibly duplicate ones in the order of the documents
    Page[] DuplicatesInOrder()
    {
        return workspace.Pages.Where(duplicate.ContainsKey).ToArray();
    }

    // A completely identical document only counts once here
    Page[] DuplicatePlaces()
    {
        return DuplicatesInOrder()
            .GroupBy(x => workspace.DocOf(x))
            .SelectMany(g => wholeDuplicates.ContainsKey(g.Key) ? g.Take(1) : g)
            .ToArray();
    }

    string SameAs(Doc d)
    {
        return Lang.T("Same as document {0}", Docs.IndexOf(wholeDuplicates[d]) + 1);
    }

    // The note for the whole document is there once, in the image of the first visible page; otherwise null
    string WholeHintHere(Doc d, Page s)
    {
        return wholeDuplicates.ContainsKey(d) && d.Pages.FirstOrDefault(x => !x.Omitted && !Hidden(x)) == s ? SameAs(d) : null;
    }

    // Lies on top of the image like the note on a page, so it moves nothing
    UIElement WholeDuplicateHint(Doc d)
    {
        var content = new StackPanel();
        content.Children.Add(
            new TextBlock
            {
                Text = SameAs(d),
                Foreground = Brushes.White,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 4),
            }
        );
        var gone = AddButton(
            content,
            Lang.T("Leave out"),
            Lang.T("None of the pages of this document go into the PDF. “Undo” brings them back"),
            () => Omit(d.Visible)
        );
        var compare = AddButton(
            content,
            Lang.T("Compare"),
            Lang.T("Both documents side by side, with “Keep both” (Ctrl+D)"),
            () => CompareDuplicates(d.Visible.FirstOrDefault())
        );
        foreach (var x in new[] { gone, compare })
        {
            x.Focusable = false;
            x.FontSize = 12;
            x.MinHeight = 0;
            x.Padding = new Thickness(4, 1, 4, 1);
            x.Margin = new Thickness(0, 0, 0, 4);
        }
        var notice = new Border
        {
            Background = Hue("#C4651B"),
            VerticalAlignment = VerticalAlignment.Top,
            Padding = new Thickness(34, 1, 6, 1),
            Cursor = Cursors.Arrow,
            Child = content,
        };
        notice.MouseLeftButtonDown += (o, e) => e.Handled = true; // otherwise dragging starts
        return notice;
    }

    // Both are wanted: the note disappears, "Rückgängig" brings it back
    public void KeepBoth(Doc d)
    {
        Doc others;
        if (!workspace.WholeDuplicates().TryGetValue(d, out others))
            return;
        Remember(Lang.T("Both kept"));
        // what is itself duplicated in the other document stays reported
        var same = workspace.Duplicates();
        foreach (var s in d.Visible.Concat(others.Visible.Where(x => !same.ContainsKey(x))).ToArray())
            s.NoDuplicate = true;
        Draw();
    }

    public void KeepBoth(Page s)
    {
        Page others;
        if (!workspace.Duplicates().TryGetValue(s, out others))
            return;
        Remember(Lang.T("Both kept"));
        s.NoDuplicate = others.NoDuplicate = true;
        Draw();
    }

    // Shows s beside the page it matches, then the next one. null = start with the first
    public Window CompareDuplicates(Page s)
    {
        s = s ?? DuplicatesInOrder().FirstOrDefault();
        if (s == null || !duplicate.ContainsKey(s))
        {
            Report(Lang.T("No duplicate pages found."));
            return null;
        }
        var window = new Window
        {
            Title = Lang.T("Maybe duplicate"),
            Owner = this,
            Width = Math.Min(1200, SystemParameters.WorkArea.Width),
            Height = SystemParameters.WorkArea.Height * 0.95,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Hue("#F3F4F6"),
            FontFamily = FontFamily,
            FontSize = 14,
        };
        var content = new DockPanel { Margin = new Thickness(12, 10, 12, 12) };
        window.Content = content;
        var top = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        DockPanel.SetDock(top, Dock.Top);
        content.Children.Add(top);
        var position = Position();
        Action<int> turnPage = null;
        // only for whole documents; the space remains, otherwise it jumps when moving on
        var back = AddButton(top, "◀", Lang.T("Previous page in both documents (left arrow)"), () => turnPage(-1));
        top.Children.Add(position);
        var forward = AddButton(top, "▶", Lang.T("Next page in both documents (right arrow)"), () => turnPage(1));
        var pages = new Grid();
        content.Children.Add(pages);
        var places = new TextBlock[2];
        var images2 = new Image[2];
        var omitButtons = new Button[2];
        Page others = null;
        Doc whole = null; // s belongs to this completely identical document
        var handled = new Stack<Page>(); // for Ctrl+Z in this window

        Action show = () =>
        {
            whole = workspace.DocOf(s);
            Doc sameThing;
            if (!wholeDuplicates.TryGetValue(whole, out sameThing))
                whole = null;
            var here = whole == null ? null : whole.Visible;
            int number = whole == null ? 0 : Array.IndexOf(here, s);
            others = whole == null ? workspace.Duplicates()[s] : sameThing.Visible[number];
            var row = DuplicatePlaces();
            int positionIndex = Array.IndexOf(row, whole == null ? s : here[0]) + 1;
            position.Text =
                whole == null
                    ? Lang.T("Duplicate? {0} of {1}", positionIndex, row.Length)
                    : Lang.T("Same documents? {0} of {1}", positionIndex, row.Length);
            back.Visibility = forward.Visibility = whole != null && here.Length > 1 ? Visibility.Visible : Visibility.Hidden;
            back.IsEnabled = number > 0;
            forward.IsEnabled = whole != null && number < here.Length - 1;
            foreach (var k in omitButtons)
                k.Content = whole == null ? Lang.T("Leave this one out") : Lang.T("Leave out document");
            omitButtons[0].ToolTip =
                whole == null
                    ? Lang.T("The left page is not put into the PDF (1)")
                    : Lang.T("Leave out all pages of the left document (1)");
            omitButtons[1].ToolTip =
                whole == null
                    ? Lang.T("The right page is not put into the PDF (2, Del or Enter)")
                    : Lang.T("Leave out all pages of the right document (2, Del or Enter)");
            var both = new[] { others, s };
            for (int i = 0; i < 2; i++)
            {
                var d = workspace.DocOf(both[i]);
                places[i].Text = Lang.T("Document {0}, {1} ({2})", Docs.IndexOf(d) + 1, Caption(d, both[i]), both[i].Origin);
                images2[i].Source = PageImage.Load(both[i].Jpg, 1600);
            }
        };
        turnPage = n =>
        {
            if (whole == null)
                return;
            var here = whole.Visible;
            int number = Array.IndexOf(here, s) + n;
            if (number < 0 || number >= here.Length)
                return;
            s = here[number];
            show();
        };
        // then the next one after it, otherwise from the start, without any more it is over
        Action<Action> run = what =>
        {
            var last = whole == null ? s : whole.Visible.Last();
            var afterwards = workspace.Pages.SkipWhile(x => x != last).Skip(1).ToArray();
            handled.Push(s);
            what();
            s = afterwards.FirstOrDefault(duplicate.ContainsKey) ?? DuplicatesInOrder().FirstOrDefault();
            if (s == null)
                window.Close();
            else
                show();
        };
        Action first = () => run(() => Omit(whole == null ? new[] { others } : workspace.DocOf(others).Visible));
        Action second = () => run(() => Omit(whole == null ? new[] { s } : whole.Visible));
        Action keep = () =>
            run(() =>
            {
                if (whole == null)
                    KeepBoth(s);
                else
                    KeepBoth(whole);
            });

        for (int i = 0; i < 2; i++)
        {
            pages.ColumnDefinitions.Add(new ColumnDefinition());
            var column = new DockPanel { Margin = new Thickness(i == 0 ? 0 : 6, 0, i == 0 ? 6 : 0, 0) };
            Grid.SetColumn(column, i);
            pages.Children.Add(column);
            places[i] = new TextBlock
            {
                TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 0, 6),
            };
            DockPanel.SetDock(places[i], Dock.Top);
            column.Children.Add(places[i]);
            var space = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            DockPanel.SetDock(space, Dock.Top);
            column.Children.Add(space);
            var button = omitButtons[i] = AddButton(space, "", "", i == 0 ? first : second);
            if (i == 1)
                AsMainButton(button);
            images2[i] = new Image { VerticalAlignment = VerticalAlignment.Top };
            RenderOptions.SetBitmapScalingMode(images2[i], BitmapScalingMode.HighQuality);
            column.Children.Add(images2[i]);
        }
        AddButton(top, Lang.T("Keep both"), Lang.T("Both are wanted, the note disappears (B)"), keep);

        window.PreviewKeyDown += (o, e) =>
        {
            e.Handled = true;
            if (e.Key == Key.Escape)
                window.Close();
            else if (e.Key == Key.Left || e.Key == Key.Right)
                turnPage(e.Key == Key.Left ? -1 : 1);
            else if (e.IsRepeat)
                return; // holding the key down must not go through all of them
            else if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control)
            {
                if (handled.Count == 0 || IsScanning)
                    return;
                Undo();
                s = handled.Pop();
                if (duplicate.ContainsKey(s))
                    show();
                else
                    window.Close();
            }
            else if (e.Key == Key.D1 || e.Key == Key.NumPad1)
                first();
            else if (e.Key == Key.D2 || e.Key == Key.NumPad2 || e.Key == Key.Delete)
                second();
            else if (e.Key == Key.B)
                keep();
            else
                e.Handled = false;
        };
        window.Loaded += (o, e) =>
        {
            foreach (var k in omitButtons)
                FixWidth(k, Lang.T("Leave this one out"), Lang.T("Leave out document"));
        };
        show();
        Show(window);
        return window;
    }
}
