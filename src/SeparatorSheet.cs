// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// The separator sheet: a page to print and put between the documents of a stack. Makes it as a PDF and recognizes it by its text
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GD = System.Drawing;

public static class SeparatorSheet
{
    // On every sheet, no matter in which language it was printed. A letter that only mentions one of the words is not one
    const string Mark = "Scan-Editor  ·  Separator sheet";
    const int MostCharacters = 700; // the sheet has far fewer, also with what is misread from the half that is upside down

    public static bool Is(string text)
    {
        if (string.IsNullOrEmpty(text) || text.Length > MostCharacters)
            return false;
        string t = Letters(text);
        return t.Contains(Letters("Scan-Editor"))
            && (t.Contains(Letters("Separator sheet")) || t.Contains(Letters("Trennblatt")));
    }

    // Without spaces and what text recognition easily confuses
    static string Letters(string text)
    {
        return Regex.Replace(Regex.Replace(Regex.Replace(text.ToLowerInvariant(), "[i1|]", "l"), "0", "o"), "[^a-z]", "");
    }

    // A4. Everything is on it twice, once upside down: so it does not matter which way round it goes into the feeder
    public static void Write(string destinationPath)
    {
        string image = destinationPath + ".jpg";
        const int dpi = 150;
        using (var b = new GD.Bitmap(1240, 1754, GD.Imaging.PixelFormat.Format24bppRgb))
        {
            b.SetResolution(dpi, dpi);
            using (var g = GD.Graphics.FromImage(b))
            {
                g.Clear(GD.Color.White);
                g.TextRenderingHint = GD.Text.TextRenderingHint.AntiAlias;
                for (int half = 0; half < 2; half++)
                {
                    Line(g, Lang.T("SEPARATOR SHEET"), 72, true, 200, 200);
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
        try
        {
            Pdf.Write(new[] { Tuple.Create(image, dpi) }, destinationPath);
        }
        finally
        {
            File.Delete(image);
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
