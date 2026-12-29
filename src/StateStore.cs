// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Continuously backs up what is in the window, so work continues after a crash or closing. Everything stays on this PC
using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

public class SavedState
{
    public class PageData
    {
        public int Folge;
        public string Paar;
        public string Jpg;
        public string Pdf;
        public string Text;
        public string Inhalt;
        public string Codes; // missing in states of older versions
        public bool? Trennblatt; // likewise, null = no
        public string Quelle;
        public string Vorher;
        public string Gescannt;
        public bool Geprueft;
        public int Nr;
        public int Dpi;
        public int Stapel;
        public double Dunkel;
        public bool Weg;
        public bool KeinDoppel;
    }

    public class DocData
    {
        public string Name;
        public string Titel;
        public string Datum;
        public string Korr;
        public string Typ;
        public string VName;
        public string VDatum;
        public string VKorr;
        public string VTyp;
        public string[] Tags;
        public string[] VTags;
        public bool DatumVonHand;
        public string NameMuster;
        public string TitelMuster;
        public int[] Seiten;
        public bool Geschickt;
        public string Sendung;
        public string Unterwegs;
        public int? Vorbelegung; // position in Vorbelegungen
    }

    public class DocStepData
    {
        public int Dok;
        public int[] Seiten;
        public bool[] Weg;
        public string[] Text;
        public bool[] KeinDoppel;
        public DocFields Felder;
        public Suggestion Vorschlag;
        public int? Vorbelegung;
    } // a document in an earlier step

    public class StepData
    {
        public DocStepData[] D;
        public int[] V;
        public int R;
        public string Frage;
        public string Was; // missing in states of older versions
        public bool Geleert;
        public string Vergabe;
        public PictureData[] Bilder; // missing in states of older versions
    }

    // the other image files of a page, for a step that rotated or straightened it
    public class PictureData
    {
        public int Seite;
        public string Jpg;
        public string Vorher;
    }

    public PageData[] Seiten;
    public DocData[] Doks;
    public int[] Offen;
    public int[] Vorder;
    public int Rueck;
    public int Lauf; // Offen = what is in the window right now; Doks and Seiten also contain those from the steps
    public StepData[] Zurueck;
    public StepData[] Vor;
    public Presets[] Vorbelegungen; // each only once
}

// One folder per running editor. The locked file "offen" shows others that it is in use; after a crash Windows releases it
public class StateStore
{
    public string Folder;
    FileStream lockFile;
    string lastValue = "";
    readonly object gate = new object();
    string FilePath
    {
        get { return Path.Combine(Folder, "stand.json"); }
    }
    static JavaScriptSerializer Js
    {
        get { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; }
    }

    bool TryLock(string o)
    {
        try
        {
            lockFile = new FileStream(Path.Combine(o, "offen"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            Folder = o;
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    // Takes over the newest state left behind or creates a new folder (then null)
    public SavedState Begin(string root)
    {
        Directory.CreateDirectory(root);
        foreach (
            var o in Directory
                .GetDirectories(root)
                .OrderByDescending(x => File.GetLastWriteTimeUtc(Path.Combine(x, "stand.json")))
        )
        {
            if (!TryLock(o))
                continue;
            try
            {
                if (File.Exists(FilePath))
                {
                    var g = Js.Deserialize<SavedState>(File.ReadAllText(FilePath));
                    if (g != null && g.Doks != null && g.Seiten != null && g.Vorder != null)
                    {
                        g.Offen = g.Offen ?? Enumerable.Range(0, g.Doks.Length).ToArray();
                        g.Zurueck = g.Zurueck ?? new SavedState.StepData[0];
                        g.Vor = g.Vor ?? new SavedState.StepData[0];
                        return g;
                    }
                }
            }
            catch (Exception) { }
            bool empty = !File.Exists(FilePath);
            Release();
            if (empty && Directory.GetCreationTimeUtc(o) < DateTime.UtcNow.AddMinutes(-5))
                try
                {
                    Directory.Delete(o, true);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { } // leftovers without a state; unreadable states are left alone
        }
        string fresh = Path.Combine(
            root,
            DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-" + System.Diagnostics.Process.GetCurrentProcess().Id
        );
        Directory.CreateDirectory(fresh);
        for (int i = 0; i < 20 && !TryLock(fresh); i++)
            System.Threading.Thread.Sleep(50);
        Folder = fresh;
        return null;
    }

    // null = nothing to back up. First write beside it, then swap, so half a file never remains
    public bool Write(SavedState g)
    {
        lock (gate) // comes from the window and, when sending, from the background
            return Replace(g);
    }

    bool Replace(SavedState g)
    {
        try
        {
            string t = g == null ? "" : Js.Serialize(g);
            if (t == lastValue)
                return true;
            if (t == "")
                File.Delete(FilePath);
            else
            {
                string n = FilePath + ".neu";
                File.WriteAllText(n, t);
                if (File.Exists(FilePath))
                    File.Replace(n, FilePath, null);
                else
                    File.Move(n, FilePath);
            }
            lastValue = t;
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    void Release()
    {
        if (lockFile != null)
            lockFile.Dispose();
        lockFile = null;
    }

    public void Finish(bool keep)
    {
        Release();
        if (!keep)
            try
            {
                Directory.Delete(Folder, true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
    }
}
