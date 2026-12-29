// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Open and insert existing PDFs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;

public partial class Editor
{
    public enum InsertMode
    {
        Nowhere,
        AtEnd,
        BackPages,
        Own,
    }

    // Every PDF becomes a document of its own. The user is only asked if it could be the backs of the last stack
    protected async Task OpenPdfs(string[] files)
    {
        if (files.Length == 0 || IsScanning || busy)
            return;
        bool asked = files.Length == 1 && BacksExpected;
        var destination = asked ? WhereTo(files) : InsertMode.Own;
        if (destination == InsertMode.AtEnd)
        {
            var d = Docs[Docs.Count - 1];
            await Append(d, d.Pages.LastOrDefault(), files);
        }
        if (destination == InsertMode.BackPages)
            await Open(files[0], ImportKind.Backs);
        if (destination == InsertMode.Own)
            await OwnDocuments(files, asked);
    }

    // The last import was a stack that has no backs yet
    protected bool BacksExpected
    {
        get
        {
            return Backs == 0
                && Fronts.Count > 0
                && !Docs[Docs.Count - 1].IsSent
                && Docs[Docs.Count - 1].Pages.Contains(Fronts[Fronts.Count - 1]);
        }
    }

    // files = null: a page from the flatbed
    protected virtual InsertMode WhereTo(string[] files)
    {
        bool flatbed = files == null;
        StackPanel content;
        WrapPanel buttons;
        var window = Window(flatbed ? Lang.T("Scan from glass") : Lang.T("Sort in PDF"), out content, out buttons);
        window.Width = 480;
        Heading(
            content,
            flatbed
                ? Lang.T("Where should the page from the glass go?")
                : Lang.T("Where should “{0}” go?", Path.GetFileName(files[0])),
            Lang.T("You can take this back with “Undo”.")
        );
        var choice = InsertMode.Nowhere;
        int position = 2;
        Func<string, string, InsertMode, Button> button = (title, text, destination) =>
        {
            var lines = new StackPanel();
            lines.Children.Add(new TextBlock { Text = title, FontWeight = System.Windows.FontWeights.SemiBold });
            lines.Children.Add(
                new TextBlock
                {
                    Text = text,
                    Foreground = Hue("#5B6472"),
                    TextWrapping = System.Windows.TextWrapping.Wrap,
                }
            );
            var k = AddButton(
                buttons,
                "",
                null,
                () =>
                {
                    choice = destination;
                    window.DialogResult = true;
                }
            );
            buttons.Children.Remove(k);
            k.Content = lines;
            lines.Width = 410;
            k.Margin = new System.Windows.Thickness(0, 8, 0, 0);
            content.Children.Insert(position++, k);
            return k;
        };
        Button first = null;
        if (!flatbed)
        {
            var front = workspace.LastFronts();
            first = button(
                Lang.T("As back pages"),
                Lang.N("For the {0} front page from {1}", "For the {0} front pages from {1}", front.Length, front[0].Source),
                InsertMode.BackPages
            );
        }
        var last = Docs[Docs.Count - 1];
        var atEnd = button(
            Lang.T("Append at the end"),
            Lang.T("To document {0}", Docs.Count) + (last.Name != "" ? ": " + last.Name : ""),
            InsertMode.AtEnd
        );
        button(Lang.T("Own document"), Lang.T("Comes after it as a new document"), InsertMode.Own);
        AddButton(buttons, Lang.T("Cancel"), null, () => { }).IsCancel = true;
        window.Loaded += (s, e) => (first ?? atEnd).Focus();
        window.ShowDialog();
        return choice;
    }

