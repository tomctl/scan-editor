// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Log of the outbox: one CSV file per month that Excel opens directly. Stays on this PC, the token is never in it
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

public class SendLog
{
    static string Header
    {
        get { return Lang.T("Time;Operation;Title;Date;Correspondent;Type;Tags;Pages;Number in Paperless;Message"); }
    }
    static string Column
    {
        get { return ";" + Lang.T("Connection"); }
    } // at the very end, so older lines of the same file still fit

    public readonly string Folder;
    public volatile bool WithConnection; // with two or more connections it says where it was sent
    readonly object gate = new object();

    public SendLog(string folder)
    {
        Folder = folder;
    }

    public string FilePath
    {
        get { return Path.Combine(Folder, "protokoll-" + DateTime.Now.ToString("yyyy-MM") + ".csv"); }
    }

    // s = null: entry without a document
    public void Write(string operation, OutboxItem s, string message, string destination)
    {
        Write(operation, new[] { s ?? new OutboxItem { Tags = new string[0] } }, message, destination);
    }

    // An error here must never hold up sending
    public void Write(string operation, IEnumerable<OutboxItem> which, string message, string destination)
    {
        bool with = WithConnection;
        string time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        var lines = which
            .Select(s =>
                string.Join(
                    ";",
                    new[]
                    {
                        time,
                        operation,
                        s.Titel,
                        s.Datum,
                        s.Korrespondent,
                        s.Typ,
                        string.Join(", ", s.Tags),
                        s.Seiten > 0 ? s.Seiten.ToString() : "",
                        s.Nummer,
                        message,
                    }.Select(Field)
                ) + (with ? ";" + Field(destination) : "")
            )
            .ToArray();
        lock (gate)
            for (int i = 0; i < 5; i++)
                try
                {
                    Append(lines, with);
                    return;
                }
                catch (IOException)
                {
                    Thread.Sleep(50); // a second editor is writing, or Excel keeps the file open
                }
                catch (UnauthorizedAccessException)
                {
                    return;
                }
    }

    void Append(string[] lines, bool with)
    {
        Directory.CreateDirectory(Folder);
        bool fresh = !File.Exists(FilePath);
        if (!fresh && with)
        {
            string header = File.ReadLines(FilePath).FirstOrDefault();
            // maybe written in another language
            if (header != null && header.Split(';').Length == Header.Split(';').Length) // the second connection was added in the middle of the month
                File.WriteAllLines(
                    FilePath,
                    new[] { header + Column }.Concat(File.ReadAllLines(FilePath).Skip(1)),
                    new UTF8Encoding(true)
                );
        }
        using (var w = new StreamWriter(FilePath, true, new UTF8Encoding(fresh)))
        {
            if (fresh)
                w.WriteLine(Header + (with ? Column : ""));
            foreach (var line in lines)
                w.WriteLine(line);
        }
    }

    static string Field(string t)
    {
        t = (t ?? "").Replace("\r", " ").Replace("\n", " ");
        if (t != "" && "=+-@\t".IndexOf(t[0]) >= 0)
            t = "'" + t; // otherwise Excel calculates with it, and titles come from other people's letters
        return t.IndexOfAny(new[] { ';', '"' }) < 0 ? t : "\"" + t.Replace("\"", "\"\"") + "\"";
    }
}
