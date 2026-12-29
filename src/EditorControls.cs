// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Reused building blocks: colors, buttons and dialogs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

public partial class Editor
{
    static readonly Brush[] Colors = new[] { "#2F6FDE", "#1E8E5A", "#C4651B", "#8A4FC7", "#B8323F", "#127C8A" }
        .Select(f => (Brush)new BrushConverter().ConvertFromString(f))
        .ToArray();

    static readonly Dictionary<string, Brush> hues = new Dictionary<string, Brush>();

    // "#RRGGBB" or with opacity "#AARRGGBB"
    static Brush Hue(string s)
    {
        Brush b;
        if (!hues.TryGetValue(s, out b))
        {
            b = (Brush)new BrushConverter().ConvertFromString(s);
            b.Freeze();
            hues[s] = b;
        }
        return b;
    }

    protected bool menuOpen;
    protected ContextMenu lastMenu;

    // combo box that is being typed in
    ComboBox OpenField()
    {
        var x = Keyboard.FocusedElement as DependencyObject;
        while (x != null && !(x is ComboBox))
            x = x is Visual ? VisualTreeHelper.GetParent(x) : null;
        var c = x as ComboBox;
        return c != null && c.Tag != null ? c : null;
    }

    bool Locked
    {
        get
        {
            var c = OpenField();
            return dragging || menuOpen || c != null && c.IsDropDownOpen;
        }
    }

    Button AddButton(Panel panel, string text, string tip, Action action)
    {
        var button = new Button
        {
            Content = text,
            ToolTip = tip,
            Padding = new Thickness(14, 7, 14, 7),
            Margin = new Thickness(0, 0, 8, 6),
            Background = Brushes.White,
            Foreground = Hue("#1B2430"),
            BorderBrush = Hue("#D5DAE1"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (action != null)
            button.Click += (s, e) => action();
        panel.Children.Add(button);
        return button;
    }

    // As wide as the longest text the button can have: otherwise its neighbors shift when the text changes.
    // Only call it once it is in the window, before that the font is not right
    static void FixWidth(Button button, params string[] texts)
    {
        var current = button.Content;
        double width = 0;
        foreach (var text in texts)
        {
            button.Content = text;
            button.UpdateLayout(); // otherwise it still measures the old text
            button.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            width = Math.Max(width, button.DesiredSize.Width - button.Margin.Left - button.Margin.Right);
        }
        button.Content = current;
        button.Width = Math.Ceiling(width);
    }

    // "Dokument 12, Seite 3 von 40" between two buttons that stay in place while turning pages
    static TextBlock Position()
    {
        return new TextBlock
        {
            Width = 262, // enough for four-digit numbers
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 6),
        };
    }

    // Flat button on the right in the header of a document
    Button HeaderButton(DockPanel header, string text, string tip, Action action)
    {
        var button = AddButton(header, text, tip, action);
        button.Padding = new Thickness(10, 3, 10, 3);
        button.Margin = new Thickness(4, 0, 0, 0);
        Flat(button);
        DockPanel.SetDock(button, Dock.Right);
        return button;
    }

    // label to the left of a field
    static TextBlock FieldLabel(string text)
    {
        return new TextBlock
        {
            Text = text,
            Foreground = Hue("#5B6472"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
        };
    }

    // Menu below an element, null = at the mouse. As long as it is open, nothing is redrawn
    ContextMenu Menu(UIElement below)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = below,
            Placement = below == null ? PlacementMode.MousePoint : PlacementMode.Bottom,
        };
        lastMenu = menu;
        menu.Opened += (s, e) => menuOpen = true;
        menu.Closed += (s, e) => menuOpen = false;
        return menu;
    }

    static MenuItem MenuEntry(ItemsControl menu, string text, Action action)
    {
        var menuItem = new MenuItem { Header = text };
        menuItem.Click += (s, e) => action();
        menu.Items.Add(menuItem);
        return menuItem;
    }

    // Run in the window, from any thread and without waiting
    void InWindow(Action action)
    {
        Dispatcher.BeginInvoke(action);
    }

