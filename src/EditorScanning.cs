// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// The process of scanning: feeder, backs, from the flatbed, rescan
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

public partial class Editor
{
    async void FlatbedButton()
    {
        var destination = Docs.All(d => d.IsSent) ? InsertMode.Own : WhereTo(null);
        if (destination != InsertMode.Nowhere)
            await ScanFlatbed(destination == InsertMode.Own);
    }

    int Dpi
    {
        get { return new[] { 300, 200, 150 }[DpiIndex]; }
    }

    Scanner.Capabilities can; // what the chosen scanner can do, also remembered from last time; null = unknown
    Scanner.Capabilities canShown; // the buttons at the top follow this. If the answer comes later, they stay until the next scan
    protected bool duplex; // the running scan
    string scannerLast = ""; // badge of the scanner last used for scanning
    protected Button scannerButton; // arrow beside "Einzug scannen" if there are several
    readonly HashSet<Page> interrupted = new HashSet<Page>(); // after this the feeder did not finish
    int interleaved; // stack whose backs were just interleaved automatically

    // for the tests: do not ask the real scanner
    protected virtual bool AskScannerByItself
    {
        get { return true; }
    }

    // On start and after the settings, in the background. If it does not answer, everything stays as it is
    protected async Task AskCapabilities()
    {
        if (!AskScannerByItself)
            return;
        string choice = Choice;
        string lastValue = scannerLast;
        var foundOnes = await Task.Run(() =>
        {
            var g = Scanner.Search(choice, lastValue);
            if (g != null)
                g.Ask();
            return g;
        });
        if (foundOnes == null || choice != Choice)
            return;
        if (Device == null && !IsScanning)
            Device = foundOnes;
        can = foundOnes.Can ?? can;
        if (!busy)
            ShowStep();
    }

    // Forgets what the previous one could do
    void SetScanner(string choice)
    {
        if (choice == Choice)
            return;
        Choice = choice;
        Device = null;
        canShown = can = null;
    }

    // What is used for scanning, in the tooltips of the buttons. Empty = not known yet
    string ScannerName()
    {
        return Shortened(Device != null ? Device.DisplayName : Choice, 60);
    }

    string WithScanner(string tip)
    {
        return ScannerName() == "" ? tip : Lang.T("Scans with {0}", ScannerName()) + "\n" + tip;
    }

    // What Windows knows is certain without asking the network. It only looks again when the buttons change anyway
    string[] scannerNames;

    void ShowScannerArrow(bool feeder, bool flatbed)
    {
        if (scannerNames == null || IsScanning)
            scannerNames = Scanner.Listed().Select(x => x.Item1).Distinct().ToArray();
        bool on = (feeder || flatbed) && scannerNames.Length > 1;
        var links = feeder ? feederButton : flatbedButton;
        ShowButton(scannerButton, on, links == mainButton);
        scannerButton.Padding = new Thickness(7, 0, 7, 0);
        links.Margin = new Thickness(0, 0, on ? 2 : 8, 6);
        var row = (Panel)scannerButton.Parent;
        if (row.Children.IndexOf(scannerButton) == row.Children.IndexOf(links) + 1)
            return;
        row.Children.Remove(scannerButton);
        row.Children.Insert(row.Children.IndexOf(links) + 1, scannerButton);
    }

    void ShowScannerMenu()
    {
        ScannerMenu().IsOpen = true;
    }

    protected ContextMenu ScannerMenu()
    {
        var menu = Menu(scannerButton);
        foreach (var x in new[] { "", Choice }.Concat(Scanner.Listed().Select(x => x.Item1)).Distinct())
        {
            string choice = x;
            string text =
                choice != "" ? Shortened(choice, 60)
                : Choice == "" && Device != null ? Lang.T("Automatic") + ": " + ScannerName()
                : Lang.T("Automatic");
            var menuItem = MenuEntry(menu, text.Replace("_", "__"), async () => await ChangeScanner(choice));
            menuItem.IsCheckable = true;
            menuItem.IsChecked = choice == Choice;
        }
        return menu;
    }

