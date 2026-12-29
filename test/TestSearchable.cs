// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Searchable text in saved PDFs: every word lies on its picture, also on straightened and rotated pages, and PDFs for Paperless stay the same
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using GD = System.Drawing;

partial class T
{
    static void Turned(string file, string destinationPath, float degrees)
    {
        using (var b = new GD.Bitmap(file))
        using (var z = new GD.Bitmap(b.Width, b.Height, GD.Imaging.PixelFormat.Format24bppRgb))
        {
            z.SetResolution(300, 300);
            using (var g = GD.Graphics.FromImage(z))
            {
                g.Clear(GD.Color.White);
                g.InterpolationMode = GD.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.TranslateTransform(b.Width / 2f, b.Height / 2f);
                g.RotateTransform(degrees);
                g.TranslateTransform(-b.Width / 2f, -b.Height / 2f);
                g.DrawImage(b, 0, 0, b.Width, b.Height);
            }
            Rotation.Jpeg(z, destinationPath);
        }
    }

    static PageText.Word Find(PageText p, string word)
    {
        return p.Lines.SelectMany(x => x).First(x => x.Text.Contains(word));
    }

    static double[] Center(PageText p, string word)
    {
        var w = Find(p, word);
        double x;
        double y;
        p.ToImage(w.X + w.Width / 2, w.Y + w.Height / 2, out x, out y);
        return new[] { x, y };
    }

