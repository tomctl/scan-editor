// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Reset the settings, or only parts of them. Only runs when the window is closed: this way nobody writes something old back
// afterwards, and the next start reads everything anew. Usable without a window
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;

[Flags]
public enum Resettable
{
    Nothing = 0,
    View = 1,
    Settings = 2,
    Suggestions = 4,
    Connections = 8, // with their fixed values and rules and everything still waiting for them
    Documents = 16,
    Outbox = 32,
    Everything = 63,
}

public static class Reset
{
    static readonly string[] View =
    {
        "spalten",
        "vorschau",
        "vorschaubreite",
        "bildgroesse",
        "weggelassene",
        "ansicht",
        "einstellungsbereich",
    };
    static readonly string[] Settings =
    {
        "ordner",
        "ordnerauf",
        "kopie",
        "pdfeigenschaften",
        "pdftitel",
        "pdfautor",
        "pdfthema",
        "pdfstichwoerter",
        "pdfdatum",
        "pdfprogramm",
        "haupt",
        "drucker",
        "dpi",
        "farbe",
        "gerade",
        "richten",
        "beideseiten",
        "trennzeichen",
        "scannerkann",
        "scannerzuletzt",
        "glasbekannt",
        "fehlerberichte",
        "sprache",
        "updates",
        "updatebetas",
    };
    static readonly string[] Suggestions = { "vorschlagname", "vorschlagtitel", "vorschlagzeitraum", "vorschlagdatum" };
    static readonly string[] Connections = { "paperless", "verbindung" };

    // null = done, otherwise why not. It stops at the first error, what is left then still fits together
    public static string Make(string configFile, Resettable what)
    {
        string data = Path.GetDirectoryName(configFile);
        try
        {
            if (Updater.OtherOpen(Path.Combine(data, "stand"), null))
                return OtherOpen;
            if (what == Resettable.Everything)
                RemoveAll(data);
            else
                RemoveParts(configFile, data, what);
            return null;
        }
        catch (Exception e)
        {
            return Lang.T("Not everything could be reset: {0}", e.Message);
        }
    }

    public static string OtherOpen
    {
        get { return Lang.T("Another Scan-Editor is still open\n\nPlease close the other window first, then reset."); }
    }

    static void RemoveAll(string data)
    {
        if (!Directory.Exists(data))
            return;
        // First the items: without them nothing can go to a wrong address any more
        RemoveItems(data);
        foreach (var x in Directory.GetDirectories(data).Where(x => Path.GetFileName(x) != "update"))
            RemoveFolder(x);
        foreach (var x in Directory.GetFiles(data))
            DeleteFile(x);
        string update = Path.Combine(data, "update");
        if (!Directory.Exists(update))
            return;
        // Stays: after an update the next start uses it to clear away the previous version
        foreach (var x in Directory.GetFiles(update).Where(x => Path.GetFileName(x) != "tausch.json"))
            DeleteFile(x);
        if (!File.Exists(Path.Combine(update, "tausch.json")))
            RemoveFolder(update);
    }

    static void RemoveParts(string configFile, string data, Resettable what)
    {
        Func<Resettable, bool> with = x => (what & x) != 0;
        var key = new List<string>();
        if (with(Resettable.Documents))
            RemoveFolder(Path.Combine(data, "stand"));
        if (with(Resettable.Outbox | Resettable.Connections))
            RemoveItems(data);
        if (with(Resettable.Outbox))
            RemoveFolder(Path.Combine(data, "ausgang"));
        string connections = Path.ChangeExtension(configFile, "verbindungen.json");
        if (with(Resettable.Connections))
        {
            foreach (var x in Directory.GetFiles(data, "token*.dat"))
                DeleteFile(x);
            DeleteFile(connections);
            key.AddRange(Connections);
        }
        else if (with(Resettable.Suggestions))
            RemoveRules(connections);

        var remembered = new Remembered(Remembered.FileFor(configFile));
        if (with(Resettable.Suggestions))
        {
            remembered.Forget(Remembered.EverythingForNames);
            key.AddRange(Suggestions);
        }
        if (with(Resettable.Settings))
        {
            remembered.Forget(Remembered.Folders);
            key.AddRange(Settings);
        }
        if (with(Resettable.View))
            key.AddRange(View);
        RemoveKeys(configFile, key, with(Resettable.Suggestions), with(Resettable.Connections));
    }

    static void RemoveKeys(string file, List<string> gone, bool recommend, bool withoutPaperless)
    {
        if (gone.Count == 0)
            return;
        var lines = (File.Exists(file) ? File.ReadAllLines(file) : new string[0]).Where(z => !gone.Contains(z.Split('=')[0]));
        // Without Paperless the large button can no longer send, then the initial state applies again
        if (withoutPaperless)
            lines = lines.Where(z => z.Trim() != "haupt=senden");
        if (recommend)
            lines = lines.Concat(Presets.Recommended.Select(x => x.Key + "=" + x.Value));
        string fresh = file + ".neu";
        File.WriteAllLines(fresh, lines.ToArray());
        DeleteFile(file);
        File.Move(fresh, file);
    }

    // Fixed values and rules are stored with the connection, which itself stays
    static void RemoveRules(string file)
    {
        if (!File.Exists(file))
            return;
        var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        var all = js.DeserializeObject(File.ReadAllText(file)) as object[];
        if (all == null)
            return;
        foreach (var x in all.OfType<Dictionary<string, object>>())
            x.Remove("Vorbelegung");
        File.WriteAllText(file + ".neu", js.Serialize(all));
        File.Replace(file + ".neu", file, null);
    }

    // Everything still waiting or displayed. The log stays, what was not sent is already in there
    static void RemoveItems(string data)
    {
        string outbox = Path.Combine(data, "ausgang");
        if (!Directory.Exists(outbox))
            return;
        var folder = new[] { outbox }.Concat(Directory.GetDirectories(outbox, "verbindung-*")).ToArray();
        foreach (var file in folder.SelectMany(x => Directory.GetFiles(x, "*.json"))) // before the PDFs: without JSON an item does not count
            DeleteFile(file);
        foreach (var x in folder.Skip(1))
            RemoveFolder(x);
        foreach (var x in Directory.GetFiles(outbox))
            DeleteFile(x);
    }

    static void DeleteFile(string file)
    {
        RetryIo(() => File.Delete(file));
    }

    static void RemoveFolder(string folder)
    {
        RetryIo(() =>
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
        });
    }

    // Virus scanners, a last step of the outbox or a page still being read can hold on to files, on a busy PC for some seconds
    static void RetryIo(Action run)
    {
        for (int i = 0; ; i++)
            try
            {
                run();
                return;
            }
            catch (IOException)
            {
                if (i == 100)
                    throw;
                Thread.Sleep(100);
            }
            catch (UnauthorizedAccessException)
            {
                if (i == 100)
                    throw;
                Thread.Sleep(100);
            }
    }
}
