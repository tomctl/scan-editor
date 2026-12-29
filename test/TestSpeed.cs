// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Measures how long the editor takes with a large stack: run.sh speed
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

partial class T
{
    // Average time in ms, the best of three rounds
    static double Measure(int times, Action run)
    {
        double best = double.MaxValue;
        for (int k = 0; k < 3; k++)
        {
            var clock = Stopwatch.StartNew();
            for (int i = 0; i < times; i++)
                run();
            best = Math.Min(best, clock.Elapsed.TotalMilliseconds / times);
        }
        return best;
    }

    // 500 documents with two pages each, with and without searchable text in turns, so a slow moment hits both
    static void SaveMany(Page[] pages, string o)
    {
        var plain = new Stopwatch();
        var searchable = new Stopwatch();
        for (int i = 0; i < 500; i++)
        {
            var two = new[] { pages[i % pages.Length], pages[(i + 1) % pages.Length] };
            for (int k = 0; k < 2; k++)
            {
                bool text = (i + k) % 2 == 0;
                var clock = text ? searchable : plain;
                clock.Start();
                BuildPdf(two, o + @"\many" + i % 10 + ".pdf", text);
                clock.Stop();
            }
        }
        Console.WriteLine(
            "500 documents, save: " + plain.ElapsedMilliseconds + " ms, searchable " + searchable.ElapsedMilliseconds + " ms"
        );
        Ok("searchable text hardly slows down saving", searchable.ElapsedMilliseconds < plain.ElapsedMilliseconds + 5000);
    }

    void Redraw()
    {
        Draw();
        UpdateLayout();
    }

    async Task Speed(string o)
    {
        try
        {
            // Load 24 pages, set them upright, straighten and read them
            var names = new[] { "b1", "b2", "b3", "b4", "v1", "r2" };
            string pdf = o + @"\tempo.pdf";
            Pdf.Write(Enumerable.Range(0, 24).Select(i => Tuple.Create(o + "\\" + names[i % 6] + ".jpg", 300)).ToList(), pdf);
            var clock = Stopwatch.StartNew();
            await Open(pdf, ImportKind.Finished);
            Console.WriteLine("Load, 24 pages: " + clock.ElapsedMilliseconds + " ms");
            await WaitFor(() => Docs[0].Pages.All(s => s.Omitted || s.Content != null && s.Checked));
            Console.WriteLine("until everything is read: " + clock.ElapsedMilliseconds + " ms");

            await Task.Run(() => SaveMany(Docs[0].Visible, o));

            // 72 pages in 12 documents, all with text of their own
            var all = Docs[0].Pages.ToList();
            string text =
                Docs[0].Pages[0].Content
                + "\n"
                + string.Join(" ", Enumerable.Range(0, 250).Select(i => "wort" + (char)(97 + i % 26) + (char)(97 + i / 26)));
            Docs.Clear();
            for (int d = 0; d < 12; d++)
                Docs.Add(
                    new Doc
                    {
                        Pages = Enumerable
                            .Range(0, 6)
                            .Select(i =>
                            {
                                var v = all[(d * 6 + i) % all.Count];
                                return new Page
                                {
                                    Jpg = v.Jpg,
                                    Pdf = v.Pdf,
                                    Image = v.Image,
                                    Text = "Seite " + (i + 1),
                                    Content =
                                        text + "\nNummer " + (d * 100 + i) + " " + (d * 7 + i * 131) + " " + (d * 13 + i * 977),
                                    Checked = true,
                                };
                            })
                            .ToList(),
                    }
                );
            Unsaved = true;
            Redraw();
            var page = Docs[0].Pages[1];
            Action omit = () =>
            {
                Omit(page);
                UpdateLayout();
            };
            Console.WriteLine("Omit a page, 72 pages: " + Measure(4, omit).ToString("0.0") + " ms");
            Console.WriteLine("Redraw, 72 pages: " + Measure(5, Redraw).ToString("0.0") + " ms");
            Console.WriteLine("  of that without layout: " + Measure(5, Draw).ToString("0.0") + " ms");
            for (int i = 0; i < 25; i++)
            {
                Omit(Docs[i % 12].Pages[1]);
                Omit(Docs[i % 12].Pages[1]);
            }
            var backup = typeof(Editor).GetMethod(
                "Backup",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance
            );
            backup.Invoke(this, null);
            Console.WriteLine(
                "Backup without a change, 50 steps: " + Measure(5, () => backup.Invoke(this, null)).ToString("0.0") + " ms"
            );
            var t = await MeasureList(500);
            Ok("list with 500 documents is smooth", t.Open < 500 && t.Draw < 50 && t.Enter < 50);
            new Paperless { FilePath = Service.FilePath }.Remember("geheim");
            SetLists();
            SavingIsMain = false;
            Outbox.Pause();
            var send = await SendMany();
            Console.WriteLine(
                "500 documents, send one by one: " + Center(send) + " ms, recently " + Center(send.Skip(50)) + " ms"
            );
            Ok("sending one by one stays fast", Docs.Count == 440 && Center(send.Skip(50)) < 200, Docs.Count);
            Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        }
        catch (Exception e)
        {
            Console.WriteLine("ABORTED " + e);
        }
        Unsaved = false;
        WithoutAsking();
        Close();
    }
}
