// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Outbox: all items to all Paperless connections. Every connection has its own sender,
// so one with problems does not hold up the others. Usable without a window
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

public class OutboxItem
{
    public const string Waiting = "wartet";
    public const string Loading = "laedt"; // upload started; after a crash it is unclear whether it arrived
    public const string Reading = "liest"; // arrived, Paperless is working
    public const string Finished = "fertig";
    public const string NeedsDecision = "frage"; // may already exist there, the user decides
    public const string Error = "fehler";

    public string Id;
    public string Verbindung; // id of the Paperless it goes to, and never to another one; null = from before 1.0.0
    public string Verbindungsname; // only for display, in case the connection no longer exists
    public string Stand = Waiting;
    public string Titel;
    public string Datei; // file name in Paperless
    public string Datum;
    public string Korrespondent;
    public string Typ;
    public string[] Tags;
    public int Seiten;
    public string Stapel; // sent together; equal titles within a stack are not worth asking about
    public string Kopie; // folder for a copy after sending, otherwise null
    public Dictionary<string, string> Eigenschaften; // for this copy, null = none
    public string Auftrag;
    public string[] Aufgegeben; // tasks Paperless never finished, null = none
    public string Nummer;
    public string Meldung;
    public int Versuche;
    public bool Trotzdem; // the user has decided: even if something identical already exists there
    public string[] Bekannt = new string[0]; // numbers that already existed there before sending

    [ScriptIgnore]
    public bool Haengt; // only in snapshots: Paperless has been reading for long without finishing anything, see Sender.Silent

    public string Kennung
    {
        get { return Verbindung ?? global::Connection.First; }
    }
    public bool Offen
    {
        get { return Stand == Waiting || Stand == Loading || Stand == Reading; }
    }
    public bool BrauchtHilfe
    {
        get { return Stand == NeedsDecision || Stand == Error; }
    }

    public OutboxItem Snapshot()
    {
        return (OutboxItem)MemberwiseClone();
    }
}

public class Outbox
{
    const string Prefix = "verbindung-";

    readonly string folder;
    readonly SendLog log;
    volatile Sender[] senders = new Sender[0]; // is only replaced, never changed
    bool started;

    public event Action Changed; // these three come from the background
    public event Action<string> TokenInvalid; // connection
    public event Action<string, string, string, int> Created; // connection, list, name, number in Paperless

    public Outbox(string folder, SendLog log)
    {
        this.folder = folder;
        this.log = log;
        Directory.CreateDirectory(folder);
    }

    // only the first connection
    public Outbox(string folder, Func<Paperless> access, SendLog log)
        : this(folder, log)
    {
        Add(Connection.First, access, () => "Paperless");
    }

    // ---------- Connections ----------

    // The first one is right in the folder as before 1.0.0, when there was only one. The others are below it
    // and so cannot send them to the wrong Paperless
    string FolderOf(string connection)
    {
        return connection == Connection.First ? folder : Path.Combine(folder, Prefix + connection);
    }

    public string[] Connections
    {
        get { return senders.Select(x => x.Connection).ToArray(); }
    }

    public void Add(string connection, Func<Paperless> access, Func<string> name)
    {
        var fresh = new Sender(connection, FolderOf(connection), access, name, log);
        fresh.Changed += Notify;
        fresh.TokenInvalid += () =>
        {
            var t = TokenInvalid;
            if (t != null)
                t(connection);
        };
        fresh.Created += (list, what, number) =>
        {
            var a = Created;
            if (a != null)
                a(connection, list, what, number);
        };
        senders = senders.Concat(new[] { fresh }).ToArray();
        log.WithConnection = senders.Length > 1;
        if (started)
            fresh.Start();
    }

    // Connection deleted. Returns what is not sent because of this
    public string[] RemoveIt(string connection)
    {
        var v = Of(connection);
        senders = senders.Where(x => x != v).ToArray();
        var ids = v.Dissolve();
        if (connection != Connection.First)
            DeleteFolder(FolderOf(connection));
        Notify();
        return ids;
    }

    static void DeleteFolder(string which)
    {
        try
        {
            Directory.Delete(which, true);
        }
        catch (IOException) { } // is cleaned up on the next start
        catch (UnauthorizedAccessException) { }
    }

