// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Reset the settings: every check mark on its own, everything, and the window for it
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class T
{
    string rd; // data folder of this test

    static readonly string[] ResetConfig =
    {
        "spalten=x",
        "ansicht=liste",
        "ordner=C:\\alt",
        "updates=tag",
        "haupt=senden",
        "drucker=HP",
        "vorschlagname={Art}",
        "vorschlagdatum=scan",
        "paperless=https://a.example.com",
        "verbindung=1",
        "neueres=bleibt",
    };

    // Everything that piles up over time
    void ResetFill()
    {
        if (Directory.Exists(rd))
            Directory.Delete(rd, true);
        foreach (
            var x in new[]
            {
                @"stand\alt",
                @"ausgang\protokoll",
                @"ausgang\verbindung-0123456789ab",
                "update",
                @"vor-beta\1.0.0-beta.1",
            }
        )
            Directory.CreateDirectory(rd + "\\" + x);
        File.WriteAllLines(rd + @"\einstellungen.txt", ResetConfig);
        File.WriteAllText(
            rd + @"\einstellungen.verbindungen.json",
            "[{\"Id\":\"1\",\"Name\":\"Zuhause\",\"Neues\":7,\"Vorbelegung\":{\"Typ\":\"x\"}}]"
        );
        File.WriteAllText(rd + @"\token.dat", "x");
        File.WriteAllText(rd + @"\token-0123456789ab.dat", "x");
        File.WriteAllText(rd + @"\stand\alt\stand.json", "{}");
        ResetItem(rd + @"\ausgang", "a", OutboxItem.Waiting, null);
        ResetItem(rd + @"\ausgang", "b", OutboxItem.Finished, null);
        ResetItem(rd + @"\ausgang\verbindung-0123456789ab", "c", OutboxItem.NeedsDecision, "0123456789ab");
        File.WriteAllText(rd + @"\ausgang\protokoll\protokoll-2026-01.csv", "x");
        File.WriteAllText(rd + @"\update\geladen.json", "{}");
        File.WriteAllText(rd + @"\vor-beta\1.0.0-beta.1\token.dat", "x");
        var g = new Remembered(Remembered.FileFor(rd + @"\einstellungen.txt"));
        g.ToFront(Remembered.Names, "{Art}");
        g.ToFront(Remembered.Folders, @"C:\alt");
        g.Take(41);
        g.Learn(
            new[]
            {
                new Remembered.Learned
                {
                    Verbindung = "a",
                    Art = "Gehaltsabrechnung",
                    Korrespondent = "Muster AG",
                },
            }
        );
    }

    static void ResetItem(string folder, string id, string workspace, string connection)
    {
        var s = new OutboxItem
        {
            Id = id,
            Stand = workspace,
            Titel = "Rechnung " + id,
            Tags = new string[0],
            Seiten = 1,
            Verbindung = connection,
        };
        File.WriteAllText(folder + "\\" + id + ".pdf", "x");
        File.WriteAllText(folder + "\\" + id + ".json", new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(s));
    }

    // All files except locks
    string[] ResetPresent()
    {
        return Directory.Exists(rd)
            ? Directory
                .GetFiles(rd, "*", SearchOption.AllDirectories)
                .Select(x => x.Substring(rd.Length + 1))
                .Where(x => !x.EndsWith(".sperre"))
                .OrderBy(x => x)
                .ToArray()
            : new string[0];
    }

    // What of it is missing afterwards?
    string ResetGone(Resettable what)
    {
        ResetFill();
        var before = ResetPresent();
        string reason = Reset.Make(rd + @"\einstellungen.txt", what);
        return reason ?? string.Join(" ", before.Except(ResetPresent()));
    }

    string[] ResetRows()
    {
        return File.ReadAllLines(rd + @"\einstellungen.txt");
    }

    static string Missing(string[] lines)
    {
        return string.Join(" ", ResetConfig.Except(lines).Select(x => x.Split('=')[0]));
    }

    Remembered ResetRemembered()
    {
        return new Remembered(Remembered.FileFor(rd + @"\einstellungen.txt"));
    }

    void ResetLogic()
    {
        string gone = ResetGone(Resettable.View);
        Ok("view: only the view", gone == "" && Missing(ResetRows()) == "spalten ansicht", gone + "|" + Missing(ResetRows()));

        gone = ResetGone(Resettable.Settings);
        Ok(
            "scanning, saving, updates: token, patterns and unknown values stay",
            gone == "" && Missing(ResetRows()) == "ordner updates haupt drucker",
            gone + "|" + Missing(ResetRows())
        );
        var g = ResetRemembered();
        Ok(
            "recent folders gone, counter and patterns stay",
            g.AllLearned().Length == 1
                && g.List(Remembered.Folders).Length == 0
                && g.List(Remembered.Names).Length == 1
                && g.State().Next == 42
        );

        gone = ResetGone(Resettable.Suggestions);
        g = ResetRemembered();
        Ok(
            "presets: as in a new installation again",
            gone == ""
                && Missing(ResetRows()) == "vorschlagname vorschlagdatum"
                && ResetRows().Contains("vorschlagname=" + Presets.RecommendedName)
                && ResetRows().Contains("vorschlagtitel=" + Presets.RecommendedTitle),
            gone + "|" + string.Join(" ", ResetRows())
        );
        string v = File.ReadAllText(rd + @"\einstellungen.verbindungen.json");
        Ok("rules gone, connection stays", !v.Contains("Vorbelegung") && v.Contains("Zuhause") && v.Contains("\"Neues\":7"), v);
        Ok(
            "remembered correspondents gone, counter at 1 again, folders stay",
            g.AllLearned().Length == 0 && g.State().Next == 1 && g.List(Remembered.Folders).Length == 1
        );

        ResetFill();
        File.WriteAllText(Remembered.FileFor(rd + @"\einstellungen.txt"), "kaputt");
        string corrupt = Reset.Make(rd + @"\einstellungen.txt", Resettable.Suggestions);
        Ok("unreadable counter: starts anew", corrupt == null && ResetRemembered().State().Next == 1, corrupt);

        gone = ResetGone(Resettable.Connections);
        Ok(
            "connections: token and waiting items gone, log stays",
            gone
                == @"ausgang\a.json ausgang\a.pdf ausgang\b.json ausgang\b.pdf ausgang\verbindung-0123456789ab\c.json ausgang\verbindung-0123456789ab\c.pdf einstellungen.verbindungen.json token.dat token-0123456789ab.dat"
                && Missing(ResetRows()) == "haupt paperless verbindung",
            gone + "|" + Missing(ResetRows())
        );

        gone = ResetGone(Resettable.Documents);
        Ok("documents: only them", gone == @"stand\alt\stand.json" && Missing(ResetRows()) == "", gone);

        gone = ResetGone(Resettable.Outbox);
        Ok(
            "outbox: with the log, connections stay",
            !Directory.Exists(rd + @"\ausgang") && File.Exists(rd + @"\token.dat") && Missing(ResetRows()) == "",
            gone
        );

        ResetGone(Resettable.Everything);
        Ok(
            "everything: nothing stays",
            ResetPresent().Length == 0 && !Directory.EnumerateFileSystemEntries(rd).Any(),
            string.Join(" ", ResetPresent())
        );

        ResetFill();
        File.WriteAllText(rd + @"\update\tausch.json", "{}");
        Reset.Make(rd + @"\einstellungen.txt", Resettable.Everything);
        Ok(
            "after an update: the previous version is still cleaned up",
            ResetPresent().SequenceEqual(new[] { @"update\tausch.json" })
        );

        ResetFill();
        using (new FileStream(rd + @"\stand\alt\offen", FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            string reason = Reset.Make(rd + @"\einstellungen.txt", Resettable.Everything);
            Ok("another window open: nothing happens", reason != null && File.Exists(rd + @"\token.dat"), reason);
        }

        ResetFill();
        using (new FileStream(rd + @"\ausgang\a.json", FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            string reason = Reset.Make(rd + @"\einstellungen.txt", Resettable.Connections);
            Ok(
                "an item cannot be deleted: reported, the connection stays, too",
                reason != null && File.Exists(rd + @"\token.dat") && Missing(ResetRows()) == "",
                reason
            );
        }
        Directory.Delete(rd, true);
        Ok("nothing there at all: no error", Reset.Make(rd + @"\einstellungen.txt", Resettable.Everything) == null);
    }

    T ResetEditor()
    {
        var x = new T
        {
            Left = -9000,
            ShowInTaskbar = false,
            ShowActivated = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            ConfigFile = rd + @"\einstellungen.txt",
        };
        x.Service.FilePath = rd + @"\token.dat"; // never the real one
        x.ReadConfig();
        x.Continue();
        x.Show();
        return x;
    }

    static CheckBox CheckMark(Window f, string name)
    {
        return Children<CheckBox>(f).First(x => name.Equals(x.Content));
    }

    static string Checked(Window f)
    {
        return string.Join("", Children<CheckBox>(f).Select(x => x.IsChecked == true ? "1" : "0"));
    }

    Window ResetShow(out Window settings)
    {
        settings = OpenSettings(SectionGeneral);
        Click(settings, "Zurücksetzen …");
        Preview.UpdateLayout();
        return Preview;
    }

    // Like Program.cs after closing
    string ResetAfterwards(T x)
    {
        return Reset.Make(x.ConfigFile, x.ToReset);
    }

    async Task ResetWindow(string o)
    {
        var x = ResetEditor();
        Window settingsWindow;
        var f = x.ResetShow(out settingsWindow);
        Photo(settingsWindow, o + @"\z1.png");
        Photo(f, o + @"\z2.png");
        Ok("nothing used yet: two check marks", Checked(f) == "1100000", Checked(f));
        Ok(
            "says that nothing is open",
            Shows(f, "Gerade ist nichts offen.") && Shows(f, "Gerade ist keine eingerichtet."),
            Visible(f)
        );
        CheckMark(f, "Alles löschen").IsChecked = true;
        Ok("„Alles löschen“ sets all", Checked(f) == "1111111", Checked(f));
        CheckMark(f, "Vorschläge").IsChecked = false;
        Ok("one off: no longer everything", Checked(f) == "1101110", Checked(f));
        CheckMark(f, "Vorschläge").IsChecked = true;
        Ok("all again", Checked(f) == "1111111", Checked(f));
        CheckMark(f, "Alles löschen").IsChecked = false;
        var started = Children<Button>(f).First(k => "Zurücksetzen und neu starten".Equals(k.Content));
        Ok("nothing chosen: button off", Checked(f) == "0000000" && !started.IsEnabled, Checked(f));
        Click(f, "Abbrechen");
        f.Close();
        settingsWindow.Close();
        Ok("canceled", x.ToReset == Resettable.Nothing);
        x.Close();

        // Full: one open document, one in the outbox
        ResetItem(rd + @"\ausgang", "a", OutboxItem.Waiting, null);
        x = ResetEditor();
        await x.OpenPdfs(new[] { o + @"\all.pdf" });
        await Until(() => x.Docs.Count > 0 && !x.IsScanning, 20);
        x.Unsaved = true;
        x.RememberedValues.Take(41);
        x.asList = true;
        f = x.ResetShow(out settingsWindow);
        Photo(f, o + @"\z3.png");
        Ok(
            "says exactly what would be gone",
            Shows(f, "1 Dokument ist noch offen, Seiten: 6.")
                && Shows(f, "1 Dokument wartet noch auf das Senden")
                && Shows(f, "steht auf 0042"),
            Visible(f)
        );
        CheckMark(f, "Paperless-Verbindungen und Token").IsChecked = true;
        Answer.Enqueue(false);
        Click(f, "Zurücksetzen und neu starten");
        Ok(
            "waiting items: question, if declined everything stays",
            Last.Contains("wartet noch auf das Senden")
                && !Last.Contains("offen,")
                && x.ToReset == Resettable.Nothing
                && f.IsVisible,
            Last
        );
        CheckMark(f, "Paperless-Verbindungen und Token").IsChecked = false;

        var y = ResetEditor(); // second window
        Click(f, "Zurücksetzen und neu starten");
        Ok("second window open: close it first", Last.StartsWith("Es ist noch ein Scan-Editor offen") && f.IsVisible, Last);
        y.Close();

        int ask = Answer.Count;
        Click(f, "Zurücksetzen und neu starten");
        Ok("nothing gets lost: without asking", Answer.Count == ask && !f.IsVisible && !settingsWindow.IsVisible);
        x.CloseToReset();
        string reason = ResetAfterwards(x);
        Ok("closed and reset", !x.IsVisible && reason == null && !ResetRows().Any(z => z.StartsWith("ansicht=")), reason);
        x = ResetEditor();
        Ok(
            "afterwards: page view, document and waiting item still there",
            !x.asList && x.Docs.Count == 1 && x.Outbox.All().Length == 1,
            x.asList + " " + x.Docs.Count + " " + x.Outbox.All().Length
        );

        // Everything
        f = x.ResetShow(out settingsWindow);
        CheckMark(f, "Alles löschen").IsChecked = true;
        Answer.Enqueue(true);
        Click(f, "Zurücksetzen und neu starten");
        Ok("the question names both", Last.Contains("wartet noch auf das Senden") && Last.Contains("Seiten: 6"), Last);
        x.CloseToReset();
        reason = ResetAfterwards(x);
        Ok("everything gone", reason == null && ResetPresent().Length == 0, reason + string.Join(" ", ResetPresent()));
        x = ResetEditor();
        Ok(
            "as on the first start",
            x.Docs.Count == 0
                && x.Outbox.All().Length == 0
                && x.namePattern == Presets.RecommendedName
                && x.RememberedValues.State().Next == 1,
            x.Docs.Count + " " + x.namePattern
        );
        x.Close();
    }

    async Task ResetTest(string o)
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        try
        {
            rd = o + @"\reset";
            ResetLogic();
            await ResetWindow(o);
        }
        catch (Exception e)
        {
            failures++;
            Console.WriteLine("ABORTED " + e);
        }
        Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        Unsaved = false;
        Close();
        Environment.Exit(0);
    }
}
