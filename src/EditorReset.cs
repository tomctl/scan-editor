// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Settings → Allgemein → "Zurücksetzen …": choose what should go. Reset.cs does it once the window is closed
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

public partial class Editor
{
    // Chosen and confirmed: the window closes, then Program.cs resets and restarts
    public Resettable ToReset { get; private set; }

    void ResetBox(SettingsSection b, Window settings)
    {
        var box = Box(b.Page, Lang.T("Reset"));
        var line = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        box.Children.Add(line);
        var button = AddButton(line, Lang.T("Reset …"), null, () => Show(ResetDialog(settings)));
        button.Padding = new Thickness(10, 4, 10, 4);
        button.Margin = new Thickness(0);
        line.Children.Add(
            new TextBlock
            {
                Text = Lang.T("Put single parts or everything back to the start. You choose what first."),
                FontSize = 12,
                Foreground = Hue("#5B6472"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0),
            }
        );
    }

    // What would be affected right now
    class Affected
    {
        public int Waiting; // in the outbox, not arrived yet
        public int Documents;
        public int Pages;
        public bool HistoryOnly; // nothing in the window, but "Rückgängig" or "Wiederherstellen" would still bring something back
        public int Earlier; // states of other windows left behind

        public bool DocumentsGone
        {
            get { return Documents > 0 || HistoryOnly || Earlier > 0; }
        }
    }

    Affected WhatIsAffected()
    {
        var pending = Docs.Where(d => !d.IsSent).ToArray();
        var b = new Affected
        {
            Waiting = Outbox.All().Count(x => x.Offen || x.BrauchtHilfe),
            Documents = workspace.Pending ? pending.Length : 0,
            Pages = pending.Sum(d => d.Pages.Count),
            HistoryOnly = workspace.Pending && pending.Length == 0,
        };
        string states = Path.Combine(DataFolder, "stand");
        if (Directory.Exists(states))
            b.Earlier = Directory
                .GetDirectories(states)
                .Count(x => Path.GetFileName(x) != Path.GetFileName(Folder) && File.Exists(Path.Combine(x, "stand.json")));
        return b;
    }

    static string WaitingText(int n)
    {
        return n == 1
            ? Lang.T("1 document is still waiting to be sent, it will not be sent then.")
            : Lang.T("{0} documents are still waiting to be sent, they will not be sent then.", n);
    }

    static string DocumentsText(Affected b)
    {
        var sentences = new List<string>();
        if (b.Documents == 1)
            sentences.Add(Lang.T("1 document is still open, pages: {0}.", b.Pages));
        else if (b.Documents > 1)
            sentences.Add(Lang.T("{0} documents are still open, pages: {1}.", b.Documents, b.Pages));
        if (b.HistoryOnly)
            sentences.Add(Lang.T("“Undo” and “Redo” can still bring back pages here, but not afterwards."));
        if (b.Earlier > 0)
            sentences.Add(Lang.T("Unfinished from earlier windows: {0}.", b.Earlier));
        return sentences.Count == 0 ? Lang.T("Nothing is open right now.") : string.Join(" ", sentences);
    }

    string CounterText()
    {
        try
        {
            var z = RememberedValues.State();
            if (z.Next > 1)
                return Lang.T(
                    "Patterns, date, fixed values, rules and remembered correspondents. The counter is at {0} and starts again at 1.",
                    z
                );
        }
        catch (Exception) { } // unreadable: then it starts anew anyway
        return Lang.T("Patterns, date, fixed values, rules, remembered correspondents and the counter.");
    }

