// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// What "Mehrere bearbeiten" and "Speichern" remember: recently used patterns and folders, plus the counter. And which correspondent
// was sent with which kind. Usable without a window.
// A file of its own in a folder of its own: all open windows share it, and copying back a backup from before a beta
// does not set the counter back
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

public class Remembered
{
    public const string Names = "Namen";
    public const string Title = "Titel";
    public const string Folders = "Ordner";
    const int AtMost = 8;
    const int LargestNumber = 999999999;

    const string Correspondents = "Korrespondenten";
    const int MostCorrespondents = 300;

    // Sent with this kind and this correspondent, so many times
    public class Learned
    {
        public string Verbindung;
        public string Art;
        public string Korrespondent;
        public int Anzahl;

        public bool Same(Learned x)
        {
            var same = StringComparer.CurrentCultureIgnoreCase;
            return Verbindung == x.Verbindung && same.Equals(Art, x.Art) && same.Equals(Korrespondent, x.Korrespondent);
        }
    }

    // Numbers that were given out at once
    public class NumberBlock
    {
        public string Id;
        public int Von;
        public int Bis;
        public int Stellen;
    }

    public class Counter
    {
        public int Next = 1;
        public int Digits = 4;

        // How it appears in the window, the leading zeros show the digits
        public override string ToString()
        {
            return Next.ToString().PadLeft(Digits, '0');
        }

        // null = not a number
        public static Counter FromText(string text)
        {
            int n;
            text = text.Trim();
            return text.Length > 0 && text.Length <= 9 && text.All(x => x >= '0' && x <= '9') && int.TryParse(text, out n)
                ? new Counter { Next = n, Digits = text.Length }
                : null;
        }
    }

    public static readonly string[] EverythingForNames =
    {
        Names,
        Title,
        "Zaehler",
        "Stellen",
        "Vergaben",
        "Zurueckgegeben",
        Correspondents,
    };

    readonly string file;

    public static string FileFor(string configFile)
    {
        string name = Path.GetFileNameWithoutExtension(configFile) + ".json";
        return Path.Combine(Path.GetDirectoryName(configFile), "gemerkt", name);
    }

    public Remembered(string file)
    {
        this.file = file;
    }

    // Newest first; empty if nothing can be read
    public string[] List(string what)
    {
        try
        {
            string[] list = null;
            WithFile(d =>
            {
                list = Texts(d, what);
                return false;
            });
            return list;
        }
        catch (Exception)
        {
            return new string[0];
        }
    }

    // To the front; failing to remember it holds nothing up
    public void ToFront(string what, params string[] values)
    {
        try
        {
            WithFile(d =>
            {
                var old = Texts(d, what);
                var fresh = values.Where(x => !string.IsNullOrWhiteSpace(x)).Concat(old).Distinct().Take(AtMost).ToArray();
                d[what] = fresh;
                return !fresh.SequenceEqual(old);
            });
        }
        catch (Exception) { }
    }

    // Newest first; empty if nothing can be read
    public Learned[] AllLearned()
    {
        try
        {
            var list = new Learned[0];
            WithFile(d =>
            {
                list = ReadLearned(d);
                return false;
            });
            return list;
        }
        catch (Exception)
        {
            return new Learned[0];
        }
    }

    // Failing to remember it holds nothing up
    public void Learn(IEnumerable<Learned> fresh)
    {
        try
        {
            WithFile(d =>
            {
                var list = ReadLearned(d).ToList();
                foreach (var x in fresh)
                {
                    var old = list.FirstOrDefault(x.Same);
                    list.Remove(old);
                    x.Anzahl = 1 + (old == null ? 0 : old.Anzahl);
                    list.Insert(0, x);
                }
                d[Correspondents] = list.Take(MostCorrespondents).ToArray();
                return true;
            });
        }
        catch (Exception) { }
    }

    // Throws if it cannot be written: whoever deletes something has to know that it is still there
    public void Unlearn(IEnumerable<Learned> gone)
    {
        WithFile(d =>
        {
            d[Correspondents] = ReadLearned(d).Where(x => !gone.Any(x.Same)).ToArray();
            return true;
        });
    }

    static Learned[] ReadLearned(Dictionary<string, object> d)
    {
        object x;
        return d.TryGetValue(Correspondents, out x) && x != null
            ? new JavaScriptSerializer()
                .ConvertToType<Learned[]>(x)
                .Where(y =>
                    y != null && y.Verbindung != null && !string.IsNullOrEmpty(y.Art) && !string.IsNullOrEmpty(y.Korrespondent)
                )
                .ToArray()
            : new Learned[0];
    }

    // If the file is corrupt, everything is forgotten anyway
    public void Forget(params string[] what)
    {
        if (!File.Exists(file))
            return;
        SetAside();
        WithFile(d => what.Count(d.Remove) > 0);
        File.Delete(file + ".kaputt");
    }

    // Throws if it cannot be read: starting at 1 would give numbers twice
    public Counter State()
    {
        Counter z = null;
        WithFile(d =>
        {
            z = Read(d);
            return false;
        });
        return z;
    }

