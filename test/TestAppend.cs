// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Another PDF: notice with "Anhängen" and "Als Rückseiten", dragging PDFs onto a document, whole documents twice
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

partial class T
{
    const string Add = "Mit Dokument 1 verbinden";
    const string AddMenu = Add + "  ▾"; // could be backs, too

    // The buttons for joining on the documents, in order
    string Offer()
    {
        UpdateLayout();
        return string.Join(" | ", ConnectButtons().Select(x => (string)x.Content));
    }

    Button[] ConnectButtons()
    {
        return Buttons(this)
            .Where(x => x.IsVisible && x.Content is string && Regex.IsMatch((string)x.Content, "^(Mit Dokument |✓ (Wird|Kommt))"))
            .ToArray();
    }

    // Like a click on the menu item; false = does not exist or is disabled
    static bool Pick(ContextMenu menu, string text)
    {
        var menuItem = menu.Items.OfType<MenuItem>().FirstOrDefault(x => text.Equals(x.Header) && x.IsEnabled);
        if (menuItem != null)
            menuItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        return menuItem != null;
    }

    // Pages per document: import and page in it, e.g. "1.1 1.2 | 2.1"
    string Where()
    {
        return string.Join(
            " | ",
            Docs.Select(d => string.Join(" ", d.Pages.Select(s => s.Source.Split('.')[0] + "." + (s.Number + 1))))
        );
    }

    async Task Waiting(Task loadingTask, int pages)
    {
        while (!loadingTask.IsCompleted && (!IsScanning || Docs.Sum(d => d.Pages.Count) < pages))
            await Task.Delay(5);
    }

    void New()
    {
        Clear();
        selected.Clear();
        Draw();
        Last = "";
    }

    // Two parts, so they run side by side: "append" and "drag" (also restart and whole documents twice)
    async Task AppendTest(string o, bool drag)
    {
        try
        {
            TargetFolder = o + @"\target-" + (drag ? "drag" : "append");
            Directory.CreateDirectory(TargetFolder);
            OpenFolderAfter = false;
            if (drag)
            {
                DuplicateLogic();
                await RestartTest(o);
                await DragTest(o);
                await WholeDuplicateTest(o);
            }
            else
            {
                AppendLogic();
                await NoticeTest(o);
                await BacksNoticeTest(o);
                await SeveralTest(o);
                await WhileLoadingTest(o);
                await SpaceTest(o);
            }
        }
        catch (Exception e)
        {
            failures++;
            Console.WriteLine("ABORTED " + e);
        }
        Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        IsScanning = false;
        Unsaved = false;
        Close();
    }

    // ---------- without a window ----------

    static Page[] PageRow(string source, int figure)
    {
        return Enumerable
            .Range(0, figure)
            .Select(i => new Page
            {
                Source = source,
                Number = i,
                Text = "Seite " + (i + 1),
            })
            .ToArray();
    }

    static void AppendLogic()
    {
        var a = new Workspace();
        var front = PageRow("1. PDF", 2);
        var two = PageRow("2. PDF", 3);
        var three = PageRow("3. PDF", 1);
        foreach (var x in new[] { front, two, three })
            a.Docs.Add(new Doc { Pages = x.ToList() });
        a.Docs[1].Name = "Zwei";
        a.Docs[2].Name = "Drei";
        var pdfs = new List<Page[]> { two, three };
        a.Split(two[2]);
        Ok("Logic: split still works", a.Joinable(front[1], pdfs));
        a.Join(front[1], pdfs);
        Func<string> image = () => string.Join("|", a.Docs.Select(d => d.Pages.Count));
        Ok("Logic: appended, the split in the middle stays", image() == "4|2" && a.Docs[0].Name == "Zwei", image());
        a.Docs[1].Name = "von Hand";
        a.Undo();
        Ok(
            "Logic: one step back, including the name taken over",
            image() == "2|2|1|1" && a.Docs[0].Name == "" && a.Docs[1].Name == "Zwei",
            image() + a.Docs[0].Name
        );
        a.Redo();
        Ok("Logic: redone", image() == "4|2" && a.Docs[0].Name == "Zwei", image());
        a.Undo();
        a.Move(new[] { two[1] }, a.Docs[1], two[0]);
        Ok("Logic: rearranged no longer works", !a.Joinable(front[1], pdfs));
        a.TakenBack.Clear();
        a.Docs.RemoveAt(0);
        Ok("Logic: the document before it is gone", !a.Joinable(front[1], new List<Page[]> { three }));
        a = new Workspace();
        a.Docs.Add(new Doc { Pages = front.ToList() });
        Ok("Logic: number of pages matches", a.FrontsFor(a.Docs[0], 2).Length == 2 && a.FrontsFor(a.Docs[0], 3).Length == 0);
        a.Docs[0].Sent = a.Docs[0].Visible;
        Ok("Logic: a sent one gets no backs", a.FrontsFor(a.Docs[0], 2).Length == 0);
        a.Docs[0].Sent = null;
        front[1].Text = "Blatt 1 hinten";
        Ok("Logic: already has backs", a.FrontsFor(a.Docs[0], 2).Length == 0);
    }

