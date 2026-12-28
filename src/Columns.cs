// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Columns of the list: which are visible, order and width. Knows no window
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

public class Column
{
    public string Key;
    public double Width; // how wide it should be
    public double Fitted; // what its contents need, only used until the width is set by hand; 0 = not known
    public double Straight; // how wide it is when space is short; 0 = not distributed yet
    public bool On;
    public bool Main; // always there, editable at once, takes the space the others leave

    public bool OnlyPaperless
    {
        get { return Columns.Paperless.Contains(Key); }
    }
    public bool Writable
    {
        get { return OnlyPaperless || Key == Columns.Date || Key == Columns.Name; }
    }
}

public class Columns
{
    public const string Name = "name";
    public const string Title = "titel";
    public const string Date = "datum";
    public const string Correspondent = "korrespondent";
    public const string Type = "typ";
    public const string Tags = "tags";
    public const string Pages = "seiten";
    public const string Status = "status";
    public const string Source = "quelle";

    const double SmallestMain = 180;
    const double GoodMain = 260;
    const double Narrow = 70; // tags and type, if the main column would get too little otherwise
    const double Smallest = 40;
    const double Largest = 900;

    // These fields only exist in Paperless
    public static readonly string[] Paperless = { Title, Correspondent, Type, Tags };

    public List<Column> All = Default();

    static List<Column> Default()
    {
        return new List<Column>
        {
            new Column
            {
                Key = Title,
                Width = 200,
                On = true,
            },
            new Column { Key = Name, Width = 200 },
            new Column
            {
                Key = Date,
                Width = 90,
                On = true,
            },
            new Column
            {
                Key = Correspondent,
                Width = 130,
                On = true,
            },
            new Column
            {
                Key = Type,
                Width = 100,
                On = true,
            },
            new Column
            {
                Key = Tags,
                Width = 120,
                On = true,
            },
            new Column
            {
                Key = Pages,
                Width = 58,
                On = true,
            },
            new Column { Key = Status, Width = 150 },
            new Column { Key = Source, Width = 90 },
        };
    }

    // With Paperless the title: the name only repeats what is in the other columns. Without Paperless there is only the name
    public static string MainColumn(bool paperless)
    {
        return paperless ? Title : Name;
    }

