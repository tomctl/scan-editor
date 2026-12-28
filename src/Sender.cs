// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Sends in the background to exactly one Paperless connection, with its own folder, thread and pauses.
// Everything pending is on disk as PDF + JSON, so it continues after closing or a crash. Usable without a window
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;

public class Sender
{
    const int ParallelAtPaperless = 100; // Paperless queues them itself
    const int ChecksAtOnce = 10;
    const int ErrorsUntilPause = 5;

    public readonly string Connection; // id, see Connection.Id
    readonly string folder;
    readonly Func<Paperless> access;
    readonly Func<string> name;
    readonly SendLog log;
    readonly object gate = new object();
    readonly List<OutboxItem> all = new List<OutboxItem>();
    readonly AutoResetEvent wake = new AutoResetEvent(false);
    readonly Dictionary<string, string> sent = new Dictionary<string, string>(); // number in Paperless -> stack
    readonly Dictionary<string, int> lostPages = new Dictionary<string, int>();
    FileStream lockFile;
    Thread worker;
    Paperless service;
    string serviceFrom;
    string pauseWith;
    volatile bool end;
    bool dissolved;
    volatile bool paused;
    volatile string problem;
    DateTime next = DateTime.MinValue;
    DateTime nextReadIn = DateTime.MinValue;
    DateTime nextCheck = DateTime.MinValue;
    readonly Dictionary<string, DateTime> checkedAt = new Dictionary<string, DateTime>();
    readonly Dictionary<string, DateTime> readingSince = new Dictionary<string, DateTime>();
    DateTime lastResult = DateTime.MinValue; // Paperless has finished or refused something
    int silentOnes;
    int pauses;
    int errorsInRow;

    // If Paperless is restarted in the middle, it forgets the file but keeps calling the task running
    public static TimeSpan SilentAfter = TimeSpan.FromMinutes(5);

    public event Action Changed; // comes from the background
    public event Action TokenInvalid;
    public event Action<string, string, int> Created; // list, name, number in Paperless

    public Sender(string connection, string folder, Func<Paperless> access, Func<string> name, SendLog log)
    {
        Connection = connection;
        this.name = name;
        this.folder = folder;
        this.access = access;
        this.log = log;
        Directory.CreateDirectory(folder);
    }

    static JavaScriptSerializer Js
    {
        get { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; }
    }

    public string PdfOf(string id)
    {
        return Path.Combine(folder, id + ".pdf");
    }

    string JsonOf(string id)
    {
        return Path.Combine(folder, id + ".json");
    }

    // ---------- for the window ----------

    public OutboxItem[] All()
    {
        lock (gate)
            return all.Select(x =>
                {
                    var s = x.Snapshot();
                    s.Haengt = Silent(x);
                    return s;
                })
                .ToArray();
    }

    // Asked at least once since the start: what was finished overnight is not silent. Only within the lock
    bool Silent(OutboxItem s)
    {
        DateTime since;
        return s.Stand == OutboxItem.Reading
            && checkedAt.ContainsKey(s.Id)
            && readingSince.TryGetValue(s.Id, out since)
            && DateTime.UtcNow - (since > lastResult ? since : lastResult) > SilentAfter;
    }

    public string Name
    {
        get { return name(); }
    }

    // name and address, for the log
    string Destination
    {
        get
        {
            string address = access().Url;
            return name() + (address != "" ? " (" + address + ")" : "");
        }
    }

    // Why nothing is making progress right now, otherwise null
    public string Problem
    {
        get { return problem; }
    }
    public bool Paused
    {
        get { return paused; }
    }

    // false: another editor is sending, here you only see what happens
    public bool Responsible
    {
        get { return lockFile != null; }
    }

    // The PDFs are already at PdfOf(Id). An item only counts once its JSON file exists
    public void Accept(IList<OutboxItem> newOnes)
    {
        // Both would be a bug in the program: rather fail loudly than send to the wrong Paperless
        if (newOnes.Any(s => s.Kennung != Connection || !File.Exists(PdfOf(s.Id))))
            throw new InvalidOperationException(Lang.T("This item does not belong to this connection."));
        foreach (var s in newOnes)
            Write(s);
        lock (gate)
        {
            var present = new HashSet<string>(all.Select(x => x.Id));
            all.AddRange(newOnes.Where(s => !present.Contains(s.Id)));
        }
        log.Write(Lang.T("accepted"), newOnes, "", Destination);
        Notify();
        wake.Set();
    }

