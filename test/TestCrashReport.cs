// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Error report: never anything personal, even if it is in the error message
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class T
{
    static readonly string[] Secret =
    {
        "Erika",
        "Muster",
        "Mietvertrag",
        "geheim",
        "example.com",
        "192.0.2.7",
        "SN4711",
        "abcdef0123456789",
    };
    const string AllSecrets =
        @"C:\Users\Erika Muster\geheim\Mietvertrag.pdf https://paperless.example.com 192.0.2.7 SN4711 Token abcdef0123456789";

    static Exception Thrown(Action run)
    {
        try
        {
            run();
        }
        catch (Exception e)
        {
            return e;
        }
        return null;
    }

    static Exception Throws(Exception e)
    {
        e.Data["Datei"] = AllSecrets;
        e.Source = AllSecrets;
        e.HelpLink = AllSecrets;
        return Thrown(() =>
        {
            throw e;
        });
    }

    static string Personal(string text)
    {
        var toAdd = new[] { Environment.UserName, Environment.MachineName, @":\", "://" };
        return string.Join(", ", Secret.Concat(toAdd).Where(x => text.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0));
    }

    void ReportLogik()
    {
        var kinds = new List<Exception>
        {
            Throws(new Exception(AllSecrets)),
            Throws(new IOException(AllSecrets)),
            Throws(new FileNotFoundException(AllSecrets, AllSecrets)),
            Throws(new UnauthorizedAccessException(AllSecrets)),
            Throws(new ArgumentException(AllSecrets, AllSecrets)),
            Throws(new Win32Exception(5, AllSecrets)),
            Throws(new WebException(AllSecrets)),
            Throws(new HttpRequestException(AllSecrets, new WebException(AllSecrets))),
            Throws(new AggregateException(AllSecrets, new IOException(AllSecrets), new Exception(AllSecrets))),
            // real ones from Windows
            Thrown(() => File.ReadAllText(@"C:\Users\Erika Muster\geheim\Mietvertrag.pdf")),
            Thrown(() => new Uri("https://paperless.example.com:abcdef0123456789/")),
            Thrown(() => Enum.Parse(typeof(PageOrder), "Mietvertrag Erika")),
            Thrown(() => new Dictionary<string, int> { { "Erika", 1 } }.Add("Erika", 2)),
            Thrown(() =>
                Task.Run(() =>
                    {
                        throw new IOException(AllSecrets);
                    })
                    .Wait()
            ),
        };
        foreach (var e in kinds)
        {
            string text = CrashReport.Text(e, "scanning", "1.2.3");
            string what = Personal(text);
            Ok(
                "nothing personal: " + e.GetType().Name,
                what == "" && text.Contains(e.GetType().FullName) && text.Contains("  at "),
                what + "\n" + text
            );
        }
        // every kind of error of our own, future ones, too
        var own = typeof(Editor).Assembly.GetTypes().Where(x => typeof(Exception).IsAssignableFrom(x) && !x.IsAbstract).ToArray();
        foreach (var kind in own)
        {
            var e = (Exception)FormatterServices.GetUninitializedObject(kind);
            foreach (
                var field in kind.GetFields(
                        System.Reflection.BindingFlags.Instance
                            | System.Reflection.BindingFlags.Public
                            | System.Reflection.BindingFlags.NonPublic
                    )
                    .Where(x => x.FieldType == typeof(string))
            )
                field.SetValue(e, AllSecrets);
            typeof(Exception)
                .GetField("_message", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(e, AllSecrets);
            string what = Personal(CrashReport.Text(e, "scanning", "1.2.3"));
            Ok("nothing personal: " + kind.Name, what == "", what);
        }
        Ok("own kinds of error found", own.Length >= 3, own.Length);

        Action<int> deep = null;
        deep = n =>
        {
            if (n == 0)
                throw new InvalidOperationException();
            deep(n - 1);
        };
        string longText = CrashReport.Text(Thrown(() => deep(500)), "scanning", "1.2.3");
        Ok("stays short", longText.Length < 4100 && longText.Split('\n').Length < 40, longText.Length);
    }

    void ReportWindowTest(string o)
    {
        string folder = o + @"\report-t";
        if (Directory.Exists(folder))
            Directory.Delete(folder, true);
        ConfigFile = folder + @"\einstellungen.txt";
        Service.FilePath = folder + @"\token.dat"; // never the real one
        ReadConfig();
        Continue();
        Draw();
        Ok("no error: nothing to see", !reportButton.IsVisible);

        var error = Throws(new IOException(AllSecrets));
        Answer.Enqueue(false);
        ShowError(error);
        UpdateLayout();
        Ok("error: message as before, the report at the bottom", Last.Contains("Mietvertrag") && reportButton.IsVisible, Last);
        Photo(this, o + @"\z5.png");
        string file = CrashReport.FilePath(ConfigFile);
        string text = File.ReadAllText(file);
        Ok(
            "nothing personal on disk",
            Personal(text) == "" && text.Contains("While: nothing special") && text.Contains("Windows: 10.0."),
            text
        );

        var fresh = ReportEditor();
        Ok("still there after the next start", fresh.reportButton.Visibility == Visibility.Visible);
        fresh.Close();

        Show(ReportWindow());
        var f = Preview;
        f.UpdateLayout();
        Photo(f, o + @"\z6.png");
        Ok("shows the whole report", Children<TextBox>(f).Single().Text == text);
        Click(f, "Später");
        f.Close();
        Ok("later: stays", File.Exists(file) && reportButton.IsVisible);
        Ok("nothing opened by itself", browser == null || !browser.Contains("report="), browser);

        Show(ReportWindow());
        Click(Preview, "Auf GitHub melden");
        Ok(
            "report: form with exactly this text, deleted afterwards",
            browser.Contains("template=bug.yml")
                && browser.EndsWith("&report=" + Uri.EscapeDataString(text))
                && !File.Exists(file)
                && !reportButton.IsVisible,
            browser
        );

        Answer.Enqueue(true);
        ShowError(error);
        Click(Preview, "Bericht verwerfen");
        Ok("discarded: deleted", !File.Exists(file) && !reportButton.IsVisible);

        // switched off
        Answer.Enqueue(false);
        ShowError(error);
        f = OpenSettings(SectionGeneral);
        Photo(f, o + @"\z7.png");
        Children<CheckBox>(f).First(x => ((string)x.Content).StartsWith("Nach einem unerwarteten")).IsChecked = false;
        var a = Current();
        a.Reports = false;
        TargetFolder = a.Folder = o;
        Ok("switch off", Apply(a) == null && !File.Exists(file));
        f.Close();
        ShowError(error);
        Ok("switched off: only the message", !File.Exists(file) && !reportButton.IsVisible && Answer.Count == 0);
    }

    T ReportEditor()
    {
        var x = new T
        {
            Left = -9000,
            ShowInTaskbar = false,
            ShowActivated = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            ConfigFile = ConfigFile,
        };
        x.Service.FilePath = Service.FilePath;
        x.ReadConfig();
        x.Continue();
        x.Show();
        return x;
    }

    void ReportTest(string o)
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        try
        {
            ReportLogik();
            ReportWindowTest(o);
        }
        catch (Exception e)
        {
            failures++;
            Console.WriteLine("ABORTED " + e);
        }
        Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        Unsaved = false;
        Close();
        Environment.Exit(0);
    }
}
