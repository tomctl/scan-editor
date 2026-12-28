// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Straighten pages and set them upright, checked with pages of known skew
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GD = System.Drawing;

partial class T
{
    const string Naps2 = @"C:\Program Files\NAPS2\NAPS2.Console.exe"; // only for cross-checking in the tests

    static void Naps(string o, string a)
    {
        using (
            var p = Process.Start(
                new ProcessStartInfo(Naps2, a)
                {
                    WorkingDirectory = o,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                }
            )
        )
            p.WaitForExit();
    }

    // Page with a known skew: letter, little text, table, photo, blank; some noise and tinted paper as when scanning
    static void Skew(string file, string kind, double degrees, bool landscape)
    {
        int w = landscape ? 3508 : 2480;
        int h = landscape ? 2480 : 3508;
        var z = new Random(5);
        using (var b = new GD.Bitmap(w, h, GD.Imaging.PixelFormat.Format24bppRgb))
        {
            b.SetResolution(300, 300);
            using (var g = GD.Graphics.FromImage(b))
            using (var f = new GD.Font("Arial", 11))
            using (var gr = new GD.Font("Arial", 20))
            {
                g.Clear(GD.Color.FromArgb(244, 243, 239));
                g.TextRenderingHint = GD.Text.TextRenderingHint.AntiAlias;
                g.TranslateTransform(w / 2f, h / 2f);
                g.RotateTransform((float)degrees);
                g.TranslateTransform(-w / 2f, -h / 2f);
                var k = kind == "pale" ? GD.Brushes.DarkGray : GD.Brushes.Black;
                if (kind == "letter" || kind == "pale")
                {
                    g.DrawString("Hausverwaltung Beispiel", gr, k, 280, 260);
                    for (int i = 0; i < (h - 900) / 80; i++)
                        if (i % 7 != 6)
                            g.DrawString(
                                "Lorem ipsum dolor sit amet, consetetur sadipscing elitr, sed diam" + new string(' ', 1),
                                f,
                                k,
                                280 + (i % 7 == 0 ? 60 : 0),
                                600 + i * 80
                            );
                }
                if (kind == "little")
                {
                    g.DrawString("Seite 4 von 6", f, k, 1100, h - 350);
                    g.DrawString("Mit freundlichen Grüßen", f, k, 280, 700);
                    g.DrawString("Erika Muster, Hausverwaltung", f, k, 280, 1000);
                }
                if (kind == "table")
                    for (int i = 0; i < 22; i++)
                    {
                        g.DrawLine(new GD.Pen(k, 3), 280, 500 + i * 100, w - 280, 500 + i * 100);
                        g.DrawString("Position " + i, f, k, 300, 520 + i * 100);
                        g.DrawString((i * 37.5).ToString("0.00"), f, k, w - 600, 520 + i * 100);
                    }
                if (kind == "photo")
                    for (int i = 0; i < 900; i++)
                        using (var p = new GD.SolidBrush(GD.Color.FromArgb(z.Next(256), z.Next(256), z.Next(256))))
                            g.FillEllipse(p, z.Next(300, w - 500), z.Next(300, h - 500), z.Next(20, 250), z.Next(20, 250));
                for (int i = 0; i < 400; i++)
                    g.FillEllipse(GD.Brushes.Gray, z.Next(w), z.Next(h), 3, 3);
            }
            Rotation.Jpeg(b, file);
        }
    }

    static string[] PdfImages(string pdf, string o)
    {
        using (var file = new PdfReader(pdf))
            return Enumerable
                .Range(0, file.Count)
                .Select(i =>
                {
                    string destinationPath = o + @"\wieder" + i + ".jpg";
                    file.Page(i, destinationPath);
                    return destinationPath;
                })
                .ToArray();
    }

    static double Rest(string f)
    {
        using (var b = new GD.Bitmap(f))
            return Rotation.Angle(b);
    }

    // Cross-check: rotate by exactly 1 more degree; if that is not detected, the measurement is worthless
    static double Trial(string f)
    {
        using (var b = new GD.Bitmap(f))
        using (var z = new GD.Bitmap(b.Width, b.Height, GD.Imaging.PixelFormat.Format24bppRgb))
        {
            using (var g = GD.Graphics.FromImage(z))
            {
                g.Clear(GD.Color.White);
                g.InterpolationMode = GD.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.TranslateTransform(b.Width / 2f, b.Height / 2f);
                g.RotateTransform(1);
                g.TranslateTransform(-b.Width / 2f, -b.Height / 2f);
                g.DrawImage(b, new GD.Rectangle(0, 0, b.Width, b.Height));
            }
            return Math.Abs(Rotation.Angle(z) - 1);
        }
    }

