// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Files saved by versions before 1.0.0 (test/data) stay readable, and what we write keeps their names.
// The files were written by those versions. Never change them to make this test pass
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

partial class T
{
    void SavedDataTest(string o)
    {
        try
        {
            string old = o + @"\test\data\before-1.0.0\";
            string beta = o + @"\test\data\beta\";
            Kept<SavedState>(old + "Gesichert.json");
            Kept<OutboxItem>(old + "Sendung.json");
            Same<SavedState>(beta + "Gesichert.json");
            Same<OutboxItem>(beta + "Sendung.json");
            Same<UpdateInfo>(beta + "Fund.json");
            Same<Updater.DownloadedUpdate>(beta + "Aktualisierung.Geladen.json");
            Same<Updater.Swap>(beta + "Aktualisierung.Tausch.json");
            Same<Defaults>(beta + "Vorgaben.json");
            Same<Presets>(beta + "Vorbelegung.json");
            Same<Remembered.NumberBlock>(beta + "Gemerkt.Vergabe.json");
            ConnectionsFile(o, beta);
            CounterFile(o, beta);
            SettingsFile(o, old);
        }
        catch (Exception e)
        {
            failures++;
            Console.WriteLine("ABORTED " + e);
        }
        Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        Unsaved = false;
        Close();
    }

    static string Again<X>(string text)
    {
        var js = new JavaScriptSerializer();
        return js.Serialize(js.Deserialize<X>(text));
    }

    // A field added since then may be there as long as it is empty
    static void Same<X>(string file)
    {
        var js = new JavaScriptSerializer();
        string text = File.ReadAllText(file);
        object old = js.DeserializeObject(text);
        object now = js.DeserializeObject(Again<X>(text));
        string lost = Lost(old, now, "") ?? Lost(now, old, Added);
        Ok(typeof(X).Name + " of the beta reads and writes the same", lost == null, lost);
    }

    // Newer versions may write more, but nothing of the old file may be lost
    static void Kept<X>(string file)
    {
        var js = new JavaScriptSerializer();
        string text = File.ReadAllText(file);
        string lost = Lost(js.DeserializeObject(text), js.DeserializeObject(Again<X>(text)), "");
        Ok(typeof(X).Name + " from before 1.0.0 is read completely", lost == null, lost);
    }

    const string Added = "new: ";

    static string Lost(object old, object now, string path)
    {
        var d = old as Dictionary<string, object>;
        if (d != null)
        {
            var other = now as Dictionary<string, object>;
            return other == null
                ? path
                : d.Where(x => x.Value != null || other.ContainsKey(x.Key) || !path.StartsWith(Added))
                    .Select(x => other.ContainsKey(x.Key) ? Lost(x.Value, other[x.Key], path + "/" + x.Key) : path + "/" + x.Key)
                    .FirstOrDefault(x => x != null);
        }
        var list = old as object[];
        if (list != null)
        {
            var other = now as object[];
            return other == null || other.Length != list.Length
                ? path
                : list.Select((x, i) => Lost(x, other[i], path + "/" + i)).FirstOrDefault(x => x != null);
        }
        return Equals(old, now) ? null : path;
    }

    static void ConnectionsFile(string o, string beta)
    {
        var all = new Connections();
        all.All[0].Service.FilePath = o + @"\saved\token.dat";
        all.Read(beta + "verbindungen.json", "https://a.example.com", "0123456789ab");
        var one = all.All[0];
        Ok(
            "connections of the beta",
            all.All.Length == 2
                && all.Active.Service.Url == "https://b.example.com"
                && one.Name == "Home"
                && one.TokenFor == "https://a.example.com"
                && one.Service.Certificate == "AB"
                && one.Defaults.KorrespondentArt == Defaults.Fixed
                && one.Defaults.Korrespondent == "Bank"
                && one.Defaults.TypArt == Defaults.Empty
                && one.Defaults.TagsImmer.Single() == "Bank"
                && one.Defaults.Eigene.Single().Art == "Stromrechnung"
                && one.Rest.Keys.Single() == "Neueres"
        );
    }

    static void CounterFile(string o, string beta)
    {
        string file = o + @"\saved\gemerkt.json";
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.Copy(beta + "gemerkt.json", file, true);
        var g = new Remembered(file);
        Ok(
            "patterns, folders and counter of the beta",
            g.List(Remembered.Names).Single() == "{Datum} {Titel}"
                && g.List(Remembered.Title).Single() == "{Art}"
                && g.List(Remembered.Folders).Single() == @"C:\Scans"
                && g.State().ToString() == "00042"
        );
        Ok("numbers given out by the beta can be returned", g.GiveBack("a") && g.State().Next == 40);
    }

    static void SettingsFile(string o, string old)
    {
        string file = o + @"\saved\einstellungen.txt";
        File.Copy(old + "einstellungen.txt", file, true);
        var before = File.ReadAllLines(file);
        var w = new T
        {
            Left = -9000,
            ShowInTaskbar = false,
            ShowActivated = false,
            ConfigFile = file,
            OutboxFolder = o + @"\saved\ausgang",
        };
        w.ReadConfig();
        w.Continue();
        w.Show();
        Ok(
            "settings from before 1.0.0",
            w.TargetFolder == @"C:\Users\Erika\Scans"
                && w.Service.Url == "https://paperless.example.com:8081"
                && w.Choice == "192.0.2.7"
                && !w.OpenFolderAfter
                && w.Copy
                && w.DpiIndex == 2
                && w.ColorIndex == 1
                && !w.Straight
                && !w.SetUpright
                && w.SavingIsMain
        );
        w.WriteConfig(w.Current());
        // The view is only read while the window is built, before the test can name its own file
        var view = new[] { "bildgroesse", "weggelassene", "ansicht" };
        var now = File.ReadAllLines(file);
        var lost = before.Except(now).Where(x => !view.Contains(x.Split('=')[0])).ToArray();
        Ok("a version before 1.0.0 finds the view settings", view.All(x => now.Any(y => y.StartsWith(x + "="))));
        Ok("a version before 1.0.0 finds its settings again", lost.Length == 0, string.Join(" | ", lost));
        w.Unsaved = false;
        w.Close();
    }
}
