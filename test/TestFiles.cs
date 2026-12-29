// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Start of all tests and shared helpers; files, open PDFs, split and rearrange pages
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

partial class T : Editor
{
    static int failures;

    // With BIG=1 run.sh: the really big batches. Otherwise the smaller number is enough
    static readonly bool Large = File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "big.txt"));

    static int Many(int large, int otherwise)
    {
        return Large ? large : otherwise;
    }

    public static Queue<bool> Answer = new Queue<bool>();
    public static Queue<string> Text = new Queue<string>();

    public string Suggested; // what was in the field
    public bool Always = true;

    protected override string AskSeparator(string value, out bool always)
    {
        Suggested = value;
        always = Always;
        return Text.Dequeue();
    }

    public string Copied = ""; // never into the real clipboard

    protected override void CopyText(string text)
    {
        Copied = text;
    }

    public override string Prompt(string a, string b)
    {
        return Text.Dequeue();
    }

    public Queue<bool?> ClosingAnswer = new Queue<bool?>(); // empty = close now
    public int StillSending;

    protected override bool? AskWhileSending(int pending)
    {
        StillSending = pending;
        return ClosingAnswer.Count > 0 ? ClosingAnswer.Dequeue() : false;
    }

    // No real scanner in the test: none is searched for automatically
    public bool Automatic;

    protected override bool AskScannerByItself
    {
        get { return Automatic; }
    }

    protected override bool AskPaperlessByItself
    {
        get { return Automatic; }
    }

    public Queue<InsertMode> DestinationAnswer = new Queue<InsertMode>();

    protected override InsertMode WhereTo(string[] files)
    {
        return DestinationAnswer.Count > 0 ? DestinationAnswer.Dequeue() : base.WhereTo(files);
    }

    public bool ShowForReal; // build the window, but do not wait for it

    public override bool ShowSettings()
    {
        if (ShowForReal)
        {
            Show(SettingsWindow());
            return false;
        }
        var k = Text.Dequeue();
        return k != null && Umlauts(TargetFolder, Service.Url, k, Choice, true, false) == null;
    }

    public override bool ShowConnect(Connection v)
    {
        return ShowSettings();
    }

    public static string Last = "";
    public static Window Preview;

    protected override Window Adjust(Window f)
    {
        f.WindowStartupLocation = WindowStartupLocation.Manual;
        f.Left = -9000;
        f.Top = 0;
        f.ShowActivated = false;
        return f;
    }

    public bool Flatbed = true;
    public int AskFlatbed;

    public override bool FlatbedReady()
    {
        AskFlatbed++;
        return Flatbed;
    }

    public override bool Ask(string t, string yes, string no)
    {
        Last = t;
        return Answer.Dequeue();
    }

    public override void Notice(string t)
    {
        Last = t;
        t = t.Replace("\n", " ");
        Console.WriteLine("  Notice: " + t);
    }

    public override void ShowFolder() { }

    public static Queue<string> FolderAnswer = new Queue<string>(); // empty = canceled

    public override string ChooseFolder(string question, string current)
    {
        Last = question;
        return FolderAnswer.Count > 0 ? FolderAnswer.Dequeue() : null;
    }

    public override void Show(Window f)
    {
        f.Left = -9000;
        f.WindowStartupLocation = WindowStartupLocation.Manual;
        f.ShowInTaskbar = false;
        f.ShowActivated = false;
        f.Show();
        Preview = f;
    }

    string Umlauts(string folder, string url, string token, string printer, bool open, bool copy)
    {
        var a = Current();
        a.Folder = folder;
        a.Url = url;
        a.Token = token;
        a.Printer = printer;
        a.Open = open;
        a.Copy = copy;
        return Apply(a);
    }

    static readonly System.Diagnostics.Stopwatch sinceOk = System.Diagnostics.Stopwatch.StartNew();

    static void Ok(string n, bool b, object x = null)
    {
        if (!b)
            failures++;
        double s = sinceOk.Elapsed.TotalSeconds;
        sinceOk.Restart();
        // this way time wasters are visible at once
        Console.WriteLine((b ? "ok    " : "FAIL  ") + n + (s >= 3 ? " [" + (int)s + " s]" : "") + (b ? "" : "  " + x));
    }

    string Image()
    {
        return string.Join(
            " | ",
            Docs.Select(d =>
                string.Join(",", d.Pages.Select(s => (s.Omitted ? "-" : "") + s.Pdf.Replace(".pdf", "") + "." + s.Number))
            )
        );
    }

    static void Photo(Window w, string file)
    {
        if (w == null)
            return;
        w.UpdateLayout();
        w.Dispatcher.Invoke(new Action(() => { }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        var v = (FrameworkElement)w.Content;
        var r = new RenderTargetBitmap((int)v.ActualWidth, (int)v.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        var dv = new DrawingVisual();
        using (var c = dv.RenderOpen())
        {
            c.DrawRectangle(w.Background, null, new Rect(0, 0, v.ActualWidth, v.ActualHeight));
            var everything = new Rect(0, 0, v.ActualWidth, v.ActualHeight); // otherwise the brush cuts off empty edges and distorts
            c.DrawRectangle(
                new VisualBrush(v) { Viewbox = everything, ViewboxUnits = BrushMappingMode.Absolute },
                null,
                everything
            );
        }
        r.Render(dv);
        var e = new PngBitmapEncoder();
        e.Frames.Add(BitmapFrame.Create(r));
        using (var f = File.Create(file))
            e.Save(f);
    }

    // Workspace on its own, without a window
    static void LogicTest()
    {
        var s = Enumerable.Range(1, 6).Select(i => new Page { Text = "Seite " + i }).ToArray();
        var a = new Workspace();
        Func<string> image = () =>
            string.Join("|", a.Docs.Select(d => string.Join("", d.Pages.Select(x => Array.IndexOf(s, x) + 1))));
        a.Docs.Add(new Doc { Pages = s.ToList() });
        a.Remember(null);
        a.Split(s[2]);
        a.Remember(null);
        a.Move(new[] { s[0], s[5] }, a.Docs[1], s[3]);
        Ok("logic: split, move", image() == "2|31645", image());
        a.Remember(null);
        a.IntoNew(new[] { s[1] });
        a.JoinWithPrevious(a.Docs[1]);
        Ok("logic: join", image() == "231645", image());
        a.Undo();
        a.Undo();
        string back = image();
        a.Redo();
        Ok("logic: history", back == "12|3456" && image() == "2|31645", back + " " + image());
    }

    // Load a PDF: every page appears at once, splitting already works, canceling takes everything back
    async Task DownloadTest(string o)
    {
        Clear();
        Func<string> image = () => System.Text.RegularExpressions.Regex.Replace(Image(), @"s\d+\.", "");
        Func<int, Task> toPage = async n =>
        {
            while (IsScanning && (Docs.Count == 0 || Docs.Sum(d => d.Pages.Count) < n))
                await Task.Delay(5);
        };
        var loadingTask = Open(o + @"\all.pdf", ImportKind.Finished);
        while (!IsScanning && !loadingTask.IsCompleted)
            await Task.Delay(5);
        await toPage(2);
        int present = Docs.Sum(d => d.Pages.Count);
        Ok(
            "pages appear while loading",
            IsScanning && present >= 2 && present < 6 && TitleText.StartsWith("PDF wird geladen: Seite"),
            present + TitleText
        );
        Split(Docs[0].Pages[1]);
        Photo(this, o + @"\e3.png");
        await loadingTask;
        Ok("split while loading, the rest follows", image() == "0 | 1,2,-3,4,5" && !IsScanning, image());
        loadingTask = Open(o + @"\all.pdf", ImportKind.Finished);
        while (!IsScanning && !loadingTask.IsCompleted)
            await Task.Delay(5);
        await toPage(7);
        Split(Docs.Last().Pages.Last()); // belongs to loading, is taken back with it
        Cancel();
        await loadingTask;
        Ok("canceling only takes back the new PDF", image() == "0 | 1,2,-3,4,5" && !IsScanning, image());
        Undo();
        Ok("loading undone", Docs.Count == 0, Image());
        Clear();
    }

    // Hide omitted ones, shift in the large view, reverse the selection
    async Task SortTest(string o)
    {
        Clear();
        Func<string> image = () => System.Text.RegularExpressions.Regex.Replace(Image(), @"s\d+\.", "");
        await Open(o + @"\all.pdf", ImportKind.Finished);
        var s = Docs[0].Pages.ToArray(); // 0,1,2,-3,4,5
        Choose(s[1], false);
        Choose(s[5], true);
        Ok("five marked", Selection.Length == 5);
        InvertSelection();
        Ok("five reversed, the selection stays", image() == "0,5,4,-3,2,1" && Selection.Length == 5, image());
        Undo();
        Ok("reversing undone", image() == "0,1,2,-3,4,5", image());
        SetFilter(Filter.WithoutOmitted);
        Choose(s[1], false);
        Choose(s[5], true);
        Ok("hidden = not selected", Hidden(s[3]) && Selection.Length == 4, Selection.Length);
        InvertSelection();
        Ok("a hidden one stays in place when reversing", image() == "0,5,4,-3,2,1", image());
        Undo();
        Photo(this, o + @"\e4.png");
        SelectAll(Docs[0]);
        IntoNew(Selection);
        Ok("everything visible is already one document", Docs.Count == 1, image());
        SelectNothing();
        Shift(s[2], 1);
        Ok("back, past the hidden one", image() == "0,1,4,-3,2,5", image());
        Shift(s[2], -1);
        Shift(s[0], -1);
        Shift(s[5], 1);
        Ok("forward, nothing happens at the edge", image() == "0,1,2,-3,4,5", image());
        var window = OpenPreview(s[2]);
        window.UpdateLayout();
        Ok("large view shows the place", window.Title.StartsWith("Dokument 1, Seite 3 von 5"), window.Title);
        Photo(window, o + @"\e5.png");
        Func<string> places = () =>
        {
            window.UpdateLayout();
            var area = (UIElement)window.Content;
            return string.Join(" ", Buttons(window).Select(k => k.TranslatePoint(new Point(), area) + "/" + k.ActualWidth));
        };
        Action<string> click = text =>
            Buttons(window)
                .First(k => k.Content as string == text)
                .RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        string calmly = places();
        click("Seite weglassen");
        Ok("omitted: buttons stay in place", places() == calmly && s[2].Omitted, calmly + " | " + places());
        click("Seite behalten");
        s[4].Before = "x";
        click("▶");
        Ok(
            "page turned: buttons stay in place",
            places() == calmly && Buttons(window).Any(k => k.Content as string == "Begradigen zurücknehmen"),
            calmly + " | " + places()
        );
        s[4].Before = null;
        window.Close();
        Omit(s[0]);
        Split(s[4]);
        Omit(s[4], s[5]);
        Ok("document with only hidden ones", image() == "-0,1,2,-3 | -4,-5", image());
        Photo(this, o + @"\e6.png");
        Omit(s[0], s[4], s[5]); // all three are omitted, so keep them again
        SelectAll(Docs[0]);
        SelectAll(Docs[0]);
        IntoNew(Selection);
        Ok("several documents joined, hidden ones come along", image() == "0,1,2,-3,4,5", image());
        Choose(s[1], false);
        Choose(s[4], true);
        SplitUp(Selection);
        Ok("split into single ones, the blank back stays with its page", image() == "0,5 | 1 | 2,-3 | 4", image());
        SplitUp(new[] { s[1] });
        Ok("already single: nothing happens", Docs.Count == 4 && Selection.Length == 0, image());
        Undo();
        SelectAll(Docs[0]);
        SplitUp(Selection);
        Ok("whole document split up", image() == "0 | 1 | 2,-3 | 4 | 5", image());
        Delete(new[] { s[1], s[2] });
        Ok("deleted, hidden ones stay", image() == "0 | -3 | 4 | 5" && !Docs[0].Pages.Contains(s[1]), image());
        Undo();
        Delete(OmittedPages);
        Ok("all omitted ones deleted", image() == "0 | 1 | 2 | 4 | 5" && OmittedPages.Length == 0, image());
        Undo();
        Ok("deleting undone", image() == "0 | 1 | 2,-3 | 4 | 5", image());
        Fronts.Add(s[0]);
        Backs = 1;
        Answer.Enqueue(false);
        Delete(new[] { s[0] });
        Ok("front before the backs: asks", Last.StartsWith("Danach sind keine Rückseiten") && Docs.Count == 5, image());
        Fronts.Clear();
        Backs = 0;
        WriteConfig(Current());
        Ok("the check mark is remembered", File.ReadAllText(ConfigFile).Contains("weggelassene=0"));
        SetFilter(Filter.All);
        Ok("shown again", !s.Any(Hidden));
        WriteConfig(Current());
        Clear();
        Draw();
    }

    void Cancel()
    {
        typeof(Editor)
            .GetField("stopRequested", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .SetValue(this, true);
    }

    static IEnumerable<string> Texts(DependencyObject x)
    {
        var t = x as TextBlock;
        if (t != null)
            return new[] { t.Text };
        return LogicalTreeHelper
            .GetChildren(x)
            .Cast<object>()
            .SelectMany(y =>
                y is string ? new[] { (string)y }
                : y is DependencyObject ? Texts((DependencyObject)y)
                : new string[0]
            );
    }

    async Task BacksTest(string o)
    {
        Clear();
        const string sort = "Rückseiten einsortieren";
        const string flip = "Rückseiten umdrehen";
        Func<string, bool> inMenu = text =>
            selected.Count > 0 && SelectionMenu(null).Items.OfType<MenuItem>().Any(x => text.Equals(x.Header));
        Func<string, bool> exists = text =>
        {
            UpdateLayout();
            return Buttons(this).Any(x => x.IsVisible && x.Content as string == text) || inMenu(text);
        };
        await Open(o + @"\all.pdf", ImportKind.Finished);
        int figure = workspace.Pages.Count();
        Func<string> order = () => string.Join(",", workspace.Pages.Select(x => x.Number));
        string so = order();
        string around = string.Join(",", Enumerable.Range(0, figure / 2).Select(i => i + "," + (figure - 1 - i)));
        string gl = string.Join(",", Enumerable.Range(0, figure / 2).Select(i => i + "," + (figure / 2 + i)));
        Func<string> bar = () => string.Join("|", Texts(filterBar));
        Ok(
            "normal PDF: nothing about backs",
            !Buttons(this).Any(x => x.IsVisible && ((x.Content as string) ?? "").Contains("Rückseiten")),
            bar()
        );
        Ok(
            "one import: at the top right, without a label",
            bar().Contains("1. PDF (5)") && workspace.Pages.All(x => Chip(x) == ""),
            bar()
        );
        Photo(this, o + @"\e8.png");
        selected.UnionWith(workspace.Pages.Take(4));
        Draw();
        Ok("only a part marked: no interleaving", !exists(sort));
        selected.Clear();
        SelectImport("1. PDF");
        Ok("whole PDF: two clicks", Click(sort) && order() == around, order());
        Photo(this, o + @"\e9.png");
        Split(workspace.Pages.ElementAt(2));
        SelectImport("1. PDF");
        if (selected.Count == 0)
            SelectImport("1. PDF");
        Ok(
            "click again: the other way round, the split stays",
            Pick(SelectionMenu(null), flip) && order() == gl && Docs.Count == 2 && Docs[0].Pages.Count == 2,
            order()
        );
        Ok("and back again", Pick(SelectionMenu(null), flip) && order() == around, order());
        Undo();
        Undo();
        Undo();
        Undo();
        Ok("undo: as loaded", order() == so && Docs.Count == 1, order());
        selected.Clear();
        SetFilter(Filter.WithoutOmitted);
        SelectImport("1. PDF");
        Ok("hidden blank pages count when sorting", ToInterleave() != null && ToInterleave().Length == figure);
        SetFilter(Filter.All);

        // Further PDFs: documents of their own without asking
        Clear();
        await OpenPdfs(new[] { o + @"\v.pdf" });
        await OpenPdfs(new[] { o + @"\v.pdf" });
        await OpenPdfs(new[] { o + @"\v.pdf", o + @"\r2.pdf" });
        Ok("further PDFs without asking", string.Join(" ", Docs.Select(d => d.Pages.Count)) == "3 3 3 2", Image());
        Ok(
            "several imports: label on every page",
            workspace.Pages.All(x => Chip(x) == x.Source && x.Source != "") && Chip(Docs[1].Pages[0]) == "2. PDF",
            string.Join(",", workspace.Pages.Select(Chip))
        );
        // Ctrl+J and Ctrl+arrow
        Func<string> counts = () => string.Join(" ", Docs.Select(d => d.Pages.Count));
        selected.Clear();
        selected.Add(Docs[0].Pages[0]);
        JoinHere(false);
        Ok("Ctrl+J: the first document has none before it", counts() == "3 3 3 2", counts());
        selected.Clear();
        selected.Add(Docs[3].Pages[1]);
        JoinHere(false);
        Ok("Ctrl+J: joined with the one before", counts() == "3 3 5", counts());
        Undo();
        Ok("  back", counts() == "3 3 3 2", counts());
        selected.Clear();
        selected.Add(Docs[1].Pages[2]);
        JoinHere(true);
        Ok("Ctrl+Shift+J: as the backs of the one before", counts() == "6 3 2" && Docs[0].Pages[1].Source == "2. PDF", counts());
        Undo();
        selected.Clear();
        selected.Add(Docs[3].Pages[0]);
        JoinHere(true);
        Ok(
            "  other number of pages: nothing happens",
            counts() == "3 3 3 2" && status.Text.StartsWith("Das können nicht"),
            status.Text
        );
        selected.Clear();
        var turned = Docs[2].Pages[0];
        var other = Docs[2].Pages[1];
        for (int i = 0; i < 600 && images.Pending(Docs[2].Pages); i++) // being set upright would turn them, too
            await Task.Delay(50);
        await Task.Delay(100);
        bool upright = turned.Image.PixelHeight > turned.Image.PixelWidth;
        bool otherUpright = other.Image.PixelHeight > other.Image.PixelWidth;
        selected.Add(turned);
        RotateHere(90);
        for (int i = 0; i < 200 && turned.Image.PixelHeight > turned.Image.PixelWidth == upright; i++)
            await Task.Delay(50);
        Ok(
            "Ctrl+arrow: only the selected page is rotated",
            turned.Image.PixelHeight > turned.Image.PixelWidth != upright
                && other.Image.PixelHeight > other.Image.PixelWidth == otherUpright
        );
        // Both marked, the same number of pages
        Clear();
        Func<string> marks = () => string.Join(",", workspace.Pages.Select(x => (selected.Contains(x) ? "+" : "") + x.Number));
        await Open(o + @"\v.pdf", ImportKind.Finished);
        await Open(o + @"\v.pdf", ImportKind.Finished);
        SelectImport("1. PDF");
        Ok("three pages alone: no interleaving", !exists(sort));
        SelectImport("2. PDF");
        Ok("two PDFs", Click(sort) && order() == "0,2,1,1,2,0" && selected.Count == 6, order());
        SelectImport("1. PDF");
        Ok("matching import alone: no interleaving", !inMenu(flip) && marks() == "0,+2,1,+1,2,+0", marks());
        Photo(this, o + @"\f8.png");
        selected.Clear();
        await Open(o + @"\r2.pdf", ImportKind.Finished);
        SelectImport("1. PDF");
        SelectImport("3. PDF");
        Ok("unequal number of pages: no interleaving", !exists(sort) && !exists(flip));
        Undo();
        selected.Clear();

        // Backs are missing right now: then and only then it asks
        Clear();
        await Open(o + @"\v.pdf", ImportKind.Fronts);
        foreach (var flatbed in new[] { false, true })
        {
            bool g = flatbed;
            var task = Dispatcher.BeginInvoke(
                DispatcherPriority.ApplicationIdle,
                new Action(() =>
                {
                    var f = OwnedWindows.Cast<Window>().Last(x => x.IsVisible);
                    Photo(f, o + (g ? @"\e7.png" : @"\f9.png"));
                    f.Close();
                })
            );
            Ok("dialog canceled = do nothing", WhereTo(g ? null : new[] { o + @"\v.pdf" }) == InsertMode.Nowhere);
        }
        DestinationAnswer.Enqueue(InsertMode.BackPages);
        await OpenPdfs(new[] { o + @"\v.pdf" });
        Ok("backs as a PDF: interleaved automatically", DestinationAnswer.Count == 0 && order() == "0,2,1,1,2,0", order());
        Ok(
            "„Rückseiten umdrehen“ in the menu",
            Pick(DocMenu(null, Docs[0]), "Rückseiten umdrehen") && order() == "0,0,1,1,2,2",
            order()
        );
        Undo();
        await OpenPdfs(new[] { o + @"\v.pdf" });
        Ok(
            "no question again afterwards, reversing is gone",
            Docs.Count == 2 && !Pick(DocMenu(null, Docs[1]), "Rückseiten umdrehen"),
            Image()
        );

        // With every selection and every filter everything in the bar is in the same place
        Clear();
        await Open(o + @"\v.pdf", ImportKind.Finished);
        await Open(o + @"\v.pdf", ImportKind.Finished);
        Func<string> scheduler = () =>
        {
            UpdateLayout();
            return filterFrame.ActualHeight.ToString("0")
                + ": "
                + string.Join(
                    " ",
                    Buttons(filterBar)
                        .Where(x => x.IsVisible && !"Gezeigte löschen".Equals(x.Content)) // comes and goes, the rest stays in place
                        .Select(x => x.TranslatePoint(new Point(), filterBar).ToString() + "/" + x.ActualWidth.ToString("0"))
                );
        };
        string calm = scheduler();
        var selections = new Dictionary<string, Action>
        {
            { "eine Seite", () => selected.Add(workspace.Pages.First()) },
            { "drei Seiten", () => selected.UnionWith(workspace.Pages.Take(3)) },
            { "Import 1", () => selected.UnionWith(workspace.Pages.Where(x => x.Source == "1. PDF")) },
            { "alle", () => selected.UnionWith(workspace.Pages) },
        };
        foreach (var x in selections)
        {
            selected.Clear();
            x.Value();
            Draw();
            Ok("the bar does not jump: " + x.Key, scheduler() == calm, calm + "\n   " + scheduler());
        }
        selected.Clear();
        SetView(true);
        string inList = scheduler();
        Ok("list: without imports", !bar().Contains("Importe") || !importScrollerVisible());
        Omit(new[] { workspace.Pages.First() });
        Ok("the bar does not jump: in the list", scheduler() == inList, inList + "\n   " + scheduler());
        Undo();
        SetView(false);
        UpdateLayout();
        double height = filterFrame.ActualHeight;
        Omit(new[] { workspace.Pages.First() });
        string withFilter = scheduler();
        Ok("the filter does not push the pages down", Math.Abs(filterFrame.ActualHeight - height) < 1, filterFrame.ActualHeight);
        foreach (var f in new[] { Filter.WithoutOmitted, Filter.OnlyOmitted, Filter.All })
        {
            SetFilter(f);
            Ok("the bar does not jump: filter " + f, scheduler() == withFilter, withFilter + "\n   " + scheduler());
            bool present = Buttons(filterBar).Any(x => x.IsVisible && "Gezeigte löschen".Equals(x.Content));
            Ok("„Gezeigte löschen“ only when possible: " + f, present == (f == Filter.OnlyOmitted));
        }
        Undo();
        Ok("two imports to choose from", bar().Contains("1. PDF (3)") && bar().Contains("2. PDF (3)"), bar());
        Func<string> inSight = () =>
        {
            UpdateLayout();
            return string.Join("|", Children<TextBlock>(filterBar).Where(x => x.IsVisible).Select(x => x.Text));
        };
        Ok("  both visible", inSight().Contains("1. PDF (3)") && inSight().Contains("2. PDF (3)"), inSight());
        Delete(workspace.Pages.Where(x => x.Source == "2. PDF").ToArray());
        Ok(
            "deleted import disappears, the first one stays",
            !inSight().Contains("2. PDF") && inSight().Contains("1. PDF"),
            inSight()
        );
        Undo();
        Omit(workspace.Pages.Where(x => x.Source == "2. PDF").ToArray());
        Ok("omitted import disappears", !inSight().Contains("2. PDF"), inSight());
        Undo();
        Ok("undone: there again", bar().Contains("2. PDF (3)"), bar());
        Clear();
        Draw();
    }

    bool importScrollerVisible()
    {
        return Children<ScrollViewer>(filterBar).Any(x => x.IsVisible);
    }

    async Task Go(string o)
    {
        try
        {
            TargetFolder = o + @"\target";
            LogicTest();
            Photo(this, o + @"\e0.png");
            await Open(o + @"\all.pdf", ImportKind.Both);
            Ok("both interleaved, blank ones gone", Image() == "s1.0,s1.5,s1.1,s1.4,s1.2,-s1.3", Image());
            Split(Docs[0].Pages[2]);
            Split(Docs[1].Pages[2]);
            Ok("split twice", Image() == "s1.0,s1.5 | s1.1,s1.4 | s1.2,-s1.3", Image());
            Move(Docs[2].Pages[0], Docs[0], Docs[0].Pages[1]);
            Ok("moved", Image() == "s1.0,s1.2,s1.5 | s1.1,s1.4 | -s1.3", Image());
            Move(Docs[1].Pages[0], Docs[1], null);
            Ok("to the end in the same document", Image() == "s1.0,s1.2,s1.5 | s1.4,s1.1 | -s1.3", Image());
            Undo();
            Undo();
            Omit(Docs[2].Pages[1]);
            Ok("back, blank page kept", Image() == "s1.0,s1.5 | s1.1,s1.4 | s1.2,s1.3", Image());
            Undo();
            Ok("keeping undone", Image().EndsWith("-s1.3"), Image());
            Merge(Docs[1]);
            Ok("connected", Image() == "s1.0,s1.5,s1.1,s1.4 | s1.2,-s1.3", Image());
            Undo();
            Docs[0].Name = "Miete: 1/2";
            Docs[1].Name = "Doppelt";
            Docs[2].Name = "doppelt.pdf";
            Photo(this, o + @"\e1.png");
            OpenPreview(Docs[1].Pages[0]);
            Photo(Preview, o + @"\e2.png");
            Preview.Close();
            TargetFolder = o + @"\gibtsnicht";
            await Save();
            Ok("missing folder reported, nothing lost", Last.Contains("Zielordner") && Unsaved);
            TargetFolder = o + @"\target";
            await Save();
            var z = string.Join(",", Directory.GetFiles(TargetFolder).Select(Path.GetFileName).OrderBy(x => x));
            Ok(
                "saved",
                z == "Doppelt.pdf,doppelt (2).pdf,Miete- 1-2.pdf" || z == "doppelt (2).pdf,Doppelt.pdf,Miete- 1-2.pdf",
                z
            );
            Ok(
                "counts as saved, window empty",
                !Unsaved && Docs.Count == 0 && TitleText.StartsWith("✓ 3 Dokumente gespeichert"),
                TitleText
            );
            Undo();
            Ok("undo brings them back", Docs.Count == 3 && Unsaved, Docs.Count);
            Docs.Clear();
            Fronts.Clear();
            Backs = 0;
            await Open(o + @"\v.pdf", ImportKind.Fronts);
            Split(Docs[0].Pages[1]);
            Answer.Enqueue(false);
            await Open(o + @"\r2.pdf", ImportKind.Backs);
            Ok("wrong number rejected", Image() == "s2.0 | s2.1,s2.2", Image());
            await Open(o + @"\r.pdf", ImportKind.Backs);
            Ok("backs right after splitting", Image() == "s2.0,s4.2 | s2.1,s4.1,s2.2,-s4.0", Image());
            Undo();
            Undo();
            Docs.Clear();
            await Open(o + @"\v.pdf", ImportKind.Fronts);
            Answer.Enqueue(true);
            await Open(o + @"\r2.pdf", ImportKind.Backs);
            Ok("wrong number taken over anyway", Image() == "s5.0,s5.1,s5.2 | s6.1,-s6.0", Image());
            Docs.Clear();
            await Open(o + @"\v.pdf", ImportKind.Both);
            Ok("odd number of pages", Image() == "s7.0,s7.1,s7.2", Image());
            var dz = Docs[0];
            await Append(dz, dz.Pages[2], new[] { o + @"\v.pdf" });
            Ok("second PDF appended", Docs.Count == 1 && Image() == "s7.0,s7.1,s7.2,s8.0,s8.1,s8.2", Image());
            await Append(dz, dz.Pages[0], new[] { o + @"\v.pdf", o + @"\r2.pdf" });
            Ok(
                "two PDFs inserted in the middle",
                Image().StartsWith("s7.0,s9.0,s9.1,s9.2,")
                    && Image().EndsWith("s9-2.1,s7.1,s7.2,s8.0,s8.1,s8.2")
                    && dz.Pages.Count == 11,
                Image()
            );
            string vz = Image();
            Undo();
            Undo();
            Redo();
            Redo();
            Redo();
            Ok("redone", Image() == vz, Image());
            Ok(
                "origin",
                string.Join(",", dz.Pages.Select(Chip))
                    == "1. PDF,3. PDF,3. PDF,3. PDF,4. PDF,4. PDF,1. PDF,1. PDF,2. PDF,2. PDF,2. PDF"
                    && dz.Pages[0].Origin == "1. PDF, Seite 1"
                    && dz.Pages[10].Origin == "2. PDF, Seite 3",
                string.Join(", ", dz.Pages.Select(x => Chip(x) + "/" + x.Origin))
            );
            Func<string> bs = () =>
                string.Join("|", Docs.Select(d => string.Join(",", d.Pages.Select(s => Caption(d, s).Replace("Seite ", "")))));
            string b1 = bs();
            bool w1 = dz.Pages[1].Omitted;
            Omit(dz.Pages[1]);
            string b2 = bs();
            Undo();
            Split(dz.Pages[4]);
            string b3 = bs();
            Undo();
            Ok(
                "page numbers run through",
                b1.Replace(",,", ",")
                    .Split(',')
                    .Where(x => x != "")
                    .Select(int.Parse)
                    .SequenceEqual(Enumerable.Range(1, dz.Pages.Count(s => !s.Omitted)))
                    && !w1
                    && b2.StartsWith("1,,2")
                    && b3.Contains("|,1,2,3"),
                b1 + " / " + b2 + " / " + b3
            );
            Undo();
            Undo();
            Ok("inserting undone", Image() == "s7.0,s7.1,s7.2", Image());
            await Append(dz, null, new[] { o + @"\broken.pdf" });
            Ok("broken file when appending", Docs.Count == 1 && Docs[0].Pages.Count == 3);
            await Open(o + @"\broken.pdf", ImportKind.Finished);
            Ok("broken file reported", Docs.Count == 1 && Last.Contains("lässt sich nicht öffnen"), Last);
            await DownloadTest(o);
            await SortTest(o);
            await BacksTest(o);
        }
        catch (Exception e)
        {
            failures++;
            Console.WriteLine("ABORTED " + e);
        }
        Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        Unsaved = false;
        Close();
    }

    [STAThread]
    static void Main(string[] a)
    {
        Scanner.KnownOnes = () => new List<Tuple<string, string>>(); // do not ask a real one
        Scanner.LookUp = null;
        Lang.Windows = a[1] == "translated" ? "zz" : "de"; // the texts are checked in German, also on a PC in another language
        var app = new Application();
        if (MakeTrialStart(a))
            return;
        var t = new T
        {
            Left = -9000,
            WindowStartupLocation = WindowStartupLocation.Manual,
            ShowInTaskbar = false,
            ShowActivated = false,
        };
        t.Loaded += async (s, e) =>
        {
            if (a[1] == "files")
                await t.Go(a[0]);
            else if (a[1] == "language")
                t.LanguageTest(a[0]);
            else if (a[1] == "translated")
                await t.TranslatedTest(a[0]);
            else if (a[1] == "saved")
                t.SavedDataTest(a[0]);
            else if (a[1] == "beta")
                await t.BetaTest(a[0]);
            else if (a[1] == "update")
                await t.UpdateTest(a[0]);
            else if (a[1] == "list")
                await t.ListTest(a[0]);
            else if (a[1] == "suggestion")
                await t.PresetsTest(a[0]);
            else if (a[1] == "single")
                await t.SingleTest(a[0]);
            else if (a[1] == "singlecrash")
                await t.SingleCrash(a[0]);
            else if (a[1] == "crash")
                await t.Crash(a[0]);
            else if (a[1] == "state")
                await t.StateTest(a[0]);
            else if (a[1] == "speed")
                await t.Speed(a[0]);
            else if (a[1] == "samples")
                await t.Examples(a[0]);
            else if (a[1] == "rotation")
            {
                await t.RotationTest(a[0]);
                t.Close();
            }
            else if (a[1] == "straight")
            {
                await t.StraightTest(a[0]);
                t.Close();
            }
            else if (a[1] == "screenshots")
                await t.Images(a[0]);
            else if (a[1] == "outbox")
                await t.OutboxTest(a[0]);
            else if (a[1] == "bulk")
                await t.BulkTest(a[0]);
            else if (a[1] == "outboxwindow")
                await t.OutboxWindowTest(a[0]);
            else if (a[1] == "outboxcrash")
                await t.OutboxCrash(a[0]);
            else if (a[1] == "connection")
                await t.ConnectionTest(a[0]);
            else if (a[1] == "reset")
                await t.ResetTest(a[0]);
            else if (a[1] == "selection")
                await t.SelectionTest(a[0]);
            else if (a[1] == "report")
                t.ReportTest(a[0]);
            else if (a[1] == "settings")
                await t.SettingsTest(a[0]);
            else if (a[1] == "devices")
                await t.DevicesTest(a[0]);
            else if (a[1] == "feeder")
                await t.FeederTest(a[0]);
            else if (a[1] == "barcodes")
                BarcodeTest(a[0]);
            else if (a[1] == "separator" || a[1] == "separatorfeeder" || a[1] == "separatorown")
                await t.SeparatorTest(a[0], a[1] == "separatorfeeder", a[1] == "separatorown");
            else if (a[1] == "append" || a[1] == "drag")
                await t.AppendTest(a[0], a[1] == "drag");
            else if (a[1] == "post")
                await t.UploadTest(a[0]);
            else if (a[1] == "patterns")
                await t.PatternTest(a[0]);
            else if (a[1] == "counter")
                await t.CounterTest(a[0]);
            else if (a[1] == "properties")
                await t.PropertiesTest(a[0]);
            else if (a[1] == "searchable")
                await t.SearchableTest(a[0]);
            else if (a[1] == "folder")
                await t.FolderTest(a[0]);
            else if (a[1] == "name")
                await t.NameTest(a[0]);
            else
                await t.Scans(a[0], a[1]);
        };
        t.ConfigFile =
            a[0]
            + (
                a[1] == "crash" ? "\\st"
                : a[1] == "singlecrash" ? "\\single-st"
                : ""
            )
            + "\\konf-"
            + a[1]
            + ".txt";
        t.OutboxFolder = a[0] + "\\ausgang-" + a[1] + "-fenster";
        t.Continue();
        t.Service.Url = "http://localhost:18086";
        t.Service.FilePath = a[0] + "\\token-" + a[1] + ".dat";
        app.Run(t);
    }
}
