// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Several Paperless connections: own outboxes, switching, changing, deleting, certificates
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

// Paperless with a self-signed certificate: only empty lists
class FakeHttps
{
    public readonly string Url;
    public X509Certificate2 Certificate;
    public readonly List<string> Seen = new List<string>();

    public FakeHttps(int port)
    {
        Url = "https://localhost:" + port;
        Certificate = New();
        var eventHandle = new TcpListener(IPAddress.Loopback, port);
        eventHandle.Start();
        new Thread(() =>
        {
            while (true)
            {
                var c = eventHandle.AcceptTcpClient();
                ThreadPool.QueueUserWorkItem(x =>
                {
                    try
                    {
                        using (c)
                        using (var s = new SslStream(c.GetStream()))
                        {
                            s.AuthenticateAsServer(Certificate, false, SslProtocols.Tls12, false);
                            var r = new StreamReader(s);
                            for (string z = r.ReadLine(); !string.IsNullOrEmpty(z); z = r.ReadLine())
                                if (z.StartsWith("Authorization"))
                                    lock (Seen)
                                        Seen.Add(z);
                            string t = "{\"next\":null,\"results\":[]}";
                            var b = Encoding.ASCII.GetBytes(
                                "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nConnection: close\r\nContent-Length: "
                                    + t.Length
                                    + "\r\n\r\n"
                                    + t
                            );
                            s.Write(b, 0, b.Length);
                        }
                    }
                    catch (Exception) { }
                });
            }
        })
        {
            IsBackground = true,
        }.Start();
    }

    public static X509Certificate2 New()
    {
        using (var rsa = RSA.Create())
        {
            var a = new CertificateRequest("CN=paperless.example.com", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using (var z = a.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddYears(5)))
                return new X509Certificate2(z.Export(X509ContentType.Pfx, "x"), "x");
        }
    }
}

partial class T
{
    static string[] TitleList(FakePaperless a)
    {
        lock (a.Documents)
            return a.Documents.Select(d => d.Title).ToArray();
    }

    // Like "Übernehmen" in the settings
    string Change(Action<SettingsInput> what)
    {
        var a = Current();
        what(a);
        return Apply(a);
    }

    string DisplayLabel()
    {
        return connectionButton.Visibility != Visibility.Visible
            ? ""
            : string.Join(
                "",
                ((TextBlock)connectionButton.Content).Inlines.OfType<System.Windows.Documents.Run>().Select(x => x.Text)
            );
    }

