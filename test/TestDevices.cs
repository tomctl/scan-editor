// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Scanners of other makers: jobs that fit the device, their peculiarities, https, other ports and paths, search in the network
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
using System.Threading;
using System.Threading.Tasks;

partial class T
{
    // Made up, after the structure of real answers
    static string Device1(string model, string profile, string size = "", string version = "2.0", string more = "")
    {
        string caps = "<scan:MinWidth>16</scan:MinWidth>" + size + "<scan:SettingProfiles>" + profile + "</scan:SettingProfiles>";
        return "<?xml version=\"1.0\"?><!doctype x><scan:ScannerCapabilities xmlns:scan=\"s\" xmlns:pwg=\"p\"><pwg:Version>"
            + version
            + "</pwg:Version><pwg:MakeAndModel>"
            + model
            + "</pwg:MakeAndModel>"
            + more
            + "<scan:Platen><scan:PlatenInputCaps>"
            + caps
            + "</scan:PlatenInputCaps></scan:Platen><scan:Adf><scan:AdfSimplexInputCaps>"
            + caps
            + "</scan:AdfSimplexInputCaps></scan:Adf></scan:ScannerCapabilities>";
    }

    static string Profile1(
        string colors,
        string resolutions,
        string formats = "<pwg:DocumentFormat>image/jpeg</pwg:DocumentFormat>"
    )
    {
        return "<scan:SettingProfile><scan:ColorModes>"
            + string.Join("", colors.Split(' ').Select(x => "<scan:ColorMode>" + x + "</scan:ColorMode>"))
            + "</scan:ColorModes><scan:DocumentFormats>"
            + formats
            + "</scan:DocumentFormats><scan:SupportedResolutions>"
            + resolutions
            + "</scan:SupportedResolutions></scan:SettingProfile>";
    }

    static string Steps(params int[] dpi)
    {
        return "<scan:DiscreteResolutions>"
            + string.Join(
                "",
                dpi.Select(x =>
                    "<scan:DiscreteResolution><scan:XResolution>"
                    + x
                    + "</scan:XResolution><scan:YResolution>"
                    + x
                    + "</scan:YResolution></scan:DiscreteResolution>"
                )
            )
            + "</scan:DiscreteResolutions>";
    }

    static void JobLogic()
    {
        int dpi = 150;
        Func<string, int, bool, string> job = (xml, wish, color) =>
        {
            dpi = wish;
            return Scanner.Job(Scanner.Capabilities.Read(xml), false, false, color, false, ref dpi);
        };
        string j = job(Device1("X", Profile1("RGB24", Steps(100, 200, 300, 600))), 150, false);
        Ok(
            "job: finer rather than coarser, color instead of gray",
            dpi == 200 && j.Contains(">200<") && j.Contains(">RGB24<"),
            j
        );
        Ok("job: version of the device, no newer field", j.Contains("Version>2.0<") && !j.Contains("FormatExt"), j);
        job(Device1("X", Profile1("RGB24", Steps(75, 200))), 300, true);
        Ok("job: at most what it can do", dpi == 200, dpi);
        string range =
            "<scan:XResolutionRange><scan:Min>75</scan:Min><scan:Max>1200</scan:Max><scan:Normal>300</scan:Normal><scan:Step>50</scan:Step></scan:XResolutionRange>";
        job(Device1("X", Profile1("RGB24", range)), 200, true);
        Ok("job: range with steps", dpi == 225, dpi);
        j = job(
            Device1(
                "X",
                Profile1("RGB24 Grayscale8", Steps(300)),
                "<scan:MaxWidth>2400</scan:MaxWidth><scan:MaxHeight>3300</scan:MaxHeight>"
            ),
            300,
            false
        );
        Ok(
            "job: not larger than the glass",
            j.Contains("Width>2400<") && j.Contains("Height>3300<") && j.Contains("Grayscale8"),
            j
        );
        j = job(
            Device1(
                "X",
                Profile1("Grayscale8", Steps(600))
                    + Profile1("RGB24", Steps(300), "<scan:DocumentFormatExt>image/jpeg</scan:DocumentFormatExt>"),
                "",
                "2.63"
            ),
            200,
            true
        );
        Ok("job: profile with the right color", dpi == 300 && j.Contains("FormatExt") && j.Contains("Version>2.63<"), j);
        job(
            Device1(
                "X",
                "<scan:SettingProfile ref=\"p1\"/>",
                "",
                "2.0",
                "<scan:SettingProfiles>"
                    + Profile1("RGB24", Steps(400)).Replace("<scan:SettingProfile>", "<scan:SettingProfile name=\"p1\">")
                    + "</scan:SettingProfiles>"
            ),
            300,
            true
        );
        Ok("job: profile described elsewhere", dpi == 400, dpi);
        dpi = 300;
        j = Scanner.Job(null, true, false, true, false, ref dpi);
        Ok("job: unknown device as before", dpi == 300 && j.Contains("2.63") && j.Contains(">2480<") && j.Contains(">3508<"), j);
    }

