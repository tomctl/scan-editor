// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Select the text on the picture of a page with the mouse, to copy it
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

// As large as the image in dots, lies on top of it
public class TextSelection : Canvas
{
    readonly Cursor elsewhere;
    PageText page; // null = none, or not read yet
    PageText.Word[] words = new PageText.Word[0]; // in the order they are read
    int[] lineOf = new int[0];
    int first = -1;
    int last = -1;
    Point? pressed;
    public event Action Clicked; // without dragging

    public TextSelection(Cursor elsewhere)
    {
        this.elsewhere = elsewhere;
        Cursor = elsewhere;
        Background = Brushes.Transparent; // otherwise the mouse falls through
        MouseLeftButtonDown += (s, e) =>
        {
            pressed = e.GetPosition(this);
            Select(-1, -1);
            CaptureMouse();
        };
        MouseMove += (s, e) =>
        {
            var p = e.GetPosition(this);
            Cursor = Nearest(p, true) >= 0 ? Cursors.IBeam : elsewhere;
            if (pressed != null)
                Drag(pressed.Value, p);
        };
        MouseLeftButtonUp += (s, e) =>
        {
            bool click = pressed != null && Text == "";
            pressed = null;
            ReleaseMouseCapture();
            if (click && Clicked != null)
                Clicked();
        };
    }

    public PageText Page
    {
        set
        {
            page = value;
            var lines = value == null ? new List<PageText.Word[]>() : value.Lines;
            words = lines.SelectMany(x => x).ToArray();
            lineOf = lines.SelectMany((x, i) => x.Select(w => i)).ToArray();
            pressed = null;
            Select(-1, -1);
        }
    }

    public string Text
    {
        get
        {
            return first < 0
                ? ""
                : string.Join(
                    "\r\n",
                    Enumerable
                        .Range(first, last - first + 1)
                        .GroupBy(i => lineOf[i])
                        .Select(x => string.Join(" ", x.Select(i => words[i].Text)))
                );
        }
    }

    public bool HasText
    {
        get { return words.Length > 0; }
    }

    public void SelectAllText()
    {
        Select(words.Length > 0 ? 0 : -1, words.Length - 1);
    }

    // From one place in the picture to another, everything in between
    public void Drag(Point from, Point to)
    {
        if ((to - from).Length < 6)
            return;
        int a = Nearest(from, false);
        int b = Nearest(to, false);
        Select(Math.Min(a, b), Math.Max(a, b));
    }

    void Select(int from, int to)
    {
        if (from == first && to == last && (from >= 0 || Children.Count == 0))
            return;
        first = from;
        last = to;
        Children.Clear();
        if (from < 0)
            return;
        for (int i = from; i <= to; i++)
        {
            // Up to the next word of the line, so it does not look torn
            var w = words[i];
            bool goesOn = i < to && lineOf[i + 1] == lineOf[i] && words[i + 1].X > w.X;
            double x;
            double y;
            page.ToImage(w.X, w.Y, out x, out y);
            var box = new Rectangle
            {
                Width = Math.Max(1, goesOn ? words[i + 1].X - w.X : w.Width),
                Height = Math.Max(1, w.Height),
                Fill = new SolidColorBrush(Color.FromArgb(90, 47, 111, 222)),
                RenderTransform = new RotateTransform(page.Angle),
                IsHitTestVisible = false,
            };
            SetLeft(box, x);
            SetTop(box, y);
            Children.Add(box);
        }
    }

    // on = only if the place is on a word. Lines count more than columns. -1 = none
    int Nearest(Point p, bool on)
    {
        int best = -1;
        double least = on ? 1 : double.MaxValue;
        if (page == null)
            return -1;
        double x;
        double y;
        page.FromImage(p.X, p.Y, out x, out y);
        for (int i = 0; i < words.Length; i++)
        {
            var w = words[i];
            double beside = Math.Max(0, Math.Max(w.X - x, x - w.X - w.Width));
            double above = Math.Max(0, Math.Max(w.Y - y, y - w.Y - w.Height));
            double off = beside + 10 * above;
            if (off < least)
            {
                least = off;
                best = i;
            }
        }
        return best;
    }
}
