// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Crash and restart: the saved state brings everything back
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

partial class T
{
    // runs as a process of its own and exits hard, in the middle of scanning backs
    async Task Crash(string o)
    {
        at = new FakeScanner(18995);
        Device = new Scanner { BaseUrl = at.BaseUrl };
        Put(o, "v1", "v2", "v3");
        await ScanFeeder();
        Split(Docs[0].Pages[1]);
        Docs[0].Name = "Mein Name ä€";
        Docs[0].Title = "Mein Titel";
        Docs[1].Tags.Add("Wohnung");
        Docs[1].Date = "01.02.2024";
        Docs[1].DateByHand = true;
        at.Paper.Clear();
        Put(o, "r1");
        await ScanBacks();
        await Task.Delay(5000);
        Process.GetCurrentProcess().Kill();
    }

    async Task StateTest(string o)
    {
        try
        {
            string st = o + @"\st";
            Directory.CreateDirectory(st);
            using (
                var p = Process.Start(
                    new ProcessStartInfo(o + @"\test.exe", "\"" + o + "\" crash")
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true,
                    }
                )
            )
                await Task.Run(() => p.WaitForExit(60000));
            Func<T> fresh = () =>
            {
                var x = new T
                {
                    Left = -9000,
                    ShowInTaskbar = false,
                    ShowActivated = false,
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    ConfigFile = st + @"\k.txt",
                };
                x.Continue();
                x.Show();
                return x;
            };
            Func<int> folder = () => Directory.GetDirectories(st + @"\stand").Length;
            Ok("a crash leaves the state behind", folder() == 1, folder());
            var a = fresh();
            Ok(
                "there again after the crash",
                a.Sequence() == "1v | 2v,3v,-3h" && a.Fronts.Count == 3 && a.Backs == 1 && a.Unsaved,
                a.Sequence() + " " + a.Backs
            );
            Ok(
                "fields there again",
                a.Docs[0].Name == "Mein Name ä€"
                    && a.Docs[0].Title == "Mein Titel"
                    && a.Docs[1].Tags.Single() == "Wohnung"
                    && a.Docs[1].Date == "01.02.2024"
                    && a.Docs[1].DateByHand
            );
            Photo(a, o + @"\i1.png");
            var b = fresh();
            Ok("a second window starts empty", b.Docs.Count == 0 && folder() == 2, b.Docs.Count + " " + folder());
            b.Close();
            Ok("an empty window cleans up", folder() == 1, folder());
            Last = "";
            a.Close();
            Ok("closing without asking", Last == "" && folder() == 1, Last);
            a = fresh();
            Ok("there again after closing", a.Sequence() == "1v | 2v,3v,-3h" && a.Backs == 1, a.Sequence());
            Answer.Enqueue(true);
            a.Undo();
            string s1 = a.Sequence() + a.Backs;
            a.Undo();
            string s2 = a.Sequence();
            a.Close();
            a = fresh();
            string s3 = a.Sequence();
            a.Redo();
            string s4 = a.Sequence() + a.Backs;
            a.Redo();
            Ok(
                "steps survive crash and restart",
                s1 == "1v | 2v,3v0"
                    && s2 == "1v,2v,3v"
                    && s3 == s2
                    && s4 == s1
                    && a.Sequence() == "1v | 2v,3v,-3h"
                    && a.Backs == 1
                    && a.Docs[0].Name == "Mein Name ä€",
                s1 + " / " + s2 + " / " + s3 + " / " + s4 + " / " + a.Sequence()
            );
            a.at = new FakeScanner(18996);
            a.Device = new Scanner { BaseUrl = a.at.BaseUrl };
            a.Put(o, "r3", "r2");
            await a.ScanBacks();
            Ok("backs continue", a.Sequence() == "1v,1h | 2v,2h,3v,-3h" && a.Fronts.Count == 0, a.Sequence());
            Answer.Enqueue(true);
            a.Undo();
            string f1 = a.Sequence();
            await a.ScanBacks();
            a.Redo();
            Ok(
                "scan undone, empty feeder, redone",
                f1 == "1v | 2v,3v,-3h" && a.Sequence() == "1v,1h | 2v,2h,3v,-3h" && a.Fronts.Count == 0,
                f1 + " / " + a.Sequence()
            );
            Last = "";
            a.ClearAll();
            bool empty = a.Docs.Count == 0 && Last == "";
            a.Close();
            a = fresh(); // can still be brought back after the next start
            empty &= a.Docs.Count == 0;
            a.Undo();
            Ok(
                "clear all can be undone",
                empty && a.Sequence() == "1v,1h | 2v,2h,3v,-3h" && a.Docs[0].Name == "Mein Name ä€",
                a.Sequence()
            );
            a.TargetFolder = st;
            a.OpenFolderAfter = false;
            await a.Save();
            Ok("saving works", Directory.GetFiles(st, "*.pdf").Length == 2 && a.Docs.Count == 0);
            a.Close();
            Ok("nothing is left behind after saving", folder() == 0, folder());
            a = fresh();
            Ok("empty afterwards", a.Docs.Count == 0);
            await a.Open(o + @"\v.pdf", ImportKind.Finished);
            a.Undo();
            a.Close();
            a.images.Wait(); // otherwise still reads the files that are about to be deleted
            a.texts.Wait();
            a = fresh();
            bool l0 = a.Docs.Count == 0;
            a.Redo();
            Ok("after undo and restart: redo works", l0 && a.Docs.Count == 1 && a.Docs[0].Pages.Count == 3, a.Sequence());
            a.Close();
            a.images.Wait();
            a.texts.Wait();
            string d = Directory.GetDirectories(st + @"\stand")[0];
            foreach (var x in Directory.GetFiles(d, "*_0002*.jpg"))
                File.Delete(x);
            a = fresh();
            Ok("missing image: the rest is there", a.Docs.Count == 1 && a.Docs[0].Pages.Count == 2, a.Sequence());
            a.Close();
            string js = File.ReadAllText(d + @"\stand.json");
            js = System.Text.RegularExpressions.Regex.Replace(js, "\"(Offen|Zurueck|Vor)\":", "\"x$1\":");
            File.WriteAllText(d + @"\stand.json", js);
            a = fresh();
            Ok("state of the previous version is readable", a.Docs.Count == 1 && a.Docs[0].Pages.Count == 2, a.Sequence());
            a.Close();
            await InfoTest(fresh(), o);
            File.WriteAllText(d + @"\stand.json", "{kaputt");
            a = fresh();
            Ok("corrupt state: starts empty, deletes nothing", a.Docs.Count == 0 && File.Exists(d + @"\stand.json"));
            a.Close();

            // real dialogs: press the button as soon as they are open
            int image = 1;
            Action<string> press = text =>
            {
                var u = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
                u.Tick += (s, e) =>
                {
                    var w = OwnedWindows.Cast<Window>().LastOrDefault(x => x.IsVisible);
                    if (w == null)
                        return;
                    u.Stop();
                    Photo(w, o + @"\i" + (++image) + ".png");
                    Buttons(w).First(k => (string)k.Content == text).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                };
                u.Start();
            };
            press("Seiten entfernen");
            Ok(
                "dialog yes",
                base.Ask(
                    "Wurde der Stapel nicht umgedreht?\n\nDas sieht nochmal nach den Vorderseiten aus. Am besten diese Seiten wieder entfernen, den Stapel umdrehen und die Rückseiten nochmal scannen.",
                    "Seiten entfernen",
                    "Behalten"
                )
            );
            press("OK");
            base.Notice(
                "Zielordner nicht gefunden: C:\\Users\\Erika\\Documents\\Ein ziemlich langer Ordnername\\Noch einer\\Scans"
            );
            press("OK");
            Ok("input", base.Prompt("Neuer Tag", "Name des Tags (wird beim Senden angelegt):") == "");
            bool worked = false;
            System.ComponentModel.CancelEventHandler closed = (s, e) =>
            {
                e.Cancel = true;
                press("Verwerfen");
                worked = base.Ask(
                    "Seiten verwerfen?\n\nSie sind noch nicht gespeichert und gehen dabei verloren.",
                    "Verwerfen",
                    "Abbrechen"
                );
            };
            Closing += closed;
            Close();
            Closing -= closed;
            Ok("dialog when closing", worked);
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

    string browser = "";

    protected override void InBrowser(string url)
    {
        browser = url;
    }

    // Search for updates against a fake GitHub answer
    async Task InfoTest(T a, string o)
    {
        string answer = null;
        var l = new System.Net.HttpListener();
        l.Prefixes.Add("http://localhost:18997/");
        l.Start();
        var serve = Task.Run(() =>
        {
            try
            {
                while (true)
                {
                    var c = l.GetContext();
                    if (answer == null)
                        c.Response.StatusCode = 404;
                    else
                    {
                        var d = System.Text.Encoding.UTF8.GetBytes(
                            "{\"url\":\"x\",\"tag_name\": \"" + answer + "\",\"name\":\"n\"}"
                        );
                        c.Response.OutputStream.Write(d, 0, d.Length);
                    }
                    c.Response.Close();
                }
            }
            catch (Exception) { }
        });
        a.UpdateUrl = "http://localhost:18997/";
        var f = a.OpenSettings(SectionInfo);
        Func<Task> search = async () =>
        {
            a.searchButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            await WaitFor(() => a.searchButton.IsEnabled);
        };
        Action<string> link = text =>
            Buttons(f).First(k => k.Content as string == text).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        link("Fehler melden");
        Ok(
            "report a bug: only the versions are in the address",
            System.Text.RegularExpressions.Regex.IsMatch(
                a.browser,
                @"/issues/new\?template=bug\.yml&version=0\.0\.0%20[^&]{10,40}&setup=Windows%20[\d.]+$"
            ),
            a.browser
        );
        link("Idee vorschlagen");
        Ok("suggest an idea", a.browser.EndsWith("/issues/new?template=idea.yml"), a.browser);
        var privacy = a.PrivacyWindow(f);
        a.Show(privacy);
        string everything = string.Join("\n", Texts(privacy));
        Ok("privacy names the folder", everything.Contains(a.DataFolder) && !everything.Contains("{0}"), everything);
        Photo(privacy, o + @"\i7.png");
        privacy.Close();
        Photo(f, o + @"\z4.png");
        Entry(f, "Updates").IsSelected = true;
        await search();
        Ok(
            "updates: project private",
            a.updateText.Text.Contains("nicht öffentlich") && a.downloadButton.IsVisible,
            a.updateText.Text
        );
        Photo(f, o + @"\i6.png");
        a.downloadButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Ok("opens the release page", a.browser.EndsWith("/releases/latest"), a.browser);
        answer = "v1.12.3";
        await search();
        Ok(
            "updates: newer one there",
            a.updateText.Text.StartsWith("Version 1.12.3 ist da") && a.downloadButton.IsVisible,
            a.updateText.Text
        );
        answer = "v0.0.0";
        await search();
        Ok(
            "updates: up to date",
            a.updateText.Text == "Du hast die neueste Version." && !a.downloadButton.IsVisible,
            a.updateText.Text
        );
        l.Stop();
        await search();
        Ok("updates: no network", a.updateText.Text.Contains("nicht erreichbar"), a.updateText.Text);
        f.Close();
        a.Close();
    }

    static IEnumerable<Button> Buttons(DependencyObject x)
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(x); i++)
        {
            var c = System.Windows.Media.VisualTreeHelper.GetChild(x, i);
            if (c is Button)
                yield return (Button)c;
            foreach (var y in Buttons(c))
                yield return y;
        }
    }
}