    static Doc WithText(params int[] texts)
    {
        return new Doc
        {
            Pages = texts
                .Select(i => new Page
                {
                    Text = "Seite",
                    // every number gives words of its own
                    Content =
                        string.Join(
                            " ",
                            Enumerable
                                .Range(0, 12)
                                .Select(k => "wort" + (char)(97 + i % 26) + (char)(97 + i / 26 % 26) + (char)(97 + k))
                        )
                        + " Nummer "
                        + (1000 + i),
                })
                .ToList(),
        };
    }

    static string Whole(params Doc[] docs)
    {
        var a = new Workspace { Docs = docs.ToList() };
        var whole = a.WholeDuplicates();
        return string.Join(",", a.Docs.Select(d => whole.ContainsKey(d) ? a.Docs.IndexOf(whole[d]) + 1 : 0));
    }

    static void DuplicateLogic()
    {
        Ok("same: whole document", Whole(WithText(1, 2, 3), WithText(1, 2, 3)) == "0,1");
        Ok("same: three documents, all like the first", Whole(WithText(1, 2), WithText(1, 2), WithText(1, 2)) == "0,1,1");
        Ok("different order: not completely the same", Whole(WithText(1, 2, 3), WithText(1, 3, 2)) == "0,0");
        Ok("one page more or less", Whole(WithText(1, 2), WithText(1, 2, 3), WithText(1)) == "0,0,0");
        Ok("shared cover sheet, the right one found", Whole(WithText(1, 2), WithText(1, 3), WithText(1, 3)) == "0,0,2");
        Ok("the same page twice in it", Whole(WithText(1, 1), WithText(1, 1), WithText(1)) == "0,1,0");
        var gone = WithText(1, 9, 2);
        gone.Pages[1].Omitted = true;
        Ok("omitted ones do not count", Whole(WithText(1, 2), gone) == "0,1");
        var unread = WithText(1, 2);
        unread.Pages[1].Content = null;
        Ok("not read yet: nothing claimed yet", Whole(WithText(1, 2), unread) == "0,0");
        var empty = WithText(1);
        empty.Pages[0].Omitted = true;
        Ok("everything omitted", Whole(WithText(1), empty, WithText(1)) == "0,0,1");

        // Something large: 2 x 400 pages and 300 small ones
        var many = new List<Doc> { WithText(Enumerable.Range(0, 400).ToArray()), WithText(Enumerable.Range(0, 400).ToArray()) };
        many.AddRange(Enumerable.Range(400, 300).Select(i => WithText(i)));
        var a = new Workspace { Docs = many };
        a.Duplicates();
        var clock = Stopwatch.StartNew();
        int figure = 0;
        for (int i = 0; i < 10; i++)
            figure += a.WholeDuplicates().Count;
        long ms = clock.ElapsedMilliseconds / 10;
        Console.WriteLine("  1100 pages: " + ms + " ms per drawing");
        Ok("large document: fast", figure == 10 && ms < 30, ms);
    }

    // ---------- Notice ----------

