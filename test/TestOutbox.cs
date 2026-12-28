// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Outbox against a fake Paperless: failures, duplicates, crashes, large batches
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Input;

// Fake Paperless that can be disturbed
class FakePaperless
{
    public class Document
    {
        public int Id;
        public string Title;
        public string Date;
        public int Correspondent;
        public string Checksum;
        public string FilePath;
        public string Task;
        public int Pending; // this many times the task still reports "in progress"
    }

    public readonly List<Document> Documents = new List<Document>();
    public readonly Dictionary<string, List<string>> Names = new Dictionary<string, List<string>>
    {
        { "tags", new List<string>() },
        { "document_types", new List<string>() },
        { "correspondents", new List<string>() },
    };
    public volatile bool Omitted; // 503 to everything
    public volatile string Wrong; // it rejects documents whose title starts like this
    public volatile int Swallow; // accept this many uploads, but do not answer any more
    public volatile int Reading = 2; // this many times the task of a new document reports "in progress"
    public volatile int Asked; // questions about tasks
    public volatile bool Hanging; // does not answer
    public string Token = "geheim";
    public string Title; // own name of this Paperless
    public bool TitleSecret; // the user may not see it
    public readonly HashSet<string> Seen = new HashSet<string>(); // all tokens that ever arrived here
    public readonly string Url;
    readonly HttpListener eventHandle = new HttpListener();

    public FakePaperless(int port)
    {
        Url = "http://localhost:" + port;
        eventHandle.Prefixes.Add(Url + "/");
        eventHandle.Start();
        new Thread(() =>
        {
            while (true)
            {
                var c = eventHandle.GetContext();
                ThreadPool.QueueUserWorkItem(x =>
                {
                    try
                    {
                        Answer(c);
                    }
                    catch (Exception)
                    {
                        try
                        {
                            c.Response.Abort();
                        }
                        catch (Exception) { }
                    }
                });
            }
        })
        {
            IsBackground = true,
        }.Start();
    }

    static string Field(string everything, string name)
    {
        var m = Regex.Match(
            everything,
            "name=\"?" + name + "\"?[^\r]*\r\n(?:[^\r]+\r\n)*\r\n(.*?)\r\n--",
            RegexOptions.Singleline
        );
        return m.Success ? m.Groups[1].Value : "";
    }

    static object Task(Document d)
    {
        return new
        {
            task_id = d.Task,
            status = d.Pending > 0 ? "started" : "success",
            result_data = (object)null,
            related_document_ids = d.Pending > 0 ? new int[0] : new[] { d.Id },
            input_data = new { overrides = new { filename = d.FilePath, title = d.Title } },
        };
    }

    void Answer(HttpListenerContext c)
    {
        string path = c.Request.Url.AbsolutePath.Replace("/api/", "").Trim('/');
        var q = c.Request.QueryString;
        object result = null;
        int code = 200;
        byte[] pure;
        using (var m = new MemoryStream())
        {
            c.Request.InputStream.CopyTo(m);
            pure = m.ToArray();
        }
        Func<IEnumerable<object>, object> list = l => new { next = (string)null, results = l.ToArray() };
        while (Hanging)
            Thread.Sleep(50);
        lock (Documents)
        {
            if (c.Request.Headers["Authorization"] != null)
                Seen.Add(c.Request.Headers["Authorization"].Replace("Token ", ""));
            if (Omitted)
                code = 503;
            else if (c.Request.Headers["Authorization"] != "Token " + Token)
                code = 401;
            else if (Names.ContainsKey(path) && c.Request.HttpMethod == "POST")
            {
                string name = Regex.Match(Encoding.UTF8.GetString(pure), "\"name\":\"([^\"]*)\"").Groups[1].Value;
                if (Names[path].Contains(name))
                    code = 400;
                else
                {
                    Names[path].Add(name);
                    result = new { id = Names[path].Count };
                }
            }
            else if (Names.ContainsKey(path))
                result = list(Names[path].Select((x, i) => new { id = i + 1, name = x }));
            else if (path == "ui_settings" && TitleSecret)
                code = 403;
            else if (path == "ui_settings")
                result = new { settings = new { app_title = Title } };
            else if (path == "documents")
                result = list(
                    Documents
                        .Where(d =>
                            d.Pending == 0
                            && (q["checksum__iexact"] == null || d.Checksum == q["checksum__iexact"])
                            && (q["title__iexact"] == null || d.Title == q["title__iexact"])
                        )
                        .Select(d => new
                        {
                            id = d.Id,
                            title = d.Title,
                            created = d.Date,
                            correspondent = d.Correspondent == 0 ? (object)null : d.Correspondent,
                        })
                );
            else if (path == "documents/post_document")
            {
                string latin = Encoding.GetEncoding(28591).GetString(pure);
                string text = Encoding.UTF8.GetString(pure);
                string title = Field(text, "title");
                if (Wrong != null && title.StartsWith(Wrong))
                    code = 400;
                else
                {
                    string pdf = Field(latin, "document");
                    int k;
                    int.TryParse(Field(text, "correspondent"), out k);
                    var d = new Document
                    {
                        Id = Documents.Count + 1,
                        Title = title,
                        Date = Field(text, "created"),
                        Correspondent = k,
                        FilePath = title + ".pdf",
                        Task = Guid.NewGuid().ToString(),
                        Pending = Reading,
                    };
                    using (var sha = SHA256.Create())
                        d.Checksum = BitConverter
                            .ToString(sha.ComputeHash(Encoding.GetEncoding(28591).GetBytes(pdf)))
                            .Replace("-", "")
                            .ToLowerInvariant();
                    Documents.Add(d);
                    if (Swallow > 0)
                    {
                        Swallow--;
                        c.Response.Abort();
                        return;
                    }
                    result = d.Task;
                }
            }
            else if (path == "tasks")
            {
                Asked++;
                var matches = Documents
                    .Where(d => q["task_id"] != null ? d.Task == q["task_id"] : d.Pending > 0 && q["status"] == "started")
                    .ToArray();
                result = list(matches.Select(Task).ToArray());
                foreach (var d in matches.Where(x => q["task_id"] != null && x.Pending > 0))
                    d.Pending--;
            }
        }
        c.Response.StatusCode = code;
        var b = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(result));
        c.Response.OutputStream.Write(b, 0, b.Length);
        c.Response.Close();
    }
}

