// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Separator sheets in the stack: split there as soon as their text is read, and leave them out. The sheet itself: SeparatorSheet.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

public partial class Editor
{
    readonly HashSet<Page> sheetsSeen = new HashSet<Page>(); // only once each: what the user changes afterwards stays
    readonly List<Page> sheetsOpen = new List<Page>(); // the page after it is not there yet
    readonly List<Doc> splitBySheet = new List<Doc>(); // while scanning, becomes one step for undo at the end
    Workspace.Step sheetStep;

    // Called for every page whose text has just been read, no matter in which order
    void PageRead(Page s)
    {
        if (LeaveOutSheet(s))
            SplitAtSheets();
        Compare(s);
    }

    bool LeaveOutSheet(Page s)
    {
        if (!s.IsSeparator || workspace.DocOf(s) == null || !sheetsSeen.Add(s) || !workspace.LeaveOutSheet(s))
            return false;
        if (sheetStep != null && workspace.Elapsed.Contains(sheetStep))
            Workspace.LeaveOutIn(sheetStep, s);
        sheetsOpen.Add(s);
        return true;
    }

    // A page has arrived from the scanner or a PDF
    void SplitAtSheets()
    {
        foreach (var sheet in sheetsOpen.ToArray())
        {
            Doc fresh;
            if (workspace.SplitAfterSheet(sheet, RememberSheets, out fresh))
                sheetsOpen.Remove(sheet);
            if (fresh != null && IsScanning)
                splitBySheet.Add(fresh);
        }
    }

    // Often the last pages are only read when the scan is over. All these splits are one step, too
    void RememberSheets()
    {
        if (IsScanning || workspace.Elapsed.Count > 0 && workspace.Elapsed.Peek() == sheetStep)
            return;
        if (workspace.TakenBack.Count > 0)
            return; // "Wiederherstellen" would be gone, although the user did nothing
        Remember(Lang.T("Split at separator sheets"));
        sheetStep = workspace.Elapsed.Peek();
    }

    // After scanning: "Rückgängig" first takes back only the splitting, then the scan
    void SheetsBecomeStep()
    {
        var fresh = splitBySheet.Where(Docs.Contains).ToArray();
        splitBySheet.Clear();
        if (fresh.Length == 0)
            return;
        Remember(Lang.T("Split at separator sheets"));
        sheetStep = workspace.Elapsed.Peek();
        Workspace.JoinIn(sheetStep, fresh);
    }

    // Pages that were read while their scan was taken back
    void SheetsAfterRedo()
    {
        foreach (var s in workspace.Pages.Where(x => x.IsSeparator).ToArray())
            LeaveOutSheet(s);
        SplitAtSheets();
    }

    // Whoever uses separator sheets relies on them: do not file before every page has been read
    bool SheetsMissing()
    {
        if (!workspace.Pages.Any(x => x.IsSeparator) || !images.Pending(workspace.Pages) && !texts.Pending(workspace.Pages))
            return false;
        Report(Lang.T("Separator sheets are still being looked for, try again in a moment"), true);
        return true;
    }

    // Sheets the user already has. One: also every equal one in its document, on request from now on always. Several: just these
    public async Task UseAsSeparator(Page[] chosen)
    {
        if (IsScanning || busy || chosen.Length == 0)
            return;
        if (chosen.Length > 1)
        {
            foreach (var s in chosen)
                s.SeparatorOnce = true;
            SeparateAt(chosen);
            return;
        }
        var sheet = chosen[0];
        var pages = workspace.DocOf(sheet).Pages.ToArray();
        string text = sheet.Content;
        var codes = await CodesOf(pages, () => text = text ?? Suggestion.Read(sheet.Jpg));
        if (codes == null || workspace.DocOf(sheet) == null)
            return;
        sheet.Content = text;
        string found = codes[sheet];
        string own = null;
        if (!SeparatorSheet.Is(text, found) && SeparatorSheet.Suggest(text, found) != null)
        {
            bool always;
            if (!NewSeparator(text, found, out own, out always))
                return;
            if (always)
                own = null;
        }
        // Without text and code, for example only a picture, there is nothing to find equal ones by
        foreach (var x in codes)
            if (x.Key == sheet || own != null && SeparatorSheet.Fits(own, x.Key.Content, x.Value))
                x.Key.SeparatorOnce = true;
        SeparateAt(pages.Where(x => x.IsSeparator).ToArray());
    }

    // New ones from the settings also apply to what is already open. Whoever typed something wrong notices it here
    protected async Task SeparateOpen(string[] added)
    {
        var pages = Docs.Where(d => !d.IsSent && d.OnTheWay == null).SelectMany(d => d.Pages).ToArray();
        if (IsScanning || busy || pages.Length == 0 || await CodesOf(pages, () => { }) == null)
            return;
        var fresh = pages
            .Where(x =>
                workspace.DocOf(x) != null
                && added.Any(own => SeparatorSheet.Fits(own, x.Content, x.Codes))
                && !(x.Omitted && sheetsSeen.Contains(x))
            )
            .ToArray();
        if (fresh.Length > 0)
            SeparateAt(fresh);
        else if (!texts.Pending(pages))
            Report(Lang.T("None of the new separators was found on the open pages."), true);
    }