    // Applies at once and also on the next start
    protected async Task ChangeScanner(string choice)
    {
        if (IsScanning || busy || choice == Choice)
            return;
        SetScanner(choice);
        try
        {
            WriteConfig(Current());
        }
        catch (IOException) { } // again when closing
        catch (UnauthorizedAccessException) { }
        ShowStep();
        Report(choice == "" ? Lang.T("The scanner is chosen automatically.") : Lang.T("Now scanning with {0}.", ScannerName()));
        await AskCapabilities();
    }

    bool NoFeeder
    {
        get { return can != null && !can.Feeder; }
    }

    bool NoFlatbed
    {
        get { return can != null && !can.Flatbed; }
    }

    // Last page of a stack that is not completely scanned yet, otherwise null
    protected Page Resume
    {
        get { return interrupted.FirstOrDefault(x => workspace.LastFromFeeder(x.Source) == x); }
    }

    protected Button apartButton; // beside "Anhalten"
    protected bool sheetsApart; // every sheet its own document, only for the running scan
    readonly List<List<Page>> sheets = new List<List<Page>>(); // of the running scan, with both sides if they come together

    // The sheet starts a document of its own. A blank one stays with the page before it, otherwise a document without content would result
    void SetApart(List<Page> sheet)
    {
        var d = workspace.DocOf(sheet[0]);
        if (d != null && sheet.Any(x => !x.Omitted) && d.Pages.TakeWhile(x => x != sheet[0]).Any(x => !x.Omitted))
            workspace.Split(sheet[0]);
    }

    // Switched on in the middle of the scan: what is already there, too
    void SetSheetsApart()
    {
        if (!IsScanning)
            return;
        if (!sheetsApart)
        {
            ShowStep();
            ShowSelection();
            return;
        }
        Remember(Lang.T("Split"));
        foreach (var sheet in sheets)
            SetApart(sheet);
        Draw();
    }

    public async Task ScanFeeder()
    {
        if (Backs > 0)
        {
            Notice(
                Lang.T("Back pages of this stack are still missing\n\nPlease finish scanning first or choose “Keep as it is”.")
            );
            return;
        }
        var previous = Resume;
        int pages = 0;
        if (previous == null)
            sheetsApart = false; // a letter with several pages must not fall apart by accident
        sheets.Clear();
        int n = await Scan(
            false,
            s =>
            {
                // set differently in the meantime: then it is a new stack
                if (pages == 0 && previous != null && Fronts.Contains(previous) == duplex)
                    previous = null;
                bool atEnd = duplex && pages % 2 == 1;
                workspace.FromFeeder(previous, s, duplex, atEnd);
                if (!atEnd)
                    sheets.Add(new List<Page>());
                sheets.Last().Add(s);
                if (sheetsApart)
                    SetApart(sheets.Last());
                previous = s;
                pages++;
                return Lang.T("Page {0} …", pages);
            },
            ImportKind.Fronts
        );
        if (n == 0 || faulty || stopRequested)
            return;
        if (duplex && n % 2 == 1)
            Notice(
                Lang.T(
                    "A back page is missing\n\nThe scanner delivered {0} pages, with both sides the number should be even. Please check the last pages and scan a missing one with ＋.",
                    n
                )
            );
        Report(
            duplex ? Lang.T("Scan finished, front and back pages.")
            : n == 1 ? Lang.T("One page scanned.")
            : Lang.T("{0} pages scanned.", n)
        );
    }

