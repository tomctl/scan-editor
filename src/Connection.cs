// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// The Paperless connections and their file. Whatever differs per Paperless belongs to the class Connection.
// The address of the first one is still under "paperless" in einstellungen.txt and its token in token.dat, so that versions before 1.0.0
// can start with it. Usable without a window
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

public class Connection
{
    public const string First = "1"; // also everything from before 1.0.0, when there was only one

    public readonly string Id; // stays the same forever and is never given out again; name and address may change
    public string Name = "";
    public string TokenFor; // address the token was entered for; null = never changed yet
    public readonly Paperless Service = new Paperless();
    public readonly HashSet<string> Approved = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase); // the outbox will still create these
    public Defaults Defaults = new Defaults(); // fixed values and rules: types and tags have different names in each Paperless
    public Dictionary<string, object> Rest = new Dictionary<string, object>(); // from a newer version, is kept

    public Connection(string id)
    {
        Id = id;
    }

    public static string NewId()
    {
        return Guid.NewGuid().ToString("N").Substring(0, 12);
    }

    // The id is also part of file names
    public static bool IsId(string id)
    {
        return id != null && (id == First || Regex.IsMatch(id, "^[0-9a-f]{12}$"));
    }

    public string DisplayName
    {
        get { return DisplayText(Name, Service.Url); }
    }

    // Without a name, the server
    public static string DisplayText(string name, string url)
    {
        Uri u;
        return name != "" ? name
            : Uri.TryCreate(url, UriKind.Absolute, out u) ? u.Authority
            : url != "" ? url
            : Lang.T("New connection");
    }

    public static bool Same(string address, string others)
    {
        return string.Equals(address, others, StringComparison.OrdinalIgnoreCase);
    }

    // http:// to an address that does not look like the own network: others could read along
    public static bool Unprotected(string address)
    {
        Uri u;
        if (!Uri.TryCreate(address ?? "", UriKind.Absolute, out u) || u.Scheme != "http" || u.IsLoopback)
            return false;
        string host = u.DnsSafeHost.ToLowerInvariant();
        IPAddress ip;
        if (!IPAddress.TryParse(host, out ip))
            return host.Contains(".") && !Regex.IsMatch(host, @"\.(local|lan|home|internal|intranet|localhost|box|home\.arpa)$");
        var b = ip.GetAddressBytes();
        if (b.Length == 16)
            return !(b[0] == 0xfe && (b[1] & 0xc0) == 0x80) && (b[0] & 0xfe) != 0xfc;
        return !(
            b[0] == 10
            || b[0] == 172 && b[1] >= 16 && b[1] < 32
            || b[0] == 192 && b[1] == 168
            || b[0] == 169 && b[1] == 254
            || b[0] == 100 && b[1] >= 64 && b[1] < 128 // VPN such as Tailscale
        );
    }

    // May the remembered token go to this address?
    public bool TokenValid(string url)
    {
        return Same(TokenFor ?? Service.Url, url);
    }
}

// What the settings show before it is applied
public class ConnectionInput
{
    public string Id;
    public string Name = "";
    public string Url = "";
    public string Token = ""; // empty = the remembered one
    public string Certificate = "";

    public ConnectionInput() { }

    public ConnectionInput(Connection v)
    {
        Id = v.Id;
        Name = v.Name;
        Url = v.Service.Url;
        Certificate = v.Service.Certificate;
    }
}

public class Connections
{
    public Connection[] All = { new Connection(Connection.First) }; // never empty
    public Connection Active; // new items go there

    public Connections()
    {
        Active = All[0];
    }

    public bool Several
    {
        get { return All.Length > 1; }
    }

    public Connection Find(string id)
    {
        return All.FirstOrDefault(x => x.Id == id);
    }

    static JavaScriptSerializer Js
    {
        get { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; }
    }

    // Token of the further connections: beside that of the first
    Connection New(string id)
    {
        var v = new Connection(id);
        string first = (Find(Connection.First) ?? All[0]).Service.FilePath;
        v.Service.FilePath =
            id == Connection.First
                ? Path.Combine(Path.GetDirectoryName(first), "token.dat")
                : Path.Combine(Path.GetDirectoryName(first), "token-" + id + ".dat");
        return v;
    }

    static string Value(Dictionary<string, object> d, string field)
    {
        object w;
        return d.TryGetValue(field, out w) ? w as string : null;
    }