    async Task NoticeTest(string o)
    {
        New();
        await OpenPdfs(new[] { o + @"\v.pdf" });
        Ok("first PDF: nothing to join", Offer() == "", Offer());
        await OpenPdfs(new[] { o + @"\r2.pdf" });
        Ok("second: number of pages does not match, one click is enough", Offer() == Add, Offer());
        Photo(this, o + @"\o1.png");
        SetView(true);
        Ok("in the list by right click", Pick(DocMenu(null, Docs[1]), Add) && Where() == "1.1 1.2 1.3 2.1 2.2", Where());
        Undo();
        Ok(
            "  first document: no menu item for it",
            !DocMenu(null, Docs[0]).Items.OfType<MenuItem>().Any(x => ((string)x.Header).StartsWith("Mit Dok"))
        );
        SetView(false);
        Ok("clicked", Click(Add) && Where() == "1.1 1.2 1.3 2.1 2.2" && Offer() == "", Where() + Offer());
        PdfDialog(InsertMode.AtEnd);
        Ok("  the key does nothing then", Where() == "1.1 1.2 1.3 2.1 2.2", Where());
        Undo();
        Ok("  one undo: two again", Where() == "1.1 1.2 1.3 | 2.1 2.2" && Offer() == Add, Where());
        PdfDialog(InsertMode.AtEnd);
        Ok("Ctrl+H does the same", Where() == "1.1 1.2 1.3 2.1 2.2", Where());
        Undo();

        // Document before it filed or sent
        await FileSingleOnceRead(Docs[0]);
        Ok("the document before it is filed", Docs.Count == 1 && Offer() == "", Where() + Offer());
        PdfDialog(InsertMode.AtEnd);
        Ok("  the key does nothing", Where() == "2.1 2.2", Where());
        Undo();
        ClearAll();
        Ok("clear all", Offer() == "", Offer());
    }

    string Status()
    {
        return status.Text;
    }

    async Task FileSingleOnceRead(Doc d)
    {
        await WaitFor(() => !images.Pending(d.Pages) && !texts.Pending(d.Pages));
        await FileSingle(new[] { d }, false);
    }

    async Task BacksNoticeTest(string o)
    {
        const string backs = "Als Rückseiten einsortieren";
        New();
        await OpenPdfs(new[] { o + @"\v.pdf" });
        Split(Docs[0].Pages[1]);
        await OpenPdfs(new[] { o + @"\r.pdf" });
        Ok("number of pages matches: menu instead of click", Offer() == Add + " | Mit Dokument 2 verbinden  ▾", Offer());
        Photo(this, o + @"\o3.png");
        var menu = ConnectMenu(this, Docs[2]);
        menu.IsOpen = true;
        await Task.Delay(300);
        MenuPhoto(menu, o + @"\o8.png");
        menu.IsOpen = false;
        Ok("as backs: after their fronts, the split stays", Pick(menu, backs) && Where() == "1.1 2.3 | 1.2 2.2 1.3 2.1", Where());
        Ok(
            "  reversing is in the menu of the document",
            Pick(DocMenu(null, Docs[0]), "Rückseiten umdrehen, Dokument 1 bis 2") && Where() == "1.1 2.1 | 1.2 2.2 1.3 2.3",
            Where()
        );
        Undo();
        Undo();
        Ok("  back", Where() == "1.1 | 1.2 1.3 | 2.1 2.2 2.3" && Offer().EndsWith("▾"), Where() + Offer());
        Ok(
            "  or at the end after all",
            Pick(ConnectMenu(null, Docs[2]), "Hinten anhängen") && Where() == "1.1 | 1.2 1.3 2.1 2.2 2.3",
            Where()
        );
        Undo();
        SetView(true);
        Ok(
            "also by right click in the list",
            Pick(DocMenu(null, Docs[2]), backs) && Where() == "1.1 2.3 | 1.2 2.2 1.3 2.1",
            Where()
        );
        SetView(false);
        await OpenPdfs(new[] { o + @"\v.pdf" });
        Ok("already has backs: only append", Offer() == Add + " | Mit Dokument 2 verbinden", Offer());

        // Also later, if something else was changed in the meantime
        New();
        await OpenPdfs(new[] { o + @"\v.pdf" });
        await OpenPdfs(new[] { o + @"\r.pdf" });
        Docs[0].Name = "Von Hand";
        Unsaved = true;
        Draw();
        Ok("name changed: still works", Pick(ConnectMenu(null, Docs[1]), backs) && Where() == "1.1 2.3 1.2 2.2 1.3 2.1", Where());
        Undo();
        Split(Docs[1].Pages[1]);
        Ok("only a part of the PDF left: no longer as backs", !Offer().Contains("▾"), Offer());

        // A PDF with first all fronts, then all backs: without selecting anything
        New();
        await OpenPdfs(new[] { o + @"\all.pdf" });
        Ok(
            "one PDF: interleaved with ⋯",
            Pick(DocMenu(null, Docs[0]), "Rückseiten einsortieren") && Where() == "1.1 1.6 1.2 1.5 1.3 1.4",
            Where()
        );
        Ok(
            "  and reversed",
            Pick(DocMenu(null, Docs[0]), "Rückseiten umdrehen") && Where() == "1.1 1.4 1.2 1.5 1.3 1.6",
            Where()
        );
    }

