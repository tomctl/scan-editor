// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Talks directly to the scanner (eSCL, also called AirScan) and delivers page by page
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

public class Scanner
{
    const string DefaultRoot = "/eSCL";

    public string BaseUrl; // e.g. http://192.168.1.20
    public string Root = DefaultRoot; // where eSCL is on the device
    public string Name = ""; // as Windows knows it, otherwise what it calls itself; empty = still unknown

    public string Address
    {
        get { return Join(BaseUrl.StartsWith("https:"), BaseUrl.Substring(BaseUrl.IndexOf("//") + 2), Root); }
    }

    // Short for the usual case: only what differs from http and /eSCL is written out
    public static string Join(bool encrypted, string host, string root)
    {
        return (encrypted ? "https://" : "") + host + (root == DefaultRoot ? "" : root);
    }

    public string DisplayName
    {
        get { return Name != "" ? Name : Address; }
    }

    // How the last used one is stored in the settings
    public string Badge
    {
        get { return Address + "|" + Name; }
    }

    public static Func<List<Tuple<string, string>>> KnownOnes = FromWindows; // replaceable for the tests

    public static Func<List<Tuple<string, string>>> LookUp = ScannerNetwork.Look; // slow; null = do not ask the network (tests)
    static volatile List<Tuple<string, string>> foundOnes = new List<Tuple<string, string>>(); // by the last LookUp

    public static void AskNetwork()
    {
        if (LookUp != null)
            foundOnes = LookUp();
    }

    // Everything known right now, without waiting for the network
    public static List<Tuple<string, string>> Listed()
    {
        return Merged(KnownOnes(), foundOnes);
    }

    // The same device from both: one entry with the name from Windows, but with the port and path it gives itself
    public static List<Tuple<string, string>> Merged(List<Tuple<string, string>> windows, List<Tuple<string, string>> network)
    {
        var all = new List<Tuple<string, string>>();
        foreach (var x in windows)
        {
            var same = network.Where(y => HostOf(y.Item2) == x.Item2).ToArray();
            all.Add(same.Length == 0 || same.Any(y => y.Item2 == x.Item2) ? x : Tuple.Create(x.Item1, same[0].Item2));
        }
        all.AddRange(
            network.Where(x => windows.All(y => y.Item2 != HostOf(x.Item2) && y.Item2 != x.Item2 && y.Item1 != x.Item1))
        );
        return all;
    }

    static string HostOf(string address)
    {
        return Regex.Replace(address, @"^https?://|[:/][^/].*$|/$", "");
    }

    // Scanners Windows knows in the network: name and address (follows if the router gives out a new one)
    public static List<Tuple<string, string>> FromWindows()
    {
        var present = new List<Tuple<string, string>>();
        try
        {
            using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\SWD\DAFWSDProvider"))
                if (k != null)
                    foreach (var n in k.GetSubKeyNames())
                        using (var g = k.OpenSubKey(n))
                        {
                            var m = Regex.Match(Convert.ToString(g.GetValue("LocationInformation")), @"//(\d+\.\d+\.\d+\.\d+)");
                            if (
                                !m.Success
                                || !string.Join(" ", g.GetValue("CompatibleIDs") as string[] ?? new string[0])
                                    .Contains("ScannerServiceType")
                            )
                                continue;
                            string name = Convert.ToString(g.GetValue("FriendlyName"));
                            var kl = Regex.Match(name, @"\((.+)\)");
                            if (kl.Success)
                                name = kl.Groups[1].Value;
                            var t = Tuple.Create(name.Trim(), m.Groups[1].Value);
                            if (!present.Contains(t))
                                present.Add(t);
                        }
        }
        catch { }
        return present;
    }