    string[] ChoosePdf(bool several = true)
    {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = Lang.T("PDF files") + "|*.pdf", Multiselect = several };
        return d.ShowDialog(this) == true ? d.FileNames : new string[0];
    }

    // Insert PDFs into an existing document, after the page target (null = at the very front)
    public async Task Append(Doc d, Page target, string[] files)
    {
        if (files.Length == 0)
            return;
        int total = 0;
        string source = null;
        var previous = target;
        bool done = await LoadPdf(
            files,
            count => true,
            (s, origin) =>
            {
                if (s.Number == 0)
                    source = workspace.NewSource("PDF");
                s.Source = source;
                s.Text = "Seite " + (s.Number + 1);
                // d may have been joined with another one in the meantime
                var place = previous != null ? workspace.DocOf(previous) ?? d : d;
                if (!Docs.Contains(place))
                    Docs.Add(place);
                loadingKind = ImportKind.Finished;
                place.Sent = null;
                place.Pages.Insert(previous == null ? 0 : place.Pages.IndexOf(previous) + 1, s);
                previous = s;
                total++;
            }
        );
        if (done)
            Report(
                Lang.N(
                    "{0} page inserted into document {1}.",
                    "{0} pages inserted into document {1}.",
                    total,
                    Docs.IndexOf(workspace.DocOf(previous)) + 1
                )
            );
    }

    // false = nothing taken over
    public async Task<bool> Open(string file, ImportKind kind)
    {
        List<Page> front = null; // fronts the backs should go to
        Doc single = null; // backs that do not fit
        Page previous = null;
        string source = null;
        Func<int, bool> verify = count =>
        {
            if (kind == ImportKind.Both && count % 2 != 0)
            {
                Notice(
                    Lang.T(
                        "The PDF has {0} pages\n\nSo there cannot be as many front pages as back pages. The pages are taken over as they are.",
                        count
                    )
                );
                kind = ImportKind.Finished;
            }
            if (opened != null && opened.Running)
                opened.Count = count;
            if (kind != ImportKind.Backs)
                return true;
            // the last fronts, if they make up one or more whole stacks
            int target = workspace.TargetFor(count);
            front = Fronts.Skip(Fronts.Count - target).ToList();
            if (target == count)
                return true;
            front = workspace.LastFronts().ToList();
            bool nevertheless = Ask(
                Lang.T(
                    "{0} front pages, but {1} back pages\n\nProbably two sheets were fed in together. You can discard the back pages and scan again, or take them over anyway. Then they go to the end and you sort them in yourself.",
                    front.Count,
                    count
                ),
                Lang.T("Take over anyway"),
                Lang.T("Discard")
            );
            if (nevertheless)
                single = new Doc { Name = Lang.T("Sort in back pages") };
            else
                Report(Lang.T("Back pages discarded, please scan again."));
            return nevertheless;
        };
        bool done = await LoadPdf(
            new[] { file },
            verify,
            (s, origin) =>
            {
                if (s.Number == 0)
                {
                    source = kind == ImportKind.Backs ? front[0].Source : workspace.NewSource("PDF");
                    if (kind != ImportKind.Backs)
                        front = new List<Page>();
                }
                loadingKind = kind;
                s.Source = source;
                int sheets =
                    kind == ImportKind.Both ? origin / 2
                    : kind == ImportKind.Backs ? 0
                    : origin;
                if (single != null)
                {
                    // from last to first, so always insert at the front
                    s.Text = "Rückseite " + (origin - s.Number);
                    if (workspace.DocOf(previous) == null)
                        Docs.Add(single);
                    var target = workspace.DocOf(previous) ?? single;
                    target.Pages.Insert(previous == null ? 0 : target.Pages.IndexOf(previous), s);
                }
                else if (s.Number >= sheets)
                {
                    // backs come from last to first
                    if (s.Number == sheets)
                        workspace.Stack++;
                    s.Stack = workspace.Stack;
                    var toAdd = front[origin - 1 - s.Number];
                    if (kind == ImportKind.Backs)
                        s.Source = toAdd.Source;
                    workspace.BackOf(toAdd, s);
                }
                else
                {
                    s.Text = kind == ImportKind.Finished ? "Seite " + (s.Number + 1) : "Blatt " + (s.Number + 1) + " vorne";
                    workspace.AfterPage(previous, s);
                    front.Add(s);
                }
                previous = s;
                if (opened != null && opened.Running)
                    opened.Add(s);
            }
        );
        if (!done)
            return false;
        if (kind == ImportKind.Backs)
        {
            // this completes stack i, even if the backs did not fit
            Fronts.RemoveAll(front.Contains);
            interleaved = single == null ? workspace.Stack : 0;
        }
        if (kind == ImportKind.Fronts)
            Fronts.AddRange(front);
        Draw();
        if (kind == ImportKind.Backs && single == null)
            PreviousStackToo(front.Count, front.Count(x => x.Source == front[front.Count - 1].Source));
        Report(
            kind == ImportKind.Fronts
                ? Lang.T("{0} front pages.", front.Count)
                : Lang.T(
                    "{0} pages, {1} of them empty and left out. Split into documents with ✂ between the pages.",
                    workspace.Pages.Count(),
                    workspace.Pages.Count(x => x.Omitted)
                )
        );
        return true;
    }

    string loading; // "Loading PDF: page 3 of 20", otherwise null

    // Loads PDFs and shows each page at once. As when scanning, splitting already works meanwhile; an error or "Abbrechen" takes everything back.
    // verify: gets the number of pages before anything is loaded. sortIn: puts a page in its place, plus the number of pages of its PDF
    async Task<bool> LoadPdf(string[] files, Func<int, bool> verify, Action<Page, int> sortIn)
    {
        if (IsScanning || busy)
            return false;
        stopRequested = false;
        interleaved = 0;
        string name = "s" + (++runNumber);
        var pdfs = new List<PdfReader>();
        var beforeOld = workspace.TakenBack.Reverse().ToArray();
        bool before = Unsaved;
        bool started = false;
        string error = null;
        bool straighten = Straight;
        bool setUpright = SetUpright;
        try
        {
            bool pending = await Work(
                Lang.T("Opening PDF …"),
                () =>
                {
                    foreach (var x in files)
                        pdfs.Add(new PdfReader(x));
                }
            );
            if (!pending || !verify(pdfs.Sum(x => x.Count)))
                return false;
            Remember(Lang.T("PDF opened"));
            started = IsScanning = true;
            int total = pdfs.Sum(x => x.Count);
            int present = 0;
            loading = Lang.T("Loading PDF …");
            Draw();
            Report(loading);
            Action<Page, int> show = (s, origin) =>
            {
                present++;
                loading = Lang.T("Loading PDF: page {0} of {1}", present, total);
                sortIn(s, origin);
                workspace.LeaveOutBack(s);
                SplitAtSheets();
                ShowPage(s, present == 1);
                Prepare(s, straighten, setUpright);
            };
            await Task.Run(() => PdfPages(pdfs, name, (s, origin) => Dispatcher.Invoke(new Action(() => show(s, origin)))));
        }
        catch (Exception e)
        {
            error = e.GetBaseException().Message;
        }
        finally
        {
            foreach (var x in pdfs)
                x.Dispose();
            loading = null;
            if (started)
                IsScanning = false;
            newest = null;
        }
        if (error == null && !stopRequested)
        {
            SheetsBecomeStep();
            Draw();
            return true;
        }
        splitBySheet.Clear();
        if (started)
        {
            workspace.Undo();
            workspace.TakenBack.Clear();
            foreach (var x in beforeOld)
                workspace.TakenBack.Push(x);
            Unsaved = before;
        }
        Draw();
        Report(error ?? Lang.T("Loading canceled, nothing taken over."), error != null);
        if (error != null)
            Notice(error);
        return false;
    }

    // Deliver pages in order; while the next one is created, the previous ones are already checked and scaled down
    void PdfPages(List<PdfReader> pdfs, string name, Action<Page, int> deliver)
    {
        var inProgress = new Queue<Tuple<Task<Page>, int>>();
        Action next = () =>
        {
            var x = inProgress.Dequeue();
            deliver(x.Item1.Result, x.Item2);
        };
        for (int k = 0; k < pdfs.Count; k++)
        {
            var pdf = pdfs[k];
            string source = name + (k == 0 ? "" : "-" + (k + 1));
            for (int i = 0; i < pdf.Count && !stopRequested; i++)
            {
                int number = i;
                string destinationPath = Path.Combine(Folder, source + "_" + (number + 1).ToString("0000") + ".jpg");
                int dpi = pdf.Page(number, destinationPath);
                inProgress.Enqueue(Tuple.Create(Task.Run(() => NewPage(source, number, destinationPath, dpi)), pdf.Count));
                while (inProgress.Count > 0 && (inProgress.Count > 3 || inProgress.Peek().Item1.IsCompleted))
                    next();
            }
        }
        while (inProgress.Count > 0 && !stopRequested)
            next();
    }
}