    async Task SeveralTest(string o)
    {
        New();
        await OpenPdfs(new[] { o + @"\v.pdf", o + @"\r2.pdf", o + @"\v.pdf" });
        Ok("three at once: each on its own", Offer() == Add + " | Mit Dokument 2 verbinden", Offer());
        PdfDialog(InsertMode.AtEnd);
        Ok("  Ctrl+H: all into the first", Where() == "1.1 1.2 1.3 2.1 2.2 3.1 3.2 3.3", Where());
        Undo();
        Ok("  one step back", Where() == "1.1 1.2 1.3 | 2.1 2.2 | 3.1 3.2 3.3", Where());
        New();
        await OpenPdfs(new[] { o + @"\v.pdf" });
        await OpenPdfs(new[] { o + @"\r2.pdf", o + @"\broken.pdf", o + @"\r2.pdf" });
        PdfDialog(InsertMode.AtEnd);
        Ok("one of them is broken: the others to the document before", Where() == "1.1 1.2 1.3 2.1 2.2 3.1 3.2", Where());
        New();
        await OpenPdfs(new[] { o + @"\v.pdf" });
        await OpenPdfs(new[] { o + @"\broken.pdf" });
        Ok("only a broken one: nothing to join", Offer() == "" && Docs.Count == 1, Offer());
    }

    async Task WhileLoadingTest(string o)
    {
        New();
        await OpenPdfs(new[] { o + @"\v.pdf" });
        var loadingTask = OpenPdfs(new[] { o + @"\all.pdf" });
        await Waiting(loadingTask, 4);
        Ok("already there while loading", IsScanning && Offer() == Add, Offer());
        double wide = ConnectButtons()[0].ActualWidth;
        bool worked = Click(Add);
        Ok(
            "  chosen: check mark, nothing gets wider",
            worked && Offer() == "✓ Wird angehängt" && ConnectButtons()[0].ActualWidth == wide,
            Offer()
        );
        Click("✓ Wird angehängt");
        Ok("  double click changes nothing", Offer() == "✓ Wird angehängt", Offer());
        Photo(this, o + @"\o5.png");
        Ok("  still a document of its own, nothing mixed", Docs.Count == 2 && Docs[0].Pages.Count == 3, Where());
        Ok("  neither may go yet", Obstacle(Docs[0]) == "Wird noch geladen" && Obstacle(Docs[1]) != null, Obstacle(Docs[0]));
        await loadingTask;
        const string everything = "1.1 1.2 1.3 2.1 2.2 2.3 2.4 2.5 2.6";
        Ok("  appended afterwards", Where() == everything && Offer() == "", Where());
        Undo();
        Ok("  one undo: a document of its own again", Where() == "1.1 1.2 1.3 | 2.1 2.2 2.3 2.4 2.5 2.6", Where());

        Undo();
        loadingTask = OpenPdfs(new[] { o + @"\all.pdf" });
        await Waiting(loadingTask, 6);
        PdfDialog(InsertMode.AtEnd);
        Split(Docs[1].Pages[1]);
        await loadingTask;
        Ok("first chosen, then split: both apply", Where() == "1.1 1.2 1.3 2.1 | 2.2 2.3 2.4 2.5 2.6", Where());

        New();
        await OpenPdfs(new[] { o + @"\v.pdf" });
        loadingTask = OpenPdfs(new[] { o + @"\all.pdf" });
        await Waiting(loadingTask, 5);
        PdfDialog(InsertMode.AtEnd);
        Move(Docs[1].Pages[1], Docs[0], Docs[0].Pages[1]);
        Last = "";
        await loadingTask;
        Ok(
            "rearranged in between: rather not at all, with a message, all pages there",
            Docs.Count == 2 && workspace.Pages.Count() == 9 && Status().StartsWith("Nicht einsortiert"),
            Where() + Status()
        );

        New();
        await OpenPdfs(new[] { o + @"\v.pdf" });
        loadingTask = OpenPdfs(new[] { o + @"\all.pdf" });
        await Waiting(loadingTask, 5);
        PdfDialog(InsertMode.AtEnd);
        Cancel();
        await loadingTask;
        Ok("chosen and canceled: everything as before", Where() == "1.1 1.2 1.3" && Offer() == "", Where() + Offer());

        New();
        await OpenPdfs(new[] { o + @"\v.pdf" });
        await OpenPdfs(new[] { o + @"\r2.pdf" });
        await WaitFor(() => !images.Pending(workspace.Pages) && !texts.Pending(workspace.Pages));
        loadingTask = OpenPdfs(new[] { o + @"\all.pdf" });
        await Waiting(loadingTask, 6);
        await FileSingle(new[] { Docs[1] }, false);
        bool gone = IsScanning && Docs.Count == 2;
        PdfDialog(InsertMode.AtEnd);
        await loadingTask;
        Ok(
            "the one before filed while loading: to what is before it now",
            gone && Where() == everything.Replace(" 2.", " 3."),
            gone + Where()
        );

        New();
        await OpenPdfs(new[] { o + @"\v.pdf" });
        loadingTask = OpenPdfs(new[] { o + @"\r.pdf" });
        await Waiting(loadingTask, 4);
        Ok("backs while loading: the number is already known", Offer() == AddMenu, Offer());
        PdfDialog(InsertMode.AtEnd);
        PdfDialog(InsertMode.BackPages);
        Ok("  changed one's mind", Offer() == "✓ Kommt als Rückseiten", Offer());
        await loadingTask;
        Ok("  interleaved afterwards", Where() == "1.1 2.3 1.2 2.2 1.3 2.1", Where());

        New();
        loadingTask = OpenPdfs(new[] { o + @"\v.pdf", o + @"\r2.pdf", o + @"\r2.pdf" });
        await Waiting(loadingTask, 2);
        PdfDialog(InsertMode.AtEnd);
        await loadingTask;
        Ok("  all appended", Where() == "1.1 1.2 1.3 2.1 2.2 3.1 3.2", Where());
        Undo();
        Ok("  one undo", Docs.Count == 3, Where());
    }