    public Window ResetDialog(Window settings)
    {
        StackPanel content;
        WrapPanel buttons;
        var window = Window(Lang.T("Reset"), out content, out buttons);
        window.Owner = settings;
        window.Width = 600;
        var b = WhatIsAffected();
        var check = new Dictionary<Resettable, CheckBox>();
        CheckBox everything = null;
        Button ok = null;
        bool sets = false;
        Func<Resettable> selected = () =>
            check.Where(x => x.Value.IsChecked == true).Aggregate(Resettable.Nothing, (sum, x) => sum | x.Key);
        Action show = () =>
        {
            if (sets)
                return;
            sets = true;
            everything.IsChecked = selected() == Resettable.Everything;
            ok.IsEnabled = selected() != Resettable.Nothing;
            sets = false;
        };
        var page = new StackPanel { Margin = new Thickness(0, 14, 8, 0) };
        Func<string, string, bool, CheckBox> line = (name, text, warn) =>
        {
            var c = new CheckBox { Content = name, FontWeight = FontWeights.SemiBold };
            AutomationProperties.SetHelpText(c, text);
            page.Children.Add(c);
            page.Children.Add(
                new TextBlock
                {
                    Text = text,
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 12,
                    Foreground = Hue(warn ? "#C4651B" : "#5B6472"),
                    Margin = new Thickness(20, 1, 0, 9),
                }
            );
            return c;
        };
        Action<Resettable, string, string, bool, bool> toAdd = (what, name, text, on, warn) =>
        {
            var c = line(name, text, warn);
            c.IsChecked = on;
            c.Checked += (s, e) => show();
            c.Unchecked += (s, e) => show();
            check[what] = c;
        };
        toAdd(Resettable.View, Lang.T("View"), Lang.T("Columns, preview, image size and filter."), true, false);
        toAdd(
            Resettable.Settings,
            Lang.T("Scanning, saving and updates"),
            Lang.T("Including the chosen scanner and the recently used save folders."),
            true,
            false
        );
        toAdd(Resettable.Suggestions, Lang.T("Suggestions"), CounterText(), false, false);
        string connected = NoneYet
            ? Lang.T("None is set up right now.")
            : Lang.T(
                "{0}. Including their fixed values and rules.",
                string.Join(", ", Connections.All.Select(x => Shortened(x.DisplayName, 40)))
            );
        toAdd(
            Resettable.Connections,
            Lang.T("Paperless connections and tokens"),
            connected + (b.Waiting > 0 ? " " + WaitingText(b.Waiting) : ""),
            false,
            b.Waiting > 0
        );
        toAdd(Resettable.Documents, Lang.T("Open documents and pages"), DocumentsText(b), false, b.DocumentsGone);
        toAdd(
            Resettable.Outbox,
            Lang.T("Outbox and log"),
            b.Waiting > 0 ? WaitingText(b.Waiting) : Lang.T("Nothing is waiting. The log says what was sent when."),
            false,
            b.Waiting > 0
        );
        page.Children.Add(new Separator { Margin = new Thickness(0, 2, 0, 11) });
        everything = line(
            Lang.T("Delete everything"),
            Lang.T(
                "Afterwards the program is as on its first start. Backups from before betas and downloaded updates are gone, too."
            ),
            false
        );
        RoutedEventHandler setAll = (s, e) =>
        {
            if (sets)
                return;
            sets = true;
            foreach (var c in check.Values)
                c.IsChecked = everything.IsChecked;
            sets = false;
            show();
        };
        everything.Checked += setAll;
        everything.Unchecked += setAll;

        content.Children.Insert(0, page);
        Heading(
            content,
            Lang.T("What should be reset?"),
            Lang.T("The program restarts afterwards. Saved PDFs and everything in Paperless stay.")
        );
        ok = AddButton(
            buttons,
            Lang.T("Reset and restart"),
            null,
            () =>
            {
                if (!PrepareReset(selected()))
                    return;
                window.Close();
                settings.Close();
            }
        );
        AsMainButton(ok);
        ok.IsDefault = false; // not by accident with Enter
        AddButton(buttons, Lang.T("Cancel"), null, window.Close).IsCancel = true;
        content.Children.Remove(buttons);
        ButtonsBelow(window, content, buttons);
        show();
        return window;
    }

    // false = everything stays as it is
    public bool PrepareReset(Resettable what)
    {
        if (IsScanning || busy || updateDownloading || updateSearching || Docs.Any(d => d.OnTheWay != null))
        {
            Notice(Lang.T("Something is still running\n\nPlease wait a moment, then try again."));
            return false;
        }
        if (Updater.OtherOpen(Path.Combine(DataFolder, "stand"), Folder))
        {
            Notice(Reset.OtherOpen);
            return false;
        }
        var b = WhatIsAffected(); // something may have arrived in the meantime
        var gone = new List<string>();
        if (b.Waiting > 0 && (what & (Resettable.Outbox | Resettable.Connections)) != 0)
            gone.Add(WaitingText(b.Waiting));
        bool documents = (what & Resettable.Documents) != 0;
        if (b.DocumentsGone && documents)
            gone.Add(DocumentsText(b));
        if (
            gone.Count > 0
            && !Ask(Lang.T("This cannot be undone\n\n{0}", string.Join("\n", gone)), Lang.T("Delete anyway"), Lang.T("Cancel"))
        )
            return false;
        if (!documents && !Backup())
        {
            Notice(Lang.T("Nothing was reset\n\nYour open pages cannot be saved temporarily right now. Is the disk full?"));
            return false;
        }
        ToReset = what;
        return true;
    }

    protected void CloseToReset()
    {
        // What is not sent because of this counts as not sent again in the open documents and in the history
        if ((ToReset & (Resettable.Outbox | Resettable.Connections)) != 0)
            foreach (var id in Outbox.Connections)
                workspace.NotSent(Outbox.RemoveIt(id));
        Close();
        if (IsVisible)
            ToReset = Resettable.Nothing;
    }
}
