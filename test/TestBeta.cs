// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Beta versions: order of the numbers, search for updates, backup before the first start
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

partial class T
{
    async Task BetaTest(string o)
    {
        try
        {
            NumbersTest();
            BackupTest(o + @"\beta-daten");
            await BetaUpdateTest(o);
        }
        catch (Exception e)
        {
            failures++;
            Console.WriteLine("ABORTED " + e);
        }
        Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        Unsaved = false;
        Close();
    }

    static void NumbersTest()
    {
        var order = "0.0.0 1.0.0 1.1.0-beta.1 1.1.0-beta.2 1.1.0-beta.10 1.1.0 1.1.1-beta.1 1.10.0".Split(' ');
        var mixed = order.Reverse().Select(AppVersion.Read).OrderBy(x => x).Select(x => x.ToString()).ToArray();
        Ok("order", mixed.SequenceEqual(order), string.Join(" ", mixed));
        Ok("equal", AppVersion.Read("v1.1.0-beta.2").CompareTo(AppVersion.Read("1.1.0-beta.2")) == 0);
        var wrong = new[] { null, "", "1.1", "1.1.0.0", "1.1.0-beta", "1.1.0-beta.0", "1.1.0-rc.1", "x1.1.0", "1.1.0-beta.1 " };
        Ok("not a version number", wrong.All(x => AppVersion.Read(x) == null));
        Ok("own number", AppVersion.Own.SelfBuilt && !AppVersion.Own.IsBeta, AppVersion.Own);
    }

    static void BackupTest(string data)
    {
        var beta = AppVersion.Read("1.1.0-beta.1");
        string destinationPath = BetaBackup.Folder(data, beta);
        string outbox = data + @"\ausgang";
        Directory.CreateDirectory(outbox);
        File.WriteAllText(data + @"\einstellungen.txt", "ordner=alt");
        File.WriteAllBytes(data + @"\token.dat", new byte[] { 1, 2, 3 });
        File.WriteAllText(outbox + @"\a1.json", "{\"Id\":\"a1\",\"Titel\":\"Rechnung\"}");
        File.WriteAllText(outbox + @"\a1.pdf", "pdf");
        Directory.CreateDirectory(outbox + @"\2");
        File.WriteAllText(outbox + @"\2\b1.json", "{\"Id\":\"b1\",\"Titel\":\"Vertrag\"}");
        foreach (var x in new[] { "0.0.0", "1.1.0" })
            BetaBackup.Make(data, AppVersion.Read(x));
        Ok("a normal version backs up nothing", !Directory.Exists(data + @"\vor-beta"));

        string error;
        using (new FileStream(data + @"\token.dat", FileMode.Open, FileAccess.Read, FileShare.None))
            error = BetaBackup.Make(data, beta);
        Ok(
            "failed: reported, no half backup",
            error != null && Directory.GetFileSystemEntries(data + @"\vor-beta").Length == 0,
            error
        );

        error = BetaBackup.Make(data, beta);
        var present = string.Join(",", Directory.GetFiles(destinationPath).Select(Path.GetFileName).OrderBy(x => x));
        Ok("backed up", error == null && present == "einstellungen.txt," + BetaBackup.Outbox + ",token.dat", error + present);
        Ok(
            "content is the same",
            File.ReadAllText(destinationPath + @"\einstellungen.txt") == "ordner=alt"
                && File.ReadAllBytes(destinationPath + @"\token.dat").Length == 3
        );
        string outboxView = File.ReadAllText(destinationPath + "\\" + BetaBackup.Outbox);
        Ok(
            "outbox to look up, also from subfolders",
            outboxView.Contains("Rechnung") && outboxView.Contains("Vertrag"),
            outboxView
        );

        File.WriteAllText(data + @"\einstellungen.txt", "ordner=neu");
        BetaBackup.Make(data, beta);
        Ok("second start overwrites nothing", File.ReadAllText(destinationPath + @"\einstellungen.txt") == "ordner=alt");
        var two = AppVersion.Read("1.1.0-beta.2");
        BetaBackup.Make(data, two);
        string there = BetaBackup.Folder(data, two);
        Ok("the next beta backs up again", File.ReadAllText(there + @"\einstellungen.txt") == "ordner=neu");

        // The document has been sent in the meantime. Whoever copies back the whole backup must not send it again
        File.Delete(outbox + @"\a1.json");
        File.Delete(outbox + @"\a1.pdf");
        foreach (var x in Directory.GetFiles(destinationPath))
            File.Copy(x, Path.Combine(data, Path.GetFileName(x)), true);
        var fresh = new Outbox(outbox, () => new Paperless(), new SendLog(outbox + @"\protokoll"));
        fresh.Start();
        fresh.Finish();
        Ok(
            "everything copied back: settings as before, nothing twice in the outbox",
            fresh.All().Length == 0 && File.ReadAllText(data + @"\einstellungen.txt") == "ordner=alt",
            fresh.All().Length
        );

        string empty = data + "-leer";
        Ok("no error without data", BetaBackup.Make(empty, beta) == null);
        File.WriteAllText(empty + @"\einstellungen.txt", "von der Beta");
        BetaBackup.Make(empty, beta);
        Ok("what the beta wrote does not count as the old data", Directory.GetFiles(BetaBackup.Folder(empty, beta)).Length == 0);
    }

