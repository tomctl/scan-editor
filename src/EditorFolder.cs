// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Where "Speichern" saves to: arrow at the button, missing folder. Plus the remembered values that all open windows share
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;

public partial class Editor
{
    Remembered remembered;
    string rememberedFor;

    protected Remembered RememberedValues
    {
        get
        {
            if (remembered == null || rememberedFor != ConfigFile)
            {
                rememberedFor = ConfigFile;
                remembered = new Remembered(Remembered.FileFor(ConfigFile));
            }
            return remembered;
        }
    }

    // null = canceled
    public virtual string ChooseFolder(string question, string current)
    {
        using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = question, SelectedPath = current })
            return d.ShowDialog() == System.Windows.Forms.DialogResult.OK ? d.SelectedPath : null;
    }

    // The previous one goes into the list, to find the way back easily
    void SetFolder(string fresh)
    {
        if (fresh == TargetFolder)
            return;
        RememberedValues.ToFront(Remembered.Folders, fresh, TargetFolder);
        TargetFolder = fresh;
    }

    // Applies at once and also on the next start
    protected void ChangeFolder(string fresh)
    {
        SetFolder(fresh);
        ShowStep();
        if (savesSingle)
            Draw(); // is in the tooltip of every document
        Report(Lang.T("Now saving to {0}", TargetFolder));
        try
        {
            WriteConfig(Current());
        }
        catch (IOException) { } // again when closing
        catch (UnauthorizedAccessException) { }
    }

    void FolderMenu()
    {
        var menu = Menu(saveGroup);
        foreach (
            var x in new[] { TargetFolder }
                .Concat(RememberedValues.List(Remembered.Folders))
                .Distinct(StringComparer.OrdinalIgnoreCase)
        )
        {
            string folder = x;
            var menuItem = MenuEntry(menu, folder.Replace("_", "__"), () => ChangeFolder(folder));
            menuItem.IsChecked = folder == TargetFolder;
        }
        menu.Items.Add(new Separator());
        MenuEntry(
            menu,
            Lang.T("Another folder …"),
            () =>
            {
                string fresh = ChooseFolder(Lang.T("Where should the PDFs be saved?"), TargetFolder);
                if (fresh != null)
                    ChangeFolder(fresh);
            }
        );
        menu.IsOpen = true;
    }

    // For example a USB stick or network drive. false = canceled
    bool ReplaceFolder()
    {
        string old = TargetFolder;
        string fresh = ChooseFolder(Lang.T("Folder not found: {0}\nWhere to instead?", old), "");
        if (fresh != null)
            ChangeFolder(fresh);
        else
            Report(Lang.T("Not saved. Folder not found: {0}", old), true);
        return fresh != null;
    }

    // Before saving. Look in the background: a missing network drive only answers after seconds
    async Task<bool> FolderExists(bool quiet)
    {
        for (bool present = false; ; )
        {
            string folder = TargetFolder;
            if (!await Work(Lang.T("Saving …"), () => present = Directory.Exists(folder), quiet))
                return false;
            if (present)
                return true;
            if (!ReplaceFolder())
                return false;
        }
    }
}