    // The last used one first, so "Automatisch" does not pick another one each time.
    // The name counts more than the address, the router may give out a new one
    public static Tuple<string, string>[] OneByOne(string lastValue)
    {
        return Listed()
            .OrderBy(x =>
                lastValue == x.Item2 + "|" + x.Item1 ? 0
                : lastValue.EndsWith("|" + x.Item1) ? 1
                : lastValue.StartsWith(x.Item2 + "|") ? 2
                : 3
            )
            .ToArray();
    }

    // choice: empty = the first one that answers; otherwise a name from Listed() or an address.
    // Only if nobody answers it looks around in the network, that takes a moment
    public static Scanner Search(string choice, string lastValue = "")
    {
        var present = OneByOne(lastValue).Where(x => choice == "" || x.Item1 == choice).ToList();
        if (present.Count == 0 && choice != "" && IsAddress(choice))
            present.Add(Tuple.Create("", choice));
        var first = FirstOf(present);
        if (first != null || LookUp == null)
            return first;
        AskNetwork();
        return FirstOf(
            OneByOne(lastValue)
                .Where(x => choice == "" || x.Item1 == choice || HostOf(x.Item2) == choice)
                .Where(x => present.All(y => y.Item2 != x.Item2))
        );
    }

    static Scanner FirstOf(IEnumerable<Tuple<string, string>> all)
    {
        return all.Select(x => Reach(x.Item1, x.Item2)).FirstOrDefault(x => x != null);
    }

    // null = does not answer. Without http:// or https:// in the address it tries both
    public static Scanner Reach(string name, string address)
    {
        var m = Regex.Match(address, @"^(https?://)?([^/]+)(/.*)?$");
        string root = m.Groups[3].Value.TrimEnd('/');
        foreach (string kind in m.Groups[1].Success ? new[] { m.Groups[1].Value } : new[] { "http://", "https://" })
        {
            var s = new Scanner
            {
                BaseUrl = kind + m.Groups[2].Value,
                Root = root == "" ? DefaultRoot : root,
                Name = name,
            };
            try
            {
                // Anything else is a web page, for example one that only refers to https
                if (Value(s.Status(), "State") != "")
                    return s;
            }
            catch (WebException e)
            {
                bool nobody =
                    e.Status == WebExceptionStatus.Timeout
                    || e.Status == WebExceptionStatus.NameResolutionFailure
                    || e.Status == WebExceptionStatus.ConnectFailure && m.Groups[2].Value.Contains(":"); // the same port again
                if (nobody)
                    return null;
            }
            catch
            {
                return null;
            }
        }
        return null;
    }

    public static bool IsAddress(string a)
    {
        return Regex.IsMatch(a, @"^(https?://)?[A-Za-z0-9.-]+(:\d{1,5})?(/[A-Za-z0-9._/-]*)?$");
    }

