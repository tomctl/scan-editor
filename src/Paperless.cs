// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Upload to Paperless. The token is encrypted in %LOCALAPPDATA%\Scan-Editor and can only be read with this Windows account
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

public class InvalidTokenException : Exception
{
    public InvalidTokenException()
        : base(Lang.T("The Paperless token is not valid.")) { }
}

public class AccessDeniedException : Exception
{
    public AccessDeniedException()
        : base(Lang.T("Paperless denies access. Does the user lack a permission, or are you not in your home network?")) { }
}

// No usable connection: not the fault of the document, try again later
public class UnreachableException : Exception
{
    public UnreachableException(string reason)
        : base(reason) { }
}

// The connection is encrypted, but Windows does not know the certificate. The token has not been sent yet
public class UnknownCertificateException : UnreachableException
{
    public readonly string Fingerprint;
    public readonly string For;
    public readonly DateTime Until;

    public UnknownCertificateException(string reason, X509Certificate2 certificate)
        : base(reason)
    {
        Fingerprint = Paperless.Fingerprint(certificate);
        For = certificate.GetNameInfo(X509NameType.SimpleName, false);
        Until = certificate.NotAfter;
    }
}

// How a connection is doing. Only follows from calls that happen anyway, never from a request of its own
public class ConnectionStatus
{
    public enum State
    {
        Pending, // nothing known yet
        Connected,
        Disturbed,
    }

    readonly object gate = new object();
    public State Current { get; private set; }
    public string Shorten { get; private set; } // only with Disturbed
    public string Reason { get; private set; }
    public int Round { get; private set; }
    public volatile Action Changed; // comes from the background

    // round: answers from before a change of address or token no longer count
    public void Set(int round, State workspace, string shortText, string reason)
    {
        lock (gate)
        {
            if (round != Round || workspace == Current && shortText == Shorten && reason == Reason)
                return;
            Current = workspace;
            Shorten = shortText;
            Reason = reason;
        }
        var g = Changed;
        if (g != null)
            g();
    }

    public void Restart()
    {
        lock (gate)
            Round++;
        Set(Round, State.Pending, null, null);
    }
}

public class Paperless
{
    public event Action<string, string, int> Created; // list, name, number

