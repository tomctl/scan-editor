// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Entry point. In the tests test/TestFiles.cs starts instead
#if !TEST
using System;
using System.IO;
using System.Reflection;
using System.Windows;

static class Program
{
    [STAThread]
    static void Main(string[] a)
    {
        var app = new Application();
        if (Editor.MakeTrialStart(a))
            return;
        Editor f = null;
        string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Scan-Editor");
        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
        {
            var error = e.ExceptionObject as Exception;
            if (f != null)
                f.RememberError(error);
            else
                CrashReport.Remember(Path.Combine(data, "einstellungen.txt"), error, "starting", AppVersion.Own.ToString());
        };
        app.DispatcherUnhandledException += (s, e) =>
        {
            e.Handled = true;
            try
            {
                ((Editor)app.MainWindow).ShowError(e.Exception);
            }
            catch (Exception)
            {
                MessageBox.Show(e.Exception.Message, "Scan-Editor", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        };
        // before anything else that could write to this folder
        string exe = Assembly.GetExecutingAssembly().Location;
        var updates = new Updater(Path.Combine(data, "update"), AppVersion.Own);
        if (!updates.Start(exe))
            return;
        string notBackedUp = BetaBackup.Make(data, AppVersion.Own);
        f = new Editor();
        app.SessionEnding += (s, e) => f.ShutDown();
        f.Continue();
        if (notBackedUp != null)
            f.NotBackedUp(notBackedUp);
        f.Start(a);
        app.Run(f);
        if (f.ToReset != Resettable.Nothing)
        {
            string reason = Reset.Make(f.ConfigFile, f.ToReset);
            if (reason != null)
                updates.KeepMessage(reason.Replace("\n\n", ". "));
        }
        if (f.UpdateRestarts || f.ToReset != Resettable.Nothing)
            updates.Restart(exe);
    }
}
#endif