    // Fake GitHub with a list and "latest"
    async Task BetaUpdateTest(string o)
    {
        string list = "[]";
        string newest = "";
        string asked = "";
        var l = new System.Net.HttpListener();
        l.Prefixes.Add("http://localhost:18998/");
        l.Start();
        var serve = Task.Run(() =>
        {
            try
            {
                while (true)
                {
                    var c = l.GetContext();
                    asked = c.Request.Url.PathAndQuery;
                    var d = System.Text.Encoding.UTF8.GetBytes(asked.EndsWith("/latest") ? newest : list);
                    c.Response.OutputStream.Write(d, 0, d.Length);
                    c.Response.Close();
                }
            }
            catch (Exception) { }
        });
        UpdateUrl = "http://localhost:18998/releases";
        updateMode = UpdateMode.Click; // here only the button searches
        Func<string, string, bool, string> entry = (tag, text, prerelease) =>
            "{\"tag_name\":\"" + tag + "\",\"prerelease\":" + (prerelease ? "true" : "false") + ",\"body\":\"" + text + "\"}";
        Func<string, Task<Window>> search = async asWhat =>
        {
            own = AppVersion.Read(asWhat);
            var f = OpenSettings(SectionUpdates);
            searchButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            await WaitFor(() => searchButton.IsEnabled);
            return f;
        };
        Func<Window, string> texts = f =>
        {
            Entry(f, "Info").IsSelected = true;
            return Visible(f);
        };

        newest = entry("v1.0.0", "", false);
        list =
            "["
            + entry("v1.1.0-beta.2", "\\\"tag_name\\\": \\\"v9.0.0\\\"", true)
            + ","
            + entry("v1.1.0-beta.10", "", true)
            + ","
            + newest
            + "]";
        var window = await search("1.0.0");
        Ok(
            "normal version: no beta offered",
            updateText.Text == "Du hast die neueste Version."
                && asked == "/releases/latest"
                && !texts(window).Contains("Das ist eine Beta"),
            asked + updateText.Text
        );
        window.Close();

        string data = Path.GetDirectoryName(ConfigFile);
        string saved = BetaBackup.Folder(data, AppVersion.Read("1.1.0-beta.1"));
        window = await search("1.1.0-beta.1");
        Ok(
            "Info shows the beta",
            texts(window).Contains("Scan-Editor 1.1.0-beta.1") && texts(window).Contains("Das ist eine Beta"),
            texts(window)
        );
        Ok("without a backup no folder is named", !texts(window).Contains("vor-beta"), texts(window));
        Ok("beta: newer beta offered", updateText.Text.StartsWith("Version 1.1.0-beta.10 ist da"), updateText.Text);
        downloadButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Ok("opens the page of this beta", browser.EndsWith("/releases/tag/v1.1.0-beta.10"), browser);
        window.Close();

        Directory.CreateDirectory(saved);
        File.WriteAllText(saved + @"\einstellungen.txt", "");
        window = await search("1.1.0-beta.1");
        Ok("Info names the backup", texts(window).Contains(saved), texts(window));
        Photo(window, o + @"\h3.png");
        window.Close();

        list = "[" + entry("v1.1.0-beta.10", "", true) + "," + entry("v1.1.0", "", false) + "]";
        window = await search("1.1.0-beta.10");
        Ok("beta: the final version is newer", updateText.Text.StartsWith("Version 1.1.0 ist da"), updateText.Text);
        window.Close();
        list = "[" + entry("v1.0.0", "", false) + "," + entry("v1.1.0-beta.10", "", true) + "]";
        window = await search("1.1.0-beta.10");
        Ok("beta: up to date", updateText.Text == "Du hast die neueste Version." && !downloadButton.IsVisible, updateText.Text);
        window.Close();
        list = "<html>Anmelden</html>";
        window = await search("1.1.0-beta.10");
        Ok("nonsense instead of GitHub", updateText.Text.StartsWith("GitHub hat unerwartet"), updateText.Text);
        window.Close();
        l.Stop();
    }
}