    Task StraightTest(string o)
    {
        return Task.Run(() =>
        {
            try
            {
                o += @"\straight";
                Directory.CreateDirectory(o);
                double us = 0;
                double them = 0;
                var clock = new Stopwatch();
                int figure = 0;
                foreach (var kind in new[] { "letter", "little", "table", "pale" })
                foreach (double g in new[] { 0, 0.3, -1.2, 3.5, -7 })
                {
                    string n = kind + g.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    string f = o + "\\" + n + ".jpg";
                    Skew(f, kind, g, kind == "letter" && g == 3.5);
                    double e = Rest(f);
                    clock.Start();
                    bool yes = Rotation.Straighten(f, o + "\\" + n + "-ours.jpg");
                    clock.Stop();
                    figure++;
                    double r1 = Math.Abs(g - (yes ? e : 0));
                    us = Math.Max(us, r1);
                    Ok("straight " + n, r1 < 0.12 && (g != 0 || !yes), "detected " + e);
                    if (yes)
                    {
                        r1 = Trial(o + "\\" + n + "-ours.jpg");
                        us = Math.Max(us, r1);
                        if (r1 > 0.08)
                            Ok("result " + n, false, r1);
                    }
                    if (Large && File.Exists(Naps2)) // only for comparison, checks nothing
                    {
                        Naps(o, "-n 0 -i " + n + ".jpg -o " + n + "-theirs.jpg --deskew --disableocr -f");
                        double r2 = Trial(o + "\\" + n + "-theirs.jpg");
                        them = Math.Max(them, r2);
                        Console.WriteLine(
                            "  " + n + ": remainder ours " + r1.ToString("0.00") + ", NAPS2 " + r2.ToString("0.00")
                        );
                    }
                }
                Console.WriteLine(
                    "  largest deviation: ours "
                        + us.ToString("0.00")
                        + ", NAPS2 "
                        + them.ToString("0.00")
                        + "; "
                        + clock.ElapsedMilliseconds / figure
                        + " ms per page"
                );
                // The corners that become free when rotating get the color of the paper (244, 243, 239)
                using (var b = new GD.Bitmap(o + @"\letter-7-ours.jpg"))
                {
                    var corner = b.GetPixel(3, 3);
                    Ok("corners in paper color", Math.Abs(corner.R - 244) < 4 && Math.Abs(corner.B - 239) < 4, corner);
                }
                foreach (var kind in new[] { "photo", "blank" })
                {
                    Skew(o + "\\" + kind + ".jpg", kind, 2, false);
                    Ok(kind + " stays unchanged", !Rotation.Straighten(o + "\\" + kind + ".jpg", o + "\\x.jpg"));
                }
                // Write a PDF and open it again, also with another program
                string gray = o + @"\gray.jpg";
                var e8 = new System.Windows.Media.Imaging.JpegBitmapEncoder();
                e8.Frames.Add(
                    System.Windows.Media.Imaging.BitmapFrame.Create(
                        new System.Windows.Media.Imaging.FormatConvertedBitmap(
                            new System.Windows.Media.Imaging.BitmapImage(new Uri(o + @"\letter0.jpg")),
                            System.Windows.Media.PixelFormats.Gray8,
                            null,
                            0
                        )
                    )
                );
                using (var s = File.Create(gray))
                    e8.Save(s);
                var l = new[]
                {
                    Tuple.Create(o + @"\letter0.jpg", 300),
                    Tuple.Create(gray, 200),
                    Tuple.Create(o + @"\letter3.5.jpg", 300),
                };
                Pdf.Write(l, o + @"\a.pdf");
                Pdf.Write(l, o + @"\b.pdf");
                Ok("same pages = same file", File.ReadAllBytes(o + @"\a.pdf").SequenceEqual(File.ReadAllBytes(o + @"\b.pdf")));
                Func<IEnumerable<string>, string> gr = d =>
                    string.Join(
                        " ",
                        d.Select(x =>
                        {
                            using (var b = new GD.Bitmap(x))
                                return b.Width + "x" + b.Height + (Rest(x) == 0 ? "" : "~");
                        })
                    );
                string expected = "2480x3508 3720x5262 3508x2480~";
                string p1 = gr(PdfImages(o + @"\a.pdf", o));
                Ok("PDF opened with Windows", p1 == expected, p1);
                Naps(o, "-n 0 -i a.pdf -o naps_$(n).jpg --disableocr -f");
                string p2 = gr(Directory.GetFiles(o, "naps_*.jpg").OrderBy(x => x));
                Ok(
                    "PDF opened with NAPS2",
                    p2.Replace("3720x5262", "2480x3508") == expected.Replace("3720x5262", "2480x3508"),
                    p2
                );
                File.WriteAllText(o + @"\broken.pdf", "nix");
                string m = "";
                try
                {
                    new PdfReader(o + @"\broken.pdf");
                }
                catch (Exception e)
                {
                    m = e.Message;
                }
                Ok("broken PDF reported clearly", m.Contains("lässt sich nicht öffnen"), m);
            }
            catch (Exception e)
            {
                failures++;
                Console.WriteLine("ABORTED " + e);
            }
            Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        });
    }

    Task RotationTest(string o)
    {
        return Task.Run(() =>
        {
            try
            {
                // Orientation: every page in all four directions; lorem = not German, nothing may be rotated there
                string root = o;
                o += @"\lage";
                Directory.CreateDirectory(o);
                var u2 = Stopwatch.StartNew();
                int lz = 0;
                foreach (var n in new[] { "b1", "b2", "b3", "v1", "r2" })
                foreach (int g in new[] { 0, 90, 180, 270 })
                {
                    string f = root + "\\" + n + ".jpg";
                    string t;
                    if (g != 0)
                    {
                        string z = o + "\\l" + n + g + ".jpg";
                        Rotation.Rotate(f, z, g);
                        f = z;
                    }
                    int e = Rotation.Status(f, out t);
                    lz++;
                    bool clear = n == "b1" || n == "b3";
                    Ok("orientation " + n + " " + g, e == (360 - g) % 360 || !clear && e == 0, "gedreht um " + e);
                    Console.WriteLine("  Orientation " + n + " " + g + ": rotates by " + e + ", words " + Suggestion.Readable(t));
                }
                Console.WriteLine("  Orientation: " + u2.ElapsedMilliseconds / lz + " ms per page");
            }
            catch (Exception e)
            {
                failures++;
                Console.WriteLine("ABORTED " + e);
            }
            Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        });
    }
}
