// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Barcodes and QR codes on scanned pages: made by another program (data\codes.txt), turned, crooked, small, and pages without any
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GD = System.Drawing;

partial class T
{
    class Code
    {
        public string Kind;
        public string Content;
        public int Width;
        public bool[][] Rows;
    }

    static Code[] MadeCodes(string o)
    {
        return File.ReadAllLines(o + @"\test\data\codes.txt")
            .Where(x => !x.StartsWith("#"))
            .Select(x => x.Split('\t'))
            .Select(x => new Code
            {
                Kind = x[0],
                Content = x[1],
                Width = int.Parse(x[2]),
                Rows = x[3]
                    .Split('/')
                    .Select(r =>
                        r.Reverse()
                            .SelectMany(h =>
                                Enumerable.Range(0, 4).Select(i => (Convert.ToInt32(h.ToString(), 16) >> i & 1) == 1)
                            )
                            .ToArray()
                    )
                    .ToArray(),
            })
            .ToArray();
    }

    static void DrawCode(GD.Graphics g, Code c, int left, int top, int module)
    {
        int height = c.Rows.Length > 1 ? module : 150; // barcodes 13 mm high
        for (int y = 0; y < c.Rows.Length; y++)
        for (int x = 0; x < c.Rows[y].Length; x++)
            if (c.Rows[y][x])
                g.FillRectangle(GD.Brushes.Black, left + x * module, top + y * height, module, height);
    }

    // A4 at 300 dpi
    static void CodePage(string file, Action<GD.Graphics> draw)
    {
        using (var b = new GD.Bitmap(2480, 3508, GD.Imaging.PixelFormat.Format24bppRgb))
        {
            b.SetResolution(300, 300);
            using (var g = GD.Graphics.FromImage(b))
            {
                g.Clear(GD.Color.White);
                draw(g);
            }
            Rotation.Jpeg(b, file);
        }
    }

    static void BarcodeTest(string o)
    {
        try
        {
            var codes = MadeCodes(o);
            var tasks = new List<Tuple<string, string[], float, double>>();
            foreach (bool small in new[] { true, false })
                for (int i = 0; i < codes.Length; i += 5)
                {
                    var here = codes.Skip(i).Take(5).ToArray();
                    string page = o + @"\codes" + small + i + ".jpg";
                    CodePage(
                        page,
                        g =>
                        {
                            for (int k = 0; k < here.Length; k++)
                                DrawCode(
                                    g,
                                    here[k],
                                    500 + k * 60,
                                    250 + k * 600,
                                    here[k].Rows.Length > 1
                                        ? small
                                            ? 4
                                            : 8
                                        : small
                                            ? 3
                                            : 5
                                );
                            using (var font = new GD.Font("Arial", 11))
                                g.DrawString("Bitte zwischen zwei Dokumente legen", font, GD.Brushes.Black, 500, 3300);
                        }
                    );
                    foreach (float angle in new[] { 0f, 90f, 180f, 270f, 1.5f, -2f })
                        tasks.Add(Tuple.Create(page, here.Select(x => x.Content).Distinct().ToArray(), angle, 1.0));
                    if (!small) // 150 dpi
                        foreach (float angle in new[] { 0f, 1f, -1.5f })
                            tasks.Add(Tuple.Create(page, here.Select(x => x.Content).Distinct().ToArray(), angle, 0.5));
                }
            var results = new string[tasks.Count][];
            Parallel.For(
                0,
                tasks.Count,
                new ParallelOptions { MaxDegreeOfParallelism = 3 },
                i =>
                {
                    string z = o + @"\scan" + i + ".jpg";
                    string turned = tasks[i].Item1;
                    float angle = tasks[i].Item3;
                    if (angle % 90 == 0 && angle != 0)
                    {
                        turned = o + @"\turn" + i + ".jpg";
                        Rotation.Rotate(tasks[i].Item1, turned, (int)angle);
                        angle = 0;
                    }
                    AsScanned(turned, z, angle, tasks[i].Item4);
                    results[i] = Barcode.Read(z);
                }
            );
            for (int i = 0; i < tasks.Count; i++)
            {
                var missing = tasks[i].Item2.Except(results[i]).ToArray();
                var wrong = results[i].Except(tasks[i].Item2).ToArray();
                Ok(
                    Path.GetFileNameWithoutExtension(tasks[i].Item1)
                        + ", "
                        + tasks[i].Item3
                        + "°, "
                        + 300 * tasks[i].Item4
                        + " dpi: all read, nothing else",
                    missing.Length + wrong.Length == 0,
                    "missing: " + string.Join(" | ", missing) + " wrong: " + string.Join(" | ", wrong)
                );
            }

            // Dirt: a stroke through the code. Barcodes are read above and below it, QR codes repair themselves
            var qr = codes.First(x => x.Kind == "QR6" && x.Content == "PATCHT");
            var bars = codes.First(x => x.Kind == "Code128" && x.Content == "PATCHT");
            CodePage(
                o + @"\dirt.jpg",
                g =>
                {
                    DrawCode(g, qr, 500, 500, 8);
                    g.FillRectangle(GD.Brushes.Black, 590, 580, 20, 20);
                    g.FillRectangle(GD.Brushes.White, 560, 610, 14, 26);
                }
            );
            Ok("QR code with dirt", Barcode.Read(o + @"\dirt.jpg").SequenceEqual(new[] { "PATCHT" }));
            CodePage(
                o + @"\dirt2.jpg",
                g =>
                {
                    DrawCode(g, bars, 500, 500, 4);
                    using (var pen = new GD.Pen(GD.Color.Black, 9))
                        g.DrawLine(pen, 480, 560, 950, 590);
                }
            );
            Ok("barcode with a stroke", Barcode.Read(o + @"\dirt2.jpg").SequenceEqual(new[] { "PATCHT" }));

            var clock = new Stopwatch();
            foreach (
                string name in new[] { "b1", "b2", "b3", "b4", "v1", "r1", "r2", "e1" }.Where(x =>
                    File.Exists(o + "\\" + x + ".jpg")
                )
            )
            {
                clock.Start();
                var none = Barcode.Read(o + "\\" + name + ".jpg");
                clock.Stop();
                Ok("no code on " + name, none.Length == 0, string.Join(" | ", none));
            }
            Console.WriteLine("  8 pages without a code: " + clock.ElapsedMilliseconds + " ms");
        }
        catch (Exception e)
        {
            failures++;
            Console.WriteLine("ABORTED " + e);
        }
        Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        Environment.Exit(0);
    }
}