    // "titel:200,-name:200,datum:90": order and width, hidden with a leading -. Missing ones are added as hidden
    public static Columns Read(string text)
    {
        var preferred = Default();
        var all = new List<Column>();
        bool old = false; // Width 0: saved when the name was still always the main column
        foreach (var x in text.Split(','))
        {
            var parts = x.Trim().Split(':');
            string key = parts[0].TrimStart('-');
            var preset = preferred.FirstOrDefault(s => s.Key == key);
            if (preset == null || all.Any(s => s.Key == key))
                continue;
            double width;
            if (
                parts.Length < 2
                || !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out width)
                || double.IsNaN(width)
            )
                width = preset.Width;
            else if (key == Name && width == 0)
            {
                old = true;
                width = preset.Width;
            }
            else
                width = Allowed(width);
            all.Add(
                new Column
                {
                    Key = key,
                    Width = width,
                    On = key == Title || !parts[0].StartsWith("-"),
                }
            );
        }
        if (all.Count == 0)
            return new Columns();
        foreach (var s in preferred.Where(s => all.All(x => x.Key != s.Key)))
        {
            s.On = s.Key == Title;
            all.Insert(s.On ? 0 : all.Count, s);
        }
        if (old)
        {
            // the title takes over the space of the name
            var name = all.First(x => x.Key == Name);
            var title = all.First(x => x.Key == Title);
            name.On = false;
            all.Remove(title);
            all.Insert(all.IndexOf(name), title);
        }
        return new Columns { All = all };
    }

    public override string ToString()
    {
        return string.Join(
            ",",
            All.Select(x => (x.On ? "" : "-") + x.Key + ":" + x.Width.ToString("0", CultureInfo.InvariantCulture))
        );
    }

    static double Allowed(double width)
    {
        return Math.Max(Smallest, Math.Min(Largest, width));
    }

    public Column Of(string key)
    {
        return All.First(x => x.Key == key);
    }

    public Column[] Shown(bool paperless)
    {
        foreach (var s in All)
            s.Main = s.Key == MainColumn(paperless);
        return All.Where(x => x.Main || x.On && (paperless || !x.OnlyPaperless)).ToArray();
    }

    // How wide everything gets. When it gets tight, tags and type give way first, but not if their width was set by hand.
    // Returns the width of all columns together; more than the space = scroll sideways
    public double Distribute(Column[] shown, double space)
    {
        var preset = Default();
        foreach (var s in shown)
            s.Straight =
                s.Main ? 0
                : s.Fitted > 0 && Automatic(s) ? s.Fitted
                : s.Width;
        // What the contents want beyond the default only as long as the title can be read, too
        double main = shown.Where(s => s.Main).Select(s => s.Fitted).FirstOrDefault();
        double missing = Math.Max(GoodMain, main) + shown.Sum(s => s.Straight) - space;
        foreach (var s in shown.Where(s => !s.Main && Automatic(s) && s.Straight > s.Width).Reverse())
        {
            double fewer = Math.Max(0, Math.Min(missing, s.Straight - s.Width));
            s.Straight -= fewer;
            missing -= fewer;
        }
        missing = GoodMain + shown.Sum(s => s.Straight) - space;
        foreach (var x in preset.Where(x => x.Key == Tags || x.Key == Type).Reverse())
        {
            var s = shown.FirstOrDefault(y => y.Key == x.Key && y.Width == x.Width);
            if (s == null || missing <= 0 || s.Straight <= Narrow)
                continue;
            double fewer = Math.Min(missing, s.Straight - Narrow);
            s.Straight -= fewer;
            missing -= fewer;
        }
        return Math.Max(space, SmallestMain + shown.Sum(s => s.Straight));
    }

    // "Steuern, Wohnung +2": as many as fit into the space, followed by the number of the rest
    public static string Shorten(IList<string> texts, double space, Func<string, double> width)
    {
        for (int n = texts.Count; n > 0; n--)
        {
            string t = string.Join(", ", texts.Take(n)) + (n < texts.Count ? " +" + (texts.Count - n) : "");
            if (width(t) <= space)
                return t;
        }
        if (texts.Count == 0)
            return "";
        string rest = texts.Count > 1 ? "… +" + (texts.Count - 1) : "…";
        string first = texts[0];
        while (first.Length > 1 && width(first + rest) > space)
            first = first.Substring(0, first.Length - 1);
        return first + rest;
    }

    // To the place of another one, the rest move up
    public void Move(string which, string target)
    {
        if (which == target)
            return;
        var s = Of(which);
        int place = All.IndexOf(Of(target));
        All.Remove(s);
        All.Insert(place, s);
    }

    // Which columns a double-click on the edge to the right of left fits: the one before it.
    // The main column takes what is left over, so there the neighbor. The last one has no edge of its own, it joins in
    public static Column[] AtEdge(Column[] shown, int links)
    {
        return shown.Skip(links).Take(shown[links].Main || links == shown.Length - 2 ? 2 : 1).Where(s => !s.Main).ToArray();
    }

    public void Fit(Column s, double width)
    {
        s.Width = Allowed(width);
        s.Fitted = 0;
    }

    // Not set by hand yet
    public static bool Automatic(Column s)
    {
        return s.Width == Default().First(x => x.Key == s.Key).Width;
    }

    // Drag the edge to the right of left. It follows the mouse: the main column gives way, to the right of it the two neighbors share the space
    public void Drag(Column[] shown, int links, double far)
    {
        int main = Array.FindIndex(shown, x => x.Main);
        var l = shown[links];
        foreach (var s in shown.Skip(links).Take(2).Where(s => s.Straight > 0))
        {
            s.Width = s.Straight; // what is visible gets dragged
            s.Fitted = 0;
        }
        if (links < main)
        {
            l.Width = Allowed(l.Width + far);
            return;
        }
        var r = shown[links + 1];
        if (l.Main)
        {
            r.Width = Allowed(r.Width - far);
            return;
        }
        double together = l.Width + r.Width;
        l.Width = Math.Max(Smallest, Math.Min(together - Smallest, l.Width + far));
        r.Width = together - l.Width;
    }
}
