// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Scan against a fake scanner: feeder, backs, flatbed, rescan, problems
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

class FakeScanner
{ // fake scanner
    public List<string> Paper = new List<string>();
    public int CongestedAfter = -1;
    public int Fetched;
    public int Deleted;
    public string Adf = null;
    public string Task = "";
    int per;
    int waitHandle;
    public int Pause = 250;
    public string Can; // "s" only feeder one side, "d" feeder both sides, "g" only flatbed; null = does not answer that
    public int CanPause;
    public int AskCan;
    public string CanXml; // whole answer, instead of Can
    public string Root = "/eSCL";
    public Func<string, int> Judge; // the job as text, returns 201 or an error
    public int TooEarly; // this many times "no more pages" although some follow
    public string JobState = ""; // of the running job
    public byte[] Image; // instead of the paper
    public int Orders;
    public string Model; // Name as the scanner itself gives it (XML)
    public int Checks; // this many times the status was requested
    readonly HttpListener l = new HttpListener();
    public string BaseUrl;

    public FakeScanner(int port)
    {
        BaseUrl = "http://localhost:" + port;
        l.Prefixes.Add(BaseUrl + "/");
        l.Start();
        new Thread(() =>
        {
            while (true)
            {
                HttpListenerContext c;
                try
                {
                    c = l.GetContext();
                }
                catch
                {
                    return;
                }
                try
                {
                    Answer(c);
                }
                catch (Exception e)
                {
                    // Without an answer the editor would wait 90 seconds, and nobody would know why
                    Console.WriteLine("  fake scanner: " + c.Request.Url.AbsolutePath + " " + e);
                    try
                    {
                        c.Response.Abort();
                    }
                    catch (Exception) { }
                }
            }
        })
        {
            IsBackground = true,
        }.Start();
    }

    void Answer(HttpListenerContext c)
    {
        string p = c.Request.Url.AbsolutePath;
        if (p.StartsWith(Root + "/"))
            p = "/eSCL" + p.Substring(Root.Length);
        else
            p = "";
        var a = c.Response;
        byte[] d = new byte[0];
        if (p == "/eSCL/ScannerStatus")
            Checks++;
        if (p == "/eSCL/ScannerStatus")
            d = System.Text.Encoding.UTF8.GetBytes(
                "<scan:S><pwg:State>Idle</pwg:State><scan:AdfState>"
                    + (Adf ?? (Paper.Count > 0 ? "ScannerAdfLoaded" : "ScannerAdfEmpty"))
                    + "</scan:AdfState><scan:Jobs><scan:JobInfo><pwg:JobUri>/eSCL/ScanJobs/7</pwg:JobUri><pwg:JobState>"
                    + (Paper.Count > 0 ? JobState : "Completed")
                    + "</pwg:JobState></scan:JobInfo></scan:Jobs></scan:S>"
            );
        else if (p == "/eSCL/ScannerCapabilities" && CanXml != null)
            d = System.Text.Encoding.UTF8.GetBytes(CanXml);
        else if (p == "/eSCL/ScannerCapabilities" && Can != null)
        {
            AskCan++;
            Thread.Sleep(CanPause);
            string adf =
                Can == "g"
                    ? ""
                    : "<scan:Adf><scan:AdfSimplexInputCaps><scan:MinWidth>1</scan:MinWidth></scan:AdfSimplexInputCaps>"
                        + (
                            Can == "d"
                                ? "<scan:AdfDuplexInputCaps><scan:MinWidth>1</scan:MinWidth></scan:AdfDuplexInputCaps>"
                                : ""
                        )
                        + "</scan:Adf>";
            d = System.Text.Encoding.UTF8.GetBytes(
                "<?xml version=\"1.0\"?><scan:ScannerCapabilities>"
                    + (Model == null ? "" : "<pwg:MakeAndModel>" + Model + "</pwg:MakeAndModel>")
                    + "<scan:Platen><scan:PlatenInputCaps/></scan:Platen>"
                    + adf
                    + "</scan:ScannerCapabilities>"
            );
        }
        else if (p == "/eSCL/ScanJobs")
        {
            Task = new StreamReader(c.Request.InputStream).ReadToEnd();
            per = 0;
            waitHandle = 1;
            Orders++;
            a.StatusCode = Judge == null ? 201 : Judge(Task);
            a.Headers["Location"] = "http://anderer-name.local" + Root + "/ScanJobs/7";
        }
        else if (c.Request.HttpMethod == "DELETE")
            Deleted++;
        else if (p == "/eSCL/ScanJobs/7/NextDocument")
        {
            if (per == CongestedAfter)
            {
                Adf = "ScannerAdfJam";
                CongestedAfter = -1;
                a.StatusCode = 409;
            }
            else if (waitHandle-- > 0)
                a.StatusCode = 503;
            else if (per > 0 && TooEarly > 0)
            {
                TooEarly--;
                a.StatusCode = 404;
            }
            else if (Paper.Count == 0)
                a.StatusCode = 404;
            else
            {
                Thread.Sleep(Pause);
                d = Image ?? File.ReadAllBytes(Paper[0]);
                Paper.RemoveAt(0);
                per++;
                Fetched++;
                a.ContentType = "image/jpeg";
            }
        }
        else
            a.StatusCode = 404;
        a.OutputStream.Write(d, 0, d.Length);
        a.Close();
    }
}

