// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Save as PDF and send to Paperless
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;

public partial class Editor
{
    // only = null: everything there is
    public async Task Save(ICollection<Doc> only = null)
    {
        if (!CanFile(only) || only == null && SheetsMissing())
            return;
        DrawIfDue();
        var what = Docs.Where(d => d.Pages.Any(x => !x.Omitted) && (only == null || only.Contains(d))).ToList();
        if (what.Count == 0)
        {
            Notice(Lang.T("There are no pages to save."));
            return;
        }
        if (only == null && !StackDone())
            return;
        if (!await FolderExists(only != null))
            return;
        if (!GiveNumbers(what, Properties.On))
            return;
        NumbersUsed();
        string time = "Scan " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss");
        var ab = new List<string>();
        var task = what.Select(
                (d, i) =>
                {
                    string name = d.Name.Trim() != "" ? d.Name.Trim() : time + (what.Count > 1 ? " " + (i + 1) : "");
                    return new
                    {
                        Name = name,
                        Pages = d.Pages.Where(x => !x.Omitted).ToArray(),
                        Properties = Properties.For(d, FileNames.WithoutPdf(name), Service.Url == ""),
                    };
                }
            )
            .ToList();
        if (
            !await Work(
                Lang.T("Saving …"),
                () =>
                {
                    if (only == null)
                        images.Wait();
                    if (!Directory.Exists(TargetFolder))
                        throw new Exception(Lang.T("Save folder not found: {0}", TargetFolder));
                    for (int i = 0; i < task.Count; i++)
                        BuildPdf(task[i].Pages, Path.Combine(Folder, "fertig" + i + ".pdf"), true);
                    for (int i = 0; i < task.Count; i++)
                    { // only copy when all are finished
                        ab.Add(
                            Pdf.PutDown(
                                Path.Combine(Folder, "fertig" + i + ".pdf"),
                                TargetFolder,
                                FileNames.FileName(task[i].Name, time),
                                task[i].Properties
                            )
                        );
                    }
                },
                only != null
            )
        )
            return;
        RememberedValues.ToFront(Remembered.Folders, TargetFolder);
        TidyAway(what, Lang.N("{0} document saved", "{0} documents saved", what.Count), only != null);
        Report(
            Lang.T("Saved: {0}.", string.Join(", ", ab))
                + " "
                + (
                    Directory.Exists(Path.Combine(TargetFolder, "Paperless-Inbox"))
                        ? Lang.T("Move them to “Paperless-Inbox” after checking.")
                        : ""
                )
        );
        if (OpenFolderAfter && only == null)
            ShowFolder();
    }

    // searchable: only for saving. Paperless reads the text itself and recognizes duplicates by equal files
    protected static void BuildPdf(Page[] s, string destinationPath, bool searchable)
    {
        Pdf.Write(
            s.Select(x => Tuple.Create(x.Jpg, x.Dpi)).ToList(),
            destinationPath,
            searchable ? s.Select(x => PageText.Of(x.Jpg)).ToArray() : null
        );
    }

    // true = connected, lists loaded
    async Task<bool> SignIn(Connection which = null)
    {
        var v = which ?? Connections.Active;
        while (v.Service.Lists == null)
        {
            if (!v.Service.Ready && !(ShowConnect(v) && v.Service.Ready))
            {
                Report(Lang.T("No upload without the address and token of Paperless. “Save” still works."));
                return false;
            }
            bool wrong = false;
            UnknownCertificateException foreign = null;
            if (
                !await Work(
                    Lang.T("Connecting to Paperless …"),
                    () =>
                    {
                        try
                        {
                            v.Service.Merge(null);
                        }
                        catch (InvalidTokenException)
                        {
                            wrong = true;
                        }
                        catch (UnknownCertificateException z)
                        {
                            foreign = z;
                        }
                    }
                )
            )
                return false;
            if (foreign != null)
            {
                if (!AskCertificate(foreign, v.Service.Url, v.Service.Certificate != ""))
                {
                    Report(foreign.Message, true);
                    return false;
                }
                RememberCertificate(v, foreign.Fingerprint);
            }
            if (wrong)
            {
                v.Service.Forget();
                Notice(
                    Connections.Several
                        ? Lang.T("The token for “{0}” is not valid\n\nPlease enter it again.", v.DisplayName)
                        : Lang.T("The Paperless token is not valid\n\nPlease enter it again.")
                );
            }
        }
        return true;
    }

    // the outbox will still create these
    HashSet<string> approved
    {
        get { return Connections.Active.Approved; }
    }

