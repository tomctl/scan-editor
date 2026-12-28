// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Looks for scanners in the own network (Bonjour, also called mDNS). Finds those Windows does not know, with their port and path
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

public class ScannerNetwork
{
    const int A = 1;
    const int Ptr = 12;
    const int Txt = 16;
    const int Srv = 33;
    const string Plain = "_uscan._tcp.local";
    const string Encrypted = "_uscans._tcp.local";

    class Service
    {
        public string Host;
        public int Port;
        public IPAddress Sender;
    }

    readonly HashSet<string> instances = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, Service> services = new Dictionary<string, Service>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, string> paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, List<IPAddress>> hosts = new Dictionary<string, List<IPAddress>>(
        StringComparer.OrdinalIgnoreCase
    );

    // Name and address of every scanner that answers. Takes 2.5 seconds, so only in the background
    public static List<Tuple<string, string>> Look()
    {
        return Look(new IPEndPoint(IPAddress.Parse("224.0.0.251"), 5353), OwnAddresses(), 2500);
    }

    public static List<Tuple<string, string>> Look(IPEndPoint target, IPAddress[] from, int milliseconds)
    {
        var n = new ScannerNetwork();
        var sockets = new List<Socket>();
        try
        {
            foreach (var own in from)
            {
                var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                try
                {
                    // Not port 5353: this way the answers come straight back to this question
                    s.Bind(new IPEndPoint(own, 0));
                    s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, own.GetAddressBytes());
                    s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 255);
                    sockets.Add(s);
                }
                catch (SocketException)
                {
                    s.Close();
                }
            }
            var time = Stopwatch.StartNew();
            int asked = 0;
            while (sockets.Count > 0 && time.ElapsedMilliseconds < milliseconds)
            {
                // A second time, in case the first question got lost
                if (asked == 0 || asked == 1 && time.ElapsedMilliseconds > milliseconds * 2 / 5)
                {
                    asked++;
                    foreach (var s in sockets)
                        try
                        {
                            s.SendTo(n.Question(), target);
                        }
                        catch (SocketException) { }
                }
                var ready = sockets.ToList();
                Socket.Select(ready, null, null, 100000);
                foreach (var s in ready)
                    try
                    {
                        var d = new byte[9000];
                        EndPoint sender = new IPEndPoint(IPAddress.Any, 0);
                        int length = s.ReceiveFrom(d, ref sender);
                        n.Take(d.Take(length).ToArray(), ((IPEndPoint)sender).Address);
                    }
                    catch (SocketException) { }
            }
        }
        catch (SocketException) { }
        finally
        {
            foreach (var s in sockets)
                s.Close();
        }
        return n.Result();
    }

    static IPAddress[] OwnAddresses()
    {
        try
        {
            return NetworkInterface
                .GetAllNetworkInterfaces()
                .Where(x =>
                    x.OperationalStatus == OperationalStatus.Up
                    && x.SupportsMulticast
                    && x.NetworkInterfaceType != NetworkInterfaceType.Loopback
                )
                .SelectMany(x => x.GetIPProperties().UnicastAddresses)
                .Select(x => x.Address)
                .Where(x => x.AddressFamily == AddressFamily.InterNetwork)
                .ToArray();
        }
        catch (NetworkInformationException)
        {
            return new IPAddress[0];
        }
    }

    // Who is there? And for those known by now without an address: where?
    byte[] Question()
    {
        var questions = new[] { Plain, Encrypted }.Select(x => Tuple.Create(Encoded(x, x), Ptr)).ToList();
        foreach (var x in instances.Where(x => !services.ContainsKey(x)).Take(20))
        foreach (int kind in new[] { Srv, Txt })
            questions.Add(Tuple.Create(Encoded(x, Kind(x)), kind));
        var m = new MemoryStream();
        m.Write(new byte[] { 0, 0, 0, 0, 0, (byte)questions.Count, 0, 0, 0, 0, 0, 0 }, 0, 12);
        foreach (var q in questions)
        {
            m.Write(q.Item1, 0, q.Item1.Length);
            m.Write(new byte[] { 0, (byte)q.Item2, 0x80, 1 }, 0, 4); // 0x80 = please answer only me
        }
        return m.ToArray();
    }

    static string Kind(string instance)
    {
        return new[] { Plain, Encrypted }.FirstOrDefault(x => instance.EndsWith("." + x, StringComparison.OrdinalIgnoreCase));
    }

    // The name of a device is one single part, even with dots in it
    static byte[] Encoded(string name, string kind)
    {
        var parts = kind.Split('.').ToList();
        if (name.Length > kind.Length)
            parts.Insert(0, name.Substring(0, name.Length - kind.Length - 1));
        var m = new MemoryStream();
        foreach (var x in parts.Select(Encoding.UTF8.GetBytes))
        {
            m.WriteByte((byte)Math.Min(63, x.Length));
            m.Write(x, 0, Math.Min(63, x.Length));
        }
        m.WriteByte(0);
        return m.ToArray();
    }

    // One answer from the network. Anything can come in there, broken ones are left out
    public void Take(byte[] d, IPAddress sender)
    {
        try
        {
            if ((d[2] & 0x80) == 0)
                return;
            int at = 12;
            for (int i = Two(d, 4); i > 0; i--)
            {
                Name(d, ref at);
                at += 4;
            }
            for (int i = Two(d, 6) + Two(d, 8) + Two(d, 10); i > 0; i--)
            {
                string name = Name(d, ref at);
                int kind = Two(d, at);
                int length = Two(d, at + 8);
                at += 10;
                Entry(d, name, kind, at, length, sender);
                at += length;
            }
        }
        catch (IndexOutOfRangeException) { }
        catch (ArgumentException) { }
    }

    void Entry(byte[] d, string name, int kind, int at, int length, IPAddress sender)
    {
        if (kind == Ptr)
        {
            string instance = Name(d, ref at);
            if (Kind(instance) != null)
                instances.Add(instance);
        }
        else if (kind == Srv && Kind(name) != null)
        {
            int port = Two(d, at + 4);
            at += 6;
            instances.Add(name);
            services[name] = new Service
            {
                Host = Name(d, ref at),
                Port = port,
                Sender = sender,
            };
        }
        else if (kind == Txt && Kind(name) != null)
        {
            for (int end = at + length; at < end; at += d[at] + 1)
            {
                string text = Encoding.UTF8.GetString(d, at + 1, d[at]);
                if (text.StartsWith("rs=", StringComparison.OrdinalIgnoreCase))
                    paths[name] = text.Substring(3).Trim('/', ' ');
            }
        }
        else if (kind == A && length == 4)
        {
            var address = new IPAddress(d.Skip(at).Take(4).ToArray()); // first: a cut off one fails here
            if (!hosts.ContainsKey(name))
                hosts[name] = new List<IPAddress>();
            hosts[name].Add(address);
        }
    }

    static int Two(byte[] d, int at)
    {
        return d[at] << 8 | d[at + 1];
    }

    static string Name(byte[] d, ref int at)
    {
        var parts = new List<string>();
        int i = at;
        bool jumped = false;
        for (int steps = 0; steps < 100; steps++)
        {
            int n = d[i];
            if (n >= 0xC0)
            {
                if (!jumped)
                    at = i + 2;
                jumped = true;
                i = (n & 0x3F) << 8 | d[i + 1];
                continue;
            }
            i++;
            if (n == 0)
            {
                if (!jumped)
                    at = i;
                return string.Join(".", parts);
            }
            parts.Add(Encoding.UTF8.GetString(d, i, n));
            i += n;
        }
        throw new ArgumentException(); // goes round in circles
    }

    // Without encryption first: many devices have a certificate nobody can check, and the others already work this way
    public List<Tuple<string, string>> Result()
    {
        var all = new List<Tuple<string, string>>();
        foreach (string kind in new[] { Plain, Encrypted })
        foreach (var x in services.Where(x => Kind(x.Key) == kind).OrderBy(x => x.Key))
        {
            string name = x.Key.Substring(0, x.Key.Length - kind.Length - 1);
            name = Regex.Replace(name, @"[\s\p{C}|]+", " ").Trim();
            string path;
            if (!paths.TryGetValue(x.Key, out path) || !Regex.IsMatch(path, @"^[A-Za-z0-9._/-]+$"))
                path = "eSCL";
            string address = Scanner.Join(
                kind == Encrypted,
                Host(x.Value) + (x.Value.Port == (kind == Encrypted ? 443 : 80) ? "" : ":" + x.Value.Port),
                "/" + path
            );
            if (name != "" && x.Value.Port > 0 && all.All(y => y.Item1 != name))
                all.Add(Tuple.Create(name, address));
        }
        return all;
    }

    // The address the answer came from is certain to be reachable
    IPAddress Host(Service s)
    {
        List<IPAddress> own;
        return !hosts.TryGetValue(s.Host, out own) || own.Contains(s.Sender) ? s.Sender : own[0];
    }
}
