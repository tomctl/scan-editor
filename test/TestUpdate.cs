// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Update against a fake GitHub. Only small programs that the test builds itself are replaced:
// they contain the real Updater.cs, note that they ran, and exit
using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

class GitHub
{
    public readonly List<string> Asked = new List<string>();
    public string Answer; // null = 404
    public string Blocked; // 403, until this time in Unix seconds
    public byte[] Exe = new byte[0];
    public string Sum;
    public string Kind = "";
    public string Redirect = "http://localhost:18978";
    public readonly ManualResetEvent Resume = new ManualResetEvent(false);
    readonly HttpListener l = new HttpListener();

    public GitHub()
    {
        l.Prefixes.Add("http://localhost:18977/"); // api.github.com and github.com
        l.Prefixes.Add("http://localhost:18978/"); // the file storage
        l.Start();
        new Thread(() =>
        {
            while (true)
                try
                {
                    var c = l.GetContext();
                    Task.Run(() => Serve(c));
                }
                catch (Exception)
                {
                    return;
                }
        })
        {
            IsBackground = true,
        }.Start();
    }

    public int Figure
    {
        get
        {
            lock (Asked)
                return Asked.Count;
        }
    }

    void Serve(HttpListenerContext c)
    {
        try
        {
            var u = c.Request.Url;
            if (u.AbsolutePath.StartsWith("/haengt")) // a Paperless that does not get finished
            {
                Resume.WaitOne(60000);
                c.Response.Abort();
                return;
            }
            lock (Asked)
                Asked.Add(u.Port + u.PathAndQuery);
            byte[] d = new byte[0];
            if (u.Port % 1000 == 977 && u.AbsolutePath.Contains("/download/"))
            {
                c.Response.StatusCode = 302;
                c.Response.Headers["Location"] = Redirect + u.AbsolutePath;
            }
            else if (u.AbsolutePath.Contains("/download/"))
                d = u.AbsolutePath.EndsWith(".sha256") ? Encoding.ASCII.GetBytes(Sum + "  Scan-Editor.exe\n") : Exe;
            else if (Blocked != null)
            {
                c.Response.StatusCode = 403;
                c.Response.Headers["X-RateLimit-Remaining"] = "0";
                c.Response.Headers["X-RateLimit-Reset"] = Blocked;
            }
            else if (Answer == null)
                c.Response.StatusCode = 404;
            else
                d = Encoding.UTF8.GetBytes(Answer);
            bool exe = u.Port % 1000 == 978 && u.AbsolutePath.EndsWith(".exe");
            c.Response.ContentLength64 = d.Length;
            if (exe && (Kind == "abbruch" || Kind == "still"))
            {
                c.Response.OutputStream.Write(d, 0, d.Length / 2);
                c.Response.OutputStream.Flush();
                if (Kind == "still")
                    Resume.WaitOne(20000);
                c.Response.Abort();
                return;
            }
            c.Response.OutputStream.Write(d, 0, d.Length);
            c.Response.Close();
        }
        catch (Exception) { }
    }

    // Release with this EXE. size = announced size, -1 = the right one
    public void Offer(string numberText, string file, long size = -1)
    {
        Exe = File.ReadAllBytes(file);
        Sum = Updater.Sum(file);
        Kind = "";
        Redirect = "http://localhost:18978";
        Answer = Release(numberText, size < 0 ? Exe.Length : size);
    }

    public static string Release(string numberText, long size)
    {
        return "{\"tag_name\":\"v"
            + numberText
            + "\",\"assets\":[{\"name\":\"Scan-Editor.exe\",\"size\":"
            + size
            + "},{\"name\":\"Scan-Editor.exe.sha256\",\"size\":82}]}";
    }

    public void Closed()
    {
        Resume.Set();
        l.Stop();
    }
}

// The second rename fails: the old one is already gone, the new one does not get to its place
class SwapFailedException : Updater
{
    int number;

    public SwapFailedException(string folder, AppVersion own)
        : base(folder, own) { }

    protected override void Rename(string origin, string target)
    {
        if (++number == 2)
            throw new IOException("gestört");
        base.Rename(origin, target);
    }
}

class InvalidSignatureException : Updater
{
    public InvalidSignatureException(string folder, AppVersion own)
        : base(folder, own) { }

    protected override string Signature(string file)
    {
        return "Signatur falsch";
    }
}

partial class T
{
    static string up; // folder of this test
    static string upData;
    static GitHub gh;

    string UpExe
    {
        get { return up + @"\programm\Scan-Editor.exe"; }
    }