    // Completely visible, even when narrow and with long names
    async Task SpaceTest(string o)
    {
        foreach (double width in new double[] { 1240, 900 })
        {
            New();
            Width = width;
            await OpenPdfs(new[] { o + @"\v.pdf" });
            await OpenPdfs(new[] { o + @"\r.pdf" });
            await WaitFor(() => !DrawDue && !images.Pending(workspace.Pages) && !texts.Pending(workspace.Pages));
            foreach (var d in Docs)
                d.Name =
                    "2024-12-16 Stadtwerke Musterstadt GmbH Jahresabrechnung mit einem sehr langen Namen, der nirgends passt";
            Draw();
            UpdateLayout();
            var button = ConnectButtons().Single();
            double needs = Children<TextBlock>(button).Where(x => x.IsVisible).Sum(x => x.ActualWidth);
            var inner = (FrameworkElement)Content;
            double right = button.TranslatePoint(new Point(button.ActualWidth, 0), inner).X;
            Ok(
                "button completely visible: " + width,
                needs + 20 <= button.ActualWidth && right <= inner.ActualWidth,
                needs + " " + right
            );
            Photo(this, o + (width == 900 ? @"\o6.png" : @"\o9.png"));
        }
        Width = 1240;
        Ok("takes no keyboard focus", ConnectButtons().All(x => !x.Focusable));
    }