    // Accepting failed: remove everything again
    public void Discard(IList<OutboxItem> newOnes)
    {
        lock (gate)
            all.RemoveAll(newOnes.Contains);
        foreach (var s in newOnes)
            Delete(s);
    }

    // Send failed items, those with questions and those Paperless no longer answers about again
    public void Retry(ICollection<string> ids)
    {
        lock (gate)
            foreach (var s in all.Where(x => ids.Contains(x.Id) && (x.BrauchtHilfe || Silent(x))))
            {
                if (s.Stand == OutboxItem.Reading)
                    s.Aufgegeben = (s.Aufgegeben ?? new string[0]).Concat(new[] { s.Auftrag }).ToArray();
                if (s.Stand == OutboxItem.NeedsDecision)
                    s.Trotzdem = true;
                s.Stand = OutboxItem.Waiting;
                s.Meldung = null;
                s.Auftrag = null;
                Write(s);
            }
        Resume();
    }

    // Only what is not on the way right now. Returns what was really removed
    public string[] Remove(ICollection<string> ids)
    {
        OutboxItem[] gone;
        lock (gate)
        {
            gone = all.Where(x => ids.Contains(x.Id) && (x.BrauchtHilfe || x.Stand == OutboxItem.Waiting && Responsible))
                .ToArray();
            foreach (var s in gone)
            {
                Delete(s);
                all.Remove(s);
            }
        }
        if (gone.Length > 0)
            log.Write(Lang.T("removed"), gone, Lang.T("not sent"), Destination);
        Notify();
        return gone.Select(x => x.Id).ToArray();
    }

    public void Pause()
    {
        paused = true;
        log.Write(Lang.T("stopped"), (OutboxItem)null, "", Destination);
        Notify();
    }

    public void Resume()
    {
        paused = false;
        problem = null;
        next = DateTime.MinValue;
        pauses = errorsInRow = 0;
        serviceFrom = null;
        Notify();
        wake.Set();
    }

    // Take handled ones out of the display
    public void HideFinished()
    {
        lock (gate)
            all.RemoveAll(x => x.Stand == OutboxItem.Finished);
        Notify();
    }

    public void Start()
    {
        if (worker != null)
            return;
        ReadIn();
        worker = new Thread(Loop) { IsBackground = true, Name = "Postausgang" };
        worker.Start();
    }

    // Waits briefly for the current step. If it breaks off, the next start finds out whether the document arrived
    public void Finish()
    {
        end = true;
        wake.Set();
        if (worker != null)
            worker.Join(1500);
        lock (gate)
            if (lockFile != null)
                lockFile.Dispose();
    }

    // The connection was deleted: stop and leave nothing behind. Returns what was not sent
    public string[] Dissolve()
    {
        OutboxItem[] gone;
        end = true;
        wake.Set();
        if (worker != null)
            worker.Join(1500);
        lock (gate)
        {
            dissolved = true;
            gone = all.Where(x => x.Stand != OutboxItem.Finished).ToArray();
            foreach (var s in gone)
                Delete(s);
            all.Clear();
        }
        if (gone.Length > 0)
            log.Write(Lang.T("removed"), gone, Lang.T("not sent, connection deleted"), Destination);
        Finish();
        return gone.Select(x => x.Id).ToArray();
    }

    void Notify()
    {
        var g = Changed;
        if (g != null)
            g();
    }

    // ---------- Disk ----------

    void Write(OutboxItem s)
    {
        if (dissolved)
            return; // a step was still running
        string n = JsonOf(s.Id) + ".neu";
        File.WriteAllText(n, Js.Serialize(s));
        if (File.Exists(JsonOf(s.Id)))
            File.Replace(n, JsonOf(s.Id), null);
        else
            File.Move(n, JsonOf(s.Id));
    }

    // What the connection was called when this item was created
    public static string NameFrom(string file)
    {
        try
        {
            return Js.Deserialize<OutboxItem>(File.ReadAllText(file)).Verbindungsname ?? "";
        }
        catch (Exception)
        {
            return "";
        }
    }