    void Click()
    {
        connectionButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    static ConnectionInput Inputs(string name, string url, string token)
    {
        return new ConnectionInput
        {
            Id = Connection.NewId(),
            Name = name,
            Url = url,
            Token = token,
        };
    }

    async Task ConnectionTest(string o)
    {
        // beside this window others are created that are never shown
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        try
        {
            var a = new FakePaperless(18987) { Token = "token-a" };
            var b = new FakePaperless(18983) { Token = "token-b" };
            a.Names["correspondents"].AddRange(new[] { "Erika", "Stadtwerke" });
            b.Names["correspondents"].Add("Nur im Test");
            await SenderTest(o, a, b);
            var own = new T
            {
                ConfigFile = o + @"\z\einstellungen.txt",
                OutboxFolder = o + @"\z\ausgang",
                Left = -9000,
                ShowInTaskbar = false,
                ShowActivated = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            own.Service.FilePath = o + @"\z\token.dat";
            Directory.CreateDirectory(o + @"\z");
            own.Continue();
            own.Show();
            await own.ConditionTest(o, a);
            own.Close();
            await SwitchTest(o, a, b);
            await CertificateTest(o);
            await ImagesTest(o);
        }
        catch (Exception e)
        {
            failures++;
            Console.WriteLine("ABORTED " + e);
        }
        Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        Unsaved = false;
        ShutDown();
        Close();
        Environment.Exit(0); // the windows never shown cannot be closed properly
    }

    // The outbox on its own
    async Task SenderTest(string o, FakePaperless a, FakePaperless b)
    {
        string folder = o + @"\ausgang-v";
        var present = new Paperless { Url = a.Url, FilePath = o + @"\va.tok" };
        var db = new Paperless { Url = b.Url, FilePath = o + @"\vb.tok" };
        present.Remember("token-a");
        db.Remember("token-b");
        string kb = Connection.NewId();
        // from before 1.0.0: the field is missing
        Directory.CreateDirectory(folder);
        File.WriteAllText(folder + @"\alt-1.pdf", "%PDF alt");
        File.WriteAllText(
            folder + @"\alt-1.json",
            "{\"Id\":\"alt-1\",\"Stand\":\"wartet\",\"Titel\":\"alt 1\",\"Datei\":\"alt 1.pdf\",\"Datum\":\"\",\"Korrespondent\":\"\",\"Typ\":\"\",\"Tags\":[],\"Seiten\":1,\"Stapel\":\"alt\",\"Bekannt\":[]}"
        );
        var p = new Outbox(folder, new SendLog(folder + @"\protokoll"));
        p.Add(Connection.First, () => present, () => "Zuhause");
        p.Add(kb, () => db, () => "Test");
        a.Hanging = true;
        p.Start();
        Func<string, int, string, OutboxItem[]> send = (stack, figure, destination) =>
        {
            var l = Enumerable
                .Range(1, figure)
                .Select(i => new OutboxItem
                {
                    Id = stack + "-" + i.ToString("00000"),
                    Verbindung = destination,
                    Verbindungsname = "Test",
                    Stapel = stack,
                    Titel = stack + " " + i,
                    Datei = stack + " " + i + ".pdf",
                    Datum = "",
                    Korrespondent = "",
                    Typ = "",
                    Tags = new string[0],
                    Seiten = 1,
                })
                .ToArray();
            foreach (var s in l)
                File.WriteAllText(p.PdfOf(s), "%PDF " + s.Id);
            p.Accept(l);
            return l;
        };
        send("fuer-a", 5, Connection.First);
        send("fuer-b", 5, kb);
        Ok("one hangs: the other one still sends", await Until(() => ExactlyOnce(b, "fuer-b", 5), 15));
        a.Omitted = true;
        a.Hanging = false;
        Ok(
            "the problem only names the connection concerned",
            await Until(() => p.Problem != null, 15) && p.Problem.StartsWith("Zuhause: ") && !p.Problem.Contains("Test:"),
            p.Problem
        );
        send("spaeter-b", 3, kb);
        Ok("one has a problem: the other one still sends", await Until(() => ExactlyOnce(b, "spaeter-b", 3), 15));
        // Versions before 1.0.0 only reads *.json right in the folder
        p.Pause();
        await Task.Delay(300);
        send("warten-b", 2, kb);
        Ok(
            "a version before 1.0.0 only sees what is for the first one",
            Directory.GetFiles(folder, "*.json").Length == 6
                && Directory.GetFiles(folder, "*.json").All(x => !File.ReadAllText(x).Contains(kb))
        );
        bool reportedAs = false;
        try
        {
            var wrong = new OutboxItem
            {
                Id = "x",
                Verbindung = kb,
                Tags = new string[0],
            };
            File.WriteAllText(p.PdfOf("x"), "liegt bei der ersten");
            p.Accept(new[] { wrong });
        }
        catch (InvalidOperationException)
        {
            reportedAs = true;
        }
        Ok("wrong compartment is rejected", reportedAs && p.All().All(x => x.Id != "x"));
        a.Omitted = false;
        p.Resume();
        await Until(() => p.All().All(x => !x.Offen));
        Ok(
            "everything exactly where it should go",
            ExactlyOnce(a, "fuer-a", 5)
                && ExactlyOnce(a, "alt", 1)
                && ExactlyOnce(b, "warten-b", 2)
                && a.Documents.Count == 6
                && b.Documents.Count == 10,
            string.Join(",", TitleList(a)) + " / " + string.Join(",", TitleList(b))
        );
        Ok(
            "token only to its own address",
            a.Seen.SetEquals(new[] { "token-a" }) && b.Seen.SetEquals(new[] { "token-b" }),
            string.Join(",", a.Seen.Concat(b.Seen))
        );
        var csv = File.ReadAllLines(p.LogFile);
        Ok(
            "the log names the destination",
            csv[0].EndsWith(";Verbindung")
                && csv.Any(x => x.Contains(";angekommen;fuer-b 1;") && x.EndsWith("Test (" + b.Url + ")"))
                && csv.Any(x => x.Contains(";unterbrochen;") && x.EndsWith("Zuhause (" + a.Url + ")"))
                && !csv.Any(x => x.Contains("token-")),
            csv[0]
        );
        // a wrong token here does not hold up the other one and is reported with its connection
        string reported = null;
        p.TokenInvalid += v => reported = v;
        b.Token = "anders";
        send("tok-b", 1, kb);
        send("tok-a", 1, Connection.First);
        Ok(
            "a wrong token only affects one",
            await Until(() => reported != null && ExactlyOnce(a, "tok-a", 1), 15) && reported == kb,
            reported
        );
        b.Token = "token-b";
        p.Finish();
        var q = new Outbox(folder, new SendLog(folder + @"\protokoll"));
        var without = q.Orphaned(new[] { Connection.First });
        Ok("items waiting without a connection are noticed", without.Count == 1 && without[kb] == "Test", without.Count);
        Ok("known ones are not orphaned", q.Orphaned(new[] { Connection.First, kb }).Count == 0);
        a.Documents.Clear();
        b.Documents.Clear();
        a.Seen.Clear();
        b.Seen.Clear();

        // Log: a second connection is added in the middle of the month
        var log = new SendLog(o + @"\log");
        log.Write("vorher", (OutboxItem)null, "", "Zuhause");
        bool withoutColumn = !File.ReadAllText(log.FilePath).Contains("Verbindung");
        log.WithConnection = true;
        log.Write("nachher", (OutboxItem)null, "", "Test");
        var lines = File.ReadAllLines(log.FilePath);
        Ok(
            "log: the column only with two connections or more",
            withoutColumn && lines.Length == 3 && lines[0].EndsWith(";Verbindung") && lines[2].EndsWith(";Test"),
            string.Join(" | ", lines)
        );
    }

    // The connected Paperless at the top right
    async Task ConditionTest(string o, FakePaperless a)
    {
        var home = new[]
        {
            "https://paperless.example.com",
            "http://localhost:8000",
            "http://127.0.0.1",
            "http://192.168.1.5:8000",
            "http://10.0.0.2",
            "http://172.20.1.1",
            "http://100.100.1.1",
            "http://nas",
            "http://nas.local",
            "http://nas.fritz.box:8000",
            "http://[fe80::1]",
            "http://[fd00::5]:8000",
            "",
            null,
        }.Where(Connection.Unprotected);
        Ok("own network or encrypted: no warning", !home.Any(), string.Join(" ", home));
        var outside = new[]
        {
            "http://paperless.example.com",
            "http://203.0.113.7:8000",
            "http://172.32.0.1",
            "http://[2001:db8::1]",
        };
        Ok("unencrypted over the internet: warning", outside.All(Connection.Unprotected));
        Change(x => x.Url = "");
        Draw();
        Ok("no Paperless: nothing to see", DisplayLabel() == "", DisplayLabel());
        Change(x => x.Url = a.Url);
        Draw();
        Ok("token is missing", DisplayLabel().EndsWith("  Token fehlt"), DisplayLabel());
        string name = a.Url.Replace("http://", "");
        Change(x => x.Token = "token-a");
        Draw();
        Ok("no name given = host, connecting", DisplayLabel() == "●  " + name + "  wird verbunden …", DisplayLabel());
        Photo(this, o + @"\k0.png");
        await LoadConnections();
        await Until(() => DisplayLabel().EndsWith("  verbunden"), 5);
        Ok("connected", DisplayLabel() == "●  " + name + "  verbunden", DisplayLabel());
        double top = connectionButton.TranslatePoint(new Point(), this).Y;
        Photo(this, o + @"\l1.png");
        Click();
        Ok("one connection: a click opens Paperless", browser == a.Url);

        // The outbox notices it when sending, without a request of its own
        await Open(o + @"\letters.pdf", ImportKind.Finished);
        await WaitFor(() => Docs[0].Pages.All(s => s.Content != null));
        Docs[0].Correspondent = Docs[0].Type = "";
        Docs[0].Tags.Clear();
        a.Omitted = true;
        await Send();
        Ok(
            "a problem while sending shows at once, reason in the tooltip",
            await Until(() => DisplayLabel().EndsWith("  nicht erreichbar"), 15)
                && ((string)connectionButton.ToolTip).Contains("503"),
            DisplayLabel()
        );
        Width = 900;
        Photo(this, o + @"\l2.png");
        Ok("nothing jumps", connectionButton.TranslatePoint(new Point(), this).Y == top);
        Width = 1240;
        a.Omitted = false;
        Outbox.Resume();
        Ok("back again", await Until(() => DisplayLabel().EndsWith("  verbunden"), 15), DisplayLabel());
        await Until(() => Outbox.All().All(x => !x.Offen));
        a.Token = "anders";
        await FetchLists(Connections.Active);
        Ok("token invalid", await Until(() => DisplayLabel().EndsWith("  Token ungültig"), 5), DisplayLabel());
        a.Token = "token-a";
        await Task.Run(() => PaperlessCheck("http://localhost:1", "x"));
        await Task.Delay(200);
        Ok("testing another address does not change the display", DisplayLabel().EndsWith("  Token ungültig"), DisplayLabel());

        // An answer from before the change no longer counts
        var status = new ConnectionStatus();
        int old = status.Round;
        status.Restart();
        status.Set(old, ConnectionStatus.State.Connected, null, null);
        Ok("a late answer does not count", status.Current == ConnectionStatus.State.Pending);

        Unsaved = false;
        a.Documents.Clear();
        a.Seen.Clear();
    }

    // In the editor: switch while something is waiting
    async Task SwitchTest(string o, FakePaperless a, FakePaperless b)
    {
        // State from before 1.0.0: only address and token.dat
        ConfigFile = o + @"\v\einstellungen.txt";
        OutboxFolder = o + @"\v\ausgang";
        Directory.CreateDirectory(o + @"\v");
        File.WriteAllLines(ConfigFile, new[] { "ordner=" + o, "paperless=" + a.Url, "neueres=bleibt" });
        Service.FilePath = o + @"\v\token.dat";
        Service.Remember("token-a");
        ReadConfig();
        Ok(
            "an existing address is the first connection",
            !Connections.Several && Connections.Active.Id == Connection.First && Service.Url == a.Url && Service.Ready
        );
        Continue();
        await Task.Run(() => Service.Merge(null));
        Draw();
        Ok(
            "only one: name and status, the send button as before",
            DisplayLabel().EndsWith("  verbunden")
                && DisplayLabel().Contains("localhost:")
                && !DisplayLabel().Contains("▾")
                && Children<Button>(this).Any(x => "An Paperless senden".Equals(x.Content))
        );

        string message = Change(x => x.Connections.Add(Inputs("Test", b.Url, "token-b")));
        var second = Connections.All.Last();
        Ok(
            "second one created, the first stays active",
            message == null && Connections.All.Length == 2 && Service.Url == a.Url,
            message
        );
        Ok(
            "token encrypted, one file per connection",
            File.Exists(second.Service.FilePath)
                && second.Service.FilePath != Service.FilePath
                && !Encoding.ASCII.GetString(File.ReadAllBytes(second.Service.FilePath)).Contains("token-b")
                && !File.ReadAllText(o + @"\v\einstellungen.verbindungen.json").Contains("token-b")
        );
        Ok(
            "same names rejected",
            Change(x => x.Connections.Add(Inputs("test", "http://localhost:1", "x"))) != null && Connections.All.Length == 2
        );
        Ok(
            "empty connection is not created",
            Change(x => x.Connections.Add(Inputs("", "", ""))) == null && Connections.All.Length == 2
        );

        // Failure of A while something is waiting
        await Open(o + @"\letters.pdf", ImportKind.Finished);
        await WaitFor(() => Docs[0].Pages.All(s => s.Content != null));
        Docs[0].Name = "Fuer Zuhause";
        Docs[0].Title = "Fuer Zuhause";
        Docs[0].Correspondent = "Erika";
        a.Omitted = true;
        await Send();
        await Until(() => Outbox.Problem != null);
        await SetConnection(second);
        Ok(
            "switched, lists loaded again",
            Service == second.Service && Service.Lists["correspondents"].ContainsKey("Nur im Test")
        );
        Ok(
            "the destination is on the button",
            Children<Button>(this).Any(x => "An Test senden".Equals(x.Content)) && DisplayLabel() == "●  Test  verbunden  ▾"
        );
        var menu = ConnectionMenu();
        var points = menu.Items.OfType<MenuItem>().ToArray();
        Ok(
            "two connections: choice for switching",
            points.Length == 4
                && points[1].IsChecked
                && !points[0].IsChecked
                && "Im Browser öffnen".Equals(points[2].Header)
                && "Verbindungen bearbeiten …".Equals(points[3].Header)
        );
        points[2].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Ok("open in browser: the active one", browser == b.Url, browser);
        Ok(
            "what is waiting stays with the first one",
            Outbox.WaitingCount(Connection.First) == 1 && Outbox.WaitingCount(second.Id) == 0
        );
        await Open(o + @"\letters.pdf", ImportKind.Finished);
        await WaitFor(() => Docs[0].Pages.All(s => s.Content != null));
        Docs[0].Name = "Fuer Test";
        Docs[0].Title = "Fuer Test";
        Docs[0].Correspondent = "Von Hand";
        Docs[0].Type = "";
        Docs[0].Tags.Clear();
        await SetConnection(Connections.All[0]);
        await SetConnection(second);
        Ok(
            "what was entered stays when switching",
            Docs[0].Correspondent == "Von Hand" && Docs[0].Title == "Fuer Test",
            Docs[0].Correspondent
        );
        Photo(this, o + @"\k9.png");
        Answer.Enqueue(true);
        await Send();
        Ok(
            "the second one sends although the first has a problem",
            await Until(() => TitleList(b).Contains("Fuer Test"), 15),
            Outbox.Problem
        );
        Ok("nothing in the wrong place", !TitleList(b).Contains("Fuer Zuhause") && TitleList(a).Length == 0);
        ShowOutbox();
        Photo(outboxWindow, o + @"\k1.png");

        // Exit and restart while it is still waiting
        var fresh = new T { ConfigFile = ConfigFile, OutboxFolder = OutboxFolder };
        fresh.Service.FilePath = o + @"\v\token.dat";
        fresh.ReadConfig();
        Ok(
            "after the restart: both there, the second active",
            fresh.Connections.All.Length == 2
                && fresh.Connections.Active.Id == second.Id
                && fresh.Service.Url == b.Url
                && fresh.Service.Ready,
            fresh.Connections.All.Length
        );
        a.Omitted = false;
        await Until(() => TitleList(a).Contains("Fuer Zuhause"), 60);
        await Until(() => Outbox.All().All(x => !x.Offen));
        Ok(
            "switched while something is waiting: still arrives in the right place",
            TitleList(a).SequenceEqual(new[] { "Fuer Zuhause" }) && TitleList(b).SequenceEqual(new[] { "Fuer Test" }),
            string.Join(",", TitleList(a)) + " / " + string.Join(",", TitleList(b))
        );
        Ok("every token only at its Paperless", a.Seen.SetEquals(new[] { "token-a" }) && b.Seen.SetEquals(new[] { "token-b" }));
        outboxWindow.Close();

        // Versions before 1.0.0 only knows these two
        Ok(
            "a version before 1.0.0 still starts with the first one",
            File.ReadAllLines(ConfigFile).Contains("paperless=" + a.Url)
                && File.ReadAllLines(ConfigFile).Contains("neueres=bleibt")
                && Encoding.UTF8.GetString(
                    ProtectedData.Unprotect(File.ReadAllBytes(o + @"\v\token.dat"), null, DataProtectionScope.CurrentUser)
                ) == "token-a"
        );

        // Unknown values from a newer version stay in the file
        string json = o + @"\v\einstellungen.verbindungen.json";
        File.WriteAllText(json, File.ReadAllText(json).Replace("\"Name\":\"Test\"", "\"Name\":\"Test\",\"Regeln\":[1,2]"));
        ReadConfig();
        Change(x => x.Connections[1].Name = "Umbenannt");
        Ok(
            "renamed, same id, unknown values stay",
            Connections.All[1].Id == second.Id
                && Connections.All[1].DisplayName == "Umbenannt"
                && File.ReadAllText(json).Contains("\"Regeln\":[1,2]")
        );

        // New address without a new token
        b.Seen.Clear();
        a.Seen.Clear();
        await SetConnection(Connections.All[0]);
        a.Seen.Clear();
        string test = await Task.Run(() => PaperlessCheck(b.Url, ""));
        Ok(
            "new address without a token: notice, the old one does not go there",
            test.StartsWith("✗ Token: Neue Adresse") && b.Seen.Count == 0,
            test
        );
        Change(x => x.Url = b.Url);
        Ok("the old token is not valid at the new address", !Service.Ready && Service.HasToken && Service.Lists == null);
        fresh = new T { ConfigFile = ConfigFile };
        fresh.Service.FilePath = o + @"\v\token.dat";
        fresh.ReadConfig();
        Ok("not after a restart either", fresh.Service.Url == b.Url && !fresh.Service.Ready);
        Change(x => x.Url = a.Url);
        Ok("back to the old address: valid again", Service.Ready);
        Ok("no foreign token anywhere", b.Seen.Count == 0, string.Join(",", b.Seen));

        // Change address and token while something is waiting
        Outbox.Pause();
        var list = new[]
        {
            new OutboxItem
            {
                Id = "z-1",
                Verbindung = second.Id,
                Verbindungsname = "Umbenannt",
                Titel = "Wartet",
                Datei = "Wartet.pdf",
                Datum = "",
                Korrespondent = "",
                Typ = "",
                Tags = new string[0],
                Stapel = "z",
            },
        };
        File.WriteAllText(Outbox.PdfOf(list[0]), "%PDF wartet");
        Outbox.Accept(list);
        var changed = Current().Connections;
        changed[1].Url = "http://localhost:1";
        changed[1].Token = "x";
        Answer.Enqueue(false);
        Ok(
            "new address while something is waiting: question",
            !NewAddressAllowed(changed[1]) && Last.StartsWith("Ist das dasselbe Paperless?"),
            Last
        );

        // Delete
        Answer.Enqueue(false);
        Ok(
            "deleting with something waiting asks",
            !AskDeleteConnection(second) && Last.StartsWith("„Umbenannt“ löschen?") && Last.Contains(": 1."),
            Last
        );
        Answer.Enqueue(true);
        Ok(
            "deleting with nothing waiting: question with the name, without a number",
            AskDeleteConnection(Connections.All[0])
                && Last.StartsWith("„" + Connections.All[0].DisplayName + "“ löschen?")
                && !Last.Contains("Postausgang"),
            Last
        );
        string slot = Path.GetDirectoryName(Outbox.PdfOf(list[0]));
        string tok = second.Service.FilePath;
        Change(x => x.Connections.RemoveAt(1));
        Ok(
            "deleted: waiting items, token and folder gone",
            !Connections.Several && !File.Exists(tok) && !Directory.Exists(slot) && Outbox.All().All(x => x.Kennung != second.Id)
        );
        Draw();
        Ok("only one again: no choice any more", !DisplayLabel().Contains("▾"), DisplayLabel());
        Outbox.Resume();

        // Delete the first: the other one stays, a version before 1.0.0 then finds none
        Change(x => x.Connections.Add(Inputs("Test", b.Url, "token-b")));
        Change(x => x.Connections.RemoveAt(0));
        Ok(
            "first one deleted, the other becomes active",
            Connections.All.Length == 1 && Service.Url == b.Url && !File.Exists(o + @"\v\token.dat")
        );
        fresh = new T { ConfigFile = ConfigFile };
        fresh.Service.FilePath = o + @"\v\token.dat";
        fresh.ReadConfig();
        Ok("also after the restart", fresh.Connections.All.Length == 1 && fresh.Service.Url == b.Url && fresh.Service.Ready);
        foreach (var x in new[] { "9f2d34d00000", "../../boese" })
            Ok("id checked: " + x, Connection.IsId(x) == !x.Contains("."));
    }

    // Self-signed certificate: only after confirming, then exactly this one
    async Task CertificateTest(string o)
    {
        var s = new FakeHttps(18982);
        var input = Inputs("Eigenes Zertifikat", s.Url, "token-s");
        Answer.Enqueue(false);
        string x = await Task.Run(() => PaperlessCheck(input));
        Ok("unknown certificate: rejected, no token sent", x.StartsWith("✗") && input.Certificate == "" && s.Seen.Count == 0, x);
        Ok(
            "the question shows the fingerprint",
            Last.Contains(
                string.Join(
                    ":",
                    Regex
                        .Matches(Paperless.Fingerprint(s.Certificate).ToUpper(), "..")
                        .Cast<Match>()
                        .Take(16)
                        .Select(m => m.Value)
                )
            ),
            Last
        );
        string question = Last;
        Answer.Enqueue(true);
        x = await Task.Run(() => PaperlessCheck(input));
        Ok("confirmed: connected", x.StartsWith("✓") && input.Certificate == Paperless.Fingerprint(s.Certificate), x);
        Ok("saved", Change(y => y.Connections.Add(input)) == null);
        var v = Connections.Find(input.Id);
        Ok("no question afterwards", await ListsWork(v));
        var others = Inputs("Andere", s.Url, "token-t");
        Answer.Enqueue(false);
        x = await Task.Run(() => PaperlessCheck(others));
        Ok("only applies to this connection", x.StartsWith("✗") && !s.Seen.Any(z => z.Contains("token-t")), x);
        int soFar = s.Seen.Count;
        s.Certificate = FakeHttps.New();
        Ok("other certificate: no longer valid", !await ListsWork(v) && s.Seen.Count == soFar);
        Last = "";
        Answer.Enqueue(false);
        await Task.Run(() => PaperlessCheck(new ConnectionInput(v)));
        Ok("the question says that it has changed", Last.StartsWith("Das Zertifikat hat sich geändert"), Last);
        Show(
            DialogWindow(question.Replace("localhost:18982", "paperless.example.com"), "Diesem Zertifikat vertrauen", "Abbrechen")
        );
        Photo(Preview, o + @"\k2.png");
        Preview.Close();
    }

    static async Task<bool> ListsWork(Connection v)
    {
        try
        {
            await Task.Run(() => v.Service.Merge(null));
            return true;
        }
        catch (UnreachableException)
        {
            return false;
        }
    }

    async Task ImagesTest(string o)
    {
        var names = new[] { "Zuhause", "Test", "Verein mit einem ziemlich langen Namen", "Büro" };
        Action<int> open = n =>
        {
            var l = Enumerable
                .Range(0, n)
                .Select(i => new ConnectionInput
                {
                    Id = i == 0 ? Connection.First : Connection.NewId(),
                    Name = names[i],
                    Url = "https://paperless" + i + ".example.com",
                    Token = "x",
                })
                .ToList();
            Change(x =>
            {
                x.Connections = l;
                x.Active = l[0].Id;
            });
        };
        open(2);
        Draw();
        Photo(this, o + @"\k3.png");
        OpenSettings(SectionPaperless);
        Photo(Preview, o + @"\k4.png");
        Preview.Close();
        Width = 900;
        open(3);
        Connections.Active = Connections.All[2];
        Draw();
        Ok("long name shortened", DisplayLabel().StartsWith("●  Verein mit einem ziemlich l…  "), DisplayLabel());
        Photo(this, o + @"\k6.png");
        open(4);
        Draw();
        Photo(this, o + @"\k7.png");
        open(1);
        Draw();
        OpenSettings(SectionPaperless);
        Photo(Preview, o + @"\k8.png");
        Preview.Close();
        Width = 1240;
        await Task.Delay(1);
    }
}
