// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// View a page in large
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
    public Window OpenPreview(Page s)
    {
        var window = new Window
        {
            Title = Lang.T("Preview"),
            Owner = this,
            Width = Math.Min(900, SystemParameters.WorkArea.Width),
            Height = SystemParameters.WorkArea.Height * 0.95,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Hue("#F3F4F6"),
            FontFamily = FontFamily,
            FontSize = 14,
        };
        var content = new DockPanel();
        window.Content = content;
        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(8, 8, 8, 2) };
        DockPanel.SetDock(buttons, Dock.Top);
        content.Children.Add(buttons);
        var space = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(8, 0, 8, 2) };
        DockPanel.SetDock(space, Dock.Top);
        content.Children.Add(space);
        // Both as large as the image in dots, so the text lies exactly on it, and then fitted into the window together
        var image = new Image { Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        var text = new TextSelection(null);
        var both = new Grid();
        both.Children.Add(image);
        both.Children.Add(text);
        content.Children.Add(new Viewbox { Margin = new Thickness(10), Child = both });
        CopyMenu(text);
        Button splitButton = null;
        Button removeButton = null;
        Button straightenButton = null;
        Button previousButton = null;
        Button nextButton = null;
        var position = Position();
        string keep = Lang.T("Keep page");
        string omit = Lang.T("Leave page out");
        string straight = Lang.T("Straighten");
        string back = Lang.T("Undo straightening");
        window.Loaded += (o, e) =>
        {
            FixWidth(removeButton, keep, omit);
            FixWidth(straightenButton, straight, back);
        };
        Action show = () =>
        {
            var d = Docs.First(x => x.Pages.Contains(s));
            var source = PageImage.Load(s.Jpg, 0);
            image.Source = source;
            both.Width = source.PixelWidth;
            both.Height = source.PixelHeight;
            string jpg = s.Jpg;
            text.Page = null;
            // Almost always already read, otherwise it takes a moment
            Task.Run(() => PageText.Of(jpg))
                .ContinueWith(t =>
                    InWindow(() =>
                    {
                        if (s.Jpg == jpg && window.IsVisible | !window.IsLoaded)
                            text.Page = t.Result;
                    })
                );
            image.Opacity = s.Omitted ? 0.35 : 1;
            splitButton.IsEnabled = Splittable(d, s);
            previousButton.IsEnabled = !IsScanning && Neighbor(s, -1) != null;
            nextButton.IsEnabled = !IsScanning && Neighbor(s, 1) != null;
            removeButton.Content = s.Omitted ? keep : omit;
            straightenButton.Content = s.Before != null ? back : straight;
            string place = s.Omitted
                ? Lang.T("Document {0}", Docs.IndexOf(d) + 1) + ", " + Lang.T("left out")
                : Lang.T("Document {0}, page {1} of {2}", Docs.IndexOf(d) + 1, Array.IndexOf(d.Visible, s) + 1, d.Visible.Length);
            position.Text = place;
            window.Title = place + " (" + s.Origin + ")";
        };
        Action<int> turnPage = n =>
        {
            var a = Docs.SelectMany(d => d.Pages).ToList();
            int k = a.IndexOf(s) + n;
            while (k >= 0 && k < a.Count && Hidden(a[k]))
                k += n;
            if (k >= 0 && k < a.Count)
            {
                s = a[k];
                show();
            }
        };
        AddButton(buttons, "◀", Lang.T("Previous page (left arrow)"), () => turnPage(-1));
        splitButton = AddButton(
            buttons,
            Lang.T("✂ New document from here"),
            Lang.T("This page becomes the first one of a new document (T)"),
            () =>
            {
                Split(s);
                show();
            }
        );
        removeButton = AddButton(
            buttons,
            "",
            "",
            () =>
            {
                Omit(s);
                show();
            }
        );
        AddButton(
            buttons,
            Lang.T("↻ Rotate"),
            Lang.T("Rotate right"),
            () =>
            {
                var x = s;
                Rotate(
                    x,
                    90,
                    () =>
                    {
                        if (s == x && window.IsVisible)
                            show();
                    }
                );
            }
        );
        straightenButton = AddButton(
            buttons,
            "",
            Lang.T("Set a page straight that was fed in crooked"),
            () =>
            {
                var x = s;
                StraightenSelection(
                    new[] { x },
                    () =>
                    {
                        if (s == x && window.IsVisible)
                            show();
                    }
                );
            }
        );
        AddButton(buttons, "▶", Lang.T("Next page (right arrow)"), () => turnPage(1));
        Action<int> shift = direction =>
        {
            Shift(s, direction);
            show();
        };
        previousButton = AddButton(space, Lang.T("One place forward"), Lang.T("Swap with the page before"), () => shift(-1));
        space.Children.Add(position);
        nextButton = AddButton(space, Lang.T("One place back"), Lang.T("Swap with the page after"), () => shift(1));
        window.PreviewKeyDown += (o, e) =>
        {
            if (e.Key == Key.Left)
            {
                turnPage(-1);
                e.Handled = true;
            }
            if (e.Key == Key.Right)
            {
                turnPage(1);
                e.Handled = true;
            }
            if ((e.Key == Key.C || e.Key == Key.A) && Keyboard.Modifiers == ModifierKeys.Control)
            {
                e.Handled = true;
                if (e.Key == Key.A)
                    text.SelectAllText();
                else
                    CopyText(text.Text);
            }
            if (e.Key == Key.T && !e.IsRepeat && Keyboard.Modifiers != ModifierKeys.Alt)
            {
                e.Handled = true;
                if (splitButton.IsEnabled)
                {
                    Split(s);
                    show();
                }
            }
            if (e.Key == Key.Escape || e.Key == Key.F3 && !e.IsRepeat)
                window.Close();
        };
        show();
        Show(window);
        return window;
    }

    void CopyMenu(TextSelection text)
    {
        text.MouseRightButtonUp += (o, e) =>
        {
            e.Handled = true;
            var menu = Menu(null);
            var copy = MenuEntry(menu, Lang.T("Copy"), () => CopyText(text.Text));
            copy.InputGestureText = Lang.T("Ctrl+C");
            copy.IsEnabled = text.Text != "";
            var all = MenuEntry(menu, Lang.T("Select all text"), text.SelectAllText);
            all.InputGestureText = Lang.T("Ctrl+A");
            all.IsEnabled = text.HasText;
            menu.IsOpen = true;
        };
    }

    protected virtual void CopyText(string text)
    {
        if (text == "")
            return;
        try
        {
            Clipboard.SetDataObject(text, true);
        }
        catch (System.Runtime.InteropServices.COMException) { } // another program is using it right now
    }
}