    void Message(string text)
    {
        typeof(Editor)
            .GetMethod("Report", BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(this, new object[] { text, false });
    }

    async Task RestartTest(string o)
    {
        string folder = o + @"\append-state";
        Directory.CreateDirectory(folder);
        Func<T> fresh = () =>
        {
            var x = new T
            {
                Left = -9000,
                ShowInTaskbar = false,
                ShowActivated = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                ConfigFile = folder + @"\k.txt",
            };
            x.Continue();
            x.Show();
            return x;
        };
        Action<T> closed = x =>
        {
            x.Close();
            x.images.Wait();
            x.texts.Wait();
        };
        var a = fresh();
        await a.OpenPdfs(new[] { o + @"\v.pdf" });
        await a.OpenPdfs(new[] { o + @"\r.pdf" });
        a.PdfDialog(InsertMode.AtEnd);
        closed(a);
        a = fresh();
        bool present = a.Where() == "1.1 1.2 1.3 2.1 2.2 2.3";
        a.Undo();
        Ok(
            "restart: appending can be undone",
            present && a.Where() == "1.1 1.2 1.3 | 2.1 2.2 2.3" && a.Offer() == AddMenu,
            a.Where()
        );
        a.Undo();
        await a.OpenPdfs(new[] { o + @"\r.pdf" });
        a.PdfDialog(InsertMode.BackPages);
        string status = a.Where();
        closed(a);
        a = fresh();
        present = status == "1.1 2.3 1.2 2.2 1.3 2.1" && a.Where() == status;
        a.Undo();
        Ok("restart: backs can be undone", present && a.Where() == "1.1 1.2 1.3 | 2.1 2.2 2.3", status + " / " + a.Where());
        a.Clear();
        closed(a);
    }

    // ---------- Dragging in ----------

    DragEventArgs Drag(UIElement open, RoutedEvent what, params string[] files)
    {
        var e = (DragEventArgs)
            Activator.CreateInstance(
                typeof(DragEventArgs),
                BindingFlags.NonPublic | BindingFlags.Instance,
                null,
                new object[]
                {
                    new DataObject(DataFormats.FileDrop, files),
                    DragDropKeyStates.LeftMouseButton,
                    DragDropEffects.Copy | DragDropEffects.Move,
                    open,
                    new Point(5, 5),
                },
                null
            );
        e.RoutedEvent = what;
        open.RaiseEvent(e);
        return e;
    }

    async Task DropOn(UIElement open, params string[] files)
    {
        var previous = workspace.Elapsed.FirstOrDefault();
        Drag(open, DragDrop.PreviewDropEvent, files);
        if (files.Any(x => x.EndsWith(".pdf")))
            await WaitFor(() => !IsScanning && workspace.Elapsed.FirstOrDefault() != previous);
        await Task.Delay(50);
        UpdateLayout();
    }

    async Task DragTest(string o)
    {
        New();
        await OpenPdfs(new[] { o + @"\v.pdf" });
        await OpenPdfs(new[] { o + @"\r2.pdf" });
        UpdateLayout();
        string pdf = o + @"\r2.pdf";
        // Name of document 1: a text box rejects files otherwise
        Func<TextBox> name = () =>
        {
            UpdateLayout();
            return Children<TextBox>(this).First(x => x.IsVisible);
        };
        var field = name();
        double high = Children<StackPanel>(view).First().ActualHeight;
        var e = Drag(field, DragDrop.PreviewDragOverEvent, pdf);
        UpdateLayout();
        Ok(
            "over the document: target marked, also over the name",
            e.Handled
                && e.Effects == DragDropEffects.Copy
                && dropFrame != null
                && dropFrame.Text == "Hinten an Dokument 1 anhängen",
            e.Effects
        );
        Ok("  the mark moves nothing", Children<StackPanel>(view).First().ActualHeight == high);
        Photo(this, o + @"\o8.png");
        Drag(field, DragDrop.PreviewDragLeaveEvent, pdf);
        Ok("  left: mark gone", dropFrame == null);
        Drag(field, DragDrop.PreviewDragOverEvent, o + @"\b1.jpg");
        Ok("  not a PDF: no mark", dropFrame == null);
        await DropOn(name(), o + @"\b1.jpg");
        Ok("  not a PDF dropped: notice", Last.StartsWith("Bitte PDF") && Docs.Count == 2, Last);
        await DropOn(name(), pdf);
        Ok("dropped: appended at the end", Where() == "1.1 1.2 1.3 3.1 3.2 | 2.1 2.2" && dropFrame == null, Where());
        Undo();
        Ok("  one undo", Where() == "1.1 1.2 1.3 | 2.1 2.2", Where());
        await DropOn(name(), o + @"\v.pdf", pdf);
        Ok("several onto one document: by name, one step", Where() == "1.1 1.2 1.3 3.1 3.2 4.1 4.2 4.3 | 2.1 2.2", Where());
        Undo();
        Ok("  one undo", Where() == "1.1 1.2 1.3 | 2.1 2.2", Where());
        Drag(view, DragDrop.PreviewDragOverEvent, pdf);
        Ok("beside it: no mark", dropFrame == null);
        await DropOn(view, pdf);
        Ok(
            "beside it: a document of its own, can be joined",
            Docs.Count == 3 && Offer() == Add + " | Mit Dokument 2 verbinden  ▾",
            Where() + Offer()
        );
        Docs[0].Sent = Docs[0].Visible;
        Draw();
        field = name();
        Drag(field, DragDrop.PreviewDragOverEvent, pdf);
        Ok("already sent: no target", dropFrame == null);
        await DropOn(name(), pdf);
        Ok("  becomes a document of its own, the sent one stays sent", Docs.Count == 4 && Docs[0].IsSent, Where());
        Docs[0].Sent = null;
        SetView(true);
        UpdateLayout();
        await Task.Delay(100);
        var line = Children<TextBox>(view).ElementAt(1);
        Drag(line, DragDrop.PreviewDragOverEvent, pdf);
        UpdateLayout();
        Ok("in the list: row marked", dropFrame != null && dropFrame.Text.Contains("Dokument 2"));
        Photo(this, o + @"\oa.png");
        await DropOn(line, pdf);
        Ok("  appended there", Docs.Count == 4 && Docs[1].Pages.Count == 4, Where());
        SetView(false);
        IsScanning = true;
        Draw();
        field = name();
        e = Drag(field, DragDrop.PreviewDragOverEvent, pdf);
        Ok(
            "while loading: not possible, the mouse pointer shows it",
            e.Effects == DragDropEffects.None && dropFrame == null,
            e.Effects
        );
        string before = Where();
        Drag(field, DragDrop.PreviewDropEvent, pdf);
        await Task.Delay(50);
        Ok("  dropped: nothing happens", Where() == before, Where());
        IsScanning = false;
    }

    // Button with exactly this text, completely readable
    static bool Labeled(DependencyObject where, string text)
    {
        var button = Children<Button>(where).First(x => x.IsVisible && x.Content as string == text);
        var texts = TextsIn(button).Where(x => x.IsVisible && x.Text != "").ToArray();
        var inner = texts[0].TranslatePoint(new Point(), button);
        return texts.Length == 1 && inner.X >= 0 && !Shortened(texts[0]);
    }

    // also those from the template of the button, for example an icon before it
    static IEnumerable<TextBlock> TextsIn(DependencyObject x)
    {
        if (x is TextBlock)
            return new[] { (TextBlock)x };
        return Enumerable
            .Range(0, VisualTreeHelper.GetChildrenCount(x))
            .SelectMany(i => TextsIn(VisualTreeHelper.GetChild(x, i)));
    }

    static bool Shortened(TextBlock t)
    {
        var free = new TextBlock
        {
            Text = t.Text,
            FontFamily = t.FontFamily,
            FontSize = t.FontSize,
            FontWeight = t.FontWeight,
        };
        free.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return t.ActualWidth < free.DesiredSize.Width - 1;
    }

    // ---------- Whole document twice ----------

    async Task WholeDuplicateTest(string o)
    {
        New();
        string pdf = o + @"\letters.pdf";
        await OpenPdfs(new[] { pdf });
        await WaitFor(() => workspace.Pages.All(s => s.Content != null) && !DrawDue);
        await OpenPdfs(new[] { pdf });
        UpdateLayout();
        Func<double> high = () =>
        {
            UpdateLayout();
            return Children<StackPanel>(view).First().ActualHeight;
        };
        await WaitFor(() => workspace.Pages.All(s => s.Content != null) && !DrawDue);
        await Task.Delay(300);
        Func<string> notices = () =>
        {
            UpdateLayout();
            return string.Join(
                ",",
                Children<TextBlock>(view).Where(x => x.IsVisible && x.Text.StartsWith("Gleich wie")).Select(x => x.Text)
            );
        };
        Func<int> perPage = () => Children<TextBlock>(view).Count(x => x.IsVisible && x.Text.StartsWith("Doppelt?"));
        Ok(
            "same PDF again: one note on the document",
            notices() == "Gleich wie Dokument 1" && perPage() == 0,
            notices() + perPage()
        );
        Ok("  the count is right", Duplicates == 3 && Texts(filterBar).Any(x => x == "Vielleicht doppelt 3"), Duplicates);
        double with = high();
        size.Value = 110;
        UpdateLayout();
        Ok("  readable even with the smallest images", Labeled(view, "Weglassen") && Labeled(view, "Vergleichen"));
        Photo(this, o + @"\oc.png");
        size.Value = 170;
        Photo(this, o + @"\ob.png");
        KeepBoth(Docs[1]);
        Ok(
            "keep both: applies to all pages, nothing jumps",
            notices() == "" && Duplicates == 0 && high() == with,
            high() + " " + with
        );
        Undo();
        Ok("  back", notices() != "" && Duplicates == 3, Duplicates);
        Ok(
            "omit",
            Click("Weglassen") && Docs.Count == 2 && Docs[1].Pages.All(x => x.Omitted) && Docs[0].Pages.All(x => !x.Omitted),
            Where()
        );
        Ok("  note gone, pages still there", notices() == "" && Duplicates == 0 && Docs[1].Pages.Count == 3);
        Undo();
        Ok("  one undo", Docs[1].Pages.All(x => !x.Omitted) && notices() == "Gleich wie Dokument 1", notices());

        SetFilter(Filter.Duplicates);
        Ok(
            "the filter „Vielleicht doppelt“ shows the whole document",
            notices() == "Gleich wie Dokument 1" && !Docs[1].Pages.Any(Hidden)
        );
        SetFilter(Filter.All);
        SetView(true);
        ShowColumn(Columns.Status, true);
        UpdateLayout();
        Ok("list: is in the status", Children<TextBlock>(view).Any(x => x.Text == "Gleich wie Dokument 1"));
        ShowColumn(Columns.Status, false);
        SetView(false);

        // Compare
        Preview = null;
        Ok("comparing opens", Click("Vergleichen") && Preview != null && Preview.IsVisible);
        var f = Preview;
        Func<string> places = () =>
        {
            f.UpdateLayout();
            return string.Join(" / ", Texts(f).Where(x => x.StartsWith("Dokument ") && x.Contains("Seite")));
        };
        Func<string> buttons = () =>
        {
            f.UpdateLayout();
            return string.Join(
                " ",
                Buttons(f).Select(k => k.TranslatePoint(new Point(), (UIElement)f.Content) + "/" + k.ActualWidth)
            );
        };
        string space = buttons();
        Ok(
            "  page 1 beside page 1",
            places().StartsWith("Dokument 1, Seite 1 ") && places().Contains("Dokument 2, Seite 1 "),
            places()
        );
        Photo(f, o + @"\od.png");
        f.Width = 900;
        Photo(f, o + @"\oe.png");
        Ok("  „Dokument weglassen“ completely readable", Labeled(f, "Dokument weglassen"));
        f.Width = 1200;
        PressKey(f, Key.Right);
        PressKey(f, Key.Right);
        PressKey(f, Key.Right);
        Ok(
            "  turned pages, both together, stops at the end",
            places().StartsWith("Dokument 1, Seite 3 ") && places().Contains("Dokument 2, Seite 3 "),
            places()
        );
        Ok("  buttons stay in place", buttons() == space, buttons() + "\n   " + space);
        PressKey(f, Key.B);
        Ok("  keep both: done", !f.IsVisible && Duplicates == 0 && workspace.Pages.All(x => !x.Omitted));
        Undo();
        f = CompareDuplicates(null);
        PressKey(f, Key.D1);
        Ok(
            "  omit left: the whole first one",
            Docs[0].Pages.All(x => x.Omitted) && Docs[1].Pages.All(x => !x.Omitted) && !f.IsVisible
        );
        Undo();

        // Three identical ones
        await OpenPdfs(new[] { pdf });
        await WaitFor(() => workspace.Pages.All(s => s.Content != null) && !DrawDue);
        await Task.Delay(300);
        Ok(
            "three identical ones",
            notices() == "Gleich wie Dokument 1,Gleich wie Dokument 1" && Duplicates == 6,
            notices() + Duplicates
        );
        f = CompareDuplicates(null);
        Func<string> position = () => Texts(f).First(x => x.StartsWith("Gleiche Dokumente?"));
        Ok("  two places", position() == "Gleiche Dokumente? 1 von 2", position());
        PressKey(f, Key.Delete);
        Ok(
            "  after omitting straight to the next",
            f.IsVisible && position() == "Gleiche Dokumente? 1 von 1" && places().Contains("Dokument 3"),
            places()
        );
        PressKey(f, Key.Delete);
        Ok(
            "  only the first remains",
            !f.IsVisible && Docs[0].Pages.All(x => !x.Omitted) && Docs.Skip(1).All(d => d.Pages.All(x => x.Omitted))
        );
        Undo();
        Undo();

        // Different order and only partly identical: per page as before
        Delete(Docs[2].Pages.ToArray());
        Shift(Docs[1].Pages[0], 1);
        Ok("different order: per page", notices() == "" && perPage() == 3 && Duplicates == 3, notices() + perPage());
        Shift(Docs[1].Pages[0], 1);
        Ok("  the same again", notices() == "Gleich wie Dokument 1", notices());
        Omit(Docs[1].Pages[2]);
        Ok("only partly identical: per page", notices() == "" && perPage() == 2, notices() + perPage());
        Omit(Docs[0].Pages[2]);
        Ok(
            "  the same one omitted in the first, too: whole again",
            notices() == "Gleich wie Dokument 1" && Duplicates == 2,
            notices()
        );
        New();
    }
}
