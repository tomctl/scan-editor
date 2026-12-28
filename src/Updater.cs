// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Search, download, verify and install new versions, without a window
//
// Sequence: Search → Download (beside it, into the data folder) → Verify → TrialStart → Replace (rename) → Start the new one
// → Started clears away the previous version. If the new one does not get that far twice, Start brings the previous one back.
//
// The checksum is in the same release as the EXE. It protects against download errors, not against someone taking over the
// GitHub account. Only the signature helps against that, see Signature().
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

// What happens automatically. The value is stored like this in einstellungen.txt
public static class UpdateMode
{
    public const string Click = "klick";
    public const string Notify = "suchen";
    public const string Automatic = "selbst";
    public const string Standard = Notify;
    public static readonly string[] All = { Click, Notify, Automatic };
}

// Result of the last search. Nummer = null: nothing found
public class UpdateInfo
{
    public DateTime Wann;
    public bool Privat; // GitHub shows nothing there: project not public or no version yet
    public string Nummer;
    public long Groesse; // 0 = can only be downloaded in the browser, because a file is missing in the release

    public bool Ladbar
    {
        get { return Groesse > 0; }
    }
}

// A message that can be displayed as it is
public class UpdateException : Exception
{
    public UpdateException(string text)
        : base(text) { }
}

public class Updater
{
    public const string TrialStart = "/startprobe";
    const string ExeName = "Scan-Editor.exe";
    public const long MaxSize = 50L * 1024 * 1024;
    const int FailedStarts = 2;

    public class DownloadedUpdate
    {
        public string Nummer;
        public string Summe;
    }

    // Installed, but not confirmed yet
    public class Swap
    {
        public string Exe;
        public string Alt; // the previous version, is beside it and can be started by hand if need be
        public string Nach;
        public int Starts;
        public bool Gut;
    }

    readonly string folder;
    public AppVersion Own;

    public string ReleasesUrl = "https://api.github.com/repos/tomctl/scan-editor/releases";
    public string Files = "https://github.com/tomctl/scan-editor/releases/download/";

    // GitHub redirects there when downloading the files, otherwise nowhere
    public string[] DownloadHosts = { "https://release-assets.githubusercontent.com", "https://objects.githubusercontent.com" };
    public int TrialTime = 60000;
    public int SilenceTime = 30000; // for this long nothing may arrive while downloading

    DateTime nextTry;
    static FileStream starting; // locked as long as this new version is not confirmed yet

    public Updater(string folder, AppVersion own)
    {
        this.folder = folder;
        Own = own;
    }

    // ---------- Notes on disk ----------

    string In(string name)
    {
        return Path.Combine(folder, name);
    }

    string DownloadedExe
    {
        get { return In(ExeName); }
    }