    // Connections for which something is still waiting but which are gone from the settings: id and name
    public Dictionary<string, string> Orphaned(ICollection<string> knownOnes)
    {
        var result = new Dictionary<string, string>();
        var slots = new DirectoryInfo(folder)
            .GetDirectories(Prefix + "*")
            .Select(x => x.Name.Substring(Prefix.Length))
            .Where(Connection.IsId)
            .Concat(new[] { Connection.First });
        foreach (var id in slots.Where(x => !knownOnes.Contains(x)))
        {
            var slot = new DirectoryInfo(FolderOf(id));
            var file = slot.GetFiles("*.json").FirstOrDefault();
            if (file != null)
                result[id] = Sender.NameFrom(file.FullName);
            else if (id != Connection.First && slot.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-1))
                DeleteFolder(slot.FullName);
        }
        return result;
    }

    Sender Of(string connection)
    {
        var v = senders.FirstOrDefault(x => x.Connection == connection);
        if (v == null)
            throw new InvalidOperationException(Lang.T("This connection does not exist any more."));
        return v;
    }

    // ---------- Items ----------

    public OutboxItem[] All()
    {
        var v = senders;
        return v.Length == 1 ? v[0].All() : v.SelectMany(x => x.All()).OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();
    }

    // pending ones and those that need a decision
    public int WaitingCount(string connection)
    {
        var v = senders.FirstOrDefault(x => x.Connection == connection);
        return v == null ? 0 : v.All().Count(x => x.Offen || x.BrauchtHilfe);
    }

    public string PdfOf(OutboxItem s)
    {
        return Of(s.Kennung).PdfOf(s.Id);
    }

    // Only for the first connection or for items already accepted
    public string PdfOf(string id)
    {
        var v = senders;
        return (v.Length == 1 ? v[0] : v.FirstOrDefault(x => x.All().Any(s => s.Id == id)) ?? Of(Connection.First)).PdfOf(id);
    }

    // The PDFs are already at PdfOf(OutboxItem). An item only counts once its JSON file exists
    public void Accept(IList<OutboxItem> newOnes)
    {
        foreach (var g in newOnes.GroupBy(x => x.Kennung).ToArray())
            Of(g.Key).Accept(g.ToArray());
    }

    // Accepting failed: remove everything again
    public void Discard(IList<OutboxItem> newOnes)
    {
        foreach (var g in newOnes.GroupBy(x => x.Kennung).ToArray())
            Of(g.Key).Discard(g.ToArray());
    }

    public void Retry(ICollection<string> ids)
    {
        foreach (var v in senders.Where(v => v.All().Any(x => ids.Contains(x.Id))))
            v.Retry(ids);
    }

    // connection = null: no matter where they go
    public string[] Remove(ICollection<string> ids, string connection = null)
    {
        return senders.Where(x => connection == null || x.Connection == connection).SelectMany(x => x.Remove(ids)).ToArray();
    }

    public void HideFinished()
    {
        foreach (var v in senders)
            v.HideFinished();
    }

    // ---------- Pausing and problems ----------

    public void Pause()
    {
        foreach (var v in senders)
            v.Pause();
    }

    public void Resume()
    {
        foreach (var v in senders)
            v.Resume();
    }

    public bool Paused
    {
        get { return senders.Any(x => x.Paused); }
    }

    // Something is waiting somewhere and not making progress
    public bool Stuck
    {
        get { return senders.Any(x => (x.Problem != null || x.Paused) && x.All().Any(s => s.Offen)); }
    }

    // Something is being sent somewhere
    public bool Sending
    {
        get { return senders.Any(x => x.Problem == null && !x.Paused && x.All().Any(s => s.Offen)); }
    }

    // Why nothing is making progress, otherwise null. With several connections one line per connection
    public string Problem
    {
        get
        {
            var v = senders;
            var lines = v.Where(x => x.Problem != null && (x.Paused || x.All().Any(s => s.Offen)))
                .Select(x => v.Length == 1 ? x.Problem : x.Name + ": " + x.Problem)
                .ToArray();
            return lines.Length == 0 ? null : string.Join("\n", lines);
        }
    }

    // false: another editor is sending, here you only see what happens
    public bool Responsible
    {
        get { return senders.Any(x => x.Responsible); }
    }

    public bool ResponsibleFor(string connection)
    {
        return Of(connection).Responsible;
    }

    // This many are still to be sent by this editor
    public int PendingHere
    {
        get { return senders.Where(x => x.Responsible).Sum(x => x.All().Count(s => s.Offen)); }
    }

    // This many have not arrived yet and are on their way right now. Without those that Paperless is already reading
    public int OnTheWay
    {
        get
        {
            return senders
                .Where(x => x.Responsible && x.Problem == null && !x.Paused)
                .Sum(x => x.All().Count(s => s.Stand == OutboxItem.Waiting || s.Stand == OutboxItem.Loading));
        }
    }

    public string LogFile
    {
        get { return log.FilePath; }
    }

    // ---------- Start and end ----------

    public void Start()
    {
        started = true;
        foreach (var v in senders)
            v.Start();
    }

    public void Finish()
    {
        // all at once, otherwise closing waits for each connection in turn
        System.Threading.Tasks.Parallel.ForEach(senders, v => v.Finish());
    }

    void Notify()
    {
        var g = Changed;
        if (g != null)
            g();
    }
}