    // probe: answers the trial start; kind: gut | stirbt | wartet
    string Build(string o, string numberText, bool trial, string kind)
    {
        string file = up + "\\" + numberText + (trial ? "" : "-ohneprobe") + "-" + kind + ".exe";
        string source =
            "[assembly: System.Reflection.AssemblyInformationalVersion(\""
            + numberText
            + "\")]\nstatic class P { static void Main(string[] a) {"
            + "string ich = System.Reflection.Assembly.GetExecutingAssembly().Location;"
            + "System.IO.File.AppendAllText(@\""
            + up
            + "\\log.txt\", \""
            + numberText
            + " \" + (a.Length > 0 ? a[0] : \"start\") + \"\\n\");"
            + "if (a.Length == 2) { "
            + (trial ? "System.IO.File.WriteAllText(a[1], \"" + numberText + "\");" : "")
            + " return; }"
            + "var u = new Updater(@\""
            + upData
            + "\\update\", AppVersion.Own); if (!u.Start(ich)) return;"
            + (kind == "stirbt" ? "return;" : "")
            + "System.IO.File.AppendAllText(@\""
            + up
            + "\\log.txt\", \""
            + numberText
            + " läuft\\n\");"
            + (
                kind == "wartet"
                    ? "System.Threading.Thread.Sleep(120000);"
                    : "u.Started(ich); System.Threading.Thread.Sleep(3000);"
            )
            + "} }";
        var p = new CompilerParameters
        {
            GenerateExecutable = true,
            OutputAssembly = file,
            CompilerOptions = "/target:winexe /codepage:65001",
        };
        p.ReferencedAssemblies.AddRange(
            new[] { "System.dll", "System.Core.dll", "System.Net.Http.dll", "System.Web.Extensions.dll" }
        );
        string main = up + "\\main.cs";
        File.WriteAllText(main, source, new UTF8Encoding(true));
        var r = new Microsoft.CSharp.CSharpCodeProvider().CompileAssemblyFromFile(
            p,
            main,
            o + @"\src\Updater.cs",
            o + @"\src\AppVersion.cs",
            o + @"\src\Lang.cs"
        );
        if (r.Errors.HasErrors)
            throw new Exception(string.Join("\n", r.Errors.Cast<CompilerError>()));
        return file;
    }

    string UpLog()
    {
        if (!File.Exists(up + @"\log.txt"))
            return "";
        // The small programs must be able to write meanwhile
        using (var f = new FileStream(up + @"\log.txt", FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var r = new StreamReader(f))
            return r.ReadToEnd().Replace("\n", ", ").TrimEnd(',', ' ');
    }

    // Program folder with this version, otherwise everything fresh
    void UpFrom(string exe, bool keepData = false)
    {
        Directory.CreateDirectory(up + @"\programm");
        for (int i = 0; ; i++)
            try
            {
                foreach (var x in Directory.GetFiles(up + @"\programm"))
                    File.Delete(x);
                if (!keepData && Directory.Exists(upData))
                    Directory.Delete(upData, true);
                break;
            }
            catch (Exception) // a program from the test before is still running
            {
                if (i == 100)
                    throw;
                Thread.Sleep(100);
            }
        File.Copy(exe, UpExe);
        File.Delete(up + @"\log.txt");
    }

    string UpFiles()
    {
        return string.Join(",", Directory.GetFiles(up + @"\programm").Select(Path.GetFileName).OrderBy(x => x));
    }

    Updater Up(string own, Updater u = null)
    {
        u = u ?? new Updater(upData + @"\update", AppVersion.Read(own));
        u.ReleasesUrl = "http://localhost:18977/releases";
        u.Files = "http://localhost:18977/releases/download/";
        u.DownloadHosts = new[] { "http://localhost:18978" };
        return u;
    }

    // asNew: with the default for updates, otherwise only a click searches until the test changes it
    T UpWindow(string asWhat, bool asNew = false)
    {
        var x = new T
        {
            Left = -9000,
            ShowInTaskbar = false,
            ShowActivated = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            ConfigFile = upData + @"\einstellungen.txt",
            UpdateUrl = "http://localhost:18977/releases",
            own = AppVersion.Read(asWhat),
            ownExe = UpExe,
        };
        x.ReadConfig();
        if (!asNew && !(File.Exists(x.ConfigFile) && File.ReadAllText(x.ConfigFile).Contains("updates=")))
            x.updateMode = UpdateMode.Click;
        x.Service.Url = "";
        x.Service.FilePath = upData + @"\token.dat"; // never the real one
        Up(asWhat, x.Updates);
        x.Continue();
        x.Show();
        return x;
    }

    string UpNotice()
    {
        return updateButton.IsVisible ? updateNoticeText.Text : "";
    }

    TextBlock UpStatusField()
    {
        var f = typeof(Editor).GetField(
            "status",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance
        );
        return (TextBlock)f.GetValue(this);
    }

    string UpStatus()
    {
        return UpStatusField().Text;
    }

    string UpProvide(string kind, bool betas)
    {
        var a = Current();
        a.Folder = up;
        a.Updates = kind;
        a.Betas = betas;
        return Apply(a);
    }

    // The last search was yesterday
    void UpYesterday()
    {
        string d = upData + @"\update\gesucht.json";
        long ms = (long)(DateTime.UtcNow.AddHours(-25) - new DateTime(1970, 1, 1)).TotalMilliseconds;
        File.WriteAllText(
            d,
            System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(d), @"Date\(-?\d+\)", "Date(" + ms + ")")
        );
    }

    static string Fails(Action run)
    {
        try
        {
            run();
            return "";
        }
        catch (UpdateException e)
        {
            return e.Message;
        }
    }