    // Checks the fields and puts everything into the outbox, sending happens in the background
    // only = null: everything there is
    public async Task Send(ICollection<Doc> only = null)
    {
        if (!CanFile(only) || only == null && SheetsMissing())
            return;
        DrawIfDue();
        if (Service.Lists == null)
        {
            if (await SignIn())
            {
                Draw();
                Report(
                    Lang.T(
                        "Connected to Paperless. Now choose date, correspondent, type and tags for the documents and click “Send to {0}” again.",
                        DestinationName()
                    )
                );
            }
            return;
        }
        var what = Docs.Where(d => d.Visible.Length > 0 && !d.IsSent && (only == null || only.Contains(d))).ToList();
        if (what.Count == 0)
        {
            Notice(Lang.T("All documents have already been sent to Paperless."));
            return;
        }
        if (only == null && !StackDone())
            return;
        var wrong = what.FirstOrDefault(d => FileNames.DateIso(d.Date) == null);
        if (wrong != null)
        {
            Notice(
                Lang.T(
                    "Document {0}: check date\n\nPlease enter it as YYYY-MM-DD, for example 2024-12-16.",
                    Docs.IndexOf(wrong) + 1
                )
            );
            return;
        }
        var fresh = new List<string>();
        Action<string, string, string> missing = (l, kind, n) =>
        {
            string t = kind + " " + Lang.T("“{0}”", n);
            if (
                n != ""
                && !Service.Lists[l].ContainsKey(n)
                && !approved.Contains(t)
                && !fresh.Contains(t, StringComparer.CurrentCultureIgnoreCase)
            )
                fresh.Add(t);
        };
        foreach (var d in what)
        {
            missing("correspondents", Lang.T("Correspondent"), d.Correspondent);
            missing("document_types", Lang.T("Type"), d.Type);
            foreach (var t in d.Tags)
                missing("tags", Lang.T("Tag"), t);
        }
        if (
            fresh.Count > 0
            && !Ask(
                Lang.T("Create in Paperless?\n\nThis does not exist there yet:\n\n• {0}", string.Join("\n• ", fresh)),
                Lang.T("Create and send")
            )
        )
            return;
        if (!GiveNumbers(what, true))
            return;
        string time = "Scan " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss");
        string stack = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
        var outboxView = what.Select(
                (d, i) =>
                {
                    string n =
                        FileNames.WithoutPdf(d.Name) != ""
                            ? FileNames.WithoutPdf(d.Name)
                            : time + (what.Count > 1 ? " " + (i + 1) : "");
                    return new OutboxItem
                    {
                        Id = stack + "-" + (i + 1).ToString("00000"),
                        Verbindung = Connections.Active.Id,
                        Verbindungsname = Connections.Active.DisplayName,
                        Stapel = stack,
                        Titel = FileNames.TitleOf(d, n),
                        Datei = FileNames.FileName(n, time) + ".pdf",
                        Datum = FileNames.DateIso(d.Date),
                        Korrespondent = d.Correspondent,
                        Typ = d.Type,
                        Tags = d.Tags.ToArray(),
                        Seiten = d.Visible.Length,
                        Kopie = Copy ? TargetFolder : null,
                        Eigenschaften = Copy ? Properties.For(d, n, false) : null,
                    };
                }
            )
            .ToList();
        var pages = what.Select(d => d.Visible).ToArray();
        NumbersUsed();
        var onTheWay = RememberOnTheWay(what, outboxView);
        bool inside = await Work(
            Lang.T("Putting into the outbox …"),
            () =>
            {
                if (only == null)
                    images.Wait();
                try
                {
                    for (int i = 0; i < outboxView.Count; i++)
                    {
                        BuildPdf(pages[i], Outbox.PdfOf(outboxView[i]), false);
                        string where = Lang.T("Putting into the outbox: {0} of {1}", i + 1, outboxView.Count);
                        InWindow(() => Report(where));
                    }
                    stateStore.Write(onTheWay);
                    Outbox.Accept(outboxView); // only when all PDFs are finished
                }
                catch
                {
                    Outbox.Discard(outboxView);
                    throw;
                }
            },
            only != null
        );
        foreach (var d in what)
            d.OnTheWay = null;
        if (!inside)
            return;
        approved.UnionWith(fresh);
        LearnCorrespondents(what);
        var replaced = what.Where(d => d.Item != null).Select(d => d.Item).ToArray();
        if (replaced.Length > 0)
            Outbox.Remove(replaced, Connections.Active.Id); // changed and sent again: do not send the old version as well
        for (int i = 0; i < what.Count; i++)
        {
            what[i].Sent = pages[i];
            what[i].Item = outboxView[i].Id;
        }
        TidyAway(what, Lang.N("{0} document in the outbox", "{0} documents in the outbox", what.Count), only != null);
        if (only == null)
            Backup(); // at once, so they do not count as open again after a crash. For single ones "on the way" is enough
        Report(Lang.T("Sending to {0} in the background. You can carry on.", DestinationName()));
    }

    public virtual void ShowFolder()
    {
        Process.Start("explorer.exe", "\"" + TargetFolder + "\"");
    }
}
