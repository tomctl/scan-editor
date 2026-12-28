// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Send or save single documents already
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

partial class T
{
    async Task SingleTest(string o)
    {
        try
        {
            var at = new FakePaperless(18984);
            string tok = o + @"\einzeln.tok";
            await Open(o + @"\letters.pdf", ImportKind.Finished);
            await Task.Run(() =>
            {
                images.Wait();
                texts.Wait();
            });
            await Calm();

            // without Paperless it is saved
            TargetFolder = o + @"\target-single";
            Directory.CreateDirectory(TargetFolder);
            ManyDocs(3, i => "Vertrag " + (i + 1));
            Draw();
            await Calm();
            Photo(this, o + @"\l2.png");
            Ok(
                "without Paperless: the button saves",
                FileButtons().Length == 3 && FileButtons().All(x => (string)x.Content == "Speichern")
            );
            await FileSingle(new[] { Docs[1] }, false);
            Ok(
                "only this one saved",
                Docs.Select(d => d.Name).SequenceEqual(new[] { "Vertrag 1", "Vertrag 3" })
                    && Directory.GetFiles(TargetFolder).Select(Path.GetFileName).SequenceEqual(new[] { "Vertrag 2.pdf" }),
                string.Join(",", Directory.GetFiles(TargetFolder))
            );
            Undo();
            Ok("undo after saving", Docs.Count == 3 && Docs[1].Name == "Vertrag 2" && Unsaved);

            new Paperless { FilePath = tok }.Remember("geheim");
            Service.Url = at.Url;
            Service.FilePath = tok;
            Service.Merge(null);
            SavingIsMain = false;
            Outbox.Pause();
            var template = workspace.Pages.ToArray();
            Clear();

            // 20 in a row with Ctrl+Enter, first in the list, then in the pages
            foreach (bool sendAsList in new[] { true, false })
            {
                Clear();
                Docs.Add(new Doc { Pages = template.ToList() });
                ManyDocs(20, i => "2024-12-16 Rechnung " + (i + 1));
                SetView(sendAsList);
                await Calm();
                string where = sendAsList ? "List: " : "Pages: ";
                if (!sendAsList)
                {
                    await FileCurrent();
                    await Calm();
                    Ok(
                        where + "nothing sent without a document, jumped to the first",
                        Docs.Count == 20 && Mark() == "1 name",
                        Mark()
                    );
                }
                string field = sendAsList ? "titel " : "name ";
                int before = Outbox.All().Length;
                var order = new List<string>();
                var timesList = new List<long>();
                for (int i = 0; i < 20; i++)
                {
                    order.Add(Mark() + " " + Docs[0].Name.Split(' ').Last());
                    var clock = Stopwatch.StartNew();
                    await FileCurrent();
                    UpdateLayout();
                    timesList.Add(clock.ElapsedMilliseconds);
                    await Calm();
                }
                Console.WriteLine("  " + where + "Sending in ms: " + string.Join(" ", timesList));
                Ok(
                    where + "Ctrl+Enter 20 times",
                    order.SequenceEqual(Enumerable.Range(1, 20).Select(i => "1 " + field + i)) && Docs.Count == 0,
                    string.Join("|", order)
                );
                Ok(
                    where + "each exactly once in the outbox",
                    Outbox
                        .All()
                        .Skip(before)
                        .Select(x => x.Titel)
                        .SequenceEqual(Enumerable.Range(1, 20).Select(i => "Rechnung " + i)),
                    string.Join("|", Outbox.All().Select(x => x.Titel))
                );
                Ok(where + "afterwards empty and done", TitleText.StartsWith("✓") && !Unsaved, TitleText);
                Undo();
                Undo();
                await Calm();
                Ok(
                    where + "undo brings back one after another",
                    Docs.Count == 2 && Docs.All(d => d.IsSent) && !Unsaved,
                    Docs.Count
                );
                await FileCurrent();
                Ok(where + "what was handed over is not sent again", Outbox.All().Length == before + 20, Outbox.All().Length);
            }

            // large batch: fast even with many steps in the history
            Clear();
            Docs.Add(new Doc { Pages = template.ToList() });
            var duration = await SendMany();
            ShowColumn("status", true);
            DragPreview(850);
            await Calm();
            Photo(this, o + @"\l5.png");
            Width = 900;
            foreach (var s in new[] { "datum", "korrespondent", "typ", "tags", "status" })
                ShowColumn(s, false);
            DragPreview(420);
            await Calm();
            Photo(this, o + @"\l6.png");
            Ok(
                "very narrow list: the title stays readable",
                view.ScrollableWidth < 1 && Lines()[0].Main.ActualWidth > 170,
                Lines()[0].Main.ActualWidth
            );
            Width = 1240;
            await Calm();
            Console.WriteLine(
                "  " + Many(500, 100) + " documents, sent " + duration.Count + " times, ms each: " + string.Join(" ", duration)
            );
            Console.WriteLine("  of that: " + Timing());
            // Compared instead of timed: here all parts run at the same time. "speed" checks the real time
            Ok(
                "many documents: sending does not get slower with the history",
                Center(duration.Skip(duration.Count - 10)) < 2 * Center(duration.Take(10)) + 30,
                Center(duration.Take(10)) + " " + Center(duration.Skip(duration.Count - 10))
            );

            // from the middle
            Clear();
            Docs.Add(new Doc { Pages = template.ToList() });
            ManyDocs(40, i => "2024-12-16 Brief " + (i + 1));
            SetView(false);
            await Calm();
            view.ScrollToVerticalOffset(4000);
            await Calm();
            Func<string> top = () =>
            {
                UpdateLayout();
                var b = ((Panel)view.Content)
                    .Children.OfType<FrameworkElement>()
                    .Select(
                        (x, i) =>
                            new
                            {
                                Y = Math.Round(x.TranslatePoint(new Point(), view).Y),
                                Up = x.ActualHeight,
                                Doc = Docs[i],
                            }
                    )
                    .First(x => x.Y + x.Up > 0);
                return b.Doc.Name + " " + b.Y;
            };
            string start = top();
            int first = Docs.FindIndex(d => start.StartsWith(d.Name + " "));
            await FileSingle(new[] { Docs[2], Docs[5] }, false);
            await Calm();
            Ok("sent above: page position stays", top() == start && Docs.Count == 38, start + " / " + top());
            var later = Docs[first + 1];
            await FileSingle(new[] { later }, false);
            await Calm();
            Ok("sent below: page position stays", top() == start && !Docs.Contains(later), start + " / " + top());
            Photo(this, o + @"\l3.png");
            Ok(
                "numbers run through",
                Texts(view)
                    .Where(x => x.StartsWith("Dokument "))
                    .SequenceEqual(Enumerable.Range(1, 37).Select(i => "Dokument " + i))
            );
            selected.Add(Docs[0].Pages[0]);
            selected.Add(Docs[3].Pages[0]);
            Draw();
            await Calm();
            Photo(this, o + @"\l4.png");
            await FileSingle(new[] { Docs[1] }, false);
            Ok("selection stays", Selection.Length == 2, Selection.Length);
            int figure = Outbox.All().Length;
            await FileSingle(BulkDocs(), false);
            Ok("selection sent", Outbox.All().Length == figure + 2 && Docs.Count == 34 && selected.Count == 0, Docs.Count);
            var last = Docs.Last();
            SetView(true);
            await Calm();
            FocusCell(Lines()[10], MainColumn);
            await Calm();
            string afterwards = Docs[11].Name;
            await FileCurrent();
            await Calm();
            Ok(
                "list, from the middle: the next one in the same place",
                Mark() == "11 titel" && Docs[10].Name == afterwards,
                Mark()
            );
            FocusCell(Lines().Last(), MainColumn);
            await Calm();
            await FileCurrent();
            await Calm();
            Ok("after the last one comes the one before", Mark() == Docs.Count + " titel" && !Docs.Contains(last), Mark());

            // Questions and protection
            Docs[0].Correspondent = "Ganz Neu";
            Answer.Enqueue(false);
            figure = Docs.Count;
            await FileSingle(new[] { Docs[0] }, true);
            Ok("new correspondent: asks", Last.StartsWith("In Paperless neu anlegen?") && Docs.Count == figure, Last);
            Docs[1].Date = "31.02.2024";
            await FileSingle(new[] { Docs[1] }, true);
            Ok("wrong date: stays", Last.StartsWith("Dokument 2: Datum prüfen") && Docs.Count == figure, Last);
            Fronts.Add(Docs[2].Pages[0]);
            Fronts.Add(Docs[4].Pages[0]);
            Backs = 1;
            await FileSingle(new[] { Docs[2] }, true);
            Ok("backs still missing: stays", Docs.Count == figure && Obstacle(Docs[2]) != null);
            await FileSingle(new[] { Docs[3] }, true);
            Ok(
                "others can go, the open stack stays",
                Docs.Count == figure - 1 && Fronts.Count == 2,
                Docs.Count + " " + Fronts.Count
            );
            Fronts.Clear();
            Backs = 0;

            await LoadAndSend(o);
            await OnTheWayTest(o);
        }
        catch (Exception e)
        {
            failures++;
            Console.WriteLine("ABORTED " + e);
        }
        Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        Unsaved = false;
        Outbox.Remove(Outbox.All().Select(x => x.Id).ToArray());
        Close();
    }