    HttpWebRequest Call(string path, string kind, int seconds)
    {
        var q = (HttpWebRequest)WebRequest.Create(BaseUrl + path);
        q.Method = kind;
        q.Timeout = q.ReadWriteTimeout = seconds * 1000;
        q.Proxy = null;
        q.KeepAlive = false;
        q.AllowAutoRedirect = false;
        if (q.RequestUri.Scheme == "https")
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            // Printers make their certificates themselves, nobody can check them. Still better than http
            q.ServerCertificateValidationCallback = (o, certificate, chain, errors) => true;
        }
        if (Epson)
            q.Host = q.RequestUri.Host + ":" + q.RequestUri.Port;
        return q;
    }

    public string Status()
    {
        using (var a = Call(Root + "/ScannerStatus", "GET", 6).GetResponse())
        using (var r = new StreamReader(a.GetResponseStream()))
            return r.ReadToEnd();
    }

    // What the device can do
    public class Capabilities
    {
        public bool Feeder;
        public bool Duplex; // both sides in one pass
        public bool Flatbed;

        // Only from a fresh answer, null = not known. The settings only remember the three above
        public ScannerSource Glass;
        public ScannerSource OneSide;
        public ScannerSource BothSides;
        public string Version = "";
        public string[] Intents = new string[0];

        // from the eSCL answer ScannerCapabilities; null = not understood
        public static Capabilities Read(string xml)
        {
            Func<string, bool> present = n => Regex.IsMatch(xml, @"<(\w+:)?" + n + @"(\s[^>]*)?(?<!/)>");
            var k = new Capabilities
            {
                Feeder = present("Adf") || present("AdfSimplexInputCaps") || present("AdfDuplexInputCaps"),
                Duplex = present("AdfDuplexInputCaps") || Regex.IsMatch(xml, @"<(\w+:)?AdfOption>\s*Duplex\s*<"),
                Flatbed = present("Platen") || present("PlatenInputCaps"),
            };
            var root = ScannerSource.Parse(xml);
            k.Glass = ScannerSource.Read(root, "PlatenInputCaps");
            k.OneSide = ScannerSource.Read(root, "AdfSimplexInputCaps");
            k.BothSides = ScannerSource.Read(root, "AdfDuplexInputCaps");
            k.Version = ScannerSource.Texts(root, "Version").FirstOrDefault(x => Regex.IsMatch(x, @"^\d\.\d+$")) ?? "";
            k.Intents = ScannerSource.Texts(root, "Intent").Concat(ScannerSource.Texts(root, "SupportedIntent")).ToArray();
            return k.Feeder || k.Flatbed ? k : null;
        }

        public override string ToString()
        {
            return (Feeder ? "e" : "") + (Duplex ? "b" : "") + (Flatbed ? "g" : "");
        }

        // Counterpart to ToString, for the settings
        public static Capabilities FromText(string t)
        {
            return t == ""
                ? null
                : new Capabilities
                {
                    Feeder = t.Contains("e"),
                    Duplex = t.Contains("b"),
                    Flatbed = t.Contains("g"),
                };
        }
    }

    public Capabilities Can; // null = not asked yet or no usable answer

    // Asks the device, successfully at most once
    public Capabilities Ask()
    {
        if (Can == null)
            try
            {
                using (var a = Call(Root + "/ScannerCapabilities", "GET", 8).GetResponse())
                using (var r = new StreamReader(a.GetResponseStream()))
                {
                    string xml = r.ReadToEnd();
                    model = Model(xml);
                    if (Name == "")
                        Name = model;
                    Can = Capabilities.Read(xml);
                }
            }
            catch (WebException) { }
            catch (IOException) { }
        return Can;
    }

    // Peculiarities of single devices, known from their users. Everything else follows from what the device says it can do
    string model = "";

    // Only accepts calls that name the port
    bool Epson
    {
        get { return model.StartsWith("EPSON", StringComparison.OrdinalIgnoreCase); }
    }

    // Says "no more pages" if the next one is asked for too quickly
    bool Brother
    {
        get { return model.StartsWith("Brother", StringComparison.OrdinalIgnoreCase); }
    }

    // Only starts once it was asked for its state
    bool Ricoh
    {
        get { return model.StartsWith("RICOH", StringComparison.OrdinalIgnoreCase); }
    }

    // Says "no more pages" while it is still working on the next one
    bool Xerox
    {
        get { return Regex.IsMatch(model, @"\b(B205|B215|WorkCentre 3345)\b"); }
    }

    static string Model(string xml)
    {
        var m = Regex.Match(xml, @"<(\w+:)?MakeAndModel(\s[^>]*)?>([^<]*)<");
        return m.Success ? Regex.Replace(WebUtility.HtmlDecode(m.Groups[3].Value), @"[\s\p{C}]+", " ").Trim() : "";
    }

    static string Value(string x, string n)
    {
        var m = Regex.Match(x, "<([^>]*:)?" + n + @"(\s[^>]*)?>([^<]*)<");
        return m.Success ? m.Groups[3].Value.Trim() : "";
    }

    static string Reason(string adf)
    {
        if (adf.Contains("Jam"))
            return Lang.T("Paper jam");
        if (adf.Contains("Mispick") || adf.Contains("Misfeed"))
            return Lang.T("A sheet was not fed in properly");
        if (adf.Contains("HatchOpen") || adf.Contains("DoorOpen"))
            return Lang.T("The feeder cover is open");
        if (adf.Contains("Multipick"))
            return Lang.T("Several sheets were fed in at once");
        return null;
    }

    // The job in the words of the device. dpi afterwards: what it really scans with.
    // plain: only what every device has to know, for those that reject the full one
    public static string Job(Capabilities can, bool flatbed, bool duplex, bool color, bool plain, ref int dpi)
    {
        int width = 2480;
        int height = 3508;
        string mode = color ? "RGB24" : "Grayscale8";
        bool newFormat = true;
        var source =
            can == null ? null
            : flatbed ? can.Glass
            : duplex ? can.BothSides ?? can.OneSide
            : can.OneSide ?? can.BothSides;
        if (source != null)
            source.Adapt(ref width, ref height, ref dpi, ref mode, ref newFormat);
        string version =
            plain ? "2.0"
            : can != null && can.Version != "" ? can.Version
            : "2.63";
        bool intent = !plain && (can == null || can.Intents.Length == 0 || can.Intents.Contains("Document"));
        return "<?xml version=\"1.0\" encoding=\"UTF-8\"?><scan:ScanSettings xmlns:scan=\"http://schemas.hp.com/imaging/escl/2011/05/03\" xmlns:pwg=\"http://www.pwg.org/schemas/2010/12/sm\"><pwg:Version>"
            + version
            + "</pwg:Version>"
            + (intent ? "<scan:Intent>Document</scan:Intent>" : "")
            + "<pwg:ScanRegions><pwg:ScanRegion><pwg:ContentRegionUnits>escl:ThreeHundredthsOfInches</pwg:ContentRegionUnits><pwg:Height>"
            + height
            + "</pwg:Height><pwg:Width>"
            + width
            + "</pwg:Width><pwg:XOffset>0</pwg:XOffset><pwg:YOffset>0</pwg:YOffset></pwg:ScanRegion></pwg:ScanRegions>"
            + "<pwg:InputSource>"
            + (flatbed ? "Platen" : "Feeder")
            + "</pwg:InputSource><scan:ColorMode>"
            + mode
            + "</scan:ColorMode><scan:XResolution>"
            + dpi
            + "</scan:XResolution><scan:YResolution>"
            + dpi
            + "</scan:YResolution>"
            // only ask devices that know this: others may reject the job otherwise
            + (!flatbed && can != null && can.Duplex ? "<scan:Duplex>" + (duplex ? "true" : "false") + "</scan:Duplex>" : "")
            + "<pwg:DocumentFormat>image/jpeg</pwg:DocumentFormat>"
            + (newFormat && !plain ? "<scan:DocumentFormatExt>image/jpeg</scan:DocumentFormatExt>" : "")
            + "</scan:ScanSettings>";
    }

    // Path of the accepted job
    string Order(string xml)
    {
        var b = Encoding.UTF8.GetBytes(xml);
        var q = Call(Root + "/ScanJobs", "POST", 30);
        q.ContentType = "text/xml";
        using (var s = q.GetRequestStream())
            s.Write(b, 0, b.Length);
        string job;
        using (var a = (HttpWebResponse)q.GetResponse())
            job = a.Headers["Location"];
        if (string.IsNullOrEmpty(job))
            throw new Exception(Lang.T("The scanner did not accept the job."));
        // Always to the known address: some name a host that does not exist
        return "/" + Regex.Replace(job.Trim(), "^https?://[^/]*", "").Trim('/');
    }

    static int Code(WebException e)
    {
        var r = e.Response as HttpWebResponse;
        return r == null ? 0 : (int)r.StatusCode;
    }

    // Is the device still working on this job?
    bool StillWorking(string job)
    {
        try
        {
            string state = Regex
                .Matches(Status(), @"<([^>]*:)?JobInfo[\s>].*?</([^>]*:)?JobInfo>", RegexOptions.Singleline)
                .Cast<Match>()
                .Where(x => Value(x.Value, "JobUri").TrimEnd('/').EndsWith(job))
                .Select(x => Value(x.Value, "JobState"))
                .FirstOrDefault();
            return state == "Pending" || state == "Processing";
        }
        catch (WebException)
        {
            return false;
        }
    }

    // page: gets every finished image and its resolution, in duplex always first the front, then the back of a sheet.
    // Exception on a problem; pages already delivered stay valid
    public void ScanAll(bool flatbed, bool duplex, int dpi, bool color, Action<byte[], int> page, Func<bool> stopRequested)
    {
        string st = Status();
        string adf = Value(st, "AdfState");
        for (int i = 0; i < 20 && (Value(st, "State") == "Processing" || Value(st, "State") == "Testing"); i++)
        {
            Thread.Sleep(1000);
            st = Status();
            adf = Value(st, "AdfState");
        }
        if (!flatbed)
        {
            if (Reason(adf) != null)
                throw new Exception(Lang.T("{0}. Please fix it at the printer.", Reason(adf)));
            if (adf.Contains("Empty"))
                throw new Exception(Lang.T("There is no paper in the feeder."));
        }
        string job = null;
        int wish = dpi;
        bool plain = false;
        for (int busy = 0; job == null; )
            try
            {
                dpi = wish;
                job = Order(Job(Can, flatbed, duplex, color, plain, ref dpi));
            }
            catch (WebException e)
            {
                int c = Code(e);
                if (c == 503 && ++busy < 5)
                {
                    Thread.Sleep(1000);
                    continue;
                }
                if ((c == 400 || c == 409 || c == 500) && !plain)
                {
                    plain = true;
                    continue;
                }
                throw new Exception(
                    c == 503 || c == 409
                        ? Lang.T("The scanner is busy right now. Please try again in a moment.")
                        : Lang.T("The scanner did not accept the job ({0})", e.Message)
                );
            }
        if (Ricoh)
            try
            {
                Status();
            }
            catch (WebException) { }
        int n = 0;
        int waiting = 0;
        bool end = false;
        var time = new Stopwatch();
        try
        {
            while (!end)
            {
                // never between front and back: the sheet has already gone through
                if (stopRequested() && (!duplex || n % 2 == 0))
                    return;
                if (Brother && n > 0)
                    Thread.Sleep((int)Math.Min(1000, time.ElapsedMilliseconds / 2));
                try
                {
                    time.Restart();
                    using (var a = (HttpWebResponse)Call(job + "/NextDocument", "GET", 90).GetResponse())
                    using (var s = a.GetResponseStream())
                    using (var m = new MemoryStream())
                    {
                        s.CopyTo(m);
                        var d = m.ToArray();
                        if (d.Length < 100)
                            throw new Exception(Lang.T("The scanner delivered an empty image."));
                        if (d[0] != 0xFF || d[1] != 0xD8)
                            throw new Exception(Lang.T("The scanner delivered a format that cannot be read here."));
                        time.Stop();
                        Resolution(d, dpi);
                        n++;
                        waiting = 0;
                        page(d, dpi);
                        if (flatbed)
                            end = true;
                    }
                }
                catch (WebException e)
                {
                    int c = Code(e);
                    bool finished = c == 404 || c == 410;
                    if (c == 503 && ++waiting < 60 || finished && Xerox && ++waiting < 15 && StillWorking(job))
                    {
                        Thread.Sleep(1000);
                        continue;
                    }
                    if (finished)
                    {
                        end = true;
                        break;
                    }
                    string g = null;
                    try
                    {
                        g = Reason(Value(Status(), "AdfState"));
                    }
                    catch { }
                    throw new Exception(
                        g
                            ?? (
                                c == 0
                                    ? Lang.T("The scanner does not answer any more")
                                    : Lang.T("The scanner reports error {0}", c)
                            )
                    );
                }
            }
            if (!flatbed)
            {
                string g = null;
                try
                {
                    g = Reason(Value(Status(), "AdfState"));
                }
                catch { }
                if (g != null)
                    throw new Exception(g);
            }
            if (n == 0)
                throw new Exception(Lang.T("The scanner did not deliver a page."));
        }
        finally
        {
            // Also after the last page: some stay busy otherwise. These Xerox do not like it
            if (!end || !Xerox)
                try
                {
                    Call(job, "DELETE", 8).GetResponse().Close();
                }
                catch { }
        }
    }

    // Write the resolution into the JPEG, so the page size in the PDF is right
    static void Resolution(byte[] d, int dpi)
    {
        if (d.Length > 18 && d[2] == 0xFF && d[3] == 0xE0 && d[6] == 'J' && d[7] == 'F')
        {
            d[13] = 1;
            d[14] = d[16] = (byte)(dpi >> 8);
            d[15] = d[17] = (byte)dpi;
        }
    }
}