    // firstAddress: from einstellungen.txt, empty = not set up. Existing connections are only refreshed
    public void Read(string file, string firstAddress, string active)
    {
        var fresh = new List<Connection>();
        try
        {
            foreach (var d in ((object[])Js.DeserializeObject(File.ReadAllText(file))).OfType<Dictionary<string, object>>())
            {
                string id = Value(d, "Id");
                if (!Connection.IsId(id) || fresh.Any(x => x.Id == id))
                    continue;
                var v = Find(id) ?? New(id);
                v.Name = Value(d, "Name") ?? "";
                v.TokenFor = Value(d, "TokenFuer");
                v.Service.Certificate = Value(d, "Zertifikat") ?? "";
                object defaults;
                v.Defaults = d.TryGetValue("Vorbelegung", out defaults) ? Defaults.Read(defaults) : new Defaults();
                if (id != Connection.First)
                    v.Service.Url = Value(d, "Url") ?? "";
                v.Rest = d.Where(x => !Own.Contains(x.Key)).ToDictionary(x => x.Key, x => x.Value);
                fresh.Add(v);
            }
        }
        catch (Exception) { } // missing or corrupt: the first one exists anyway, waiting items bring theirs back
        if (fresh.Count == 0 || firstAddress != "" && fresh.All(x => x.Id != Connection.First))
            fresh.Insert(0, Find(Connection.First) ?? New(Connection.First));
        var first = fresh.FirstOrDefault(x => x.Id == Connection.First);
        if (first != null && firstAddress != "")
            first.Service.Url = firstAddress;
        foreach (var v in fresh)
            v.Service.TokenFits = v.TokenValid(v.Service.Url);
        All = fresh.ToArray();
        Active = Find(active) ?? All[0];
    }

    static readonly string[] Own = { "Id", "Name", "Url", "TokenFuer", "Zertifikat", "Vorbelegung" };

    // Something is still waiting for a connection that is missing in the settings: show it again without an address instead of hiding it
    public void AddMissing(string id, string name)
    {
        var v = New(id);
        v.Name = name;
        All = All.Concat(new[] { v }).ToArray();
    }

    static void Write(string file, IEnumerable<Tuple<ConnectionInput, string, Connection>> what)
    {
        var list = what.Select(x =>
            {
                var d = new Dictionary<string, object>(x.Item3.Rest);
                d["Id"] = x.Item1.Id;
                d["Name"] = x.Item1.Name;
                if (x.Item1.Id != Connection.First)
                    d["Url"] = x.Item1.Url;
                if (x.Item2 != null)
                    d["TokenFuer"] = x.Item2;
                d["Zertifikat"] = x.Item1.Certificate;
                if (!x.Item3.Defaults.AsAtStart())
                    d["Vorbelegung"] = x.Item3.Defaults;
                return d;
            })
            .ToArray();
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file + ".neu", Js.Serialize(list));
        if (File.Exists(file))
            File.Replace(file + ".neu", file, null);
        else
            File.Move(file + ".neu", file);
    }

    // Saves and applies. settings: writes einstellungen.txt.
    // If it breaks off halfway, at worst no token is valid, but never the old one at the new address
    public void Apply(IList<ConnectionInput> fresh, string file, Action settings)
    {
        lock (Paperless.TokenLock)
        {
            var targets = fresh.Select(a => new { Input = a, Connection = Find(a.Id) ?? New(a.Id) }).ToArray();
            var forWhat = targets.ToDictionary(
                x => x.Input.Id,
                x =>
                    x.Connection.TokenFor
                    ?? (Connection.Same(x.Input.Url, x.Connection.Service.Url) ? null : x.Connection.Service.Url)
            );
            Action write = () => Write(file, targets.Select(x => Tuple.Create(x.Input, forWhat[x.Input.Id], x.Connection)));
            write();
            settings();
            foreach (var x in targets.Where(x => x.Input.Token != ""))
            {
                x.Connection.Service.Remember(x.Input.Token);
                forWhat[x.Input.Id] = x.Input.Url;
            }
            write();
            var newlySet = new List<Paperless>();
            foreach (var x in targets)
            {
                var a = x.Input;
                var service = x.Connection.Service;
                if (a.Url != service.Url || a.Token != "" || a.Certificate != service.Certificate)
                {
                    service.Lists = null;
                    newlySet.Add(service);
                }
                x.Connection.Name = a.Name;
                x.Connection.TokenFor = forWhat[a.Id];
                service.Url = a.Url;
                service.Certificate = a.Certificate;
                service.TokenFits = x.Connection.TokenValid(a.Url);
            }
            foreach (var d in newlySet)
                d.Status.Restart(); // only now: before, address and token do not belong together yet
            foreach (var v in All.Where(v => fresh.All(a => a.Id != v.Id)))
                v.Service.Forget();
            All = targets.Select(x => x.Connection).ToArray();
            if (!All.Contains(Active))
                Active = All[0];
        }
    }
}