    async Task UpdateTest(string o)
    {
        try
        {
            up = o + @"\update";
            upData = up + @"\daten";
            Directory.CreateDirectory(up);
            gh = new GitHub();
            string old = Build(o, "1.0.0", true, "gut");
            string fresh = Build(o, "1.2.0", true, "gut");
            UpAddressesTest();
            await UpNoRequestTest(old, fresh); // first: counts the requests from zero
            await UpDefaultTest(old, fresh);
            await UpSearchTest(o, old, fresh);
            await UpPrivateTest(o, old);
            UpDownloadTest(o, old, fresh);
            UpLockTest(o, old, fresh);
            await UpCycleTest(o, old, fresh);
            await UpCorruptTest(o, old);
            await UpAutomaticTest(o, old, fresh);
            await UpBusyTest(old, fresh);
            await UpTrialStartTest(o);
        }
        catch (Exception e)
        {
            Console.WriteLine("ABORTED " + e);
            Environment.Exit(1); // otherwise the open windows hold up the test
        }
        gh.Closed();
        Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        Unsaved = false;
        Close();
    }

    void UpAddressesTest()
    {
        var u = new Updater(upData, AppVersion.Read("1.0.0"));
        Ok(
            "only https and only this project",
            u.ReleasesUrl == "https://api.github.com/repos/tomctl/scan-editor/releases"
                && u.Files == "https://github.com/tomctl/scan-editor/releases/download/"
                && u.DownloadHosts.All(x => x.StartsWith("https://") && x.EndsWith(".githubusercontent.com"))
        );
        Ok("storage allowed", Updater.Allowed(new Uri("https://release-assets.githubusercontent.com/a/b?c=d"), u.DownloadHosts));
        foreach (
            var x in new[]
            {
                "http://release-assets.githubusercontent.com/a",
                "https://release-assets.githubusercontent.com:8443/a",
                "https://release-assets.githubusercontent.com.example.com/a",
                "https://release-assets.githubusercontent.com@example.com/a",
                "https://x@release-assets.githubusercontent.com/a",
                "https://raw.githubusercontent.com/a",
                "https://example.com/a",
            }
        )
            Ok("redirect rejected: " + x, !Updater.Allowed(new Uri(x), u.DownloadHosts));
    }

    async Task UpDefaultTest(string old, string fresh)
    {
        UpFrom(old);
        gh.Offer("1.2.0", fresh);
        int before = gh.Figure;
        var a = UpWindow("1.0.0", true);
        Ok("default: search and tell me", a.updateMode == UpdateMode.Notify && !a.UpdateBetas);
        await a.UpdateTick();
        await a.UpdateTick();
        Ok("default: one request, a notice", gh.Figure == before + 1 && a.UpNotice() == "Version 1.2.0 ist da", a.UpNotice());
        Ok("default: nothing downloaded", !a.Updates.Ready("1.2.0"));
        a.UpProvide(UpdateMode.Click, false);
        a.Close();
        a = UpWindow("1.0.0", true);
        Ok("switched off stays off", a.updateMode == UpdateMode.Click);
        a.Close();
    }

    async Task UpNoRequestTest(string old, string fresh)
    {
        UpFrom(old);
        gh.Offer("1.2.0", fresh);
        var a = UpWindow("1.0.0");
        Ok("only on click", a.updateMode == UpdateMode.Click && !a.UpdateBetas);
        Ok("a search would be due", a.Updates.Due(DateTime.UtcNow));
        await Task.Delay(6000); // the window's own clock ticks after 5 seconds
        await a.UpdateTick();
        await a.UpdateTick();
        var info = a.OpenSettings(SectionInfo);
        var settingsWindow = a.OpenSettings(SectionUpdates);
        Ok("apply without changing it", a.UpProvide(UpdateMode.Click, false) == null);
        await a.UpdateTick();
        info.Close();
        settingsWindow.Close();
        a.Close();
        a = UpWindow("1.0.0");
        await a.UpdateTick();
        Ok("no request without changing it", gh.Figure == 0, string.Join(" ", gh.Asked));
        Ok("no notice", a.UpNotice() == "");
        Ok("beta wish not fixed in the file", !File.ReadAllText(a.ConfigFile).Contains("updatebetas"));

        // It works on click, right in the program
        info = a.OpenSettings(SectionUpdates);
        a.searchButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        await WaitFor(() => a.searchButton.IsEnabled);
        Ok(
            "on click: exactly one request",
            gh.Figure == 1 && gh.Asked[0].EndsWith("977/releases/latest"),
            string.Join(" ", gh.Asked)
        );
        Ok(
            "on click: offered",
            a.updateText.Text == "Version 1.2.0 ist da."
                && (string)a.downloadButton.Content == "Jetzt aktualisieren"
                && a.downloadButton.IsVisible,
            a.updateText.Text
        );
        Photo(info, up + @"\..\j7.png");
        Click(info, "Was ist neu?");
        Ok("the changes of the new version open in the browser", a.browser.EndsWith("/blob/v1.2.0/CHANGELOG.md"), a.browser);
        Ok("searching downloads nothing", a.UpNotice() == "" && gh.Figure == 1);
        info.Close();

        // the same with the version at the bottom
        Preview = null;
        a.ShowForReal = true;
        a.versionButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        await WaitFor(() => gh.Figure == 2 && a.searchButton.IsEnabled);
        Ok(
            "click on the version: updates open and searched",
            a.settingsSection == SectionUpdates && a.updateText.Text == "Version 1.2.0 ist da." && gh.Figure == 2,
            a.updateText.Text
        );
        a.ShowForReal = false;
        Preview.Close();
        info = a.OpenSettings(SectionUpdates);
        await Task.Delay(300);
        Ok("opened normally: no search by itself", gh.Figure == 2, gh.Figure);
        info.Close();
        a.Close();
    }