partial class T
{
    bool Visible()
    {
        if (newTile == null || view.ScrollableHeight < 50)
            return false;
        double y = newTile.TransformToAncestor(view).Transform(new System.Windows.Point(0, 0)).Y;
        return y > -5 && y < view.ViewportHeight - 50;
    }

    FakeScanner at;

    void Put(string o, params string[] n)
    {
        at.Paper.AddRange(n.Select(x => o + "\\" + x + ".jpg"));
        at.Adf = null;
    }

    // Which original is it? By the text on the page
    string Sequence()
    {
        return string.Join(
            " | ",
            Docs.Select(d =>
                string.Join(
                    ",",
                    d.Pages.Select(s =>
                        (s.Omitted ? "-" : "") + s.Text.Replace("Blatt ", "").Replace(" vorne", "v").Replace(" hinten", "h")
                    )
                )
            )
        );
    }

    async Task Scans(string o, string part)
    {
        try
        {
            TargetFolder = o + @"\target1";
            at = new FakeScanner(part == "scan1" ? 18991 : 18992);
            Device = new Scanner { BaseUrl = at.BaseUrl };
            if (part == "scan1")
            {
                await ScanFeeder();
                Ok("empty feeder reported", Last.Contains("kein Papier") && Docs.Count == 0 && !Unsaved, Last);
                Put(o, "v1", "v2", "v3");
                var t = ScanFeeder();
                while (at.Fetched < 2 || Docs.Count == 0 || Docs[0].Pages.Count < 2)
                    await Task.Delay(30);
                Ok("pages appear while scanning", IsScanning && Docs[0].Pages.Count == 2, Docs[0].Pages.Count);
                Split(Docs[0].Pages[1]);
                Photo(this, o + @"\f1.png");
                await t;
                Ok("split meanwhile, the rest follows", Sequence() == "1v | 2v,3v", Sequence());
                Ok(
                    "job: feeder, 300, color",
                    at.Task.Contains(">Feeder<") && at.Task.Contains(">300<") && at.Task.Contains("RGB24"),
                    at.Task
                );
                Put(o, "r1", "r2", "r3");
                int before = at.Fetched;
                Height = 480;
                size.Value = 240;
                UpdateLayout();
                view.ScrollToTop();
                UpdateLayout();
                var tr = ScanBacks();
                while (Backs < 1)
                    await Task.Delay(20);
                Ok("the view moves to the first back", IsScanning && Visible(), view.VerticalOffset);
                Photo(this, o + @"\h2.png");
                view.ScrollToTop();
                UpdateLayout();
                while (Backs < 2)
                    await Task.Delay(20);
                Ok("scrolled by hand = stays there", view.VerticalOffset < 1, view.VerticalOffset);
                await tr;
                Ok("backs assigned", Sequence() == "1v,1h | 2v,2h,3v,-3h" && Fronts.Count == 0, Sequence());
                Answer.Enqueue(false);
                Undo();
                Ok("undoing a scan asks", Sequence().Contains("3h"), Sequence());
                Docs[0].Name = "A";
                Docs[1].Name = "B";
                await Save();
                Ok(
                    "two PDFs, window empty",
                    Directory.GetFiles(TargetFolder).Length == 2
                        && Docs.Count == 0
                        && TitleText.StartsWith("✓ 2 Dokumente gespeichert"),
                    TitleText
                );
                var za = ReadFrom(TargetFolder + @"\B.pdf", o);
                Ok("B has 3 pages in A4", za == "3 Seiten 2480x3508", za);
                Undo();
                Ok("saved ones brought back", Sequence() == "1v,1h | 2v,2h,3v,-3h", Sequence());
                Clear();
                Ok("step: empty", TitleText == "Stapel in den Einzug legen", TitleText);
                Put(o, "v1", "v2", "v3");
                await ScanFeeder();
                Ok(
                    "step: the stack can be used at once",
                    TitleText == "1 Dokument, 3 Seiten" && Blue() == "Speichern",
                    TitleText + Blue()
                );
                Photo(this, o + @"\f4.png");
                Last = "";
                await Save();
                Ok("without backs: save without asking", Docs.Count == 0 && Last == "", Last);
                Undo();
                Ok("brought back, backs still possible", Sequence() == "1v,2v,3v" && Fronts.Count == 3, Sequence());
                Put(o, "r1", "r2", "r3");
                await ScanBacks();
                Ok("step: done", TitleText == "1 Dokument, 5 Seiten (1 weggelassen)", TitleText);
                var vh = Docs[0].Pages.ToList();
                Split(Docs[0].Pages[2]);
                ReverseBacks();
                Ok(
                    "backs reversed, also after splitting",
                    Docs[0].Pages[1] == vh[5]
                        && Docs[1].Pages[1] == vh[3]
                        && Docs[1].Pages[3] == vh[1]
                        && Sequence() == "1v,-1h | 2v,2h,3v,3h",
                    Sequence()
                );
                Ok(
                    "origin with one stack",
                    Chip(Docs[0].Pages[1]) == "" && Docs[0].Pages[1].Origin == "1. Scan, Blatt 1 hinten",
                    Docs[0].Pages[1].Origin
                );
                Undo();
                Ok("reversing undone", Docs[0].Pages[1] == vh[1] && Sequence() == "1v,1h | 2v,2h,3v,-3h", Sequence());
                Undo();
                Answer.Enqueue(true);
                Undo();
                Ok("backs undone", Sequence() == "1v,2v,3v" && Fronts.Count == 3 && Backs == 0, Sequence());
                await Rescan(Docs[0], Docs[0].Pages[0], null, true);
                Ok("from the flatbed without an original", Last.Contains("Seite") || Last.Contains("Fehler"), Last);
                await PdfAndStackTest(o);
            }
            else
            {
                Put(o, "v1", "v2", "v3");
                at.CongestedAfter = 2;
                await ScanFeeder();
                Ok(
                    "jam: 2 pages kept",
                    Sequence() == "1v,2v" && Last.Contains("Papierstau") && Last.Contains("weiterscannen"),
                    Sequence() + Last
                );
                await ScanFeeder();
                Ok("jam not cleared yet", Last.Contains("Papierstau") && Sequence() == "1v,2v", Last);
                at.Adf = null;
                Photo(this, o + @"\f2.png");
                await ScanFeeder();
                Ok("scan resumed", Sequence() == "1v,2v,3v", Sequence());
                Put(o, "r1", "r2", "r3");
                at.CongestedAfter = 1;
                await ScanBacks();
                Ok("jam with backs", Sequence() == "1v,2v,3v,-3h" && Backs == 1, Sequence());
                at.Adf = null;
                Photo(this, o + @"\f3.png");
                await ScanBacks();
                Ok("scan of the backs resumed", Sequence() == "1v,1h,2v,2h,3v,-3h" && Fronts.Count == 0, Sequence());
                Put(o, "v2");
                await Rescan(Docs[0], Docs[0].Pages[1], null, false);
                Ok("page in between", Sequence() == "1v,1h,nachgescannt,2v,2h,3v,-3h", Sequence());
                Put(o, "v1");
                var old = Docs[0].Pages[3];
                await Rescan(Docs[0], null, old, true);
                Ok(
                    "page replaced, from the flatbed",
                    Sequence() == "1v,1h,nachgescannt,2v,2h,3v,-3h" && Docs[0].Pages[3] != old && at.Task.Contains(">Platen<"),
                    Sequence()
                );
                Docs.Clear();
                Put(o, "v1", "v3");
                await ScanFeeder();
                Put(o, "v2");
                await Rescan(Docs[0], Docs[0].Pages[0], null, false);
                Ok("missing front, renumbered", Sequence() == "1v,2v,3v" && Fronts.Count == 3, Sequence());
                Ok(
                    "printer checked: answers, does not answer",
                    ScannerCheck("localhost:18992") == "✓ " && ScannerCheck("localhost:1") == "✗",
                    ScannerCheck("localhost:18992")
                );
                Put(o, "r1", "r3");
                await ScanBacks();
                Ok("one back too few reported", Last.Contains("2 von 3") && Backs == 2, Last);
                Answer.Enqueue(true);
                Undo();
                Put(o, "r1", "r2", "r3", "r3");
                Answer.Enqueue(false); // r1 is blank, it could be left out
                await ScanBacks();
                Ok("one too many reported", Last.Contains("4 Rückseiten"), Last);
                at.Paper.Clear();
                Put(o, "v1", "v2", "v3");
                Fronts.Clear();
                Backs = 0;
                Docs.Clear();
                var t = ScanFeeder();
                while (Docs.Count == 0)
                    await Task.Delay(20);
                typeof(Editor)
                    .GetField("stopRequested", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .SetValue(this, true);
                await t;
                Ok("paused, job ended", Docs[0].Pages.Count < 3 && at.Deleted > 0, Docs[0].Pages.Count);
                Fronts.Clear();
                Backs = 0;
                Docs.Clear();
                at.Paper.Clear();
                foreach (bool fresh in new[] { false, false, true })
                {
                    Put(o, "v1");
                    await ScanFlatbed(fresh);
                }
                Ok("from the flatbed: only asked the first time", AskFlatbed == 1, AskFlatbed);
                WriteConfig(Current());
                Ok("not after the next start either", File.ReadAllText(ConfigFile).Contains("glasbekannt=1"));
                flatbedKnown = false;
                int gf = AskFlatbed;
                int gh = at.Fetched;
                Flatbed = false;
                Put(o, "v1");
                await ScanFlatbed(true);
                Flatbed = true;
                Ok("from the flatbed: no scan without confirming", AskFlatbed == gf + 1 && at.Fetched == gh);
                at.Paper.Clear();
                Show(FlatbedWindow());
                Photo(Preview, o + @"\g9.png");
                Preview.Close();
                Ok(
                    "from the flatbed: append and new document",
                    Sequence() == "vom Glas,vom Glas | vom Glas" && at.Task.Contains(">Platen<") && Fronts.Count == 0,
                    Sequence()
                );
                Ok("printer by address", Scanner.Search("localhost:18992") != null && Scanner.Search("Gibt es nicht") == null);
                var bk = Scanner.FromWindows();
                Ok("printer from Windows", bk.All(x => x.Item1 != "" && Scanner.IsAddress(x.Item2)), bk.Count);
                Ok("unknown printer rejected", Umlauts(TargetFolder, Service.Url, "", "Mein Drucker", true, false) != null);
                Ok(
                    "printer applied",
                    Umlauts(TargetFolder, Service.Url, "", "localhost:18992", true, false) == null && Device == null
                );
                Put(o, "v1");
                await ScanFlatbed(true);
                Ok("chosen printer is used", Docs.Count == 3 && Device.BaseUrl == at.BaseUrl, Last);
            }
        }
        catch (Exception e)
        {
            failures++;
            Console.WriteLine("ABORTED " + e);
        }
        Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        IsScanning = false;
        Unsaved = false;
        Close();
    }

    string ReadFrom(string pdf, string o)
    {
        string z = o + @"\lies";
        Directory.CreateDirectory(z);
        var p = System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo(Naps2, "-n 0 -i \"" + pdf + "\" -o \"" + z + "\\x_$(nn).jpg\" -f")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            }
        );
        p.WaitForExit();
        var f = Directory.GetFiles(z);
        using (var b = new System.Drawing.Bitmap(f[0]))
            return f.Length + " Seiten " + b.Width + "x" + b.Height;
    }
}