    public async Task ScanBacks()
    {
        if (Fronts.Count == 0)
        {
            Notice(Lang.T("Please scan the front pages first."));
            return;
        }
        if (Backs == 0)
        {
            workspace.Stack++;
            matches = beside = 0;
            otherSide.Clear();
            backsAsScanned.Clear();
            reported = false;
        }
        stackFront = Fronts.ToList();
        var last = lastStackNumber = workspace.LastFronts();
        var tooMuch = new Doc { Name = Lang.T("Sort in back pages") };
        int n = await Scan(
            false,
            s =>
            {
                int i = Fronts.Count - 1 - Backs;
                s.Stack = workspace.Stack;
                backsAsScanned.Add(s);
                s.Source = Fronts[Math.Max(0, i)].Source;
                if (Backs < last.Length)
                {
                    if (s.Omitted && !last[Backs].Omitted)
                        beside++;
                    otherSide[s] = last[Backs];
                }
                Backs++;
                if (i < 0)
                {
                    s.Text = "Rückseite " + Backs;
                    if (!Docs.Contains(tooMuch))
                        Docs.Add(tooMuch);
                    tooMuch.Pages.Add(s);
                }
                else
                    workspace.BackOf(Fronts[i], s);
                return Lang.T("Back page {0} of {1} …", Backs, workspace.BacksTarget);
            },
            ImportKind.Backs
        );
        if (n == 0)
            return;
        if (MixedUp)
        {
            NotFlipped();
            if (Backs == 0)
                return;
        }
        if (!faulty && !stopRequested)
            WithoutBlankSurplus();
        int r = Backs;
        int v = Fronts.Count;
        int target = workspace.BacksTarget;
        if (r == target && !faulty)
        {
            workspace.BacksDone();
            interleaved = workspace.Stack;
            Draw();
            Report(Lang.T("Done: {0} back pages sorted in. If they are wrong: “⋯” → “Reverse back pages”.", r));
            PreviousStackToo(r, last.Length);
        }
        else if (r > v)
            Notice(
                Lang.T(
                    "{0} back pages, but only {1} front pages\n\nTwo sheets were probably pulled in together when scanning the front pages. The back pages are therefore likely in the wrong place. Easiest way: “Undo”, scan the missing front page with ＋ at its place, then scan the back pages again.",
                    r,
                    v
                )
            );
        else if (!faulty && !stopRequested)
            Notice(
                r > last.Length
                    ? Lang.T(
                        "{0} back pages, but only {1} front pages\n\n• Does the stack before belong to it too? Load the remaining sheets and “Continue back pages”.\n• Otherwise two sheets were pulled in together when scanning the front pages. “Undo” and scan the stack again.",
                        r,
                        last.Length
                    )
                    : Lang.T(
                        "Only {0} of {1} back pages\n\n• Are there sheets left? Load them and “Continue back pages”.\n• Is the stack done? Then two sheets were pulled in together. “Undo” and scan the back pages again.",
                        r,
                        target
                    )
            );
    }

    // Some feeders deliver an additional blank page in between. If there are exactly as many blank backs as there are
    // too many, all others fit without them. With more blank ones it is unclear which is the additional one
    void WithoutBlankSurplus()
    {
        var all = backsAsScanned.ToArray();
        var blank = all.Where(x => x.Omitted).ToArray();
        int surplus = Backs - Fronts.Count;
        if (surplus < 0 && all.Length == Backs && all.All(x => workspace.DocOf(x) != null))
            WithoutBlankFronts(all);
        if (surplus <= 0 || blank.Length != surplus || all.Length != Backs || all.Any(x => workspace.DocOf(x) == null))
            return;
        if (
            !Ask(
                Lang.T(
                    "{0} back pages, but only {1} front pages\n\nBlank back pages: {2}. Without them the numbers match. Are all front pages there? Then the scanner delivered too many, and the other back pages can be sorted in correctly.\n\nIf a front page is missing: “Cancel”.",
                    Backs,
                    Fronts.Count,
                    surplus
                ),
                Lang.T("Leave out and sort in")
            )
        )
            return;
        Remember(Lang.T("Back pages sorted in"));
        workspace.RemoveStack(stackFront);
        foreach (var s in all.Except(blank))
            workspace.BackOf(Fronts[Fronts.Count - 1 - Backs++], s);
    }

    // The same when scanning the fronts: then there is a sheet too many
    void WithoutBlankFronts(Page[] backs)
    {
        var last = lastStackNumber.Where(Fronts.Contains).ToArray();
        var blank = last.Where(x => x.Omitted && !x.IsSeparator).ToArray();
        if (blank.Length == 0 || blank.Length != last.Length - backs.Length)
            return;
        if (
            !Ask(
                Lang.T(
                    "Only {0} of {1} back pages\n\nBlank front pages: {2}. Without them the numbers match. Did all sheets go through? Then the scanner delivered too many front pages, and the back pages can be sorted in correctly.\n\nIf there are sheets left: “Cancel”.",
                    backs.Length,
                    last.Length,
                    blank.Length
                ),
                Lang.T("Leave out and sort in")
            )
        )
            return;
        Remember(Lang.T("Back pages sorted in"));
        foreach (var s in blank)
            workspace.DocOf(s).Pages.Remove(s);
        workspace.RemoveStack(stackFront);
        workspace.NewNumbers();
        foreach (var s in backs)
            workspace.BackOf(Fronts[Fronts.Count - 1 - Backs++], s);
    }