    // Scans the stack v1 to v3 with it. Returns the number of pages or the error
    string ScanWith(string o, string xml, out int dpi)
    {
        at.Paper.Clear();
        Put(o, "v1", "v2", "v3");
        at.CanXml = xml;
        at.Orders = at.Deleted = 0;
        int n = 0;
        int real = 0;
        var s = Scanner.Reach("", at.BaseUrl);
        s.Ask();
        try
        {
            s.ScanAll(
                false,
                false,
                150,
                true,
                (b, d) =>
                {
                    n++;
                    real = d;
                },
                () => false
            );
        }
        catch (Exception e)
        {
            dpi = real;
            return e.Message;
        }
        dpi = real;
        return n.ToString();
    }

    void Peculiarities(string o)
    {
        int dpi;
        string usual = Profile1("RGB24", Steps(200, 300));
        string r = ScanWith(o, Device1("X", usual), out dpi);
        Ok("scan: page gets the real resolution, job is closed", r == "3" && dpi == 200 && at.Deleted == 1, r + " " + dpi);

        at.Judge = x => x.Contains("Intent") ? 409 : 201;
        r = ScanWith(o, Device1("X", usual), out dpi);
        Ok("rejected: again with a plain job", r == "3" && at.Orders == 2, r + " " + at.Orders);
        at.Judge = x => 409;
        r = ScanWith(o, Device1("X", usual), out dpi);
        Ok("rejected twice: message", r.Contains("beschäftigt") && at.Orders == 2, r + " " + at.Orders);
        int busy = 2;
        at.Judge = x => busy-- > 0 ? 503 : 201;
        r = ScanWith(o, Device1("X", usual), out dpi);
        Ok("busy: waits", r == "3" && at.Orders == 3, r + " " + at.Orders);
        at.Judge = null;

        at.JobState = "Processing";
        at.TooEarly = 2;
        r = ScanWith(o, Device1("Xerox B215", usual), out dpi);
        Ok("Xerox: waits while the job is running", r == "3", r);
        at.TooEarly = 1;
        r = ScanWith(o, Device1("X", usual), out dpi);
        Ok("others: no more pages means the end", r == "1", r);
        at.TooEarly = 0;
        at.JobState = "";
        foreach (string model in new[] { "Brother MFC", "RICOH SP", "EPSON XP" })
        {
            r = ScanWith(o, Device1(model, usual), out dpi);
            Ok(model + ": scans", r == "3", r);
        }
        at.Image = Encoding.ASCII.GetBytes("%PDF-1.4" + new string(' ', 200));
        r = ScanWith(o, Device1("X", usual), out dpi);
        Ok("not a picture: clear message", r.Contains("Format"), r);
        at.Image = null;
    }

