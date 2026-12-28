// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Tags: field to type in with suggestions, every tag is a chip in it
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

public partial class Editor
{
    Action applyTagInput; // for the field that currently has the caret
    protected Popup tagPopup; // tags in the list

    // Before sending with a key: something half typed counts as if confirmed with Enter
    void ApplyTag()
    {
        if (applyTagInput != null)
            applyTagInput();
    }

    // Existing ones that match, those starting with it first; at the end the typed one as new (Item2 = true)
    protected Tuple<string, bool>[] TagSuggestions(Doc d, string text, string[] all = null)
    {
        var same = StringComparison.CurrentCultureIgnoreCase;
        text = text.Trim();
        all = all ?? List("tags");
        var matching = all.Where(x => !d.Tags.Any(y => string.Equals(x, y, same)) && x.IndexOf(text, same) >= 0)
            .OrderBy(x =>
                string.Equals(x, text, same) ? 0
                : x.StartsWith(text, same) ? 1
                : 2
            )
            .Select(x => Tuple.Create(x, false));
        bool fresh = text != "" && !all.Concat(d.Tags).Any(x => string.Equals(x, text, same));
        return (fresh ? matching.Concat(new[] { Tuple.Create(text, true) }) : matching).ToArray();
    }

    // afterwards: after every change. inWindow: the suggestions stay below it instead of popping up.
    // everything: what there is, null = in the connected Paperless. missingText: tooltip for tags that do not exist there, they are gray then
    FrameworkElement TagField(
        Doc d,
        double width,
        Action afterwards,
        out TextBox inputBox,
        bool inWindow = false,
        Func<string[]> all = null,
        string missingText = null
    )
    {
        var field = new TextBox
        {
            MinWidth = width < 200 ? 20 : 70, // narrow: one chip and the caret in one line
            MinHeight = 24,
            MaxLength = 128,
            Margin = new Thickness(2, 0, 0, 0),
            Background = Brushes.Transparent,
            VerticalContentAlignment = VerticalAlignment.Center,
            Tag = Tuple.Create(d, "tags"),
        };
        field.SetResourceReference(Control.TemplateProperty, "nurText");
        inputBox = field;
        var inner = new WrapPanel();
        var frame = new Border
        {
            Width = width,
            MinHeight = 30,
            Background = Brushes.White,
            BorderBrush = Hue("#D5DAE1"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(2, 1, 2, 1),
            Child = inner,
            Cursor = Cursors.IBeam,
            ToolTip = Lang.T(
                "Type and press Enter to add, Backspace removes the last one. New tags are created when sending, after asking"
            ),
        };
        var lines = new StackPanel();
        var scroll = new ScrollViewer
        {
            Content = lines,
            MaxHeight = 260,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Focusable = false,
        };
        Popup flap = null;
        var offer = new Tuple<string, bool>[0];
        int mark = -1;
        Action<string> toAdd = null;

        Action chips = () =>
        {
            inner.Children.Clear();
            foreach (var x in d.Tags.ToArray())
            {
                string tag = x;
                var present = missingText == null ? new string[0] : all();
                bool missing = present.Length > 0 && !present.Contains(tag, StringComparer.CurrentCultureIgnoreCase);
                var content = new StackPanel { Orientation = Orientation.Horizontal };
                content.Children.Add(
                    new TextBlock
                    {
                        Text = tag,
                        Foreground = Hue(missing ? "#8A93A1" : "#1B2430"),
                        ToolTip = missing ? tag + "\n" + missingText : null,
                        MaxWidth = width - 50,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        VerticalAlignment = VerticalAlignment.Center,
                    }
                );
                var gone = AddButton(
                    content,
                    "✕",
                    Lang.T("Remove tag"),
                    () =>
                    {
                        toAdd(null);
                        SetTag(d, tag, false);
                        toAdd("");
                    }
                );
                Flat(gone).Padding = new Thickness(4, 0, 4, 0);
                gone.FontSize = 11;
                gone.Margin = new Thickness(2, 0, 0, 0);
                gone.Focusable = false;
                gone.Cursor = Cursors.Hand;
                inner.Children.Add(
                    new Border
                    {
                        Background = Hue("#E8F0FD"),
                        CornerRadius = new CornerRadius(4),
                        Padding = new Thickness(6, 1, 1, 1),
                        Margin = new Thickness(1),
                        MinHeight = 24,
                        Child = content,
                    }
                );
            }
            inner.Children.Add(field);
        };
        Action markSelection = () =>
        {
            for (int i = 0; i < lines.Children.Count; i++)
                ((Border)lines.Children[i]).Background = i == mark ? Hue("#E8F0FD") : Brushes.Transparent;
            if (mark >= 0 && mark < lines.Children.Count)
                ((Border)lines.Children[mark]).BringIntoView();
        };
        Action closed = () =>
        {
            mark = -1;
            if (flap == null || !flap.IsOpen)
                return;
            flap.IsOpen = false;
            menuOpen = false; // Closed only comes later
        };
        Action open = () =>
        {
            offer = TagSuggestions(d, field.Text, all == null ? null : all());
            lines.Children.Clear();
            foreach (var x in offer)
            {
                var meant = x;
                var line = new Border
                {
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(8, 5, 8, 5),
                    Cursor = Cursors.Hand,
                    Child = new TextBlock { Text = x.Item2 ? Lang.T("Create “{0}”", x.Item1) : x.Item1 },
                };
                line.MouseEnter += (s, e) =>
                {
                    mark = lines.Children.IndexOf(line);
                    markSelection();
                };
                line.MouseLeftButtonDown += (s, e) =>
                {
                    e.Handled = true;
                    toAdd(meant.Item1);
                };
                lines.Children.Add(line);
            }
            mark = field.Text.Trim() != "" && offer.Length > 0 ? 0 : -1;
            markSelection();
            if (inWindow)
                return;
            if (flap == null)
            {
                flap = new Popup
                {
                    PlacementTarget = frame,
                    Placement = PlacementMode.Bottom,
                    StaysOpen = true,
                    AllowsTransparency = true,
                    Child = ComboField(scroll, width),
                };
                // as long as it is open, nothing is redrawn
                flap.Opened += (s, e) => menuOpen = true;
                flap.Closed += (s, e) => menuOpen &= flap.IsOpen;
            }
            flap.IsOpen = offer.Length > 0;
        };
        // null = do nothing, only close the list; "" = only show again
        toAdd = tag =>
        {
            closed();
            if (tag == null)
                return;
            if (tag != "")
                SetTag(d, tag, true);
            field.Text = "";
            Unsaved |= Docs.Contains(d);
            chips();
            if (afterwards != null)
                afterwards();
            if (inWindow)
                open();
            field.Focus();
        };
        // what is highlighted, otherwise what was typed
        Action apply = () =>
        {
            string text = field.Text.Trim();
            string tag = mark >= 0 && mark < offer.Length ? offer[mark].Item1 : text;
            if (tag == "" || tag == text && d.Tags.Contains(text, StringComparer.CurrentCultureIgnoreCase))
            {
                field.Text = "";
                closed();
                return;
            }
            toAdd(tag);
        };

        field.TextChanged += (s, e) =>
        {
            if (field.Text.Trim() != "" || inWindow)
                open();
            else
                closed();
        };
        field.PreviewKeyDown += (s, e) =>
        {
            bool pending = flap != null && flap.IsOpen;
            if (e.Key == Key.Down || e.Key == Key.Up)
            {
                e.Handled = true;
                if (!pending && !inWindow)
                    open();
                mark = Math.Max(0, Math.Min(offer.Length - 1, mark + (e.Key == Key.Down ? 1 : -1)));
                markSelection();
            }
            else if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None && (mark >= 0 || field.Text.Trim() != ""))
            {
                e.Handled = true;
                apply();
            }
            else if (e.Key == Key.Tab && field.Text.Trim() != "")
                apply(); // and then on to the next field
            else if (e.Key == Key.Escape && (pending || field.Text != ""))
            {
                e.Handled = true;
                field.Text = "";
                closed();
            }
            else if (e.Key == Key.Back && field.Text == "" && d.Tags.Count > 0)
            {
                e.Handled = true;
                SetTag(d, d.Tags.Last(), false);
                toAdd("");
            }
        };
        field.GotKeyboardFocus += (s, e) =>
        {
            applyTagInput = apply;
            frame.BorderBrush = Hue("#2F6FDE");
        };
        field.LostKeyboardFocus += (s, e) =>
        {
            frame.BorderBrush = Hue("#D5DAE1");
            if (applyTagInput == apply)
                applyTagInput = null;
            if (e.NewFocus == null)
                return; // another program is in front
            if (field.Text.Trim() != "")
            {
                string text = field.Text.Trim();
                var meant = mark >= 0 && mark < offer.Length ? offer[mark].Item1 : text;
                field.Text = "";
                SetTag(d, meant, true);
                Unsaved |= Docs.Contains(d);
                chips();
                if (afterwards != null)
                    afterwards();
            }
            closed();
        };
        frame.MouseLeftButtonDown += (s, e) =>
        {
            e.Handled = true;
            field.Focus();
            if (!inWindow)
                open();
        };
        field.PreviewMouseLeftButtonUp += (s, e) =>
        {
            if (!inWindow && (flap == null || !flap.IsOpen))
                open();
        };
        frame.Unloaded += (s, e) => closed();
        chips();
        if (!inWindow)
            return frame;
        var both = new StackPanel();
        both.Children.Add(frame);
        scroll.Margin = new Thickness(0, 4, 0, 0);
        both.Children.Add(scroll);
        open();
        return both;
    }