    T Read<T>(string name)
        where T : class
    {
        for (int i = 0; ; i++)
            try
            {
                return new JavaScriptSerializer().Deserialize<T>(File.ReadAllText(In(name)));
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (DirectoryNotFoundException)
            {
                return null;
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
            catch (Exception e) // another editor is writing right now
            {
                if (!(e is IOException || e is UnauthorizedAccessException))
                    throw;
                if (i == 5)
                    return null;
                Thread.Sleep(50);
            }
    }

    void Write(string name, object what)
    {
        Directory.CreateDirectory(folder);
        string fresh = In(name) + ".neu";
        File.WriteAllText(fresh, new JavaScriptSerializer().Serialize(what));
        RetryIo(() =>
        {
            if (File.Exists(In(name)))
                File.Replace(fresh, In(name), null);
            else
                File.Move(fresh, In(name));
        });
    }

    static bool RemoveIt(string file)
    {
        try
        {
            File.Delete(file);
            return true;
        }
        catch (DirectoryNotFoundException)
        {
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

    // Virus scanners and cloud programs sometimes hold on to files for a moment
    static void RetryIo(Action run)
    {
        for (int i = 0; ; i++)
            try
            {
                run();
                return;
            }
            catch (IOException)
            {
                if (i == 5)
                    throw;
                Thread.Sleep(100);
            }
    }

    // Only one editor downloads or swaps
    FileStream LockFile()
    {
        Directory.CreateDirectory(folder);
        for (int i = 0; ; i++)
            try
            {
                return new FileStream(In("sperre"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException)
            {
                if (i == 20) // cleaning up only holds it briefly
                    throw new UpdateException(Lang.T("Another Scan-Editor is updating right now. Please wait a moment."));
                Thread.Sleep(100);
            }
    }

    // ---------- Searching ----------

    bool searched; // successfully since the start

    // At every start, then once a day while it stays open. Without internet it may be tried again after an hour
    public bool Due(DateTime current)
    {
        var f = Read<UpdateInfo>("gesucht.json");
        return current >= nextTry && (!searched || f == null || f.Wann > current || current - f.Wann >= TimeSpan.FromDays(1));
    }

    // What the last search found, without a request. null = never searched
    public UpdateInfo Recent()
    {
        return Read<UpdateInfo>("gesucht.json");
    }

    // For automatic updates: newer than the own version, downloadable and not failed before
    public bool Fits(UpdateInfo f, bool betas)
    {
        var n = f == null ? null : AppVersion.Read(f.Nummer);
        return n != null
            && f.Ladbar
            && n.CompareTo(Own) > 0
            && (betas || !n.IsBeta)
            && Read<string>("gescheitert.json") != f.Nummer;
    }

    static HttpClient Connection()
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var h = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            Timeout = TimeSpan.FromSeconds(15),
        };
        h.DefaultRequestHeaders.Add("User-Agent", "Scan-Editor");
        return h;
    }

    // allowed = protocol and host, e.g. https://example.com
    public static bool Allowed(Uri u, IEnumerable<string> allowed)
    {
        return u.UserInfo == "" && allowed.Contains(u.GetLeftPart(UriPartial.Authority));
    }

    // Every request goes through here. Redirects only to the given hosts
    static HttpResponseMessage Ask(HttpClient h, string address, string[] allowed)
    {
        var uri = new Uri(address);
        for (int i = 0; ; i++)
        {
            var a = h.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
            int code = (int)a.StatusCode;
            if (code < 300 || code >= 400 || a.Headers.Location == null)
                return a;
            var target = new Uri(uri, a.Headers.Location);
            a.Dispose();
            if (i == 3 || !Allowed(target, allowed))
                throw new UpdateException(Lang.T("GitHub redirects to an unknown address. Nothing was downloaded."));
            uri = target;
        }
    }

    // Latest published version. Without betas it asks for "latest", on GitHub that is never a beta
    public UpdateInfo Search(bool betas)
    {
        var old = Recent();
        var found = new UpdateInfo();
        using (var h = Connection())
        {
            HttpResponseMessage a;
            string text;
            try
            {
                string itself = new Uri(ReleasesUrl).GetLeftPart(UriPartial.Authority);
                a = Ask(h, ReleasesUrl + (betas ? "?per_page=100" : "/latest"), new[] { itself });
                text = a.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            }
            catch (UpdateException)
            {
                throw;
            }
            catch (Exception)
            {
                nextTry = DateTime.UtcNow.AddHours(1);
                throw new Exception(Lang.T("GitHub cannot be reached. Is there an internet connection?"));
            }
            var again = BlockedUntil(a, DateTime.UtcNow);
            if (again != null)
            {
                nextTry = again.Value; // does not count as today's search
                throw new Exception(
                    Lang.T(
                        "GitHub accepts no more requests from this internet connection right now. Try again from {0}.",
                        again.Value.ToLocalTime().ToString("HH:mm")
                    )
                );
            }
            if (a.StatusCode == HttpStatusCode.NotFound)
                found.Privat = true;
            else
                try
                {
                    found = Evaluate(a, text, betas);
                }
                catch (Exception)
                {
                    Remember(old ?? found); // counts as today's search, what was already found still applies
                    throw;
                }
        }
        Remember(found);
        return found;
    }

    void Remember(UpdateInfo f)
    {
        f.Wann = DateTime.UtcNow;
        searched = true;
        try
        {
            Write("gesucht.json", f);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    // GitHub allows 60 requests per hour and connection and says when it goes on. null = something else
    static DateTime? BlockedUntil(HttpResponseMessage a, DateTime current)
    {
        if (a.StatusCode != HttpStatusCode.Forbidden && (int)a.StatusCode != 429)
            return null;
        IEnumerable<string> left;
        IEnumerable<string> reset;
        long seconds;
        if (
            !a.Headers.TryGetValues("X-RateLimit-Remaining", out left)
            || left.First() != "0"
            || !a.Headers.TryGetValues("X-RateLimit-Reset", out reset)
            || !long.TryParse(reset.First(), out seconds)
        )
            return null;
        // Rounded up to the full minute, so it really works at the time shown
        double minutes = Math.Ceiling((seconds + 1) / 60.0);
        double now = (current - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMinutes;
        if (minutes < now || minutes > now + 24 * 60)
            return null;
        return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(minutes);
    }

    static UpdateInfo Evaluate(HttpResponseMessage a, string text, bool betas)
    {
        if (!a.IsSuccessStatusCode)
            throw new Exception(Lang.T("GitHub reports error {0}. Please try again later.", (int)a.StatusCode));
        object answer;
        try
        {
            answer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(text);
        }
        catch (ArgumentException) // for example the sign-in page of a Wi-Fi network
        {
            throw new Exception(Lang.T("GitHub sent an unexpected answer. Please try again later."));
        }
        var newest = (answer as object[] ?? new[] { answer })
            .OfType<Dictionary<string, object>>()
            .Where(x => x.ContainsKey("tag_name"))
            .Select(x => new { NumberText = AppVersion.Read(x["tag_name"] as string), Release = x })
            .Where(x => x.NumberText != null && (betas || !x.NumberText.IsBeta))
            .OrderByDescending(x => x.NumberText)
            .FirstOrDefault();
        return newest == null
            ? new UpdateInfo()
            : new UpdateInfo { Nummer = newest.NumberText.ToString(), Groesse = SizeOf(newest.Release) };
    }

    // 0 = EXE or checksum is missing in the release
    static long SizeOf(Dictionary<string, object> release)
    {
        object list;
        release.TryGetValue("assets", out list);
        var sizes = new Dictionary<string, long>();
        foreach (var x in (list as object[] ?? new object[0]).OfType<Dictionary<string, object>>())
        {
            object name;
            object size;
            long g;
            if (x.TryGetValue("name", out name) && x.TryGetValue("size", out size) && long.TryParse("" + size, out g))
                sizes["" + name] = g;
        }
        return sizes.ContainsKey(ExeName + ".sha256") && sizes.ContainsKey(ExeName) && sizes[ExeName] <= MaxSize
            ? sizes[ExeName]
            : 0;
    }

    // ---------- Downloading and verifying ----------

    // Is this version already verified and ready? Before swapping it is verified again anyway
    public bool Ready(string numberText)
    {
        var g = Read<DownloadedUpdate>("geladen.json");
        return g != null && numberText != null && g.Nummer == numberText && File.Exists(DownloadedExe);
    }

    // Downloads beside the program, not over it. Throws UpdateException, then everything is as before
    public void Load(UpdateInfo f)
    {
        var numberText = AppVersion.Read(f.Nummer);
        using (LockFile())
        {
            if (Ready(f.Nummer))
                return;
            RemoveIt(In("geladen.json"));
            string part = DownloadedExe + ".teil";
            try
            {
                string address = Files + "v" + numberText + "/" + ExeName;
                string sum;
                using (var h = Connection())
                {
                    sum = ReadSum(Fetch(h, address + ".sha256", 1024));
                    using (var target = File.Create(part))
                        Fetch(h, address, f.Groesse, target);
                }
                if (new FileInfo(part).Length != f.Groesse)
                    throw new UpdateException(Lang.T("The file did not arrive completely. Nothing was replaced."));
                Verify(part, numberText, sum);
                File.Delete(DownloadedExe);
                RetryIo(() => File.Move(part, DownloadedExe));
                TryOut(numberText);
                Write("geladen.json", new DownloadedUpdate { Nummer = f.Nummer, Summe = sum });
            }
            catch (UpdateException)
            {
                throw;
            }
            catch (Exception e)
            {
                throw new UpdateException(
                    Lang.T("The download did not work, nothing was replaced: {0}", e.GetBaseException().Message)
                );
            }
            finally
            {
                RemoveIt(part);
            }
        }
    }

    byte[] Fetch(HttpClient h, string address, long atMost)
    {
        using (var m = new MemoryStream())
        {
            Fetch(h, address, atMost, m);
            return m.ToArray();
        }
    }

    void Fetch(HttpClient h, string address, long atMost, Stream target)
    {
        HttpResponseMessage a;
        try
        {
            a = Ask(h, address, DownloadHosts);
        }
        catch (Exception e)
        {
            if (e is UpdateException)
                throw;
            throw Canceled();
        }
        using (a)
        {
            if (!a.IsSuccessStatusCode)
                throw new Exception(Lang.T("GitHub reports error {0}. Please try again later.", (int)a.StatusCode));
            using (var origin = a.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
            using (var guard = new Timer(x => a.Dispose(), null, SilenceTime, Timeout.Infinite))
            {
                var buffer = new byte[65536];
                long present = 0;
                for (int n; (n = ReadOn(origin, buffer)) > 0; )
                {
                    present += n;
                    if (present > atMost)
                        throw new UpdateException(Lang.T("The file is larger than announced. Nothing was replaced."));
                    target.Write(buffer, 0, n);
                    guard.Change(SilenceTime, Timeout.Infinite);
                }
            }
        }
    }

    static int ReadOn(Stream origin, byte[] buffer)
    {
        try
        {
            return origin.Read(buffer, 0, buffer.Length);
        }
        catch (Exception) // disconnected, or the guard stopped it after a long silence
        {
            throw Canceled();
        }
    }

    static UpdateException Canceled()
    {
        return new UpdateException(Lang.T("The connection to GitHub was lost. Nothing was replaced."));
    }

    static string ReadSum(byte[] content)
    {
        var m = Regex.Match(Encoding.ASCII.GetString(content), @"^([0-9a-fA-F]{64}) [ *]Scan-Editor\.exe\s*$");
        if (!m.Success)
            throw new UpdateException(Lang.T("The checksum in the release cannot be read. Nothing was replaced."));
        return m.Groups[1].Value.ToLowerInvariant();
    }

    public static string Sum(string file)
    {
        using (var sha = SHA256.Create())
        using (var f = File.OpenRead(file))
            return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
    }

    // After downloading and again right before swapping
    void Verify(string file, AppVersion numberText, string sum)
    {
        if (Sum(file) != sum)
            throw new UpdateException(Lang.T("The file does not match the checksum. Nothing was replaced."));
        if (FileVersionInfo.GetVersionInfo(file).ProductVersion != numberText.ToString())
            throw new UpdateException(Lang.T("The file contains a different version. Nothing was replaced."));
        if (numberText.CompareTo(Own) <= 0)
            throw new UpdateException(Lang.T("This version is not newer than yours. Nothing was replaced."));
        string reason = Signature(file);
        if (reason != null)
            throw new UpdateException(reason);
    }

    // Once downloads are signed, the check of the signature goes here: valid and from the expected publisher.
    // null = fine, otherwise the text for the user
    protected virtual string Signature(string file)
    {
        return null;
    }

    // Starts the downloaded EXE invisibly, see Editor.MakeTrialStart. This way none is installed that does not run here at all
    void TryOut(AppVersion numberText)
    {
        string answer = In("startprobe.txt");
        RemoveIt(answer);
        try
        {
            using (
                var p = Process.Start(
                    new ProcessStartInfo(DownloadedExe, TrialStart + " \"" + answer + "\"")
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        WorkingDirectory = folder,
                    }
                )
            )
                if (!p.WaitForExit(TrialTime))
                {
                    p.Kill();
                    p.WaitForExit(5000);
                }
        }
        catch (Win32Exception) { } // prevented by Windows or a virus scanner
        catch (InvalidOperationException) { } // finished just in time after all
        bool good = File.Exists(answer) && File.ReadAllText(answer) == numberText.ToString();
        RemoveIt(answer);
        if (good)
            return;
        RemoveIt(DownloadedExe);
        Write("gescheitert.json", numberText.ToString());
        throw new UpdateException(Lang.T("Version {0} does not start on this PC. You keep your version.", numberText));
    }

    // ---------- Swapping ----------

    // Another running editor keeps the file "offen" in its folder locked, see StateStore
    public static bool OtherOpen(string states, string own)
    {
        if (!Directory.Exists(states))
            return false;
        foreach (var o in Directory.GetDirectories(states).Where(x => !Same(x, own)))
            try
            {
                using (new FileStream(Path.Combine(o, "offen"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { }
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            catch (IOException)
            {
                return true;
            }
            catch (UnauthorizedAccessException) { }
        return false;
    }

    static bool Same(string a, string b)
    {
        return a != null
            && b != null
            && string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
    }

    // name by which it can be recognized and started
    public static string Previous(string exe)
    {
        return Path.Combine(
            Path.GetDirectoryName(exe),
            Path.GetFileNameWithoutExtension(exe) + " (vorherige Version)" + Path.GetExtension(exe)
        );
    }

    protected virtual void Rename(string origin, string target)
    {
        RetryIo(() => File.Move(origin, target));
    }

    // On Windows a running EXE can be renamed, but not overwritten. null = installed, otherwise why not
    public string Replace(string exe, string states, string own)
    {
        try
        {
            using (LockFile())
                return ReplaceLocked(exe, states, own);
        }
        catch (Exception e)
        {
            return e.Message;
        }
    }

    string ReplaceLocked(string exe, string states, string own)
    {
        var g = Read<DownloadedUpdate>("geladen.json");
        if (g == null || !File.Exists(DownloadedExe))
            return Lang.T("The new version is no longer there. Please update again.");
        if (OtherOpen(states, own))
            return Lang.T("Another Scan-Editor is still open. Please close it first, then update.");
        var t = Read<Swap>("tausch.json");
        if (t != null && !t.Gut && Same(t.Exe, exe) && File.Exists(t.Alt))
            return Lang.T("A new version is already in place. It starts next time.");
        string old = Previous(exe);
        string fresh = exe + ".neu";
        try
        {
            // First put it completely beside it: if space or the right to write is missing, nothing has happened yet
            File.Copy(DownloadedExe, fresh, true);
            Verify(fresh, AppVersion.Read(g.Nummer), g.Summe);
            File.Delete(old);
            Write(
                "tausch.json",
                new Swap
                {
                    Exe = exe,
                    Alt = old,
                    Nach = g.Nummer,
                }
            );
            Rename(exe, old);
        }
        catch (Exception e)
        {
            RemoveIt(fresh);
            RemoveIt(In("tausch.json"));
            return Reason(e, exe);
        }
        try
        {
            Rename(fresh, exe);
        }
        catch (Exception e)
        {
            Rename(old, exe);
            RemoveIt(fresh);
            RemoveIt(In("tausch.json"));
            return Reason(e, exe);
        }
        RemoveIt(In("geladen.json"));
        RemoveIt(DownloadedExe);
        return null;
    }

    static string Reason(Exception e, string exe)
    {
        return e is UnauthorizedAccessException
                ? Lang.T(
                    "The folder {0} is not writable. To update, put Scan-Editor.exe into a folder of your own.",
                    Path.GetDirectoryName(exe)
                )
            : e is IOException
                ? Lang.T(
                    "Scan-Editor.exe could not be replaced, maybe a cloud program is holding it right now. You keep your version."
                )
            : e.Message;
    }

    // ---------- After swapping ----------

    // At the very start of the program. false = exit, the right version is already running
    public bool Start(string exe)
    {
        var t = Read<Swap>("tausch.json");
        if (t == null || t.Gut)
            return true;
        // Whoever starts the previous version by hand wants it back
        bool byHand = Same(exe, t.Alt);
        if (!byHand && !Same(exe, t.Exe))
            return true;
        if (!byHand && t.Nach != Own.ToString()) // someone has replaced the file in the meantime: leave it at that
        {
            Confirm(t);
            return true;
        }
        try
        {
            starting = new FileStream(In("startet"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException) // the new version is already starting in another window
        {
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
        if (byHand || t.Starts >= FailedStarts)
        {
            bool back = SwapBack(t);
            StartDone();
            return !back || !Go(t.Exe);
        }
        t.Starts++;
        try
        {
            Write("tausch.json", t);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return true;
    }

    void Confirm(Swap t)
    {
        t.Gut = true;
        try
        {
            Write("tausch.json", t);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    static void StartDone()
    {
        if (starting != null)
            starting.Dispose();
        starting = null;
    }

    // The window is up: the previous version is no longer needed
    public void Started(string exe)
    {
        if (!Directory.Exists(folder))
            return;
        var t = Read<Swap>("tausch.json");
        // The number counts: the old version also runs for a moment after the swap and takes itself for this file
        if (t != null && Same(t.Exe, exe) && t.Nach == Own.ToString() && !t.Gut)
            Confirm(t);
        StartDone();
        new Thread(() => CleanUp(exe)) { IsBackground = true, Name = "Aufraeumen" }.Start();
    }

    // The previous version still runs for a moment on a restart, hence several attempts. The rest follows on the next start
    void CleanUp(string exe)
    {
        for (int i = 0; i < 20; i++)
        {
            try
            {
                using (LockFile())
                {
                    var t = Read<Swap>("tausch.json");
                    bool ours = t != null && Same(t.Exe, exe);
                    if (ours && !t.Gut)
                        return;
                    if (RemoveIt(exe + ".defekt") & RemoveIt(exe + ".neu") & (!ours || RemoveIt(t.Alt)))
                    {
                        if (ours)
                            RemoveIt(In("tausch.json"));
                        return;
                    }
                }
            }
            catch (Exception) { } // cleaning up must never disturb
            Thread.Sleep(500);
        }
    }

    bool SwapBack(Swap t)
    {
        if (!File.Exists(t.Alt))
        {
            RemoveIt(In("tausch.json"));
            return false;
        }
        string broken = t.Exe + ".defekt";
        try
        {
            File.Delete(broken);
            if (File.Exists(t.Exe))
                Rename(t.Exe, broken);
            try
            {
                Rename(t.Alt, t.Exe);
            }
            catch (Exception)
            {
                if (File.Exists(broken))
                    Rename(broken, t.Exe);
                throw;
            }
            RemoveIt(In("tausch.json"));
            RemoveIt(broken); // does not work while it is running; then on the next start
            Write("gescheitert.json", t.Nach);
            KeepMessage(Lang.T("Version {0} did not start. You have the previous one again.", t.Nach));
            return true;
        }
        catch (IOException)
        {
            return !File.Exists(t.Alt);
        }
        catch (UnauthorizedAccessException)
        {
            return !File.Exists(t.Alt);
        }
    }

    static bool Go(string exe)
    {
        return RunProcess(exe) != null;
    }

    static Process RunProcess(string exe)
    {
        try
        {
            return Process.Start(
                new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) }
            );
        }
        catch (Win32Exception)
        {
            return null;
        }
    }

    // Last job of the old version: start the new one and watch briefly. If it exits before its window is up, go back at once
    public void Restart(string exe, int atMost = 60000)
    {
        var p = RunProcess(exe);
        for (int i = 0; i < atMost / 250; i++)
        {
            bool closed = p == null || p.HasExited; // first: afterwards it writes nothing more
            var t = Read<Swap>("tausch.json");
            if (t == null || t.Gut)
                return;
            if (closed)
            {
                if (SwapBack(t))
                    Go(exe);
                return;
            }
            Thread.Sleep(250);
        }
    }

    // ---------- Message for the next start ----------

    public void KeepMessage(string text)
    {
        try
        {
            Write("meldung.json", text);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public string TakeMessage()
    {
        string m = Read<string>("meldung.json");
        if (m != null)
            RemoveIt(In("meldung.json"));
        return m;
    }
}