    // Never silent: the backs reached beyond the last stack
    void PreviousStackToo(int backPages, int last)
    {
        if (backPages > last)
            Notice(
                Lang.T(
                    "{0} back pages, the last stack has {1} front pages\n\nThe remaining back pages exactly match the stack before and were put there. If you only turned over the last stack, sheets were pulled in together when scanning its front pages. In that case “Undo” and scan the stack again.",
                    backPages,
                    last
                )
            );
    }

    // Flatbed: one page per click, does not belong to the stack with fronts and backs
    // Unlike with the feeder, the scanner does not report whether something is on the glass, so ask before the very first time
    public Window FlatbedWindow()
    {
        StackPanel content;
        WrapPanel buttons;
        var window = Window("Scan-Editor", out content, out buttons);
        window.Width = 480;
        Heading(
            content,
            Lang.T("Is the page on the glass?"),
            Lang.T("Put it on the glass with the printed side down and close the lid.")
        );
        AsMainButton(AddButton(buttons, Lang.T("Scan"), null, () => window.DialogResult = true));
        AddButton(buttons, Lang.T("Cancel"), null, () => { }).IsCancel = true;
        return window;
    }

    public virtual bool FlatbedReady()
    {
        return FlatbedWindow().ShowDialog() == true;
    }

    protected bool flatbedKnown; // confirmed once, without asking since then

    bool FlatbedAllowed()
    {
        flatbedKnown = flatbedKnown || FlatbedReady();
        return flatbedKnown;
    }

    public async Task ScanFlatbed(bool fresh)
    {
        if (!FlatbedAllowed())
            return;
        int n = await Scan(
            true,
            s =>
            {
                s.Text = Page.FromGlass;
                s.Omitted = false;
                if (fresh || Docs.Count == 0)
                    Docs.Add(new Doc());
                fresh = false;
                Docs[Docs.Count - 1].Pages.Add(s);
                return Lang.T("Page from the glass …");
            },
            ImportKind.Finished
        );
        if (n > 0 && !faulty)
            Report(Lang.T("Page scanned from the glass. For the next one, change the page and click “Scan from glass” again."));
    }

    // Insert single pages at a place (after = the page before it, null = start) or replace a page
    public async Task Rescan(Doc d, Page target, Page insteadOf, bool flatbed)
    {
        if (flatbed && !FlatbedAllowed())
            return;
        int pages = 0;
        await Scan(
            flatbed,
            s =>
            {
                bool atEnd = duplex && pages++ % 2 == 1; // blank backs are dropped here, too
                if (!Docs.Contains(d))
                {
                    d = target != null ? workspace.DocOf(target) : null;
                    if (d == null)
                    {
                        d = new Doc();
                        Docs.Add(d);
                        target = null;
                    }
                }
                if (insteadOf != null)
                {
                    var present = workspace.DocOf(insteadOf);
                    s.Text = insteadOf.Text;
                    s.Source = insteadOf.Source;
                    s.Stack = insteadOf.Stack;
                    s.Sequence = insteadOf.Sequence;
                    s.Pair = insteadOf.Pair;
                    s.Omitted = false;
                    present.Pages[present.Pages.IndexOf(insteadOf)] = s;
                    int v = Fronts.IndexOf(insteadOf);
                    if (v >= 0)
                        Fronts[v] = s;
                    if (interrupted.Contains(insteadOf))
                        interrupted.Add(s);
                    d = present;
                    target = s;
                    insteadOf = null;
                }
                else
                {
                    int v = target == null ? -1 : Fronts.IndexOf(target);
                    s.Text = Page.Rescanned;
                    s.Omitted &= atEnd;
                    // a forgotten front: belongs to its stack, otherwise the backs do not match
                    bool inFront = target == null && Fronts.Count > 0 && d.Pages.Contains(Fronts[0]);
                    if ((v >= 0 || inFront) && Backs == 0 && !duplex)
                    {
                        s.Source = Fronts[Math.Max(0, v)].Source;
                        if (v >= 0 && interrupted.Contains(target))
                            interrupted.Add(s);
                        Fronts.Insert(v + 1, s);
                        workspace.NewNumbers();
                    }
                    d.Pages.Insert(target != null && d.Pages.Contains(target) ? d.Pages.IndexOf(target) + 1 : 0, s);
                    target = s;
                }
                return Lang.T("Rescanning …");
            },
            ImportKind.Finished,
            insteadOf != null
        );
        if (!faulty)
            Report(Lang.T("Rescanned."));
    }