    static double Distance(double[] a, double[] b)
    {
        return Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]));
    }

    // Share of the words that have ink where they should be, and only paper right above and below
    static double OnThePicture(string image, PageText p)
    {
        using (var b = new GD.Bitmap(image))
        {
            Func<PageText.Word, double, double, bool> ink = (w, from, to) =>
            {
                for (double y = w.Y + w.Height * from; y <= w.Y + w.Height * to; y++)
                for (double x = w.X; x < w.X + w.Width; x++)
                {
                    double px;
                    double py;
                    p.ToImage(x, y, out px, out py);
                    if (px >= 0 && py >= 0 && px < b.Width && py < b.Height && b.GetPixel((int)px, (int)py).GetBrightness() < 0.4)
                        return true;
                }
                return false;
            };
            var all = p.Lines.SelectMany(x => x).ToArray();
            return all.Count(w => ink(w, 0.2, 0.8) && !ink(w, -0.5, -0.25) && !ink(w, 1.35, 1.6)) / (double)all.Length;
        }
    }

    static void PlacesLogic(string o)
    {
        string letter = o + @"\b1.jpg";
        PageText level;
        string text = Suggestion.Read(letter, out level);
        Ok("words: as many as in the text", level.Lines.Sum(x => x.Length) == Regex.Matches(text, @"\S+").Count, text);
        Ok("words lie on the picture", OnThePicture(letter, level) > 0.95, OnThePicture(letter, level));
        foreach (float degrees in new[] { 1.5f, -4f })
        {
            string crooked = o + @"\crooked" + degrees + ".jpg";
            Turned(letter, crooked, degrees);
            PageText p;
            Suggestion.Read(crooked, out p);
            p.Save(crooked);
            var there = new PageText
            {
                Width = level.Width,
                Height = level.Height,
                Angle = degrees,
                Lines = level.Lines,
            };
            double off = new[] { "Nebenkostenabrechnung", "Telefon", "Bitte" }.Max(w => Distance(Center(p, w), Center(there, w)));
            Ok(
                "crooked by " + degrees + "°: still on the picture",
                off < 8 && OnThePicture(crooked, p) > 0.9,
                off + " " + p.Angle
            );
            string straight = o + @"\straight" + degrees + ".jpg";
            Ok("  straightened", Rotation.Straighten(crooked, straight));
            var s = PageText.Load(straight);
            Ok(
                "  the words move along",
                s != null && Math.Abs(s.Angle) < 0.6 && OnThePicture(straight, s) > 0.9,
                s == null ? "none" : s.Angle + " " + OnThePicture(straight, s)
            );
        }
        File.WriteAllText(o + @"\b2.jpg.words", "half");
        Ok("unreadable file: read again", PageText.Of(o + @"\b2.jpg").Lines.Count > 2 && PageText.Load(o + @"\b2.jpg") != null);
        Ok("no image: no text, no error", PageText.Of(o + @"\missing.jpg") == null);
    }

    // What a PDF program finds in it: the words of each page
    static string[] TextIn(string pdf)
    {
        string all = Latin(pdf);
        return Regex
            .Matches(all, @"/Filter/FlateDecode/Length (\d+)>>stream\n")
            .Cast<Match>()
            .Select(m =>
            {
                var packed = Encoding
                    .GetEncoding(28591)
                    .GetBytes(all.Substring(m.Index + m.Length + 2, int.Parse(m.Groups[1].Value) - 6));
                using (
                    var d = new System.IO.Compression.DeflateStream(
                        new MemoryStream(packed),
                        System.IO.Compression.CompressionMode.Decompress
                    )
                )
                using (var r = new StreamReader(d, Encoding.ASCII))
                    return r.ReadToEnd();
            })
            .Where(x => x.Contains("3 Tr"))
            .Select(x =>
                string.Concat(
                    Regex
                        .Matches(x, "<([0-9A-F]+)> Tj")
                        .Cast<Match>()
                        .Select(m =>
                            string.Concat(
                                Enumerable
                                    .Range(0, m.Groups[1].Length / 4)
                                    .Select(i => (char)Convert.ToInt32(m.Groups[1].Value.Substring(i * 4, 4), 16))
                            )
                        )
                )
            )
            .ToArray();
    }

    // Large view and the preview beside the list
    async Task SelectText(Page[] pages, string o)
    {
        var f = OpenPreview(pages[0]);
        f.UpdateLayout();
        var text = Children<TextSelection>(f).Single();
        await WaitFor(() => text.HasText);
        Ok("large view: nothing selected yet", text.Text == "");
        var p = PageText.Load(pages[0].Jpg);
        Func<string, double, Point> at = (word, part) =>
        {
            var w = Find(p, word);
            double x;
            double y;
            p.ToImage(w.X + w.Width * part, w.Y + w.Height / 2, out x, out y);
            return new Point(x, y);
        };
        text.Drag(at("Betreff", 0.1), at("Nebenkostenabrechnung", 0.9));
        Ok("  drag over words", text.Text == "Betreff: Nebenkostenabrechnung", text.Text);
        Ok("  as large as the picture", text.ActualWidth == p.Width && text.ActualHeight == p.Height, text.ActualWidth);
        f.UpdateLayout();
        Photo(f, o + @"\z-text.png");
        text.Drag(at("Datum", 0.5), at("2023", 0.5));
        Ok("  over several lines", text.Text.Contains("16.12.2024\r\nBetreff"), text.Text);
        text.SelectAllText();
        Ok("  everything", text.Text.StartsWith("Erika") && text.Text.Split('\n').Length == p.Lines.Count, text.Text);
        text.Drag(new Point(5, 5), new Point(7, 7));
        CopyText(text.Text);
        Ok("  a click is not dragging, copied", Copied.StartsWith("Erika"));
        f.Close();
        SetView(true);
        await WaitFor(() => listText != null && listText.HasText);
        listText.Drag(at("Betreff", 0.1), at("Nebenkostenabrechnung", 0.9));
        Ok("preview beside the list, too", listText.Text == "Betreff: Nebenkostenabrechnung", listText.Text);
        UpdateLayout();
        Photo(this, o + @"\z-textlist.png");
        SetView(false);
    }

    async Task SearchableTest(string o)
    {
        await Finale(async () =>
        {
            await Task.Run(() => PlacesLogic(o));
            string z = o + @"\target_searchable";
            Directory.CreateDirectory(z);
            TargetFolder = z;
            OpenFolderAfter = false;
            SavingIsMain = true;
            Straight = SetUpright = true;
            // upright, crooked, upside down, blank
            Turned(o + @"\b3.jpg", o + @"\f1.jpg", 2);
            Rotation.Rotate(o + @"\b4.jpg", o + @"\f2.jpg", 180);
            string pdf = o + @"\mixed.pdf";
            Pdf.Write(new[] { "b1", "f1", "f2", "r1" }.Select(x => Tuple.Create(o + "\\" + x + ".jpg", 300)).ToList(), pdf);
            await Open(pdf, ImportKind.Finished);
            await WaitFor(() => !images.Pending(workspace.Pages) && !texts.Pending(workspace.Pages));
            var pages = Docs[0].Visible;
            Ok(
                "after reading the places of all words are there",
                pages.Length == 3 && pages.All(x => PageText.Load(x.Jpg) != null)
            );
            Ok(
                "  also on the straightened and the rotated page",
                pages.All(x => OnThePicture(x.Jpg, PageText.Load(x.Jpg)) > 0.9),
                string.Join(" ", pages.Select(x => OnThePicture(x.Jpg, PageText.Load(x.Jpg))))
            );
            Docs[0].Name = "Suche";
            Draw();
            await Save();
            string saved = z + @"\Suche.pdf";
            var found = TextIn(saved);
            Ok(
                "saved: the words of all pages, with umlauts",
                found.Length == 3
                    && found[0].Contains("Nebenkostenabrechnung 2023")
                    && found[1].Contains("März")
                    && found[2].Contains("Rechnungsnummer 4892"),
                string.Join(" / ", found)
            );
            using (var file = new PdfReader(saved))
            {
                file.Page(0, o + @"\back.jpg");
                double before = PageImage.Dark(pages[0].Jpg);
                Ok("  nothing of it is visible", Math.Abs(PageImage.Dark(o + @"\back.jpg") - before) < 0.1 * before);
            }
            Undo();
            await SelectText(pages, o);

            // By hand: rotated, and saved right away
            Rotate(pages[0], 180, null);
            await WaitFor(() => !images.Pending(workspace.Pages) && !texts.Pending(workspace.Pages));
            Rotate(pages[0], 180, null);
            await Save();
            Ok("rotated and saved at once: read when saving", TextIn(z + @"\Suche (2).pdf")[0].Contains("Nebenkostenabrechnung"));
            Undo();

            // For Paperless nothing changes
            var plain = pages.Select(x => Tuple.Create(x.Jpg, x.Dpi)).ToList();
            BuildPdf(pages, o + @"\sent.pdf", false);
            Pdf.Write(plain, o + @"\without.pdf");
            Ok(
                "sent PDFs stay without",
                Latin(o + @"\sent.pdf") == Latin(o + @"\without.pdf") && !Latin(o + @"\sent.pdf").Contains("/Font")
            );
            Pdf.Write(plain, o + @"\none.pdf", new PageText[3]);
            Ok("no text recognized: the same file as without", Latin(o + @"\none.pdf") == Latin(o + @"\without.pdf"));

            // Speed: 200 pages, with everything read beforehand
            var many = Enumerable.Range(0, 200).Select(i => pages[i % 3]).ToArray();
            var clock = Stopwatch.StartNew();
            Pdf.Write(many.Select(x => Tuple.Create(x.Jpg, x.Dpi)).ToList(), o + @"\m1.pdf");
            long without = clock.ElapsedMilliseconds;
            clock.Restart();
            Pdf.Write(
                many.Select(x => Tuple.Create(x.Jpg, x.Dpi)).ToList(),
                o + @"\m2.pdf",
                many.Select(x => PageText.Of(x.Jpg)).ToArray()
            );
            Ok(
                "200 pages: hardly slower",
                clock.ElapsedMilliseconds < without + 2000,
                without + " " + clock.ElapsedMilliseconds + " ms"
            );
            Console.WriteLine("  200 pages: without " + without + " ms, with text " + clock.ElapsedMilliseconds + " ms");
            Properties = new PdfProperties { On = true };
            await Save();
            Ok(
                "together with properties",
                PropertiesIn(z + @"\Suche (3).pdf") != null && TextIn(z + @"\Suche (3).pdf").Length == 3
            );
        });
    }
}