partial class T
{
    static OutboxItem[] ItemCount(Outbox p, string stack, int figure, string title = null, string date = "")
    {
        var l = Enumerable
            .Range(1, figure)
            .Select(i => new OutboxItem
            {
                Id = stack + "-" + i.ToString("00000"),
                Stapel = stack,
                Titel = title ?? stack + " " + i,
                Datei = (title ?? stack + " " + i) + ".pdf",
                Datum = date,
                Korrespondent = date != "" ? "Erika" : "",
                Typ = "",
                Tags = new[] { "Archiv" },
                Seiten = 1,
            })
            .ToArray();
        foreach (var s in l)
            File.WriteAllText(p.PdfOf(s.Id), "%PDF " + s.Id + new string('x', 20000));
        p.Accept(l);
        return l;
    }

    static async Task<bool> Until(Func<bool> f, int seconds = 40)
    {
        for (int i = 0; i < seconds * 20 && !f(); i++)
            await Task.Delay(50);
        return f();
    }

    static bool ExactlyOnce(FakePaperless at, string stack, int figure)
    {
        lock (at.Documents)
        {
            var present = at.Documents.Where(d => d.Title.StartsWith(stack + " ")).Select(d => d.Title).ToArray();
            return present.Length == figure && present.Distinct().Count() == figure;
        }
    }

    Outbox NewOutbox(string folder, string url, string token)
    {
        var d = new Paperless { Url = url, FilePath = token };
        var p = new Outbox(folder, () => d, new SendLog(folder + @"\protokoll"));
        p.Start();
        return p;
    }

    // A process of its own: sends until it is killed
    async Task OutboxCrash(string o)
    {
        var p = NewOutbox(o + @"\ausgang-absturz", "http://localhost:18985", o + @"\ausgang.tok");
        ItemCount(p, "absturz", 120);
        await Task.Delay(60000);
    }