    // Gives out this many numbers in a row, they count as used at once. byHand: start with this one, but only
    // if the counter is still at seen. null = another window has given out numbers in the meantime
    public NumberBlock Take(int count, Counter byHand = null, int seen = 0)
    {
        NumberBlock fresh = null;
        if (byHand != null && seen == 0)
            SetAside();
        WithFile(d =>
        {
            var z = Read(d);
            var blocks = Blocks(d, "Vergaben");
            if (byHand != null)
            {
                if (seen != 0 && z.Next != seen)
                    return false;
                if (z.Next != byHand.Next)
                    blocks.Clear(); // from the start: earlier ones can no longer be given back
                z = byHand;
            }
            if (z.Next > LargestNumber - count)
                throw new Exception(Lang.T("The counter has reached its end. Please enter a smaller number."));
            fresh = new NumberBlock
            {
                Id = Guid.NewGuid().ToString("N"),
                Von = z.Next,
                Bis = z.Next + count - 1,
                Stellen = z.Digits,
            };
            blocks.Add(fresh);
            d["Zaehler"] = fresh.Bis + 1;
            d["Stellen"] = z.Digits;
            Set(d, "Vergaben", blocks.Skip(blocks.Count - 100));
            return true;
        });
        return fresh;
    }

    // Go on with this number, only if the counter is still at seen (0 = could not be read). false = another window has given out numbers
    public bool GoOnWith(Counter next, int seen)
    {
        bool worked = true;
        if (seen == 0)
            SetAside();
        WithFile(d =>
        {
            var z = Read(d);
            worked = seen == 0 || z.Next == seen;
            if (!worked)
                return false;
            if (z.Next != next.Next)
                Set(d, "Vergaben", new NumberBlock[0]); // earlier ones can no longer be given back
            d["Zaehler"] = next.Next;
            d["Stellen"] = next.Digits;
            return true;
        });
        return worked;
    }

    // After "Rückgängig": only if no others were given out since
    public bool GiveBack(string id)
    {
        bool worked = false;
        WithFile(d =>
        {
            var blocks = Blocks(d, "Vergaben");
            var last = blocks.LastOrDefault();
            worked = last != null && last.Id == id && Read(d).Next == last.Bis + 1;
            if (!worked)
                return false;
            blocks.Remove(last);
            d["Zaehler"] = last.Von;
            Set(d, "Vergaben", blocks);
            Set(d, "Zurueckgegeben", Blocks(d, "Zurueckgegeben").Concat(new[] { last }));
            return true;
        });
        return worked;
    }

    // After "Wiederherstellen": false = someone else has the numbers by now
    public bool TakeAgain(string id)
    {
        bool worked = true;
        WithFile(d =>
        {
            var free = Blocks(d, "Zurueckgegeben");
            var mine = free.FirstOrDefault(x => x.Id == id);
            if (mine == null)
                return false; // never given back
            worked = Read(d).Next == mine.Von;
            if (!worked)
                return false;
            free.Remove(mine);
            d["Zaehler"] = mine.Bis + 1;
            Set(d, "Zurueckgegeben", free);
            Set(d, "Vergaben", Blocks(d, "Vergaben").Concat(new[] { mine }));
            return true;
        });
        return worked;
    }

    static string[] Texts(Dictionary<string, object> d, string what)
    {
        object x;
        var list = d.TryGetValue(what, out x) ? x as IEnumerable : null;
        return list == null ? new string[0] : list.OfType<string>().ToArray();
    }

    static int Figure(object x)
    {
        if (!(x is int) || (int)x < 0)
            throw new InvalidDataException(Lang.T("The counter cannot be read."));
        return (int)x;
    }

    static Counter Read(Dictionary<string, object> d)
    {
        object x;
        var z = new Counter();
        if (d.TryGetValue("Zaehler", out x))
            z.Next = Figure(x);
        if (d.TryGetValue("Stellen", out x))
            z.Digits = Math.Max(1, Math.Min(9, Figure(x)));
        return z;
    }

    static List<NumberBlock> Blocks(Dictionary<string, object> d, string what)
    {
        object x;
        return d.TryGetValue(what, out x)
            ? new JavaScriptSerializer().ConvertToType<List<NumberBlock>>(x)
            : new List<NumberBlock>();
    }

    static void Set(Dictionary<string, object> d, string what, IEnumerable<NumberBlock> blocks)
    {
        d[what] = blocks.ToArray();
    }

    // Put a corrupt file aside, so a number entered by hand can start anew
    void SetAside()
    {
        try
        {
            State();
        }
        catch (InvalidDataException)
        {
            File.Copy(file, file + ".kaputt", true);
            File.Delete(file);
        }
    }

    // Only one window at a time. run returns whether there is something to write. First write beside it, then swap
    void WithFile(Func<Dictionary<string, object>, bool> run)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        using (TryLock())
        {
            var js = new JavaScriptSerializer();
            var d = new Dictionary<string, object>(); // Unknown values are kept, for example from a newer version
            if (File.Exists(file))
                try
                {
                    d = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(file));
                    if (d == null)
                        throw new InvalidDataException();
                }
                catch (Exception e)
                {
                    if (e is IOException || e is UnauthorizedAccessException)
                        throw;
                    throw new InvalidDataException(Lang.T("The counter cannot be read."));
                }
            if (!run(d))
                return;
            string fresh = file + ".neu";
            using (var f = File.Create(fresh))
            {
                var b = Encoding.UTF8.GetBytes(js.Serialize(d));
                f.Write(b, 0, b.Length);
                f.Flush(true);
            }
            if (File.Exists(file))
                File.Replace(fresh, file, null);
            else
                File.Move(fresh, file);
        }
    }

    // Each change waits for the disk, which takes long while scanning. Uneven pauses, so nobody always comes too late
    FileStream TryLock()
    {
        var waiting = Stopwatch.StartNew();
        var pause = new Random(Guid.NewGuid().GetHashCode());
        while (true)
            try
            {
                return new FileStream(file + ".sperre", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException)
            {
                if (waiting.ElapsedMilliseconds > 10000)
                    throw;
                Thread.Sleep(pause.Next(5, 25));
            }
    }
}