    async Task UpSearchTest(string o, string old, string fresh)
    {
        UpFrom(old);
        gh.Offer("1.2.0", fresh);
        var a = UpWindow("1.0.0");
        int before = gh.Figure;
        a.UpProvide(UpdateMode.Notify, false);
        await WaitFor(() => a.UpNotice() != "");
        Ok("changing it searches at once", a.UpNotice() == "Version 1.2.0 ist da" && gh.Figure == before + 1, a.UpNotice());
        a.Width = 1240;
        a.UpdateLayout();
        Photo(a, o + @"\j8.png");
        a.browser = "";
        Ok("changes linked at the bottom", a.newsButton.IsVisible);
        a.newsButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Ok(
            "  opens them, updates nothing",
            a.browser.EndsWith("/blob/v1.2.0/CHANGELOG.md") && !a.Updates.Ready("1.2.0"),
            a.browser
        );
        a.Width = 1000;
        a.UpdateLayout();
        Ok("  not when narrow", !a.newsButton.IsVisible && a.updateButton.IsVisible);
        a.Width = 1240;
        await a.UpdateTick();
        await a.UpdateTick();
        Ok("while it stays open at most once a day, downloads nothing", gh.Figure == before + 1, gh.Figure - before);
        a.Close();
        Ok(
            "closing swaps nothing",
            UpFiles() == "Scan-Editor.exe" && File.ReadAllBytes(UpExe).SequenceEqual(File.ReadAllBytes(old))
        );
        a = UpWindow("1.0.0");
        Ok("the setting stays", a.updateMode == UpdateMode.Notify);
        Ok("there at once after a restart, before the search", a.UpNotice() == "Version 1.2.0 ist da" && gh.Figure == before + 1);
        await a.UpdateTick();
        Ok(
            "searches again after a restart",
            a.UpNotice() == "Version 1.2.0 ist da" && gh.Figure == before + 2,
            a.UpNotice() + " " + (gh.Figure - before)
        );
        await a.UpdateTick();
        Ok("but only once per start", gh.Figure == before + 2, gh.Figure - before);
        UpYesterday();
        await a.UpdateTick();
        Ok("again the next day", gh.Figure == before + 3, gh.Figure - before);

        foreach (var x in new[] { "1.0.0", "0.9.0", "1.0.0-beta.3" })
        {
            gh.Offer(x, fresh);
            UpYesterday();
            await a.UpdateTick();
            Ok("no notice about " + x, a.UpNotice() == "", a.UpNotice());
        }
        gh.Answer = "{\"tag_name\":\"v1.3.0\",\"assets\":[]}";
        UpYesterday();
        await a.UpdateTick();
        Ok("release without an EXE: no notice", a.UpNotice() == "", a.UpNotice());

        // Betas
        gh.Answer = "[" + GitHub.Release("1.3.0-beta.1", 100) + "," + GitHub.Release("1.2.0", 100) + "]";
        a.UpProvide(UpdateMode.Notify, true);
        await WaitFor(() => a.UpNotice() != "");
        Ok(
            "beta on request",
            a.UpNotice() == "Version 1.3.0-beta.1 ist da" && gh.Asked.Last().EndsWith("?per_page=100"),
            a.UpNotice()
        );
        a.Close();
        a = UpWindow("1.0.0");
        Ok("the wish stays", a.UpdateBetas);
        gh.Answer = GitHub.Release("1.2.0", 100);
        a.UpProvide(UpdateMode.Notify, false);
        await WaitFor(() => a.UpNotice() != "");
        Ok("betas off again", a.UpNotice() == "Version 1.2.0 ist da" && gh.Asked.Last().EndsWith("/latest"), a.UpNotice());
        a.Close();
        File.Delete(a.ConfigFile);
        a = UpWindow("1.1.0-beta.1");
        Ok("a beta user gets betas without a setting", a.UpdateBetas);
        a.UpProvide(UpdateMode.Notify, false);
        Ok("a beta user wants no more", !a.UpdateBetas);
        await WaitFor(() => a.UpNotice() != "");
        a.Close();
    }

