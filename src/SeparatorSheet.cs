// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// The separator sheet: a page to print and put between the documents of a stack. Makes it as a PDF and recognizes it by its text
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GD = System.Drawing;

public static class SeparatorSheet
{
    // On every sheet, no matter in which language it was printed. A letter that only mentions one of the words is not one
    const string Mark = "Scan-Editor  ·  Separator sheet";
    const int MostCharacters = 700; // the sheet has far fewer, also with what is misread from the half that is upside down

    // What is on sheets of the user's own, from the settings. The one above always counts. Never changed, only replaced
    public static string[] Own = new string[0];

    // codes = what barcodes and QR codes on the page contain, one per line, null = none
    public static bool Is(string text, string codes = null)
    {
        if (Own.Any(x => Fits(x, text, codes)))
            return true;
        if (!LittleText(text))
            return false;
        string t = Letters(text);
        return t.Contains(Letters("Scan-Editor"))
            && (t.Contains(Letters("Separator sheet")) || t.Contains(Letters("Trennblatt")));
    }

    // for text. A code may be shorter
    public static bool LongEnough(string own)
    {
        return own.Count(char.IsLetterOrDigit) >= 4;
    }

    public static bool LittleText(string text)
    {
        return !string.IsNullOrEmpty(text) && text.Length <= MostCharacters;
    }

    // A code must be exactly the same, then it does not matter what else is on the page. Text only counts as whole words, and only
    // on pages with little text
    public static bool Fits(string own, string text, string codes)
    {
        if (own.Trim() == "")
            return false;
        if (codes != null && codes.Split('\n').Any(x => x.Trim() == own.Trim()))
            return true;
        string letters = string.Concat(Similar(own).Where(char.IsLetterOrDigit));
        return LongEnough(own)
            && LittleText(text)
            && Regex.IsMatch(
                Similar(text),
                @"(?<![\p{L}\p{N}])" + string.Join(@"[^\p{L}\p{N}]*", letters.ToCharArray()) + @"(?![\p{L}\p{N}])"
            );
    }

    // What the user will most likely want to recognize this sheet by. null = nothing on it is suitable
    public static string Suggest(string text, string codes)
    {
        if (!string.IsNullOrEmpty(codes))
            return codes.Split('\n')[0].Trim();
        if (!LittleText(text))
            return null;
        var lines = text.Split('\n').Select(x => x.Trim()).Where(x => x.Count(char.IsLetterOrDigit) >= 4).ToArray();
        return lines.FirstOrDefault(x => Regex.IsMatch(x, "trenn|separat|patch|neues|new ", RegexOptions.IgnoreCase))
            ?? lines.FirstOrDefault();
    }

    // One per line, as in the settings
    public static string[] Lines(string text)
    {
        return text.Split('\n', '\r', '\t').Select(x => x.Trim()).Where(x => x != "").Distinct().ToArray();
    }

    static string Similar(string text)
    {
        return Regex.Replace(text.ToLowerInvariant(), "[i1|]", "l").Replace('0', 'o');
    }

    // Without spaces and what text recognition easily confuses
    static string Letters(string text)
    {
        return Regex.Replace(Similar(text), "[^a-z]", "");
    }

    // A4. Everything is on it twice, once upside down: so it does not matter which way round it goes into the feeder
    // The first page is always the same one, then one for each of the user's own
    public static void Write(string destinationPath, string[] own)
    {
        const int dpi = 150;
        var images = new List<Tuple<string, int>>();
        try
        {
            foreach (string header in new[] { Lang.T("SEPARATOR SHEET") }.Concat(own))
            {
                string image = destinationPath + "." + images.Count + ".jpg";
                images.Add(Tuple.Create(image, dpi));
                Draw(image, header, dpi);
            }
            Pdf.Write(images, destinationPath);
        }
        finally
        {
            foreach (var x in images)
                File.Delete(x.Item1);
        }
    }

    static void Draw(string image, string header, int dpi)
    {
        using (var b = new GD.Bitmap(1240, 1754, GD.Imaging.PixelFormat.Format24bppRgb))
        {
            b.SetResolution(dpi, dpi);
            using (var g = GD.Graphics.FromImage(b))
            {
                g.Clear(GD.Color.White);
                g.TextRenderingHint = GD.Text.TextRenderingHint.AntiAlias;
                for (int half = 0; half < 2; half++)
                {
                    Line(g, header, 72, true, 200, 200);
                    Line(g, Mark, 26, false, 420, 80);
                    Line(
                        g,
                        Lang.T(
                            "Put this sheet between two documents before scanning. A new document starts after it, and the sheet itself is left out."
                        ),
                        15,
                        false,
                        540,
                        130
                    );
                    g.TranslateTransform(b.Width, b.Height);
                    g.RotateTransform(180);
                }
            }
            Rotation.Jpeg(b, image);
        }
    }

    // Centered, and smaller if it does not fit
    static void Line(GD.Graphics g, string text, float points, bool bold, int top, int height)
    {
        var space = new GD.RectangleF(120, top, 1000, height);
        using (var format = new GD.StringFormat { Alignment = GD.StringAlignment.Center })
            for (; ; points -= 2)
                using (var font = new GD.Font("Arial", points, bold ? GD.FontStyle.Bold : GD.FontStyle.Regular))
                {
                    var widest = text.Split(' ').Max(x => g.MeasureString(x, font).Width);
                    if (points > 8 && (widest > space.Width || g.MeasureString(text, font, (int)space.Width).Height > height))
                        continue;
                    g.DrawString(text, font, GD.Brushes.Black, space, format);
                    return;
                }
    }
}
