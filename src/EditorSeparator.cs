// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Separator sheets in the stack: split there as soon as their text is read, and leave them out. The sheet itself: SeparatorSheet.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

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

    // The sheet the user already has: from now on it separates, here in its document at once
    public async Task UseAsSeparator(Page sheet)
    {
        if (IsScanning || busy)
            return;
        var pages = workspace.DocOf(sheet).Pages.ToArray();
        var codes = new string[pages.Length];
        string text = sheet.Content;
        // Also those of the others: the same sheet may be in there several times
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
                text = text ?? Suggestion.Read(sheet.Jpg);
            }
        );
        if (!done || workspace.DocOf(sheet) == null)
            return;
        string found = codes[Array.IndexOf(pages, sheet)];
        if (!SeparatorSheet.Is(text, found) && !NewSeparator(text, found))
            return;
        for (int i = 0; i < pages.Length; i++)
            pages[i].Codes = string.IsNullOrEmpty(codes[i]) ? null : codes[i];
        sheet.Content = text;
        Remember(Lang.T("Split at separator sheets"));
        sheetStep = null; // undo brings the sheets back, too
        var sheets = pages.Where(x => x.IsSeparator && workspace.DocOf(x) != null).ToArray();
        foreach (var s in sheets)
        {
            sheetsSeen.Remove(s);
            LeaveOutSheet(s);
        }
        sheetStep = workspace.Elapsed.Peek();
        int before = Docs.Count;
        SplitAtSheets();
        Unsaved = true;
        Draw();
        Report(
            Lang.N("{0} separator sheet left out", "{0} separator sheets left out", sheets.Length)
                + ", "
                + Lang.N("split {0} time", "split {0} times", Docs.Count - before)
        );
    }

    // Asks what to recognize it by. false = nothing was changed
    bool NewSeparator(string text, string codes)
    {
        string own = SeparatorSheet.Suggest(text, codes);
        if (own == null)
        {
            Notice(
                Lang.T(
                    "This page cannot be a separator sheet\n\nIt needs a barcode, a QR code or a few words, and without a code only little text. Otherwise letters would be taken for one, too."
                )
            );
            return false;
        }
        for (; ; )
        {
            own = Prompt(
                Lang.T("Recognize separator sheets by this?"),
                Lang.T(
                    "Every page with this text or code separates from now on and is left out. So choose something that is on no letter. You can change it under “Settings” → “Scanning”."
                ),
                own
            );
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
        SeparatorSheet.Own = SeparatorSheet.Own.Concat(new[] { own }).Distinct().ToArray();
        try
        {
            WriteConfig(Current());
        }
        catch (IOException) { } // again when closing
        catch (UnauthorizedAccessException) { }
        return true;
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