    async Task UpPrivateTest(string o, string old)
    {
        UpFrom(old);
        gh.Answer = null;
        var a = UpWindow("1.0.0");
        a.UpProvide(UpdateMode.Automatic, false);
        await WaitFor(() => a.UpStatus().Contains("öffentlich"));
        Ok("private: reported when changing it", a.UpStatus().Contains("noch nicht öffentlich"), a.UpStatus());
        var f = a.OpenSettings(SectionUpdates);
        Ok("private: is in the settings", Texts(f).Any(x => x.Contains("noch nicht öffentlich")));
        Photo(f, o + @"\j4.png");
        f.Close();
        a.UpStatusField().Text = "Bereit.";
        UpYesterday();
        int before = gh.Figure;
        await a.UpdateTick();
        Ok(
            "private: silent when automatic",
            gh.Figure == before + 1 && a.UpStatus() == "Bereit." && a.UpNotice() == "",
            a.UpStatus()
        );
        gh.Answer = "<html>Anmelden</html>";
        UpYesterday();
        await a.UpdateTick();
        Ok("nonsense: silent, counts as a search", a.UpStatus() == "Bereit." && !a.Updates.Due(DateTime.UtcNow), a.UpStatus());
        UpYesterday();
        string goodUrl = a.UpdateUrl;
        a.UpdateUrl = "http://localhost:18979/releases"; // nobody answers there
        a.Updates.Due(DateTime.UtcNow);
        await a.UpdateTick();
        Ok("silent without internet", a.UpStatus() == "Bereit." && a.UpNotice() == "", a.UpStatus());
        Ok("without internet: again later", !a.Updates.Due(DateTime.UtcNow) && a.Updates.Due(DateTime.UtcNow.AddHours(2)));
        a.UpdateUrl = goodUrl;
        UpYesterday();
        var until = DateTime.UtcNow.AddMinutes(40);
        gh.Blocked = ((long)(until - new DateTime(1970, 1, 1)).TotalSeconds).ToString();
        Func<string> search = () =>
        {
            try
            {
                a.Updates.Search(true);
                return "";
            }
            catch (Exception e)
            {
                return e.Message;
            }
        };
        string blocked = search();
        Ok(
            "too many requests: says from when on",
            new[] { 0, 1, 2 }.Any(x => blocked.Contains("Ab " + until.ToLocalTime().AddMinutes(x).ToString("HH:mm") + " Uhr")),
            blocked
        );
        Ok(
            "  tries again then, not only tomorrow",
            !a.Updates.Due(DateTime.UtcNow) && a.Updates.Due(DateTime.UtcNow.AddMinutes(43))
        );
        gh.Blocked = "nonsense";
        blocked = search();
        Ok("  without a time: the general message", blocked.Contains("Fehler 403"), blocked);
        gh.Blocked = null;
        a.Close();
    }

    // Every error while downloading leaves everything as it was
    void UpDownloadTest(string o, string old, string fresh)
    {
        UpFrom(old);
        string withoutTrial = Build(o, "1.2.0", false, "gut");
        Func<string, Updater, string> loadingTask = (numberText, u) =>
            Fails(() => u.Load(new UpdateInfo { Nummer = numberText, Groesse = gh.Exe.Length }));
        Action<string, string, string> checkOne = (name, reason, part) =>
            Ok(
                name,
                reason.Contains(part)
                    && UpFiles() == "Scan-Editor.exe"
                    && !Directory.GetFiles(upData + @"\update").Any(x => x.EndsWith(".teil") || x.EndsWith(".exe"))
                    && !Up("1.0.0").Ready("1.2.0"),
                reason + " " + string.Join(",", Directory.GetFiles(upData + @"\update"))
            );

        gh.Offer("1.2.0", fresh);
        gh.Sum = new string('0', 64);
        checkOne("falsche Prüfsumme", loadingTask("1.2.0", Up("1.0.0")), "nicht zur Prüfsumme");
        gh.Sum = "unsinn";
        checkOne("unlesbare Prüfsumme", loadingTask("1.2.0", Up("1.0.0")), "unlesbar");
        gh.Offer("1.2.0", fresh);
        gh.Kind = "abbruch";
        checkOne("Abbruch beim Laden", loadingTask("1.2.0", Up("1.0.0")), "abgebrochen");
        gh.Kind = "still";
        var u1 = Up("1.0.0");
        u1.SilenceTime = 500;
        checkOne("Stille beim Laden", loadingTask("1.2.0", u1), "abgebrochen");
        gh.Resume.Set();
        gh.Kind = "";
        checkOne(
            "größer als angekündigt",
            Fails(() => Up("1.0.0").Load(new UpdateInfo { Nummer = "1.2.0", Groesse = 100 })),
            "größer als angekündigt"
        );
        checkOne(
            "kleiner als angekündigt",
            Fails(() => Up("1.0.0").Load(new UpdateInfo { Nummer = "1.2.0", Groesse = gh.Exe.Length + 1 })),
            "nicht vollständig"
        );
        gh.Redirect = "http://127.0.0.1:18978";
        int before = gh.Figure;
        checkOne("Umleitung woandershin", loadingTask("1.2.0", Up("1.0.0")), "unbekannten Adresse");
        Ok("nothing was fetched there", gh.Figure == before + 1, gh.Figure - before);
        gh.Offer("1.3.0", fresh);
        checkOne("andere Version in der Datei", loadingTask("1.3.0", Up("1.0.0")), "andere Version");
        gh.Offer("1.2.0", fresh);
        checkOne("gleiche Version", loadingTask("1.2.0", Up("1.2.0")), "nicht neuer");
        checkOne("ältere Version", loadingTask("1.2.0", Up("1.3.0-beta.1")), "nicht neuer");
        checkOne(
            "Stelle für die Signatur",
            loadingTask("1.2.0", Up("1.0.0", new InvalidSignatureException(upData + @"\update", AppVersion.Read("1.0.0")))),
            "Signatur falsch"
        );
        gh.Answer = GitHub.Release("9.0.0", Updater.MaxSize + 1);
        var giant = Up("1.0.0").Search(false);
        Ok("too large: is not downloaded", !giant.Ladbar && !Up("1.0.0").Fits(giant, false));

        gh.Offer("1.2.0", withoutTrial);
        checkOne("startet hier nicht", loadingTask("1.2.0", Up("1.0.0")), "startet auf diesem PC nicht");
        var f = new UpdateInfo { Nummer = "1.2.0", Groesse = 100 };
        Ok("a failed one is not offered automatically again", !Up("1.0.0").Fits(f, false));
        f.Nummer = "1.2.1";
        Ok("but the next one is", Up("1.0.0").Fits(f, false));
        Ok("release file fetched without credentials", gh.Asked.All(x => !x.Contains("token")));
    }