    Button[] FileButtons()
    {
        return Buttons(view).Where(x => (string)x.Content == "Speichern" || (string)x.Content == "Senden").ToArray();
    }

    static long Center(IEnumerable<long> timesList)
    {
        var a = timesList.OrderBy(x => x).ToArray();
        return a[a.Length / 2];
    }

    // Send several of many documents one after another, in ms
    async Task<List<long>> SendMany()
    {
        ManyDocs(Many(500, 100), i => "2024-12-16 Beleg " + (i + 1));
        SetView(true);
        await Calm();
        var duration = new List<long>();
        for (int i = 0; i < Many(60, 30); i++)
        {
            var clock = Stopwatch.StartNew();
            await FileCurrent();
            UpdateLayout();
            duration.Add(clock.ElapsedMilliseconds);
            await Calm();
        }
        return duration;
    }

    // While a PDF is loading, whatever is complete can already go
    async Task LoadAndSend(string o)
    {
        SetView(false);
        Clear();
        await Open(o + @"\v.pdf", ImportKind.Finished);
        await Task.Run(() =>
        {
            images.Wait();
            texts.Wait();
        });
        await Calm();
        Docs[0].Name = "Schon da";
        int figure = Outbox.All().Length;
        var loadingTask = Open(o + @"\all.pdf", ImportKind.Finished);
        while (Docs.Count < 2 && !loadingTask.IsCompleted)
            await Task.Delay(5);
        bool inMiddle = IsScanning;
        await FileSingle(new[] { Docs[1] }, false);
        Ok("still loading: the incomplete one stays", inMiddle && Outbox.All().Length == figure && Docs.Count == 2, Docs.Count);
        await FileSingle(new[] { Docs[0] }, false);
        bool stillThere = IsScanning;
        Ok(
            "still loading: a complete one can already go",
            stillThere && Outbox.All().Length == figure + 1 && Docs.Count == 1,
            stillThere + " " + Docs.Count
        );
        await loadingTask;
        Ok("the rest finishes loading", Docs.Count == 1 && Docs[0].Pages.Count == 6, Image());
        Clear();
        await Task.Run(() =>
        {
            images.Wait();
            texts.Wait();
        });
    }