    void Delete(OutboxItem s)
    {
        foreach (var x in new[] { JsonOf(s.Id), PdfOf(s.Id) }) // first JSON, otherwise the item would still count, but without a PDF
            try
            {
                File.Delete(x);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
    }

    // Adds what is new on disk. An editor that does not send itself also takes over the state of the other one
    void ReadIn()
    {
        bool fresh = false;
        var ids = new DirectoryInfo(folder)
            .GetFiles("*.json")
            .Select(x => Path.GetFileNameWithoutExtension(x.Name))
            .OrderBy(x => x)
            .ToArray();
        lock (gate)
        {
            var present = all.ToDictionary(x => x.Id);
            foreach (var id in ids.Where(x => !Responsible || !present.ContainsKey(x)))
                try
                {
                    var s = Js.Deserialize<OutboxItem>(File.ReadAllText(JsonOf(id)));
                    if (s == null || s.Id != id || s.Kennung != Connection)
                        continue;
                    OutboxItem old;
                    if (present.TryGetValue(id, out old))
                        all[all.IndexOf(old)] = s;
                    else
                        all.Add(s);
                    if (s.Stand == OutboxItem.Reading)
                        readingSince[id] = File.GetLastWriteTimeUtc(JsonOf(id));
                    fresh = true;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
            if (!Responsible)
                fresh |= all.RemoveAll(x => x.Stand != OutboxItem.Finished && !ids.Contains(x.Id)) > 0;
        }
        if (fresh)
            Notify();
    }

    // leftovers of a crash while accepting
    void DeletePlainPdf()
    {
        foreach (var x in new DirectoryInfo(folder).GetFiles("*.pdf"))
            if (
                !File.Exists(JsonOf(Path.GetFileNameWithoutExtension(x.Name)))
                && x.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-1)
            )
                try
                {
                    x.Delete();
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
    }

    // Only one editor sends. If it closes, another one takes over
    bool TryLock()
    {
        if (lockFile != null)
            return true;
        try
        {
            var fresh = new FileStream(
                Path.Combine(folder, "aktiv"),
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None
            );
            ReadIn(); // last state of the other one
            lockFile = fresh;
            DeletePlainPdf();
            Notify();
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    // ---------- Background ----------

    void Loop()
    {
        while (!end)
        {
            bool doneActions = false;
            try
            {
                if (TryLock())
                {
                    // what another editor added; with many documents do not look before every single one
                    if (DateTime.UtcNow >= nextReadIn)
                    {
                        ReadIn();
                        nextReadIn = DateTime.UtcNow.AddSeconds(2);
                    }
                    doneActions = !paused && May() && Step();
                }
                else
                    ReadIn();
            }
            catch (InvalidTokenException e)
            {
                Pause(e.Message + " " + Lang.T("Please enter it again."), TimeSpan.FromDays(1));
                var t = TokenInvalid;
                if (t != null)
                    t();
            }
            catch (UnreachableException e)
            {
                pauses++;
                Pause(e.Message, TimeSpan.FromSeconds(Math.Min(300, 5 * Math.Pow(2, Math.Min(pauses, 6)))));
            }
            catch (Exception e) // for example disk full
            {
                pauses++;
                Pause(e.GetBaseException().Message, TimeSpan.FromSeconds(60));
            }
            if (!doneActions && !end)
                wake.WaitOne(1000);
        }
    }

    void Pause(string reason, TimeSpan how)
    {
        next = DateTime.UtcNow + how;
        pauseWith = Key(access());
        if (problem == null)
            log.Write(Lang.T("interrupted"), (OutboxItem)null, reason, Destination);
        problem = reason;
        Notify();
    }

    void Running()
    {
        pauses = 0;
        if (problem == null)
            return;
        problem = null;
        log.Write(Lang.T("continues"), (OutboxItem)null, "", Destination);
        Notify();
    }

    static string Key(Paperless p)
    {
        return p.Url
            + "|"
            + p.Certificate
            + "|"
            + p.TokenFits
            + "|"
            + (p.HasToken ? File.GetLastWriteTimeUtc(p.FilePath).Ticks : 0);
    }

    // pause over, or address or token were changed
    bool May()
    {
        return DateTime.UtcNow >= next || Key(access()) != pauseWith;
    }

    // true = did something, continue right away
    bool Step()
    {
        OutboxItem[] pending;
        lock (gate)
            pending = all.Where(x => x.Offen).ToArray();
        var template = access();
        string from = Key(template);
        if (pending.Length == 0)
            return false;
        if (!template.Ready)
        {
            if (problem == null)
                Pause(Lang.T("Paperless is not set up yet."), TimeSpan.Zero);
            return false;
        }
        if (service == null || from != serviceFrom)
        {
            var fresh = template.Snapshot();
            if (fresh == null)
                return false;
            fresh.Created += (list, name, number) =>
            {
                var a = Created;
                if (a != null)
                    a(list, name, number);
            };
            fresh.Merge(null);
            service = fresh;
            serviceFrom = from;
            Running();
        }
        bool doneActions = false;
        // Uploading comes first, in between only ask now and then what has become of the others
        if (Turn(pending) == null || DateTime.UtcNow >= nextCheck)
        {
            foreach (var s in LongestUnchecked(pending))
            {
                lock (gate)
                    checkedAt[s.Id] = DateTime.UtcNow;
                doneActions |= Check(s);
            }
            int silent = All().Count(x => x.Haengt);
            if (silent != silentOnes)
                Notify();
            silentOnes = silent;
            nextCheck = DateTime.UtcNow.AddSeconds(5);
        }
        Running();
        var turn = Turn(pending);
        if (turn == null || end)
            return doneActions;
        Upload(turn);
        return true;
    }

    // The next one to upload, null = none right now
    static OutboxItem Turn(OutboxItem[] pending)
    {
        if (pending.Count(x => x.Stand == OutboxItem.Reading) >= ParallelAtPaperless)
            return null;
        return pending.FirstOrDefault(x => x.Stand == OutboxItem.Loading)
            ?? pending.FirstOrDefault(x => x.Stand == OutboxItem.Waiting && !SameOnTheWay(x, pending));
    }

    // Only a few at a time, so many of them neither hold up the uploads nor burden Paperless
    OutboxItem[] LongestUnchecked(OutboxItem[] pending)
    {
        DateTime at;
        return pending
            .Where(x => x.Stand == OutboxItem.Reading)
            .OrderBy(x => checkedAt.TryGetValue(x.Id, out at) ? at : DateTime.MinValue)
            .Take(ChecksAtOnce)
            .ToArray();
    }

    // Paperless is still reading a sibling with the same fields: wait, otherwise it would look like a foreign one that was already there
    static bool SameOnTheWay(OutboxItem s, OutboxItem[] pending)
    {
        return s.Datum != ""
            && !s.Trotzdem
            && pending.Any(x =>
                x.Stand == OutboxItem.Reading
                && x.Stapel == s.Stapel
                && x.Datum == s.Datum
                && x.Korrespondent == s.Korrespondent
                && string.Equals(x.Titel, s.Titel, StringComparison.CurrentCultureIgnoreCase)
            );
    }

    // Has Paperless finished reading it?
    bool Check(OutboxItem s)
    {
        string number;
        bool known;
        string task;
        lock (gate)
        {
            if (s.Stand != OutboxItem.Reading || s.Auftrag == null)
                return true; // is being sent again by now
            task = s.Auftrag;
        }
        Func<bool> outdated = () =>
        {
            lock (gate)
                return s.Auftrag != task;
        };
        try
        {
            number = service.Check(task, out known);
            if (outdated())
                return true;
        }
        catch (InvalidOperationException e)
        {
            if (outdated())
                return true;
            Failed(s, Lang.T("Not accepted by Paperless: {0}", e.Message));
            return true;
        }
        if (number != null)
        {
            Handled(s, number);
            return true;
        }
        int times;
        lostPages.TryGetValue(s.Id, out times);
        lostPages[s.Id] = known ? 0 : times + 1;
        if (lostPages[s.Id] < 30)
            return false;
        lostPages.Remove(s.Id); // Paperless no longer knows the task: find out whether the document is there, otherwise send it again
        Set(s, OutboxItem.Loading, null);
        return true;
    }

    void Upload(OutboxItem s)
    {
        string pdf = PdfOf(s.Id);
        if (!File.Exists(pdf))
        {
            Failed(s, Lang.T("The PDF file in the outbox is missing."));
            return;
        }
        bool unclear = s.Stand == OutboxItem.Loading || s.Versuche > 0;
        try
        {
            string already = service.WithFile(pdf).FirstOrDefault(x => !s.Bekannt.Contains(x));
            if (already != null && unclear)
            {
                Handled(s, already);
                return;
            }
            if (unclear)
            {
                string task = service.RunningTask(s.Datei, s.Titel, Tasks());
                if (task != null)
                {
                    s.Auftrag = task;
                    Set(s, OutboxItem.Reading, null);
                    return;
                }
            }
            if (!s.Trotzdem)
            {
                string same =
                    already ?? service.Similar(s.Titel, s.Datum, s.Korrespondent).FirstOrDefault(x => !FromSameStack(x, s));
                if (same != null)
                {
                    s.Bekannt = s.Bekannt.Concat(new[] { same }).ToArray();
                    Set(
                        s,
                        OutboxItem.NeedsDecision,
                        already != null
                            ? Lang.T("Exactly this file is already there as no. {0}", same)
                            : Lang.T("Same title, date and correspondent as no. {0}", same)
                    );
                    log.Write(Lang.T("question"), s, s.Meldung, Destination);
                    return;
                }
            }
            s.Versuche++;
            Set(s, OutboxItem.Loading, null); // to disk before sending
            s.Auftrag = service.Upload(pdf, s.Datei, s.Titel, s.Datum, s.Korrespondent, s.Typ, s.Tags);
            Set(s, OutboxItem.Reading, null);
            log.Write(Lang.T("uploaded"), s, "", Destination);
        }
        catch (UnreachableException)
        {
            throw; // affects all, not this document
        }
        catch (InvalidTokenException)
        {
            throw;
        }
        catch (IOException)
        {
            throw;
        }
        catch (Exception e)
        {
            Failed(s, e.GetBaseException().Message);
        }
    }

    HashSet<string> Tasks()
    {
        lock (gate)
            return new HashSet<string>(
                all.Where(x => x.Auftrag != null)
                    .Select(x => x.Auftrag)
                    .Concat(all.SelectMany(x => x.Aufgegeben ?? new string[0]))
            );
    }

    bool FromSameStack(string numberText, OutboxItem s)
    {
        string stack;
        return sent.TryGetValue(numberText, out stack) && stack == s.Stapel;
    }

    void Set(OutboxItem s, string workspace, string message)
    {
        lock (gate)
        {
            s.Stand = workspace;
            s.Meldung = message;
            if (workspace == OutboxItem.Reading)
                readingSince[s.Id] = DateTime.UtcNow;
            Write(s);
        }
        Notify();
    }

    void Handled(OutboxItem s, string numberText)
    {
        errorsInRow = 0;
        lock (gate)
            lastResult = DateTime.UtcNow;
        s.Nummer = numberText;
        sent[numberText] = s.Stapel;
        string message = null;
        if (s.Kopie != null)
            try
            {
                message = Lang.T(
                    "Copy: {0}",
                    Pdf.PutDown(PdfOf(s.Id), s.Kopie, Path.GetFileNameWithoutExtension(s.Datei), s.Eigenschaften)
                );
            }
            catch (Exception e)
            {
                message = Lang.T("Sent, but the copy could not be saved: {0}", e.Message);
            }
        log.Write(Lang.T("arrived"), s, message, Destination);
        lock (gate)
        {
            s.Stand = OutboxItem.Finished;
            s.Meldung = message;
            Delete(s);
        }
        Notify();
    }

    void Failed(OutboxItem s, string reason)
    {
        lock (gate)
            lastResult = DateTime.UtcNow;
        Set(s, OutboxItem.Error, reason);
        log.Write(Lang.T("not sent"), s, reason, Destination);
        if (++errorsInRow < ErrorsUntilPause)
            return;
        errorsInRow = 0;
        paused = true; // otherwise a large batch fails document by document for the same reason
        problem = Lang.T("{0} documents in a row failed, so sending has stopped. Last reason: {1}", ErrorsUntilPause, reason);
        log.Write(Lang.T("stopped"), (OutboxItem)null, problem, Destination);
        Notify();
    }
}