    void UpLockTest(string o, string old, string fresh)
    {
        UpFrom(old);
        gh.Offer("1.2.0", fresh);
        var f = new UpdateInfo { Nummer = "1.2.0", Groesse = gh.Exe.Length };
        var bytes = File.ReadAllBytes(old);
        string workspace = upData + @"\stand";
        Action<string, string, string> checkOne = (name, reason, part) =>
            Ok(
                name,
                (reason ?? "getauscht").Contains(part)
                    && UpFiles() == "Scan-Editor.exe"
                    && File.ReadAllBytes(UpExe).SequenceEqual(bytes),
                reason + " " + UpFiles()
            );
        Up("1.0.0").Load(f);
        Ok("downloaded and ready", Up("1.0.0").Ready("1.2.0") && UpLog() == "1.2.0 /startprobe", UpLog());

        using (new FileStream(UpExe, FileMode.Open, FileAccess.Read, FileShare.Read)) // this is how cloud programs hold on to files
            checkOne("Datei gesperrt", Up("1.0.0").Replace(UpExe, workspace, null), "Cloud-Programm");

        string folder = Path.GetDirectoryName(UpExe);
        var permission = new FileSystemAccessRule(
            WindowsIdentity.GetCurrent().User,
            FileSystemRights.CreateFiles | FileSystemRights.AppendData,
            AccessControlType.Deny
        );
        var acl = Directory.GetAccessControl(folder);
        acl.AddAccessRule(permission);
        Directory.SetAccessControl(folder, acl);
        string baseFolder = Up("1.0.0").Replace(UpExe, workspace, null);
        acl.RemoveAccessRule(permission);
        Directory.SetAccessControl(folder, acl);
        checkOne("Ordner nicht beschreibbar", baseFolder, "darf nicht geschrieben werden");

        string other = workspace + @"\anderer";
        string own = workspace + @"\eigener";
        Directory.CreateDirectory(other);
        Directory.CreateDirectory(own);
        using (new FileStream(other + @"\offen", FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            checkOne("zweiter Editor offen", Up("1.0.0").Replace(UpExe, workspace, own), "noch ein Scan-Editor offen");

        using (new FileStream(upData + @"\update\sperre", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            checkOne("anderer aktualisiert gerade", Up("1.0.0").Replace(UpExe, workspace, null), "aktualisiert gerade");

        checkOne(
            "mittendrin gescheitert: alte wieder da",
            Up("1.0.0", new SwapFailedException(upData + @"\update", AppVersion.Read("1.0.0"))).Replace(UpExe, workspace, null),
            "Cloud-Programm"
        );
        Ok("afterwards the start is normal", Up("1.0.0").Start(UpExe));

        string loaded = upData + @"\update\Scan-Editor.exe";
        var good = File.ReadAllBytes(loaded);
        File.WriteAllBytes(loaded, good.Concat(new byte[] { 1 }).ToArray());
        checkOne("nach dem Laden verändert", Up("1.0.0").Replace(UpExe, workspace, null), "nicht zur Prüfsumme");
        File.WriteAllBytes(loaded, good);
        checkOne("inzwischen selbst neuere geholt", Up("1.3.0").Replace(UpExe, workspace, null), "nicht neuer");

        using (new FileStream(own + @"\offen", FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            string reason = Up("1.0.0").Replace(UpExe, workspace, own);
            Ok(
                "the own state does no harm, the old one is beside it",
                reason == null
                    && UpFiles() == "Scan-Editor (vorherige Version).exe,Scan-Editor.exe"
                    && File.ReadAllBytes(UpExe).SequenceEqual(File.ReadAllBytes(fresh))
                    && File.ReadAllBytes(Updater.Previous(UpExe)).SequenceEqual(bytes),
                reason + " " + UpFiles()
            );
        }
        Up("1.0.0").Started(UpExe);
        Thread.Sleep(300);
        Ok(
            "the old one does not confirm the new one",
            UpFiles().Contains("vorherige") && !File.ReadAllText(upData + @"\update\tausch.json").Contains("true")
        );
        // Whoever starts the previous one by hand gets it back
        Ok("previous one started by hand", !Up("1.0.0").Start(Updater.Previous(UpExe)));
        for (int i = 0; i < 100 && !UpLog().Contains("1.0.0 läuft"); i++)
            Thread.Sleep(100);
        checkOne("… sie ist wieder da und läuft", UpLog().Contains("1.0.0 läuft") ? null : UpLog(), "getauscht");
    }

    // With an open document: click, the new one starts, everything still there
    async Task UpCycleTest(string o, string old, string fresh)
    {
        string running = Build(o, "1.0.0", true, "wartet");
        UpFrom(running);
        gh.Offer("1.2.0", fresh);
        using (var p = Process.Start(new ProcessStartInfo(UpExe) { UseShellExecute = false })) // the old EXE is really running
        {
            await WaitFor(() => UpLog().Contains("läuft"));
            var a = UpWindow("1.0.0");
            a.UpProvide(UpdateMode.Notify, false);
            await a.Open(o + @"\v.pdf", ImportKind.Finished);
            a.Split(a.Docs[0].Pages[1]);
            a.Docs[0].Name = "Mein Name ä€";
            await WaitFor(() => a.UpNotice() != "");
            a.Width = 900;
            a.outboxButton.Visibility = Visibility.Visible;
            a.outboxButton.Content = "Postausgang: 12 offen, 3 prüfen";
            Photo(a, o + @"\j3.png");
            Ok(
                "narrow: button and message have space",
                a.updateButton.IsVisible && a.UpStatusField().ActualWidth > 60,
                a.UpStatusField().ActualWidth
            );
            a.Width = 1240;
            Last = "";
            a.updateButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Ok(
                "the button shows that it is downloading",
                a.UpNotice() == "Version 1.2.0 wird geladen …" && !a.updateButton.IsEnabled,
                a.UpNotice()
            );
            Photo(a, o + @"\j5.png");
            await WaitFor(() => !a.IsVisible);
            Ok("installed, window closed, without asking", a.UpdateRestarts && !a.IsVisible && Last == "", a.UpStatus() + Last);
            Ok(
                "running EXE renamed, new one in its place",
                !p.HasExited
                    && File.ReadAllBytes(UpExe).SequenceEqual(File.ReadAllBytes(fresh))
                    && UpFiles().Contains("vorherige"),
                UpFiles()
            );
            a.images.Wait();
            a.texts.Wait();
            var guards = Task.Run(() => Up("1.0.0").Restart(UpExe));
            await WaitFor(() => guards.IsCompleted);
            Ok("new one started", UpLog().EndsWith("1.2.0 start, 1.2.0 läuft") && guards.IsCompleted, UpLog());
            Ok("the old one stays as long as it is running", UpFiles().Contains("vorherige"), UpFiles());
            p.Kill();
            p.WaitForExit();
        }
        await WaitFor(() => UpFiles() == "Scan-Editor.exe");
        await Task.Delay(300);
        Ok(
            "cleaned up afterwards",
            UpFiles() == "Scan-Editor.exe" && !File.Exists(upData + @"\update\tausch.json"),
            UpFiles() + " " + string.Join(",", Directory.GetFiles(upData + @"\update"))
        );
        var b = UpWindow("1.2.0");
        Ok(
            "pages and settings are still there",
            b.Docs.Count == 2 && b.Docs[0].Name == "Mein Name ä€" && b.updateMode == UpdateMode.Notify && b.TargetFolder == up,
            b.Sequence()
        );
        Ok("no notice any more", b.UpNotice() == "", b.UpNotice());
        b.Clear();
        b.Close();
    }

    // The trial start works, the real start does not
    async Task UpCorruptTest(string o, string old)
    {
        string corrupt = Build(o, "1.2.0", true, "stirbt");
        gh.Offer("1.2.0", corrupt);
        var f = new UpdateInfo { Nummer = "1.2.0", Groesse = gh.Exe.Length };
        Func<Task> backAgain = async () =>
        {
            await WaitFor(() => UpLog().Contains("1.0.0 läuft") && UpFiles() == "Scan-Editor.exe");
            Ok(
                "… old version back again and started",
                UpLog().Contains("1.0.0 läuft")
                    && UpFiles() == "Scan-Editor.exe"
                    && File.ReadAllBytes(UpExe).SequenceEqual(File.ReadAllBytes(old)),
                UpLog() + " " + UpFiles()
            );
        };

        UpFrom(old);
        Up("1.0.0").Load(f);
        Ok("installed", Up("1.0.0").Replace(UpExe, upData + @"\stand", null) == null);
        await Task.Run(() => Up("1.0.0").Restart(UpExe));
        await backAgain();
        var a = UpWindow("1.0.0");
        Ok("said on the next start", a.UpStatus().StartsWith("Version 1.2.0 ließ sich nicht starten"), a.UpStatus());
        Ok("is not fetched automatically again", !a.Updates.Fits(f, false));
        a.Close();

        // Installed when closing: nobody is watching, the third start brings it back
        UpFrom(old);
        Up("1.0.0").Load(f);
        Up("1.0.0").Replace(UpExe, upData + @"\stand", null);
        for (int i = 1; i <= 3; i++)
        {
            if (i == 3)
                Ok("two failed starts: not back yet", UpFiles().Contains("vorherige") && !UpLog().Contains("1.0.0"), UpLog());
            using (var p = Process.Start(new ProcessStartInfo(UpExe) { UseShellExecute = false }))
                await Task.Run(() => p.WaitForExit(20000));
        }
        await backAgain();
    }

    async Task UpAutomaticTest(string o, string old, string fresh)
    {
        UpFrom(old);
        gh.Offer("1.2.0", fresh);
        var a = UpWindow("1.0.0");
        a.UpProvide(UpdateMode.Automatic, false);
        await WaitFor(() => a.UpNotice() != "");
        await a.UpdateTick();
        Ok(
            "downloaded automatically, nothing swapped yet",
            a.Updates.Ready("1.2.0") && UpFiles() == "Scan-Editor.exe" && a.IsVisible
        );
        Photo(a, o + @"\j6.png");
        int before = gh.Figure;
        await a.UpdateTick();
        Ok("not downloaded twice", gh.Figure == before, gh.Figure - before);

        // locked when closing: said on the next start, then it works
        using (new FileStream(UpExe, FileMode.Open, FileAccess.Read, FileShare.Read))
            a.Close();
        Ok("locked: nothing swapped", UpFiles() == "Scan-Editor.exe");
        a = UpWindow("1.0.0");
        Ok("locked: said on the next start", a.UpStatus().StartsWith("Version 1.2.0 ist noch nicht eingesetzt."), a.UpStatus());
        a.ShutDown();
        a.Close();
        Ok("not swapped when shutting down", UpFiles() == "Scan-Editor.exe", UpFiles());
        a = UpWindow("1.0.0");
        a.Close();
        Ok(
            "installed when closing, without a restart",
            !a.UpdateRestarts
                && File.ReadAllBytes(UpExe).SequenceEqual(File.ReadAllBytes(fresh))
                && UpFiles().Contains("vorherige"),
            UpFiles()
        );
        a = UpWindow("1.2.0"); // the new version runs for the first time
        Ok("previous one still there until the window is up", UpFiles().Contains("vorherige"), UpFiles());
        await Task.Delay(6000);
        await WaitFor(() => UpFiles() == "Scan-Editor.exe");
        Ok("window is up: previous one cleared away", UpFiles() == "Scan-Editor.exe", UpFiles());
        a.Close();
    }

    async Task UpBusyTest(string old, string fresh)
    {
        UpFrom(old);
        gh.Offer("1.2.0", fresh);
        gh.Resume.Reset();
        var a = UpWindow("1.0.0");
        a.UpProvide(UpdateMode.Notify, false);
        await WaitFor(() => a.UpNotice() != "");
        int before = gh.Figure;
        a.IsScanning = true;
        await a.UpdateNow(a.Updates.Recent());
        await a.UpdateTick();
        Ok(
            "while scanning: nothing downloaded, the window stays",
            a.IsVisible && gh.Figure == before && a.UpStatus().StartsWith("Gerade läuft noch etwas"),
            a.UpStatus()
        );
        a.IsScanning = false;
        a.Docs.Add(new Doc { OnTheWay = "x" }); // sent singly, on the way to the outbox
        await a.UpdateNow(a.Updates.Recent());
        await a.UpdateTick();
        Ok(
            "while sending a single one: nothing downloaded, the window stays",
            a.IsVisible && gh.Figure == before,
            gh.Figure - before
        );
        a.Docs.Clear();

        // sending is in progress: Paperless does not finish answering
        a.Service.Url = "http://localhost:18977/haengt";
        a.Service.Remember("x");
        var s = new OutboxItem
        {
            Id = "s1",
            Titel = "Rechnung",
            Datei = "s.pdf",
            Datum = "",
            Tags = new string[0],
        };
        File.WriteAllText(a.Outbox.PdfOf("s1"), "pdf");
        a.Outbox.Accept(new[] { s });
        await a.UpdateNow(a.Updates.Recent());
        await a.UpdateTick();
        Ok(
            "while sending: nothing downloaded, the window stays",
            a.IsVisible && gh.Figure == before && UpFiles() == "Scan-Editor.exe",
            a.UpStatus()
        );
        a.Outbox.Pause();
        await a.UpdateTick();
        Ok(
            "downloaded afterwards, the window stays",
            a.IsVisible && a.Updates.Ready("1.2.0") && UpFiles() == "Scan-Editor.exe",
            UpFiles()
        );
        gh.Resume.Set();
        a.Close();
        Ok("installed when closing", UpFiles().Contains("vorherige"), UpFiles());
        var b = UpWindow("1.0.0");
        Ok("outbox unchanged", b.Outbox.All().Single().Titel == "Rechnung");
        b.Outbox.Pause();
        b.Close();
    }

    // The editor's real trial start, with the test version
    async Task UpTrialStartTest(string o)
    {
        string answer = up + @"\probe mit leerzeichen.txt";
        using (
            var p = Process.Start(
                new ProcessStartInfo(o + @"\test.exe", Updater.TrialStart + " \"" + answer + "\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                }
            )
        )
        {
            await Task.Run(() => p.WaitForExit(60000));
            Ok("the editor's trial start", p.HasExited && File.Exists(answer) && File.ReadAllText(answer) == "0.0.0");
        }
    }
}