    // A process of its own: crashes as soon as the document is in the outbox, before the window knows about it
    async Task SingleCrash(string o)
    {
        Service.Url = "http://localhost:18984";
        Service.FilePath = o + @"\einzeln.tok";
        SetLists();
        SavingIsMain = false;
        await Open(o + @"\v.pdf", ImportKind.Finished);
        await Task.Run(() =>
        {
            images.Wait();
            texts.Wait();
        });
        await Calm();
        Split(Docs[0].Pages[1]);
        Split(Docs[1].Pages[1]);
        for (int i = 0; i < 3; i++)
            Docs[i].Name = "Teil " + (i + 1);
        Outbox.Pause();
        Outbox.Changed += () => Process.GetCurrentProcess().Kill();
        await FileSingle(new[] { Docs[1] }, false);
    }

    async Task OnTheWayTest(string o)
    {
        string folder = o + @"\single-st";
        using (
            var p = Process.Start(
                new ProcessStartInfo(o + @"\test.exe", "\"" + o + "\" singlecrash")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                }
            )
        )
            await Task.Run(() => p.WaitForExit(60000));
        Func<T> fresh = () =>
        {
            var x = new T
            {
                Left = -9000,
                ShowInTaskbar = false,
                ShowActivated = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                ConfigFile = folder + @"\konf-singlecrash.txt",
                OutboxFolder = o + @"\ausgang-singlecrash-fenster",
            };
            x.Service.FilePath = Service.FilePath; // never the real token
            x.Continue();
            x.Show();
            return x;
        };
        var a = fresh();
        Ok(
            "crash while sending: there exactly once",
            a.Outbox.All().Length == 1
                && a.Outbox.All()[0].Titel == "Teil 2"
                && a.Docs.Select(d => d.Name).SequenceEqual(new[] { "Teil 1", "Teil 3" }),
            a.Outbox.All().Length + " " + string.Join("|", a.Docs.Select(d => d.Name))
        );
        a.WithoutAsking();
        a.Close();
        // Crash before that: not in the outbox yet, so still open
        a = fresh();
        a.Docs[0].OnTheWay = "gibt-es-nicht";
        a.WithoutAsking();
        a.Close();
        a = fresh();
        Ok(
            "crash before the outbox: stays in the window",
            a.Docs.Count == 2 && a.Docs.All(d => d.OnTheWay == null && !d.IsSent),
            a.Docs.Count
        );
        a.WithoutAsking();
        a.Unsaved = false;
        a.Close();
    }

    string Timing()
    {
        SavedState g = null;
        double open = Measure(3, () => g = workspace.Accept(1));
        double js = Measure(
            3,
            () => new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(g)
        );
        return "Stand aufnehmen "
            + open.ToString("0")
            + " ms, schreiben "
            + js.ToString("0")
            + " ms, zeichnen "
            + Measure(3, Redraw).ToString("0")
            + " ms";
    }

    void WithoutAsking() // close right away, even with a full outbox
    {
        ShutDown();
    }
}