    async Task OutboxWindowTest(string o)
    {
        try
        {
            string tok = o + @"\fenster.tok";
            new Paperless { FilePath = tok }.Remember("geheim");
            await WindowTest(o, new FakePaperless(18986), tok);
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

    async Task OutboxTest(string o)
    {
        try
        {
            var at = new FakePaperless(18985);
            string tok = o + @"\ausgang.tok";
            new Paperless { FilePath = tok }.Remember("geheim");
            string folder = o + @"\ausgang-a";
            var p = NewOutbox(folder, at.Url, tok);
            Func<int> files = () => Directory.GetFiles(folder, "*.json").Length + Directory.GetFiles(folder, "*.pdf").Length;

            // Paperless takes long to read: the uploads do not wait for that
            at.Reading = 1000000;
            var uploading = Stopwatch.StartNew();
            ItemCount(p, "langsam", 30);
            Func<int> reads = () => p.All().Count(x => x.Stand == OutboxItem.Reading);
            Ok("uploads do not wait until Paperless has read them", await Until(() => reads() == 30), reads());
            // ten every five seconds, however long the PC takes for the uploads
            double rounds = uploading.Elapsed.TotalSeconds / 5 + 1;
            Ok("  hardly asks meanwhile", at.Asked <= 10 * rounds, at.Asked + " in " + uploading.Elapsed.TotalSeconds + " s");
            lock (at.Documents)
                foreach (var d in at.Documents)
                    d.Pending = 0;
            at.Reading = 2;
            Ok(
                "  afterwards all are done, exactly once",
                await Until(() => p.All().All(x => x.Stand == OutboxItem.Finished)) && ExactlyOnce(at, "langsam", 30),
                p.All().Count(x => x.Stand == OutboxItem.Finished)
            );
            p.HideFinished();
            lock (at.Documents)
                at.Documents.Clear();

            // Restarted in the middle: the tasks stay "started" forever
            var normally = Sender.SilentAfter;
            at.Reading = 1000000;
            ItemCount(p, "haengt", 3);
            await Until(() => reads() == 3);
            Ok("reading is not silent right away", !p.All().Any(x => x.Haengt));
            p.Retry(p.All().Select(x => x.Id).ToArray());
            Ok("  and is not sent again then", reads() == 3 && at.Documents.Count == 3, at.Documents.Count);
            Sender.SilentAfter = TimeSpan.FromSeconds(1);
            Ok("no answer for long: noticed", await Until(() => p.All().Count(x => x.Haengt) == 3), p.All().Count(x => x.Haengt));
            at.Reading = 2;
            Sender.SilentAfter = normally;
            p.Retry(p.All().Select(x => x.Id).ToArray());
            Ok("  not before the time is up", reads() == 3 && at.Documents.Count == 3, at.Documents.Count);
            Sender.SilentAfter = TimeSpan.Zero;
            p.Retry(p.All().Select(x => x.Id).ToArray());
            Sender.SilentAfter = normally;
            Ok(
                "  sent again, the old tasks are left alone",
                await Until(() => p.All().All(x => x.Stand == OutboxItem.Finished)) && at.Documents.Count == 6,
                at.Documents.Count
            );
            p.HideFinished();
            lock (at.Documents)
                at.Documents.Clear();

            var clock = Stopwatch.StartNew();
            int many = Many(200, 40);
            ItemCount(p, "viele", many);
            long into = clock.ElapsedMilliseconds;
            at.Swallow = Many(3, 1); // Paperless accepts it, the answer gets lost
            for (int i = 0; i < 6 && !await Until(() => p.All().All(x => !x.Offen), 10); i++)
                p.Resume(); // instead of waiting for the longer pause
            Ok("many documents exactly once, despite lost answers", ExactlyOnce(at, "viele", many), at.Documents.Count);
            Ok(
                "all done, folder empty",
                p.All().All(x => x.Stand == OutboxItem.Finished && x.Nummer != null) && files() == 0,
                files()
            );
            Console.WriteLine("  " + many + " documents: accept " + into + " ms, send " + clock.ElapsedMilliseconds + " ms");
            Ok("tag created once", at.Names["tags"].Count(x => x == "Archiv") == 1);

            at.Omitted = true;
            ItemCount(p, "weg", 5);
            Ok(
                "failure reported, nothing lost",
                await Until(() => p.Problem != null) && p.All().Count(x => x.Offen) == 5,
                p.Problem
            );
            at.Omitted = false;
            Ok(
                "continues by itself",
                await Until(() => p.All().All(x => !x.Offen)) && ExactlyOnce(at, "weg", 5) && p.Problem == null,
                p.Problem
            );

            at.Wrong = "schlecht 2";
            ItemCount(p, "schlecht", 4);
            await Until(() => p.All().All(x => !x.Offen));
            var corrupt = p.All().Where(x => x.Stand == OutboxItem.Error).ToArray();
            Ok(
                "one error does not hold up the others",
                corrupt.Length == 1 && corrupt[0].Titel == "schlecht 2" && !p.Paused,
                corrupt.Length
            );
            at.Wrong = null;
            p.Retry(corrupt.Select(x => x.Id).ToArray());
            await Until(() => p.All().All(x => !x.Offen));
            Ok("tried again", ExactlyOnce(at, "schlecht", 4));

            at.Wrong = "serie";
            ItemCount(p, "serie", 20);
            Ok(
                "many errors in a row: pauses",
                await Until(() => p.Paused)
                    && p.All().Count(x => x.Stand == OutboxItem.Error) == 5
                    && p.All().Count(x => x.Offen) == 15,
                p.Problem
            );
            at.Wrong = null;
            p.Retry(p.All().Select(x => x.Id).ToArray());
            await Until(() => p.All().All(x => !x.Offen));
            Ok("everything sent afterwards", ExactlyOnce(at, "serie", 20));

            ItemCount(p, "gleich1", 3, "Rechnung", "2026-01-02");
            await Until(() => p.All().All(x => !x.Offen));
            Ok(
                "same title in the same stack: no question",
                p.All().Count(x => x.Titel == "Rechnung" && x.Stand == OutboxItem.Finished) == 3
            );
            ItemCount(p, "gleich2", 1, "Rechnung", "2026-01-02");
            await Until(() => p.All().All(x => !x.Offen));
            var question = p.All().Single(x => x.Id.StartsWith("gleich2"));
            Ok(
                "same document later: question",
                question.Stand == OutboxItem.NeedsDecision && question.Meldung.Contains("Gleicher Titel"),
                question.Stand
            );
            p.Retry(new[] { question.Id });
            await Until(() => p.All().All(x => !x.Offen));
            Ok("sent anyway", TitleList(at).Count(x => x == "Rechnung") == 4);

            var second = NewOutbox(folder, at.Url, tok);
            await Task.Delay(1500);
            p.Pause();
            ItemCount(second, "zweiter", 3);
            Ok(
                "a second window does not send itself",
                !second.Responsible && await Until(() => p.All().Count(x => x.Offen) == 3, 5)
            );
            p.Finish();
            Ok(
                "takes over when the first one closes",
                await Until(() => ExactlyOnce(at, "zweiter", 3) && second.All().All(x => !x.Offen))
            );

            bool reported = false;
            second.TokenInvalid += v => reported = true;
            at.Token = "neu";
            ItemCount(second, "token", 2);
            Ok(
                "invalid token reported, documents stay",
                await Until(() => reported) && second.All().Count(x => x.Offen) == 2,
                second.Problem
            );
            await Task.Delay(50);
            new Paperless { FilePath = tok }.Remember("neu");
            Ok("continues by itself with a new token", await Until(() => ExactlyOnce(at, "token", 2)), second.Problem);
            await Until(() => second.All().All(x => !x.Offen));

            ItemCount(second, "formel", 1, "=HYPERLINK(\"x\");1");
            await Until(() => second.All().All(x => !x.Offen));
            string csv = File.ReadAllText(second.LogFile);
            Ok(
                "log complete, without formulas and token",
                csv.Contains(";angekommen;viele " + many + ";")
                    && csv.Contains(";unterbrochen;")
                    && csv.Contains(";nicht gesendet;schlecht 2;")
                    && csv.Contains("\"'=HYPERLINK(\"\"x\"\");1\"")
                    && !csv.Contains("geheim")
            );
            second.Finish();

            // Real crash in the middle of sending
            using (
                var child = Process.Start(
                    new ProcessStartInfo(o + @"\test.exe", "\"" + o + "\" outboxcrash")
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true,
                    }
                )
            )
            {
                try
                {
                    await Until(() => TitleList(at).Count(x => x.StartsWith("absturz")) >= 40);
                }
                finally
                {
                    child.Kill(); // otherwise it holds on to the test folder
                    child.WaitForExit(5000);
                }
            }
            int before = TitleList(at).Count(x => x.StartsWith("absturz"));
            var afterwards = NewOutbox(o + @"\ausgang-absturz", at.Url, tok);
            await Until(() => afterwards.All().Length > 0 && afterwards.All().All(x => !x.Offen));
            Ok(
                "continues after the crash, exactly once",
                before < 120 && ExactlyOnce(at, "absturz", 120),
                before + " " + TitleList(at).Count(x => x.StartsWith("absturz"))
            );
            afterwards.Finish();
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

    // The outbox in the editor, with a large batch
    async Task WindowTest(string o, FakePaperless at, string tok)
    {
        Service.Url = at.Url;
        Service.FilePath = tok;
        Service.Merge(null);
        await Open(o + @"\letters.pdf", ImportKind.Finished);
        Docs[0].Name = "Unterlagen";
        Outbox.Pause();
        await Send();
        Ok("window free again at once", Docs.Count == 0 && TitleText.StartsWith("✓ 1 Dokument im Postausgang"), TitleText);
        Undo();
        Ok("undo shows it as handed over", Docs.Count == 1 && Docs[0].IsSent);
        Answer.Enqueue(true);
        RemoveFromOutbox(Outbox.All());
        Ok("removed from the outbox = open again", Outbox.All().Length == 0 && !Docs[0].IsSent && Unsaved);
        await Send();
        Undo();
        Omit(Docs[0].Pages[1]);
        await WaitFor(() => Docs[0].Pages.All(s => s.Content != null));
        Docs[0].Pages[0].Content = "Gehaltsabrechnung";
        Draw();
        Docs[0].Correspondent = "Muster AG";
        Answer.Enqueue(true); // create it in Paperless
        await Send();
        Ok("remembers who it was from", RememberedValues.AllLearned().Any(x => x.Korrespondent == "Muster AG"));
        Ok("changed and sent again replaces the old one", Outbox.All().Length == 1 && Outbox.All()[0].Seiten == 2);
        int many = Many(2000, 200);
        var into = Stopwatch.StartNew();
        await Task.Run(() => ItemCount(Outbox, "archiv", many));
        Console.WriteLine("  " + many + " documents accepted in " + into.ElapsedMilliseconds + " ms");
        at.Wrong = "archiv 19"; // not "archiv 2": 20 to 29 would be ten errors in a row, then it pauses
        var clock = Stopwatch.StartNew();
        ShowOutbox();
        outboxWindow.UpdateLayout();
        long open = clock.ElapsedMilliseconds;
        Outbox.Resume();
        Func<int> done = () => Outbox.All().Count(x => x.Stand == OutboxItem.Finished);
        Ok(
            "sends, an error does not hold it up",
            await Until(() => Outbox.All().Any(x => x.Stand == OutboxItem.Error) && done() > 30),
            done()
        );
        // Uploads come first, results are only asked for every few seconds: both count as progress
        Func<string> progress = () =>
            done() + " done, " + Outbox.All().Count(x => x.Stand == OutboxItem.Reading) + " at Paperless";
        string before = progress();
        // while sending, the window must not stutter
        double longest = 0;
        for (int i = 0; i < 100; i++)
        {
            var tick = Stopwatch.StartNew();
            await Task.Delay(10);
            longest = Math.Max(longest, tick.ElapsedMilliseconds);
        }
        Console.WriteLine(
            "  " + many + " documents: window open " + open + " ms, longest stutter while sending " + longest + " ms"
        );
        string after = progress();
        Console.WriteLine("  " + before + " -> " + after);
        Ok("it was really sending meanwhile", after != before && Outbox.All().Any(x => x.Offen), before + " " + after);
        Ok("the window stays smooth with many documents", open < 1500 && longest < 250, open + " " + longest);
        Photo(outboxWindow, o + @"\j1.png");
        Photo(this, o + @"\j2.png");
        Outbox.Pause();
        await Task.Delay(500);
        Answer.Enqueue(true);
        RemoveFromOutbox(Outbox.All());
        await Until(() => Outbox.All().All(x => !x.Offen || x.Stand == OutboxItem.Reading));
        Outbox.Resume();
        await Until(() => Outbox.All().All(x => !x.Offen));
        outboxWindow.Close();
        await ClosingTest(o, at);
    }

    // Closing while something is still on its way
    async Task ClosingTest(string o, FakePaperless at)
    {
        int closed = 0;
        System.ComponentModel.CancelEventHandler stay = (s, e) =>
        {
            if (!e.Cancel)
                closed++;
            e.Cancel = true; // the test goes on
        };
        Closing += stay;
        Close();
        Ok("closing: nothing on its way, no question", closed == 1 && StillSending == 0, closed + " " + StillSending);
        at.Hanging = true;
        await Task.Run(() => ItemCount(Outbox, "schluss", 3));
        ClosingAnswer.Enqueue(null);
        Close();
        Ok(
            "  still sending: asks, cancel stays open",
            closed == 1 && StillSending == 3 && !closeWhenSent,
            closed + " " + StillSending
        );
        ClosingAnswer.Enqueue(false);
        Close();
        Ok("  close now", closed == 2);
        ClosingAnswer.Enqueue(true);
        Close();
        await Task.Delay(500);
        Ok("  wait: stays open while sending", closed == 2 && closeWhenSent, closed);
        RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = PreviewMouseDownEvent });
        Ok("  a click cancels that", !closeWhenSent);
        ClosingAnswer.Enqueue(true);
        Close();
        at.Hanging = false;
        Ok("  closes by itself once everything is sent", await Until(() => closed == 3) && Outbox.OnTheWay == 0, closed);
        bool? answer = null;
        var f = WhileSendingWindow(5, x => answer = x);
        f.Show();
        f.UpdateLayout();
        Photo(f, o + @"\j3.png");
        Click(f, "Warten und dann schließen");
        Ok("  the window gives the answer", answer == true && !f.IsVisible, answer);
        Closing -= stay;
    }
}