    public string Url = "";
    public string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        @"Scan-Editor\token.dat"
    );
    public Dictionary<string, SortedDictionary<string, int>> Lists; // tags, document_types, correspondents: name -> number
    public string Certificate = ""; // fingerprint (SHA-256) the user trusts for this connection
    public ConnectionStatus Status = new ConnectionStatus(); // the snapshot reports here, too
    int round;
    public bool TokenFits = true; // false: the remembered token was entered for another address

    // Keeps address and token together: whoever changes them or reads both takes this lock
    public static readonly object TokenLock = new object();

    // API versions that work: 10 = Paperless 3, 9 = from 2.16, 3 = older 2.x
    static readonly int[] ApiVersions = { 10, 9, 3 };
    const int NewTasksApi = 10; // from here on other fields in "tasks" and SHA-256 instead of MD5

    class UnknownApiVersionException : Exception { }

    volatile HttpClient http; // knows address, token and certificate, so none of them ever changes on its own
    int apiVersion = NewTasksApi;
    string token; // only in the snapshot, otherwise it is in the file
    volatile UnknownCertificateException rejected;
    static readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

    public bool Ready
    {
        get { return HasToken && TokenFits && Url != ""; }
    }
    public bool HasToken
    {
        get { return File.Exists(FilePath); }
    }

    public void Remember(string token)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
        File.WriteAllBytes(FilePath, ProtectedData.Protect(Encoding.UTF8.GetBytes(token), null, DataProtectionScope.CurrentUser));
    }

    public void Forget()
    {
        try
        {
            File.Delete(FilePath);
        }
        catch { }
        Lists = null;
    }

    // Address and token as they belong together now. Later changes do not affect it. null = not set up
    public Paperless Snapshot()
    {
        lock (TokenLock)
            return Ready
                ? new Paperless
                {
                    Url = Url,
                    FilePath = FilePath,
                    Certificate = Certificate,
                    token = RememberedToken(),
                    Status = Status,
                    round = Status.Round,
                }
                : null;
    }

    string RememberedToken()
    {
        try
        {
            return Encoding.UTF8.GetString(
                ProtectedData.Unprotect(File.ReadAllBytes(FilePath), null, DataProtectionScope.CurrentUser)
            );
        }
        catch (CryptographicException)
        {
            throw new InvalidTokenException();
        }
    }

    // own = null: take the remembered token. Loads the lists to choose from
    public void Merge(string own)
    {
        if (token == null)
            round = Status.Round;
        int r = round;
        try
        {
            MergeWith(own);
        }
        catch (UnreachableException)
        {
            throw; // already reported
        }
        catch (Exception e)
        {
            Status.Set(
                r,
                ConnectionStatus.State.Disturbed,
                e is InvalidTokenException ? Lang.T("token not valid") : Lang.T("no connection"),
                e.GetBaseException().Message
            );
            throw;
        }
    }

    void MergeWith(string own)
    {
        string url;
        string trusted;
        lock (TokenLock)
        {
            if (own == null && !TokenFits)
                throw new InvalidTokenException();
            own = own ?? token ?? RememberedToken();
            url = Url;
            trusted = Certificate;
        }
        Dictionary<string, SortedDictionary<string, int>> fresh = null;
        foreach (int f in ApiVersions)
        {
            http = Http(url, trusted, f);
            apiVersion = f;
            try
            {
                http.DefaultRequestHeaders.Add("Authorization", "Token " + own.Trim());
            }
            catch (FormatException)
            {
                throw new InvalidTokenException();
            }
            try
            {
                fresh = LoadLists();
                break;
            }
            catch (UnknownApiVersionException) { }
        }
        if (fresh == null)
            throw new Exception(Lang.T("The editor cannot work with this version of Paperless. It is too old or too new."));
        lock (TokenLock)
            if (url == Url) // otherwise changed in the meantime
                Lists = fresh;
    }

    // Does anything answer there at all? Without a token
    public void Reachable()
    {
        http = Http(Url, Certificate, ApiVersions[0]);
        try
        {
            Call("GET", "", null);
        }
        catch (UnreachableException)
        {
            throw;
        }
        catch (Exception) { } // a refusal is an answer, too
    }

    // What it calls itself, only after connecting. Empty = no title of its own, or the user may not see it
    public string OwnTitle()
    {
        try
        {
            using (var time = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
            {
                var everything = (Dictionary<string, object>)CallOnce("GET", "ui_settings/", null, time.Token);
                return Regex
                    .Replace(Text((Dictionary<string, object>)everything["settings"], "app_title"), @"[\s\p{C}]+", " ")
                    .Trim();
            }
        }
        catch (Exception)
        {
            return "";
        }
    }

    // Time limit per call. No redirect: the token never goes to another address
    HttpClient Http(string url, string trusted, int version)
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        rejected = null;
        var gone = new HttpClientHandler { AllowAutoRedirect = false };
        gone.ServerCertificateCustomValidationCallback = (request, certificate, chain, error) =>
        {
            if (error == SslPolicyErrors.None)
                return true;
            if (certificate == null)
                return false;
            if (trusted != "" && Fingerprint(certificate) == trusted)
                return true;
            rejected = new UnknownCertificateException(
                trusted != ""
                    ? Lang.T(
                        "The certificate of Paperless has changed. Please click “Edit” and then “Connect” in the settings under “Paperless”."
                    )
                    : Lang.T(
                        "Windows does not know the certificate of Paperless. Please click “Edit” and then “Connect” in the settings under “Paperless”."
                    ),
                certificate
            );
            return false;
        };
        var n = new HttpClient(gone) { Timeout = Timeout.InfiniteTimeSpan, BaseAddress = new Uri(url + "/api/") };
        n.DefaultRequestHeaders.Add("Accept", "application/json; version=" + version);
        return n;
    }

    public static string Fingerprint(X509Certificate2 certificate)
    {
        using (var sha = SHA256.Create())
            return Hex(sha.ComputeHash(certificate.RawData));
    }

    static string Hex(byte[] b)
    {
        return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
    }

    Dictionary<string, SortedDictionary<string, int>> LoadLists()
    {
        var l = new Dictionary<string, SortedDictionary<string, int>>();
        foreach (var w in new[] { "tags", "document_types", "correspondents" })
        {
            var d = new SortedDictionary<string, int>(StringComparer.CurrentCultureIgnoreCase);
            l[w] = d;
            for (int s = 1; ; s++)
            {
                var r = (Dictionary<string, object>)Call("GET", w + "/?page_size=100&ordering=name&page=" + s, null);
                foreach (Dictionary<string, object> e in (IEnumerable<object>)List(r["results"]))
                    d[(string)e["name"]] = (int)e["id"];
                if (r["next"] == null)
                    break;
            }
        }
        return l;
    }

    static object[] List(object o)
    {
        return ((System.Collections.IEnumerable)o).Cast<object>().ToArray();
    }

    // minutes: large PDFs take long over a slow line
    object Call(string kind, string path, HttpContent content, double minutes = 1.5)
    {
        using (var time = new CancellationTokenSource(TimeSpan.FromMinutes(minutes)))
            return Call(kind, path, content, time.Token);
    }

    // Every answer also tells how the connection is doing
    object Call(string kind, string path, HttpContent content, CancellationToken cancel)
    {
        int r = round;
        try
        {
            var answer = CallOnce(kind, path, content, cancel);
            Status.Set(r, ConnectionStatus.State.Connected, null, null);
            return answer;
        }
        catch (InvalidTokenException e)
        {
            Status.Set(r, ConnectionStatus.State.Disturbed, Lang.T("token not valid"), e.Message);
            throw;
        }
        catch (UnknownCertificateException e)
        {
            Status.Set(r, ConnectionStatus.State.Disturbed, Lang.T("unknown certificate"), e.Message);
            throw;
        }
        catch (UnreachableException e)
        {
            Status.Set(r, ConnectionStatus.State.Disturbed, Lang.T("not reachable"), e.Message);
            throw;
        }
    }

    object CallOnce(string kind, string path, HttpContent content, CancellationToken cancel)
    {
        HttpResponseMessage a;
        string t;
        try
        {
            a = http.SendAsync(new HttpRequestMessage(new HttpMethod(kind), path) { Content = content }, cancel)
                .GetAwaiter()
                .GetResult();
            t = a.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            throw new UnreachableException(Lang.T("Paperless does not answer."));
        }
        catch (HttpRequestException e)
        {
            if (rejected != null)
                throw rejected;
            throw new UnreachableException(Lang.T("Paperless cannot be reached ({0})", e.GetBaseException().Message));
        }
        catch (IOException e)
        {
            throw new UnreachableException(Lang.T("The connection to Paperless was lost ({0})", e.GetBaseException().Message));
        }
        int c = (int)a.StatusCode;
        if (c == 401)
            throw new InvalidTokenException();
        if (c == 403)
            throw new AccessDeniedException();
        if (c == 406)
            throw new UnknownApiVersionException();
        if (c == 429 || c >= 502 && c <= 504)
            throw new UnreachableException(Lang.T("Paperless is not ready right now (error {0}).", c));
        if (!a.IsSuccessStatusCode)
            throw new Exception(Lang.T("Paperless reports error {0}", c) + " " + (t.Length > 200 ? t.Substring(0, 200) : t));
        try
        {
            return json.DeserializeObject(t);
        }
        catch (ArgumentException)
        {
            throw new Exception(Lang.T("Paperless did not send a valid answer."));
        }
    }

    int NumberText(string what, string name)
    {
        int n;
        if (Lists[what].TryGetValue(name, out n))
            return n;
        var fresh = json.Serialize(new { name = name, matching_algorithm = 6 }); // 6 = automatic
        try
        {
            var r =
                (Dictionary<string, object>)Call("POST", what + "/", new StringContent(fresh, Encoding.UTF8, "application/json"));
            n = (int)r["id"];
        }
        catch (Exception e)
        {
            if (e is UnreachableException || e is InvalidTokenException)
                throw;
            Lists = LoadLists(); // someone else may have created it in the meantime
            if (Lists[what].TryGetValue(name, out n))
                return n;
            throw;
        }
        Lists[what][name] = n;
        var a = Created;
        if (a != null)
            a(what, name, n);
        return n;
    }

    // Numbers of the documents with the same title, date and correspondent. Also finds the same paper if it was scanned again
    public string[] Similar(string title, string date, string correspondent)
    {
        int k = 0;
        if (date == "" || correspondent != "" && !Lists["correspondents"].TryGetValue(correspondent, out k))
            return new string[0];
        return Documents("id,title,created,correspondent&title__iexact=" + Uri.EscapeDataString(Shorten(title)))
            .Where(d =>
                string.Equals(Convert.ToString(d["title"]), Shorten(title), StringComparison.CurrentCultureIgnoreCase)
                && Convert.ToString(d["created"]).StartsWith(date)
                && Convert.ToInt32(d["correspondent"] ?? 0) == k
            )
            .Select(d => Convert.ToString(d["id"]))
            .ToArray();
    }

    // Numbers of the documents that were made from exactly this file
    public string[] WithFile(string pdf)
    {
        string sum;
        using (var f = File.OpenRead(pdf))
        using (var kind = apiVersion >= NewTasksApi ? SHA256.Create() : (HashAlgorithm)MD5.Create())
            sum = Hex(kind.ComputeHash(f));
        return Documents("id&checksum__iexact=" + sum).Select(d => Convert.ToString(d["id"])).ToArray();
    }

    IEnumerable<Dictionary<string, object>> Documents(string search)
    {
        var r = (Dictionary<string, object>)Call("GET", "documents/?page_size=50&fields=" + search, null);
        return List(r["results"]).Cast<Dictionary<string, object>>();
    }

    static string Shorten(string title)
    {
        return title.Length > 128 ? title.Substring(0, 128) : title;
    }

    // Task in progress that belongs to this file. except: tasks that already belong to other documents
    public string RunningTask(string fileName, string title, ICollection<string> except)
    {
        if (apiVersion < NewTasksApi)
        {
            // Paperless 2 does not give the title. Wait instead of guessing, afterwards the checksum shows whether it arrived
            if (
                List(Call("GET", "tasks/?acknowledged=false", null))
                    .Cast<Dictionary<string, object>>()
                    .Any(x =>
                        Text(x, "task_file_name") == fileName
                        && (Text(x, "status") == "PENDING" || Text(x, "status") == "STARTED")
                        && !except.Contains(Text(x, "task_id"))
                    )
            )
                throw new UnreachableException(Lang.T("Paperless is still reading a file with this name."));
            return null;
        }
        foreach (var workspace in new[] { "pending", "started" })
        {
            var r =
                (Dictionary<string, object>)Call("GET", "tasks/?page_size=100&task_type=consume_file&status=" + workspace, null);
            foreach (Dictionary<string, object> task in List(r["results"]))
            {
                object value;
                var data = task.TryGetValue("input_data", out value) ? value as Dictionary<string, object> : null;
                var inputs =
                    data != null && data.TryGetValue("overrides", out value) ? value as Dictionary<string, object> : null;
                string id = Convert.ToString(task["task_id"]);
                if (
                    inputs != null
                    && inputs.TryGetValue("filename", out value)
                    && Convert.ToString(value) == fileName
                    && inputs.TryGetValue("title", out value)
                    && Convert.ToString(value) == Shorten(title)
                    && !except.Contains(id)
                )
                    return id;
            }
        }
        return null;
    }

    // returns the task number
    public string Upload(
        string pdf,
        string fileName,
        string title,
        string date,
        string correspondent,
        string type,
        IEnumerable<string> tags
    )
    {
        var f = new MultipartFormDataContent();
        Action<string, object> field = (n, w) => f.Add(new StringContent(Convert.ToString(w), Encoding.UTF8), n);
        field("title", Shorten(title));
        if (date != "")
            field("created", date);
        if (correspondent != "")
            field("correspondent", NumberText("correspondents", correspondent));
        if (type != "")
            field("document_type", NumberText("document_types", type));
        foreach (var t in tags)
            field("tags", NumberText("tags", t));
        using (var stream = File.OpenRead(pdf))
        {
            var d = new StreamContent(stream);
            d.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            f.Add(d, "document", fileName);
            return Convert.ToString(Call("POST", "documents/post_document/", f, 30));
        }
    }

    // null = still running, otherwise number of the document; exception = not accepted. known = false: Paperless does not know the task
    public string Check(string task, out bool known)
    {
        if (apiVersion < NewTasksApi)
            return CheckOldApi(task, out known);
        var r = List(((Dictionary<string, object>)Call("GET", "tasks/?task_id=" + task, null))["results"]);
        known = r.Length > 0;
        if (!known)
            return null;
        var e = (Dictionary<string, object>)r[0];
        string s = Convert.ToString(e["status"]);
        if (s == "success")
            return Convert.ToString(List(e["related_document_ids"]).FirstOrDefault());
        if (s != "failure" && s != "revoked")
            return null;
        object g;
        var x = e["result_data"] as Dictionary<string, object>;
        if (x != null && x.TryGetValue("duplicate_of", out g) && g != null)
        {
            object pk;
            throw new InvalidOperationException(AlreadyThere(g, x.TryGetValue("duplicate_in_trash", out pk) && true.Equals(pk)));
        }
        throw new InvalidOperationException(
            x != null && x.TryGetValue("error_message", out g) && g != null ? Convert.ToString(g) : Lang.T("unknown error")
        );
    }

    static string AlreadyThere(object number, bool inTrash)
    {
        return inTrash
            ? Lang.T("already there as document no. {0}, in the trash", number)
            : Lang.T("already there as document no. {0}", number);
    }

    // Paperless 2: list without pages, the result is there as a sentence
    string CheckOldApi(string task, out bool known)
    {
        var e = List(Call("GET", "tasks/?task_id=" + task, null)).Cast<Dictionary<string, object>>().FirstOrDefault();
        known = e != null;
        if (!known)
            return null;
        string s = Text(e, "status");
        if (s == "SUCCESS")
            return Text(e, "related_document");
        if (s != "FAILURE" && s != "REVOKED")
            return null;
        string reason = Text(e, "result");
        var duplicate = Regex.Match(reason, @"It is a duplicate of .* \(#(\d+)\)");
        throw new InvalidOperationException(
            duplicate.Success ? AlreadyThere(duplicate.Groups[1].Value, reason.Contains("in the trash"))
            : reason != "" ? reason
            : Lang.T("unknown error")
        );
    }

    static string Text(Dictionary<string, object> d, string field)
    {
        object w;
        return d.TryGetValue(field, out w) ? Convert.ToString(w) : "";
    }
}