    // What the barcodes of these pages contain. null = did not work
    async Task<Dictionary<Page, string>> CodesOf(Page[] pages, Action also)
    {
        var codes = new string[pages.Length];
        bool done = await Work(
            Lang.T("Looking for text and codes …"),
            () =>
            {
                images.Wait();
                Parallel.For(
                    0,
                    pages.Length,
                    new ParallelOptions { MaxDegreeOfParallelism = 3 },
                    i =>
                    {
                        try
                        {
                            codes[i] = string.Join("\n", Barcode.Read(pages[i].Jpg));
                        }
                        catch (Exception) { } // then it has none
                    }
                );
                also();
            }
        );
        if (!done)
            return null;
        for (int i = 0; i < pages.Length; i++)
            pages[i].Codes = string.IsNullOrEmpty(codes[i]) ? null : codes[i];
        return pages.ToDictionary(x => x, x => x.Codes);
    }

    // Leave these out and split after them, as one step
    void SeparateAt(Page[] sheets)
    {
        Remember(Lang.T("Split at separator sheets"));
        sheetStep = null; // undo brings the sheets back, too
        int count = 0;
        foreach (var s in sheets)
        {
            sheetsSeen.Remove(s);
            if (LeaveOutSheet(s))
                count++;
        }
        sheetStep = workspace.Elapsed.Peek();
        int before = Docs.Count;
        SplitAtSheets();
        selected.ExceptWith(sheets);
        Unsaved = true;
        Draw();
        Report(
            Lang.N("{0} separator sheet left out", "{0} separator sheets left out", count)
                + ", "
                + Lang.N("split {0} time", "split {0} times", Docs.Count - before)
        );
    }

    // Asks what to recognize it by, and for how long. false = cancelled
    bool NewSeparator(string text, string codes, out string own, out bool always)
    {
        own = SeparatorSheet.Suggest(text, codes);
        for (; ; )
        {
            own = AskSeparator(own, out always);
            if (own == null)
                return false;
            own = own.Trim();
            if (SeparatorSheet.Fits(own, text, codes))
                break;
            Notice(
                Lang.T(
                    "This was not found on the page\n\nPlease enter at least 4 characters exactly as they are on it, or the whole content of the code."
                )
            );
        }
        if (!always)
            return true;
        SeparatorSheet.Own = SeparatorSheet.Own.Concat(new[] { own }).Distinct().ToArray();
        try
        {
            WriteConfig(Current());
        }
        catch (IOException) { } // again when closing
        catch (UnauthorizedAccessException) { }
        return true;
    }

    // null = cancelled
    protected virtual string AskSeparator(string value, out bool always)
    {
        StackPanel content;
        WrapPanel buttons;
        var window = SeparatorWindow(value, out content, out buttons);
        bool ok = window.ShowDialog() == true;
        always = "always".Equals(window.Tag);
        return ok ? content.Children.OfType<TextBox>().Single().Text : null;
    }

    protected Window SeparatorWindow(string value, out StackPanel content, out WrapPanel buttons)
    {
        var window = Window("Scan-Editor", out content, out buttons);
        window.Width = 520;
        Heading(
            content,
            Lang.T("Use as separator sheet"),
            Lang.T(
                "The editor recognizes the sheet by this text or by the content of its code. Every page with it separates and is left out, so choose something that is on no letter.\n\n“Only this time” applies to this document, “Always” also to everything you scan or open later. You can change that under “Settings” → “Scanning”."
            )
        );
        var field = new TextBox
        {
            Text = value,
            Padding = new Thickness(5),
            Margin = new Thickness(0, 10, 0, 0),
        };
        content.Children.Insert(2, field);
        AsMainButton(AddButton(buttons, Lang.T("Only this time"), null, () => window.DialogResult = true));
        AddButton(
            buttons,
            Lang.T("Always"),
            null,
            () =>
            {
                window.Tag = "always";
                window.DialogResult = true;
            }
        );
        AddButton(buttons, Lang.T("Cancel"), null, () => { }).IsCancel = true;
        window.Loaded += (s, e) =>
        {
            field.Focus();
            field.SelectAll();
        };
        return window;
    }

    // In the PDF program it can be printed as often as needed, or saved
    void OpenSeparatorSheet(string[] own)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string file = Path.Combine(Folder, FileNames.FileName(Lang.T("Separator sheet"), "Separator") + ".pdf");
            try
            {
                SeparatorSheet.Write(file, own);
            }
            catch (IOException)
            {
                if (!File.Exists(file)) // otherwise still open from last time
                    throw;
            }
            OpenFile(file);
        }
        catch (Exception e)
        {
            Notice(Lang.T("The separator sheet cannot be opened: {0}", e.GetBaseException().Message));
        }
    }
}