    int matches;
    int beside;
    bool reported;
    List<Page> stackFront = new List<Page>(); // all open fronts before the backs came
    Page[] lastStackNumber = new Page[0]; // of these, the ones they probably belong to
    protected readonly List<Page> backsAsScanned = new List<Page>();
    readonly Dictionary<Page, Page> otherSide = new Dictionary<Page, Page>();

    static HashSet<string> Words(string t)
    {
        return new HashSet<string>(Regex.Matches((t ?? "").ToLower(), @"[\p{L}\d]{3,}").Cast<Match>().Select(m => m.Value));
    }

    // Forgot to flip: then the text of the fronts comes again in the same order
    bool MixedUp
    {
        get { return !reported && matches > beside && matches >= Math.Min(2, lastStackNumber.Length); }
    }

    // As soon as front and back of a sheet are read, no matter which first
    void Compare(Page read)
    {
        bool compared = false;
        foreach (var pair in otherSide.Where(x => x.Key == read || x.Value == read).ToArray())
        {
            if (pair.Key.Stack != workspace.Stack || pair.Key.Content == null || pair.Value.Content == null)
                continue;
            otherSide.Remove(pair.Key);
            var a = Words(pair.Key.Content);
            var b = Words(pair.Value.Content);
            if (Math.Max(a.Count, b.Count) < 8)
                continue;
            if (a.Intersect(b).Count() >= 0.7 * a.Union(b).Count())
                matches++;
            else
                beside++;
            compared = true;
        }
        if (!compared || !MixedUp)
            return;
        if (IsScanning)
            stopRequested = true;
        else if (!busy)
            NotFlipped();
    }

    void NotFlipped()
    {
        reported = true;
        if (!workspace.Pages.Any(x => x.Stack == workspace.Stack))
            return;
        if (
            !Ask(
                Lang.T(
                    "Was the stack not turned over?\n\nThis looks like the front pages again. It is best to remove these pages, turn the stack over and scan the back pages again."
                ),
                Lang.T("Remove pages"),
                Lang.T("Keep")
            )
        )
            return;
        Remember(Lang.T("Back pages removed"));
        workspace.RemoveStack(stackFront);
        Draw();
        Report(Lang.T("Removed. Now turn the stack over and scan the back pages."));
    }

    bool faulty;
    Page newest;
    protected FrameworkElement newTile;
    double orderState; // The view follows until the user scrolls

    // Show a new page at once, with a blue frame; the view follows, but not away from the field being typed in
    void ShowPage(Page s, bool first)
    {
        bool typing = list.IsKeyboardFocusWithin && Keyboard.FocusedElement is TextBox;
        bool follow = !typing && (first || Math.Abs(view.VerticalOffset - orderState) < 5);
        newest = s;
        Draw();
        if (!follow)
            return;
        view.UpdateLayout();
        if (newTile != null)
            newTile.BringIntoView();
        view.UpdateLayout();
        orderState = view.VerticalOffset;
    }

