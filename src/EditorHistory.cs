// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Undo, redo and the continuous backup
using System;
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
    void Remember(string question = null)
    {
        done = null;
        // Steps during scanning belong to the scan, otherwise the later pages would be missing when taking it back
        if (IsScanning && question == null)
            Unsaved = true;
        else
            workspace.Remember(question);
    }

    // For changes to names and fields of many documents
    void RememberWithFields()
    {
        done = null;
        workspace.Remember(null, true);
    }

    public void Undo()
    {
        if (workspace.Elapsed.Count == 0 || IsScanning)
            return;
        string question = workspace.Elapsed.Peek().Question;
        if (question != null && !Ask(question, Lang.T("Take back")))
            return;
        done = null;
        string numberBlock = workspace.Elapsed.Peek().NumberBlock;
        workspace.Undo();
        Draw();
        if (numberBlock != null)
            ReturnNumbers(numberBlock);
        Report(Lang.T("Last step undone. “Redo” brings it back."));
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
        workspace.Redo();
        Draw();
        Report(Lang.T("Restored."));
    }
}
