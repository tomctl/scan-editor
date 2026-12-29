// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Separator sheets in the stack: split there as soon as their text is read, and leave them out. The sheet itself: SeparatorSheet.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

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

    // In the PDF program it can be printed as often as needed, or saved
    void OpenSeparatorSheet()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string file = Path.Combine(Folder, FileNames.FileName(Lang.T("Separator sheet"), "Separator") + ".pdf");
            try
            {
                SeparatorSheet.Write(file);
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