    static void Addresses(FakeScanner other)
    {
        foreach (
            string x in new[] { "192.0.2.1", "drucker.local:8080", "https://192.0.2.1", "http://192.0.2.1:9095/eSCL/", "a/b" }
        )
            Ok("address: " + x, Scanner.IsAddress(x));
        foreach (string x in new[] { "", "Mein Drucker", "ftp://a", "a b/c", "a?x=1" })
            Ok("no address: " + x, !Scanner.IsAddress(x));
        var s = Scanner.Reach("", "localhost:18971/scan/v2/");
        Ok("other path", s != null && s.Address == "localhost:18971/scan/v2", s == null ? "-" : s.Address);
        Ok("wrong path", Scanner.Reach("", "localhost:18971") == null);

        Func<string, List<Tuple<string, string>>> list = t =>
            t.Split(' ').Where(x => x != "").Select(x => Tuple.Create(x.Split('=')[0], x.Split('=')[1])).ToList();
        Func<string, string, string> merged = (a, b) =>
            string.Join(" ", Scanner.Merged(list(a), list(b)).Select(x => x.Item1 + "=" + x.Item2));
        Ok("merged: the same one only once", merged("A=192.0.2.1", "A2=192.0.2.1") == "A=192.0.2.1");
        Ok("merged: with its port", merged("A=192.0.2.1", "A2=https://192.0.2.1:9096") == "A=https://192.0.2.1:9096");
        Ok("merged: others are added", merged("A=192.0.2.1", "B=192.0.2.2/x") == "A=192.0.2.1 B=192.0.2.2/x");

        // Windows knows none, or only one that is off: then the network is asked
        int asked = 0;
        Scanner.LookUp = () =>
        {
            asked++;
            return list("Netz=localhost:18971/scan/v2");
        };
        Knows("Alt", "localhost:18971");
        s = Scanner.Search("");
        Ok("automatic: found in the network", s != null && s.Name == "Netz" && asked == 1, asked);
        Ok(
            "now it is known",
            Scanner.Listed().Any(x => x.Item1 == "Netz") && Scanner.Search("Netz") != null && asked == 1,
            asked
        );
        Knows("Neu", "localhost:18971/scan/v2");
        Scanner.LookUp = () => list("");
        Scanner.AskNetwork();
        Scanner.LookUp = () =>
        {
            asked++;
            return list("");
        };
        Ok("one answers: the network is not asked", Scanner.Search("").Name == "Neu" && asked == 1, asked);
        Scanner.LookUp = null;
        Knows();
    }

    static byte[] Part(string name)
    {
        var b = Encoding.UTF8.GetBytes(name);
        return new[] { (byte)b.Length }.Concat(b).ToArray();
    }

    static byte[] FullName(params string[] parts)
    {
        return parts.SelectMany(Part).Concat(new byte[] { 0 }).ToArray();
    }

    static byte[] Record(byte[] name, int kind, byte[] content)
    {
        return name.Concat(new byte[] { 0, (byte)kind, 0, 1, 0, 0, 0, 120, (byte)(content.Length >> 8), (byte)content.Length })
            .Concat(content)
            .ToArray();
    }

    static byte[] Packet(params byte[][] records)
    {
        return new byte[] { 0, 0, 0x84, 0, 0, 0, 0, (byte)records.Length, 0, 0, 0, 0 }
            .Concat(records.SelectMany(x => x))
            .ToArray();
    }

