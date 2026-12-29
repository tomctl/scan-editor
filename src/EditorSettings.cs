// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Settings: file, checking and applying. The window is in EditorSettingsWindow.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

public partial class Editor
{
    public string TargetFolder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

#if TEST
    public string ConfigFile = Path.Combine(Path.GetTempPath(), @"ed-test\empty\einstellungen.txt"); // never the real ones
#else
    public string ConfigFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        @"Scan-Editor\einstellungen.txt"
    );
#endif
    public int DpiIndex;
    public int ColorIndex;
    public bool Straight = true;
    public bool SetUpright = true;
    public bool BothSides = true; // only has an effect if the scanner can do it
    public bool SavingIsMain;
    public string Choice = "";
    public bool OpenFolderAfter = true;
    public bool Copy;
    public PdfProperties Properties = new PdfProperties(); // of saved PDFs
    Dictionary<string, string> config = new Dictionary<string, string>(); // Choice = printer, empty = automatic

    string Value(string n, string otherwise)
    {
        string w;
        return config.TryGetValue(n, out w) && w != "" ? w : otherwise;
    }

    // Never used: no settings and nothing else an earlier version would have left behind.
    // This start already creates "update" and "vor-beta"
    bool NewlyInstalled()
    {
        string folder = Path.GetDirectoryName(ConfigFile);
        try
        {
            return !File.Exists(ConfigFile)
                && (
                    !Directory.Exists(folder)
                    || !Directory.GetFiles(folder).Any()
                        && Directory.GetDirectories(folder).Select(Path.GetFileName).All(x => x == "update" || x == "vor-beta")
                );
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return false;
    }

    // Straight into the file: after a crash on the first time it would look like an old installation otherwise
    void RecommendForNew()
    {
        namePattern = Presets.RecommendedName;
        titlePattern = Presets.RecommendedTitle;
        nameExact = titleExact = true;
        WritePresetConfig(config);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ConfigFile));
            File.WriteAllLines(ConfigFile, config.Select(x => x.Key + "=" + x.Value));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    string language = ""; // as in the settings, empty = like Windows

    public void ReadConfig()
    {
        if (NewlyInstalled())
            RecommendForNew();
        try
        {
            foreach (var x in Lines(File.ReadAllLines(ConfigFile)))
                config[x.Key] = x.Value;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        language = Value("sprache", "");
        Lang.Choose(language);
        TargetFolder = Value("ordner", TargetFolder);
        var first = Connections.Find(Connection.First);
        Connections.Read(ConnectionsPath, Value("paperless", first != null ? first.Service.Url : ""), Value("verbindung", ""));
        Choice = Value("drucker", "");
        OpenFolderAfter = Value("ordnerauf", "1") == "1";
        Copy = Value("kopie", "0") == "1";
        Properties = PdfProperties.Read(config);
        DpiIndex = Math.Max(0, Math.Min(2, Figure("dpi", 0)));
        ColorIndex = Figure("farbe", 0) == 1 ? 1 : 0;
        Straight = Value("gerade", "1") == "1";
        SetUpright = Value("richten", "1") == "1";
        BothSides = Value("beideseiten", "1") == "1";
        SeparatorSheet.Own = SeparatorSheet.Lines(Value("trennzeichen", ""));
        // What the scanner could do last time: this way the right buttons are there at once. Only valid for the same printer
        string capabilities = Value("scannerkann", "");
        int separator = capabilities.IndexOf('|');
        if (separator >= 0 && capabilities.Substring(separator + 1) == Choice)
            canShown = can = Scanner.Capabilities.FromText(capabilities.Substring(0, separator));
        scannerLast = Value("scannerzuletzt", "");
        flatbedKnown = Value("glasbekannt", "0") == "1";
        settingsSection = Value("einstellungsbereich", SectionGeneral);
        reports = Value("fehlerberichte", "1") == "1";
        ReadListConfig();
        SavingIsMain = Value("haupt", Service.Ready ? "senden" : "speichern") == "speichern";
        ReadUpdateConfig();
        ReadPresetConfig();
        sideSettings = SideSettings();
    }

    int Figure(string n, int otherwise)
    {
        int i;
        return int.TryParse(Value(n, ""), out i) ? i : otherwise;
    }

    public class SettingsInput
    {
        public string Folder;
        public bool? FolderExists; // already checked; null = not yet
        public List<ConnectionInput> Connections;
        public string Active; // id of the connection that Url and Token apply to
        public string Url
        {
            get { return Connections.Single(x => x.Id == Active).Url; }
            set { Connections.Single(x => x.Id == Active).Url = value; }
        }
        public string Token
        {
            get { return Connections.Single(x => x.Id == Active).Token; }
            set { Connections.Single(x => x.Id == Active).Token = value; }
        }
        public string Printer;
        public bool Open;
        public bool Copy;
        public PdfProperties Properties;
        public bool Straight;
        public bool SetUpright;
        public bool BothSides;
        public string[] SeparatorMarks;
        public bool SavingIsMain;
        public int Dpi;
        public int Color;
        public string Language; // empty = as in Windows
        public string Updates;
        public bool Betas;
        public bool Reports;
    }

    public SettingsInput Current()
    {
        return new SettingsInput
        {
            Folder = TargetFolder,
            Connections = Connections.All.Select(x => new ConnectionInput(x)).ToList(),
            Active = Connections.Active.Id,
            Printer = Choice,
            Open = OpenFolderAfter,
            Copy = Copy,
            Properties = Properties.Copy(),
            Straight = Straight,
            SetUpright = SetUpright,
            BothSides = BothSides,
            SeparatorMarks = SeparatorSheet.Own,
            SavingIsMain = SavingIsMain,
            Dpi = DpiIndex,
            Color = ColorIndex,
            Language = language,
            Updates = updateMode,
            Betas = UpdateBetas,
            Reports = reports,
        };
    }

    // A file of its own: every window writes to einstellungen.txt when closing and would remove new connections again
    string ConnectionsPath
    {
        get { return Path.ChangeExtension(ConfigFile, "verbindungen.json"); }
    }

    public void WriteConfig(SettingsInput a)
    {
        // Unknown keys are kept, for example from a newer version
        var fresh = new Dictionary<string, string>(config);
        fresh["ordner"] = a.Folder;
        var first = a.Connections.FirstOrDefault(x => x.Id == Connection.First);
        fresh["paperless"] = first != null ? first.Url : "";
        fresh["verbindung"] = a.Active;
        fresh["drucker"] = a.Printer;
        fresh["ordnerauf"] = a.Open ? "1" : "0";
        fresh["kopie"] = a.Copy ? "1" : "0";
        a.Properties.Write(fresh);
        fresh["dpi"] = a.Dpi.ToString();
        fresh["farbe"] = a.Color.ToString();
        fresh["gerade"] = a.Straight ? "1" : "0";
        fresh["richten"] = a.SetUpright ? "1" : "0";
        fresh["beideseiten"] = a.BothSides ? "1" : "0";
        if (a.SeparatorMarks.Length > 0 || fresh.ContainsKey("trennzeichen"))
            fresh["trennzeichen"] = string.Join("\t", a.SeparatorMarks);
        fresh["scannerkann"] = can == null || a.Printer != Choice ? "" : can + "|" + a.Printer;
        if (scannerLast != "")
            fresh["scannerzuletzt"] = scannerLast;
        if (flatbedKnown)
            fresh["glasbekannt"] = "1";
        fresh["einstellungsbereich"] = settingsSection;
        fresh["haupt"] = a.SavingIsMain ? "speichern" : "senden";
        fresh["bildgroesse"] = ((int)size.Value).ToString();
        fresh["weggelassene"] = filter == Filter.WithoutOmitted ? "0" : "1";
        fresh["ansicht"] = asList ? "liste" : "seiten";
        fresh["fehlerberichte"] = a.Reports ? "1" : "0";
        if (a.Language != "" || fresh.ContainsKey("sprache"))
            fresh["sprache"] = a.Language;
        WriteListConfig(fresh);
        WriteUpdateConfig(fresh, a);
        WritePresetConfig(fresh);
        Directory.CreateDirectory(Path.GetDirectoryName(ConfigFile));
        File.WriteAllLines(ConfigFile, MergeOtherWindows(fresh).Select(x => x.Key + "=" + x.Value));
        config = fresh;
        sideSettings = SideSettings();
    }

    // These values can be changed on the side. If another window did that and this one did not, the other one wins
    static readonly string[][] SideSettingGroups =
    {
        new[] { "ordner" },
        new[] { "trennzeichen" },
        new[] { "vorschlagname", "vorschlagtitel", "vorschlagzeitraum", "vorschlagdatum" },
    };
    Dictionary<string, string> sideSettings; // what they were in this window when it last read or wrote

    Dictionary<string, string> SideSettings()
    {
        var d = new Dictionary<string, string> { { "ordner", TargetFolder } };
        if (SeparatorSheet.Own.Length > 0 || config.ContainsKey("trennzeichen"))
            d["trennzeichen"] = string.Join("\t", SeparatorSheet.Own);
        WritePresetConfig(d);
        return d;
    }

    Dictionary<string, string> MergeOtherWindows(Dictionary<string, string> fresh)
    {
        if (!File.Exists(ConfigFile))
            return fresh;
        var file = Lines(File.ReadAllLines(ConfigFile));
        var everything = new Dictionary<string, string>(fresh);
        Func<Dictionary<string, string>, string, string> value = (d, n) => d.ContainsKey(n) ? d[n] : null;
        foreach (var group in SideSettingGroups)
            if (group.All(n => value(fresh, n) == value(sideSettings, n)))
                foreach (var n in group)
                {
                    everything.Remove(n);
                    if (file.ContainsKey(n))
                        everything[n] = file[n];
                }
        return everything;
    }

    static Dictionary<string, string> Lines(string[] lines)
    {
        var d = new Dictionary<string, string>();
        foreach (var z in lines)
        {
            int i = z.IndexOf('=');
            if (i > 0)
                d[z.Substring(0, i)] = z.Substring(i + 1).Trim();
        }
        return d;
    }

    // adds https:// and removes /api; null = not a valid address
    static string Address(string url)
    {
        Uri u;
        url = url.Trim();
        if (url == "")
            return "";
        if (!url.Contains("://"))
            url = "https://" + url;
        if (
            !Uri.TryCreate(url, UriKind.Absolute, out u)
            || (u.Scheme != "https" && u.Scheme != "http")
            || u.Host == ""
            || u.Query != ""
            || u.UserInfo != ""
        )
            return null;
        return Regex.Replace(url, "(/api)?/*$", "");
    }

    static string AddressInvalid
    {
        get { return Lang.T("The Paperless address is not valid. Example: https://paperless.example.com:8081"); }
    }

    // From the field in the settings. "Automatisch" is empty, no matter what follows
    static string Printer(string d)
    {
        d = d.Trim();
        return d.StartsWith(Lang.T("Automatic"), StringComparison.CurrentCultureIgnoreCase) ? "" : d;
    }

    // null = fine, otherwise in which section something is wrong, and what. Only changes are checked:
    // a folder or printer that cannot be reached right now does not hold up the other settings
    Tuple<string, string> FindInvalid(SettingsInput fresh)
    {
        if (
            fresh.Printer != ""
            && fresh.Printer != Choice
            && !Scanner.IsAddress(fresh.Printer)
            && !Scanner.Listed().Any(x => x.Item1 == fresh.Printer)
        )
            return Tuple.Create(
                SectionScanning,
                Lang.T(
                    "Windows does not know this scanner: {0}\n\nPlease choose one from the list or enter its IP address.",
                    fresh.Printer
                )
            );
        string pattern = fresh.Properties.Error();
        if (pattern != null)
            return Tuple.Create(SectionSaving, pattern);
        if (fresh.Folder == TargetFolder || (fresh.FolderExists ?? FolderIsThere(fresh.Folder)))
            return null;
        return Tuple.Create(SectionSaving, Lang.T("The save folder does not exist:\n{0}", fresh.Folder));
    }

    static bool FolderIsThere(string folder)
    {
        try
        {
            return Path.IsPathRooted(folder) && Directory.Exists(folder);
        }
        catch (ArgumentException)
        {
            return false; // invalid characters
        }
    }

    static string CleanFolder(string folder)
    {
        return folder.Trim().Trim('"');
    }

    // null = applied and saved, otherwise what is wrong
    public string Apply(SettingsInput fresh)
    {
        fresh.Printer = Printer(fresh.Printer);
        fresh.Folder = CleanFolder(fresh.Folder);
        var wrong = FindInvalid(fresh);
        if (wrong != null)
            return wrong.Item2;
        // Created, but nothing entered
        fresh.Connections = fresh
            .Connections.Where(x => Connections.Find(x.Id) != null || (x.Name + x.Url + x.Token).Trim() != "")
            .ToList();
        if (fresh.Connections.Count == 0) // the last one was deleted. A new id, because old ones are never given out again
            fresh.Connections.Add(new ConnectionInput { Id = Connection.NewId() });
        foreach (var x in fresh.Connections)
        {
            string url = Address(x.Url);
            if (url == null)
                return AddressInvalid + (fresh.Connections.Count > 1 ? "\n\n" + x.Url : "");
            x.Url = url;
            x.Token = x.Token.Trim();
        }
        var same = fresh
            .Connections.GroupBy(x => Connection.DisplayText(x.Name, x.Url), StringComparer.CurrentCultureIgnoreCase)
            .FirstOrDefault(x => x.Count() > 1);
        if (same != null)
            return Lang.T("Two connections are called “{0}”\n\nPlease give them different names.", same.Key);
        if (fresh.Connections.All(x => x.Id != fresh.Active))
            fresh.Active = fresh.Connections[0].Id;
        try
        {
            Connections.Apply(fresh.Connections, ConnectionsPath, () => WriteConfig(fresh));
        }
        catch (Exception e)
        {
            return Lang.T("The settings could not be saved: {0}", e.Message);
        }
        SyncOutbox();
        rearrange = UsesPaperless != forPaperless;
        SetScanner(fresh.Printer);
        SetFolder(fresh.Folder);
        OpenFolderAfter = fresh.Open;
        Copy = fresh.Copy;
        Properties = fresh.Properties.Copy();
        Straight = fresh.Straight;
        SetUpright = fresh.SetUpright;
        BothSides = fresh.BothSides;
        SeparatorSheet.Own = fresh.SeparatorMarks;
        DpiIndex = fresh.Dpi;
        ColorIndex = fresh.Color;
        reports = fresh.Reports;
        language = fresh.Language;
        if (!reports)
            RemoveReport();
        ApplyUpdateConfig(fresh);
        if (SavingIsMain != fresh.SavingIsMain)
        {
            SavingIsMain = fresh.SavingIsMain;
            var w = (Panel)sendButton.Parent;
            var inFront = SavingIsMain ? (UIElement)saveGroup : sendButton;
            w.Children.Remove(inFront);
            w.Children.Insert(w.Children.IndexOf(SavingIsMain ? (UIElement)sendButton : saveGroup), inFront);
        }
        return null;
    }
}
