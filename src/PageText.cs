// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// The words of a page and where they are, for the invisible text in saved PDFs. Kept in a file beside the image
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

public class PageText
{
    // Box in dots, measured as if the lines were exactly level: the page turned around its center until they are
    public class Word
    {
        public string Text;
        public double X;
        public double Y;
        public double Width;
        public double Height;
    }

    public double Angle; // degrees clockwise the lines are off level in the image
    public int Width; // of the image
    public int Height;
    public List<Word[]> Lines = new List<Word[]>();

    static string FileOf(string image)
    {
        return image + ".words";
    }

    // Of an image that was straightened by so many degrees: the words are those of the one before, which may still be being read
    public static void Straightened(string before, string image, double degrees)
    {
        Put(FileOf(image), "from\t" + Path.GetFileName(before) + "\t" + Number(degrees));
    }

    public void Save(string image)
    {
        var t = new StringBuilder("words\t" + Width + "\t" + Height + "\t" + Number(Angle));
        foreach (var line in Lines)
        {
            t.Append("\n");
            t.Append(
                string.Join(
                    "\t",
                    line.SelectMany(w => new[] { Number(w.X), Number(w.Y), Number(w.Width), Number(w.Height), Clean(w.Text) })
                )
            );
        }
        Put(FileOf(image), t.ToString());
    }

    // null = not there or unreadable
    public static PageText Load(string image)
    {
        try
        {
            var lines = File.ReadAllText(FileOf(image)).Split('\n');
            var head = lines[0].Split('\t');
            if (head[0] == "from")
            {
                var before = Load(Path.Combine(Path.GetDirectoryName(image), Path.GetFileName(head[1])));
                if (before != null)
                    before.Level(Number(head[2]));
                return before;
            }
            var p = new PageText
            {
                Width = int.Parse(head[1]),
                Height = int.Parse(head[2]),
                Angle = Number(head[3]),
            };
            foreach (var line in lines.Skip(1))
            {
                var x = line.Split('\t');
                p.Lines.Add(
                    Enumerable
                        .Range(0, x.Length / 5)
                        .Select(i => new Word
                        {
                            X = Number(x[i * 5]),
                            Y = Number(x[i * 5 + 1]),
                            Width = Number(x[i * 5 + 2]),
                            Height = Number(x[i * 5 + 3]),
                            Text = x[i * 5 + 4],
                        })
                        .ToArray()
                );
            }
            return p;
        }
        catch (Exception)
        {
            return null;
        }
    }

    // Almost always there already. Otherwise, for example with pages from an older version, it is read now. null = no text
    public static PageText Of(string image)
    {
        var p = Load(image);
        if (p != null)
            return p;
        try
        {
            Suggestion.Read(image, out p);
            if (p != null)
                p.Save(image);
        }
        catch (Exception) { }
        return p;
    }

    // The image was turned back by so many degrees, now the lines are level. Windows does not always notice small angles,
    // so the words are moved one by one instead of trusting its angle
    void Level(double degrees)
    {
        Angle -= degrees;
        foreach (var w in Lines.SelectMany(x => x))
        {
            double x;
            double y;
            ToImage(w.X + w.Width / 2, w.Y + w.Height / 2, out x, out y);
            w.X = x - w.Width / 2;
            w.Y = y - w.Height / 2;
        }
        Angle = 0;
    }

    // From the level lines to the place in the image
    public void ToImage(double x, double y, out double toX, out double toY)
    {
        double a = Angle * Math.PI / 180;
        double dx = x - Width / 2.0;
        double dy = y - Height / 2.0;
        toX = Width / 2.0 + dx * Math.Cos(a) - dy * Math.Sin(a);
        toY = Height / 2.0 + dx * Math.Sin(a) + dy * Math.Cos(a);
    }

    // The other way round
    public void FromImage(double x, double y, out double toX, out double toY)
    {
        double a = Angle * Math.PI / 180;
        double dx = x - Width / 2.0;
        double dy = y - Height / 2.0;
        toX = Width / 2.0 + dx * Math.Cos(a) + dy * Math.Sin(a);
        toY = Height / 2.0 - dx * Math.Sin(a) + dy * Math.Cos(a);
    }

    // First beside it, then swap: whoever reads meanwhile never gets half of it
    static void Put(string file, string text)
    {
        string fresh = file + Guid.NewGuid().ToString("N");
        File.WriteAllText(fresh, text);
        try
        {
            if (File.Exists(file))
                File.Replace(fresh, file, null);
            else
                File.Move(fresh, file);
        }
        catch (IOException)
        {
            File.Delete(fresh);
        }
    }

    static string Clean(string t)
    {
        return new string(t.Where(c => !char.IsControl(c) && !char.IsWhiteSpace(c) && !char.IsSurrogate(c)).ToArray());
    }

    static string Number(double d)
    {
        return d.ToString("0.###", CultureInfo.InvariantCulture);
    }

    static double Number(string t)
    {
        return double.Parse(t, CultureInfo.InvariantCulture);
    }
}