// Asks several scanners at once who is there and what they can do. For the settings, none of it waits
public class ScannerSearch
{
    public class Entry
    {
        public string Name; // empty = only the address is known
        public string Address;
        public volatile bool Finished;
        public volatile Scanner Device; // null = does not answer
    }

    public Entry[] All = new Entry[0]; // in the order in which "Automatisch" takes them
    readonly List<Entry> entered = new List<Entry>(); // by hand, per address
    readonly Action changed; // comes from the background
    readonly object order = new object();
    volatile bool looking; // around in the network
    bool looked;

    public ScannerSearch(Action changed)
    {
        this.changed = changed;
    }

    // Whoever has already answered is not asked again
    public void Start(string lastValue)
    {
        Fill(lastValue);
        if (Scanner.LookUp != null && !looked)
        {
            looked = looking = true;
            Task.Factory.StartNew(
                () =>
                {
                    try
                    {
                        Scanner.AskNetwork();
                        Fill(lastValue);
                    }
                    finally
                    {
                        looking = false;
                    }
                    changed();
                },
                TaskCreationOptions.LongRunning
            );
        }
        foreach (var x in entered.Where(x => x.Finished && x.Device == null).ToArray())
        {
            entered.Remove(x);
            entered.Add(Ask("", x.Address));
        }
    }

