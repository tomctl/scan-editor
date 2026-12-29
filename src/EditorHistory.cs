// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Undo, redo and the continuous backup
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Threading;

public partial class Editor
{
    readonly DispatcherTimer backupTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
    bool keep;
    bool backupError;

    bool Backup()
    {
        return stateStore.Write(workspace.Pending ? workspace.Accept(runNumber) : null);
    }

    // On start: bring back a state left behind
    public void Continue()
    {
        FetchState();
        StartOutbox();
        ResolveOnTheWay();
        StartUpdates();
        ShowReportButton();
    }

    void FetchState()
    {
        SavedState saved;
        try
        {
            saved = stateStore.Begin(Path.Combine(Path.GetDirectoryName(ConfigFile), "stand"));
        }
        catch (Exception e)
        {
            stateStore.Folder = Path.Combine(Path.GetTempPath(), "scan-editor-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Folder);
            Report(Lang.T("Saving temporarily does not work: {0}", e.Message), true);
            return;
        }
        backupTimer.Start();
        if (saved == null)
            return;
        runNumber = saved.Lauf + 1000; // do not give out file names twice
        int missing = workspace.BringBack(saved, Folder, PageImage.Small);
        stackFront = Fronts.ToList();
        foreach (var x in workspace.AllPages().Where(x => !x.Omitted && x.Content == null))
            Prepare(x, Straight, SetUpright); // was not finished yet when closing
        Draw();
        if (Docs.Count > 0)
            Report(
                Lang.T("Continuing where you left off.")
                    + (missing > 0 ? " " + Lang.N("{0} page is missing.", "{0} pages are missing.", missing) : ""),
                missing > 0
            );
        else if (workspace.TakenBack.Count > 0)
            Report(Lang.T("Undone pages are still there: “Redo” brings them back."));
    }

    // Call before every change, so "Rückgängig" can take it back
    // what: short, for the tooltip of "Rückgängig"
    void Remember(string what, string question = null)
    {
        done = null;
        // Steps during scanning belong to the scan, otherwise the later pages would be missing when taking it back
        if (IsScanning && question == null)
            Unsaved = true;
        else
        {
            workspace.Remember(question);
            workspace.Elapsed.Peek().What = what;
        }
    }

    // Before images are changed: every page gets a place for its current files, filled in once its turn comes
    Dictionary<Page, Workspace.PageFiles> RememberFiles(IEnumerable<Page> pages, string what)
    {
        var files = pages.Distinct().ToDictionary(x => x, x => new Workspace.PageFiles());
        Remember(what);
        if (!IsScanning)
            workspace.Elapsed.Peek().Files = files;
        return files;
    }

    // Did not change anything after all: then there is nothing to undo either
    void ForgetFiles(Dictionary<Page, Workspace.PageFiles> files)
    {
        if (workspace.Elapsed.Count > 0 && workspace.Elapsed.Peek().Files == files)
            workspace.Elapsed.Pop();
    }

    // In the same queue as rotating, so the order is right even if that has not finished yet
    void SwapFiles(Dictionary<Page, Workspace.PageFiles> files)
    {
        if (files == null)
            return;
        foreach (var d in Docs.Where(x => x.Pages.Any(files.ContainsKey)))
        {
            d.Sent = null;
            Unsaved = true;
        }
        foreach (var x in files)
        {
            var s = x.Key;
            var kept = x.Value;
            images.Add(
                s,
                () =>
                {
                    try
                    {
                        if (!kept.Swap(s))
                            return;
                        var b = PageImage.Small(s.Jpg);
                        InWindow(() =>
                        {
                            s.Image = b;
                            DrawSoon();
                            ReadText(s);
                        });
                    }
                    catch (Exception e)
                    {
                        InWindow(() => Report(Lang.T("The page could not be rotated: {0}", e.GetBaseException().Message), true));
                    }
                }
            );
        }
    }

    // For changes to names and fields of many documents
    void RememberWithFields(string what)
    {
        done = null;
        if (IsScanning) // belongs to the scan, see Remember
        {
            Unsaved = true;
            return;
        }
        workspace.Remember(null, true);
        workspace.Elapsed.Peek().What = what;
    }

    // null = nothing there, or a step saved by an older version
    static string StepName(Stack<Workspace.Step> steps)
    {
        return steps.Count == 0 ? null : steps.Peek().What;
    }

    public void Undo()
    {
        if (workspace.Elapsed.Count == 0 || IsScanning)
            return;
        later = null;
        string question = workspace.Elapsed.Peek().Question;
        if (question != null && !Ask(question, Lang.T("Take back")))
            return;
        done = null;
        string numberBlock = workspace.Elapsed.Peek().NumberBlock;
        string what = StepName(workspace.Elapsed);
        var files = workspace.Elapsed.Peek().Files;
        workspace.Undo();
        SwapFiles(files);
        Draw();
        if (numberBlock != null)
            ReturnNumbers(numberBlock);
        Report(
            what == null
                ? Lang.T("Last step undone. “Redo” brings it back.")
                : Lang.T("Undone: {0}. “Redo” brings it back.", what)
        );
    }

    // Counterpart: brings back what "Rückgängig" removed
    public void Redo()
    {
        if (workspace.TakenBack.Count == 0 || IsScanning || busy)
            return;
        string numberBlock = workspace.TakenBack.Peek().NumberBlock;
        if (numberBlock != null && !RetakeNumbers(numberBlock))
            return;
        done = null;
        string what = StepName(workspace.TakenBack);
        var files = workspace.TakenBack.Peek().Files;
        workspace.Redo();
        SwapFiles(files);
        SheetsAfterRedo();
        Draw();
        Report(what == null ? Lang.T("Restored.") : Lang.T("Restored: {0}.", what));
    }
}