    static void Network()
    {
        var kind = FullName("_uscan", "_tcp", "local");
        var kinds = FullName("_uscans", "_tcp", "local");
        var one = Part("Büro v2.0 [AB]").Concat(new byte[] { 0xC0, 12 }).ToArray(); // refers back to the first name
        var full = Part("Büro v2.0 [AB]").Concat(kind).ToArray();
        var host = FullName("drucker", "local");
        var sender = IPAddress.Parse("192.0.2.7");
        Func<int, byte[]> port = z =>
            new byte[] { 0, 0, 0, 0, (byte)(z >> 8), (byte)z }
                .Concat(host)
                .ToArray();
        Func<byte[], string> read = d =>
        {
            var n = new ScannerNetwork();
            n.Take(d, sender);
            return string.Join(" | ", n.Result().Select(x => x.Item1 + "=" + x.Item2));
        };
        var all = Packet(
            Record(kind, 12, one),
            Record(full, 33, port(8080)),
            Record(full, 16, Part("txtvers=1").Concat(Part("rs=/scan/v2/")).ToArray()),
            Record(host, 1, new byte[] { 192, 0, 2, 9 })
        );
        Ok("network: name, port and path", read(all) == "Büro v2.0 [AB]=192.0.2.9:8080/scan/v2", read(all));
        string usual = read(Packet(Record(full, 33, port(80)), Record(full, 16, Part("rs=eSCL"))));
        Ok("network: usual device stays short", usual == "Büro v2.0 [AB]=192.0.2.7", usual);
        var safe = Part("S").Concat(kinds).ToArray();
        Ok("network: only encrypted", read(Packet(Record(safe, 33, port(443)))) == "S=https://192.0.2.7");
        Ok(
            "network: strange path is ignored",
            read(Packet(Record(safe, 33, port(443)), Record(safe, 16, Part("rs=x y?")))) == "S=https://192.0.2.7"
        );
        for (int i = 0; i < all.Length; i++)
        {
            read(all.Take(i).ToArray());
            var broken = all.ToArray();
            broken[i] = 0xFF;
            read(broken);
        }
        read(new byte[] { 0, 0, 0x84, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0xC0, 12 });
        Ok("network: broken answers do no harm", true);

        // Question and answer over a real connection, on this PC only
        using (var responder = new UdpClient(new IPEndPoint(IPAddress.Loopback, 18972)))
        {
            int questions = 0;
            var t = Task.Run(() =>
            {
                try
                {
                    while (true)
                    {
                        var from = new IPEndPoint(IPAddress.Any, 0);
                        var q = responder.Receive(ref from);
                        // First only the name, the rest when asked for it
                        var answer =
                            questions++ == 0 ? Packet(Record(kind, 12, full))
                            : q.Length > 60 ? all
                            : new byte[0];
                        responder.Send(answer, answer.Length, from);
                    }
                }
                catch (SocketException) { }
                catch (ObjectDisposedException) { }
            });
            var found = ScannerNetwork.Look(new IPEndPoint(IPAddress.Loopback, 18972), new[] { IPAddress.Loopback }, 1000);
            Ok(
                "network: asks again for what is missing",
                found.Count == 1 && found[0].Item2 == "192.0.2.9:8080/scan/v2" && questions == 2,
                questions + " " + found.Count
            );
        }
        Ok(
            "network: nobody there",
            ScannerNetwork.Look(new IPEndPoint(IPAddress.Loopback, 18973), new[] { IPAddress.Loopback }, 300).Count == 0
        );
    }

    // A device that only speaks https, with a certificate it made itself
    static void EncryptedOnly()
    {
        X509Certificate2 certificate;
        using (var key = RSA.Create())
        {
            key.KeySize = 2048;
            var q = new CertificateRequest("CN=drucker", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using (var c = q.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(1)))
                certificate = new X509Certificate2(c.Export(X509ContentType.Pfx, "x"), "x");
        }
        var l = new TcpListener(IPAddress.Loopback, 18974);
        l.Start();
        var server = new Thread(() =>
        {
            while (true)
                try
                {
                    using (var c = l.AcceptTcpClient())
                    using (var s = new SslStream(c.GetStream()))
                    {
                        s.AuthenticateAsServer(certificate, false, SslProtocols.Tls12, false);
                        new StreamReader(s).ReadLine();
                        string text = "<a:S><b:State>Idle</b:State></a:S>";
                        var d = Encoding.ASCII.GetBytes(
                            "HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Length: " + text.Length + "\r\n\r\n" + text
                        );
                        s.Write(d, 0, d.Length);
                        s.Flush();
                        Thread.Sleep(100);
                    }
                }
                catch (IOException) { }
                catch (AuthenticationException) { }
                catch (SocketException)
                {
                    return;
                }
        })
        {
            IsBackground = true,
        };
        server.Start();
        var g = Scanner.Reach("", "localhost:18974");
        Ok("https by itself", g != null && g.Address == "https://localhost:18974", g == null ? "-" : g.Address);
        Ok("https entered", Scanner.Reach("", "https://localhost:18974") != null);
        Ok("only http wanted", Scanner.Reach("", "http://localhost:18974") == null);
        l.Stop();
        certificate.Dispose();
    }

    async Task DevicesTest(string o)
    {
        try
        {
            JobLogic();
            at = new FakeScanner(18970) { Pause = 20 };
            await Task.Run(() => Peculiarities(o));
            var other = new FakeScanner(18971) { Root = "/scan/v2" };
            await Task.Run(() => Addresses(other));
            await Task.Run(() => Network());
            await Task.Run(() => EncryptedOnly());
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
}