    void Fill(string lastValue)
    {
        lock (order)
        {
            var soFar = All;
            All = Scanner
                .OneByOne(lastValue)
                .Select(x =>
                    soFar.FirstOrDefault(y => y.Name == x.Item1 && y.Address == x.Item2 && (!y.Finished || y.Device != null))
                    ?? Ask(x.Item1, x.Item2)
                )
                .ToArray();
        }
    }

    public void Add(string address)
    {
        if (entered.All(x => x.Address != address))
            entered.Add(Ask("", address));
    }

    Entry Ask(string name, string address)
    {
        var e = new Entry { Name = name, Address = address };
        Task.Factory.StartNew(
            () =>
            {
                var g = name == "" ? Scanner.Search(address) : Scanner.Reach(name, address);
                if (g != null)
                    g.Ask();
                e.Device = g;
                e.Finished = true;
                changed();
            },
            TaskCreationOptions.LongRunning
        );
        return e;
    }

    // Which ones belong to this choice; empty = automatic
    public Entry[] Closed(string choice)
    {
        var present = All.Where(x => choice == "" || x.Name == choice).ToArray();
        return present.Length > 0 || choice == "" ? present : entered.Where(x => x.Address == choice).ToArray();
    }

    // What this choice would scan with. null and done = nobody answers
    public Scanner Result(string choice, out bool done)
    {
        var first = Closed(choice).FirstOrDefault(x => !x.Finished || x.Device != null);
        done = first == null ? !looking : first.Finished;
        return first == null ? null : first.Device;
    }
}