    // main = the one large button for the next step
    static void ShowButton(Button button, bool on, bool main = false, string text = null, string color = "#2F6FDE")
    {
        button.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (text != null)
            button.Content = text;
        button.Background = main ? Hue(color) : Brushes.White;
        button.Foreground = main ? Brushes.White : Hue("#1B2430");
        button.BorderBrush = main ? Hue(color) : Hue("#D5DAE1");
        button.FontWeight = main ? FontWeights.SemiBold : FontWeights.Normal;
        button.Padding = main ? new Thickness(16, 0, 16, 0) : new Thickness(12, 0, 12, 0);
        button.Height = 32;
    }

    // All dialogs look the same: heading (everything before the first empty line), explanation, buttons. no = null: only one button
    public Window DialogWindow(string text, string yes, string no)
    {
        StackPanel content;
        WrapPanel buttons;
        var window = Window("Scan-Editor", out content, out buttons);
        window.Width = 480;
        window.Owner = FrontWindow(this);
        int emptyLine = text.IndexOf("\n\n");
        string header = emptyLine < 0 ? text : text.Substring(0, emptyLine);
        string rest = emptyLine < 0 ? "" : text.Substring(emptyLine + 2);
        if (header.Length > 90)
        {
            rest = text;
            header = no == null ? Lang.T("That did not work") : Lang.T("Please confirm");
        }
        Heading(content, header, rest);
        var ok = AddButton(buttons, yes, null, () => window.DialogResult = true);
        AsMainButton(ok);
        if (no == null)
            ok.IsCancel = true;
        else
            AddButton(buttons, no, null, () => { }).IsCancel = true;
        return window;
    }

    // Dialogs open dialogs, too: the new one belongs above the frontmost window, not behind it
    Window FrontWindow(Window ab)
    {
        var above = ab.OwnedWindows.Cast<Window>().LastOrDefault(x => x.IsVisible);
        return above == null ? ab : FrontWindow(above);
    }

    static void Heading(StackPanel p, string header, string text)
    {
        p.Children.Insert(
            0,
            new TextBlock
            {
                Text = header,
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
            }
        );
        if (text != "")
            p.Children.Insert(
                1,
                new ScrollViewer
                {
                    MaxHeight = 420,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Margin = new Thickness(0, 6, 0, 0),
                    Content = new TextBlock
                    {
                        Text = text,
                        TextWrapping = TextWrapping.Wrap,
                        Foreground = Hue("#5B6472"),
                    },
                }
            );
    }

    static void AsMainButton(Button ok)
    {
        ShowButton(ok, true, true);
        ok.Padding = new Thickness(18, 7, 18, 7);
        ok.Height = double.NaN;
        ok.IsDefault = true;
    }

    public virtual bool Ask(string t, string yes, string no = null)
    {
        return DialogWindow(t, yes, no ?? Lang.T("Cancel")).ShowDialog() == true;
    }

    public virtual void Notice(string t)
    {
        DialogWindow(t, "OK", null).ShowDialog();
    }

    public virtual string Prompt(string title, string text, string value = "")
    {
        StackPanel content;
        WrapPanel buttons;
        var window = Window("Scan-Editor", out content, out buttons);
        window.Width = 480;
        Heading(content, title, text);
        var field = new TextBox
        {
            Text = value,
            Padding = new Thickness(5),
            Margin = new Thickness(0, 10, 0, 0),
        };
        content.Children.Insert(2, field);
        AsMainButton(AddButton(buttons, "OK", null, () => window.DialogResult = true));
        AddButton(buttons, Lang.T("Cancel"), null, () => { }).IsCancel = true;
        window.Loaded += (s, e) =>
        {
            field.Focus();
            field.SelectAll();
        };
        return window.ShowDialog() == true ? field.Text : null;
    }

    // for the tests: windows outside the screen
    protected virtual Window Adjust(Window f)
    {
        return f;
    }

    Window Window(string title, out StackPanel p, out WrapPanel buttons)
    {
        p = new StackPanel();
        buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        p.Children.Add(buttons);
        return Adjust(
            new Window
            {
                Title = title,
                Owner = this,
                ShowInTaskbar = false,
                Width = 620,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                FontFamily = FontFamily,
                FontSize = 14,
                Background = Hue("#F3F4F6"),
                Content = new Border
                {
                    Background = Hue("#F3F4F6"),
                    Padding = new Thickness(16),
                    Child = p,
                },
            }
        );
    }

    public virtual void Show(Window f)
    {
        f.ShowDialog();
    }
}