    // single: only the front, even if the scanner could do both
    async Task<int> Scan(bool flatbed, Func<Page, string> sortIn, ImportKind kind, bool single = false)
    {
        if (IsScanning || busy)
            return 0;
        IsScanning = true;
        duplex = false;
        interleaved = 0;
        Page lastValue = null;
        stopRequested = faulty = false;
        scanKind = kind;
        int count = 0;
        int dpi = Dpi;
        bool color = ColorIndex == 0;
        bool straighten = Straight;
        bool setUpright = SetUpright;
        string error = null;
        bool before = Unsaved;
        var beforeOld = workspace.TakenBack.Reverse().ToArray();
        Remember(Lang.T("Scanned"), Lang.T("Take back the last scan?\n\nThe pages scanned last will be removed."));
        Draw();
        Report(Lang.T("Preparing the scanner …"));
        try
        {
            Directory.CreateDirectory(Folder);
            if (Device != null)
                try
                {
                    await Task.Run(() => Device.Status());
                }
                catch
                {
                    Device = null;
                }
            if (Device == null)
            {
                Report(Lang.T("Looking for the scanner …"));
                Device = await Task.Run(() => Scanner.Search(Choice, scannerLast));
            }
            if (Device == null)
                throw new Exception(
                    Lang.T(
                        "{0} cannot be reached. Is it switched on and in the Wi-Fi, and is the VPN off?\n\nYou can choose another scanner under “Settings” → “Scanning”.",
                        Choice == "" ? Lang.T("The scanner") : Lang.T("“{0}”", Choice)
                    )
                );
            var scanner = Device;
            await Task.Run(() => scanner.Ask());
            scanner.Can = can = scanner.Can ?? can;
            if (flatbed && NoFlatbed)
                throw new Exception(Lang.T("This scanner has no glass. Use “Scan feeder”."));
            if (!flatbed && NoFeeder)
                throw new Exception(Lang.T("This scanner has no feeder. Use “Scan from glass”."));
            duplex = !flatbed && !single && kind != ImportKind.Backs && BothSides && can != null && can.Duplex;
            scannerLast = scanner.Badge;
            Report(Lang.T("Scanning with {0} …", ScannerName()));
            bool both = duplex;
            await Task.Run(() =>
                scanner.ScanAll(
                    flatbed,
                    both,
                    dpi,
                    color,
                    (b, realDpi) =>
                    {
                        string j = "p" + System.Threading.Interlocked.Increment(ref runNumber) + ".jpg";
                        string full = Path.Combine(Folder, j);
                        File.WriteAllBytes(full, b);
                        var s = NewPage(j, -1, full, realDpi);
                        Dispatcher.Invoke(
                            new Action(() =>
                            {
                                count++;
                                lastValue = s;
                                string message = sortIn(s);
                                workspace.LeaveOutBack(s);
                                SplitAtSheets();
                                ShowPage(s, count == 1);
                                Prepare(s, straighten, setUpright);
                                Report(message);
                            })
                        );
                    },
                    () => stopRequested
                )
            );
        }
        catch (Exception e)
        {
            error = e.GetBaseException().Message;
        }
        IsScanning = false;
        newest = null;
        faulty = error != null;
        if (count == 0)
        {
            workspace.Elapsed.Pop();
            foreach (var x in beforeOld)
                workspace.TakenBack.Push(x);
            Unsaved = before;
        }
        else if (kind == ImportKind.Fronts && (faulty || stopRequested))
            interrupted.Add(lastValue);
        if (kind == ImportKind.Backs)
            splitBySheet.Clear(); // "Rückgängig" has to take back the back pages first
        else
            SheetsBecomeStep();
        Draw();
        if (error != null)
        {
            Report(error, true);
            Notice(
                count == 0
                    ? error
                    : Lang.T(
                        "{0}.\n\nThe {1} pages before that are there and are kept. Take out the paper, load the sheets that were not scanned yet and click “{2}”. If a page is missing afterwards or is there twice: rescan it with ＋ or leave it out with ✕.",
                        error,
                        count,
                        kind == ImportKind.Backs ? Lang.T("Continue back pages")
                            : kind == ImportKind.Fronts ? Lang.T("Continue feeder scan")
                            : "＋"
                    )
                        + (
                            duplex && count % 2 == 1
                                ? Lang.T(
                                    "\n\nThe back of the last sheet is missing: load this sheet again as well. Its front page is then there twice, leave one of them out."
                                )
                                : ""
                        )
            );
        }
        else if (stopRequested)
            Report(Lang.T("Stopped after {0} pages. Continue scanning to go on.", count));
        return count;
    }
}