    static Border ComboField(UIElement content, double width)
    {
        return new Border
        {
            Background = Brushes.White,
            BorderBrush = Hue("#D5DAE1"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(4),
            Margin = new Thickness(0, 3, 0, 0),
            MinWidth = width,
            Child = content,
        };
    }

    // The same field below a cell of the list. Esc, Tab or Enter without input closes it
    Popup TagMenu(UIElement below, Doc d, Action afterwards)
    {
        var before = Keyboard.FocusedElement;
        TextBox inputBox;
        var window = tagPopup = new Popup
        {
            PlacementTarget = below,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
            Child = ComboField(TagField(d, 300, afterwards, out inputBox, true), 300),
        };
        var field = inputBox;
        field.KeyDown += (s, e) =>
        {
            if (e.Key != Key.Escape && e.Key != Key.Enter && e.Key != Key.Tab)
                return;
            e.Handled = true;
            window.IsOpen = false;
        };
        window.Opened += (s, e) =>
        {
            menuOpen = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => field.Focus()));
        };
        window.Closed += (s, e) =>
        {
            menuOpen = false;
            if (field.Text.Trim() != "" && applyTagInput != null)
                ApplyTag();
            if (before != null)
                before.Focus();
        };
        window.IsOpen = true;
        return window;
    }

    static void SetTag(Doc d, string t, bool on)
    {
        d.Tags.RemoveAll(x => string.Equals(x, t, StringComparison.CurrentCultureIgnoreCase));
        if (on)
            d.Tags.Add(t);
    }
}
