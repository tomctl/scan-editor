// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Settings in sections, connecting Paperless, which scanner is used
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

partial class T
{
    // ---------- For all test parts ----------

    Window OpenSettings(string section)
    {
        settingsSection = section;
        Show(SettingsWindow());
        Preview.UpdateLayout();
        return Preview;
    }

    static CheckBox OpenToo(Window f)
    {
        return Children<CheckBox>(f).FirstOrDefault(x => x.IsVisible && ((string)x.Content).StartsWith("Auch für d"));
    }

    static void ApplySettings(Window f, bool openToo)
    {
        OpenToo(f).IsChecked = openToo;
        Click(f, "Übernehmen");
    }

    static ListBoxItem Entry(Window f, string name)
    {
        return Children<ListBoxItem>(f).First(x => AutomationProperties.GetName(x) == name);
    }

    // What the red dot beside the section says; null = there is none
    static string MenuEntry(Window f, string name)
    {
        return (string)Entry(f, name).ToolTip;
    }

    static string PresetErrorIn(Window f)
    {
        return MenuEntry(f, "Vorschläge");
    }

    static string ScannerCheck(string address)
    {
        var g = Scanner.Reach("", address);
        if (g == null)
            return "✗";
        g.Ask();
        return "✓ " + Can(g.Can);
    }

    string PaperlessCheck(ConnectionInput a)
    {
        var p = CheckConnection(a);
        return p.AtAddress != null ? "✗ Adresse: " + p.AtAddress
            : p.AtToken != null ? "✗ Token: " + p.AtToken
            : "✓ Verbunden: " + p.Lists["correspondents"].Count + " Korrespondent";
    }

    string PaperlessCheck(string url, string token)
    {
        return PaperlessCheck(new ConnectionInput(Connections.Active) { Url = url, Token = token });
    }

    // ---------- The part of its own ----------

    string opened;

    protected override void OpenFile(string file)
    {
        opened = file;
    }

    static bool Shows(Window f, string text)
    {
        return Visible(f).Contains(text);
    }

    // All visible text, also from several pieces
    static string Visible(Window f)
    {
        f.UpdateLayout();
        return string.Join(
            "\n",
            Children<TextBlock>(f)
                .Where(x => x.IsVisible)
                .Select(x =>
                    x.Inlines.Count > 0
                        ? string.Join("", x.Inlines.OfType<System.Windows.Documents.Run>().Select(y => y.Text))
                        : x.Text
                )
        );
    }

    static string Statuses(Window f)
    {
        f.UpdateLayout();
        return string.Join(
            " ",
            Children<Control>(f)
                .Where(x => x.IsVisible && (x is Button || x is TextBox || x is ComboBox || x is RadioButton || x is CheckBox))
                .Select(x => x.TranslatePoint(new Point(), (UIElement)f.Content) + "/" + x.ActualWidth)
        );
    }

    static T2 With<T2>(Window f, string name)
        where T2 : Control
    {
        return Children<T2>(f).First(x => AutomationProperties.GetName(x) == name);
    }

    static ComboBox PrinterField(Window f)
    {
        return With<ComboBox>(f, "Drucker");
    }

    async Task SettingsTest(string o)
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        try
        {
            ConfigFile = o + @"\einst\einstellungen.txt";
            OutboxFolder = o + @"\einst\ausgang";
            Directory.CreateDirectory(o + @"\einst");
            File.WriteAllLines(ConfigFile, new[] { "ordner=" + o, "neueres=bleibt" });
            Service.FilePath = o + @"\einst\token.dat";
            Service.Url = "";
            ReadConfig();
            Continue();
            Draw();
            ScannerOrder();
            await ScannerSectionTest(o);
            await ScannerMainWindowTest(o);
            await ConnectTest(o);
            await OverviewTest(o);
            await SectionsTest(o);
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

    static void Knows(params string[] namesAndAddresses)
    {
        var l = Enumerable
            .Range(0, namesAndAddresses.Length / 2)
            .Select(i => Tuple.Create(namesAndAddresses[2 * i], namesAndAddresses[2 * i + 1]))
            .ToList();
        Scanner.KnownOnes = () => l;
    }

    static void ScannerOrder()
    {
        Knows("A", "192.0.2.1", "B", "192.0.2.2", "C", "192.0.2.3");
        Func<string, string> row = lastValue => string.Join("", Scanner.OneByOne(lastValue).Select(x => x.Item1));
        Ok("order: without remembering as in Windows", row("") == "ABC", row(""));
        Ok("last used one first", row("192.0.2.3|C") == "CAB", row("192.0.2.3|C"));
        Ok("also with a new address", row("192.0.2.9|B") == "BAC", row("192.0.2.9|B"));
        Ok("an unknown one changes nothing", row("192.0.2.9|X") == "ABC", row("192.0.2.9|X"));
    }

    const string Hp = "HP OfficeJet Pro";
    const string Brother = "Brother MFC-L2750DW mit einem sehr langen Namen im Arbeitszimmer oben links";
    FakeScanner hp;
    FakeScanner brother;

    async Task ScannerSectionTest(string o)
    {
        hp = new FakeScanner(18960) { Can = "d", CanPause = 700 };
        brother = new FakeScanner(18961) { Can = "g", Model = "Brother &amp; Co <!-- -->" };
        brother.Model = "Brother &amp; Co";
        Automatic = true;

        // none known
        Knows();
        var f = OpenSettings(SectionScanning);
        Ok(
            "none found: reported, with a tip, no red dot",
            PrinterField(f).Text == "Automatisch: keiner gefunden"
                && Shows(f, "eingeschaltet")
                && MenuEntry(f, "Scannen") == null,
            PrinterField(f).Text
        );
        Photo(f, o + @"\s1.png");
        f.Close();

        // two there, one gone, one answers late
        Knows("Weg", "localhost:18962", Hp, "localhost:18960", Brother, "localhost:18961");
        var clock = Stopwatch.StartNew();
        f = OpenSettings(SectionScanning);
        Ok("the window does not wait for the scanner", clock.ElapsedMilliseconds < 1500, clock.ElapsedMilliseconds);
        Ok("searching", PrinterField(f).Text == "Automatisch: wird gesucht …", PrinterField(f).Text);
        string statuses = Statuses(f);
        Photo(f, o + @"\s2.png");
        Ok("found, with a name", await Until(() => PrinterField(f).Text == "Automatisch: " + Hp, 20), PrinterField(f).Text);
        await Until(() => PrinterField(f).Items.Cast<ScannerRow>().All(x => x.Choice == "" || x.Suffix != ""), 20);
        Ok("below it the address and what it can do", Shows(f, "localhost:18960   ·   Einzug, beide Seiten, Glas"), Visible(f));
        var both = Children<CheckBox>(f).First(x => "Beide Seiten scannen".Equals(x.Content));
        Ok("both sides can be chosen", both.IsVisible);
        Ok(
            "nothing jumps",
            Statuses(f).StartsWith(statuses.Substring(0, statuses.LastIndexOf(' ') / 2))
                && statuses.Split(' ').All(x => Statuses(f).Contains(x)),
            statuses + "\n" + Statuses(f)
        );
        Ok(
            "the list shows all, the unreachable one is recognizable",
            string.Join("|", PrinterField(f).Items.Cast<ScannerRow>().Select(x => x.Text + "=" + x.Suffix))
                == "Automatisch: " + Hp + "=|Weg=antwortet nicht|" + Hp + "=localhost:18960|" + Brother + "=localhost:18961",
            string.Join("|", PrinterField(f).Items.Cast<ScannerRow>().Select(x => x.Text + "=" + x.Suffix))
        );
        Photo(f, o + @"\s3.png");
        PrinterField(f).SelectedIndex = 3;
        Ok("another one chosen: its status at once", Shows(f, "localhost:18961   ·   Glas") && !both.IsVisible, Visible(f));
        Photo(f, o + @"\s4.png");
        PrinterField(f).SelectedIndex = 1;
        Ok("unreachable one: reported, red dot", Shows(f, "Antwortet nicht") && MenuEntry(f, "Scannen") != null);
        Photo(f, o + @"\s5.png");
        PrinterField(f).SelectedIndex = 0;
        Ok("back to automatic", Shows(f, "localhost:18960") && MenuEntry(f, "Scannen") == null, Visible(f));

        // Address by hand
        PrinterField(f).Text = "localhost:18961";
        Ok(
            "entered address: name from the device",
            await Until(() => Shows(f, "Brother & Co   ·   localhost:18961   ·   Glas"), 10),
            Visible(f)
        );
        PrinterField(f).Text = "localhost:18962";
        await Until(() => Shows(f, "Antwortet nicht"), 15);
        Ok("entered address does not answer", Shows(f, "Antwortet nicht"), Visible(f));
        brother.Model = null;
        PrinterField(f).Text = "127.0.0.1";
        PrinterField(f).Text = "localhost:18960";
        Ok(
            "the device does not give a name: only the address",
            await Until(() => Shows(f, "Bereit   ·   localhost:18960"), 10),
            Visible(f)
        );
        await Task.Delay(700);
        Ok("an outdated answer changes nothing", Shows(f, "Bereit   ·   localhost:18960"), Visible(f));

        // Apply
        PrinterField(f).Text = "Mein Drucker";
        Entry(f, "Allgemein").IsSelected = true;
        Click(f, "Übernehmen");
        await Task.Delay(100);
        Ok(
            "unknown printer: rejected, the section opens",
            f.IsVisible && Last.StartsWith("Diesen Drucker kennt Windows nicht: Mein Drucker") && Entry(f, "Scannen").IsSelected,
            Last
        );
        PrinterField(f).SelectedIndex = 3;
        Click(f, "Übernehmen");
        await Until(() => !f.IsVisible, 5);
        Ok("chosen one saved", Choice == Brother && File.ReadAllText(ConfigFile).Contains(Brother), Choice);
        setScannerLast("localhost:18961|" + Brother);
        SetScannerText("");
        f = OpenSettings(SectionScanning);
        Ok(
            "several there: automatic takes the last used one",
            await Until(() => PrinterField(f).Text == "Automatisch: " + Brother, 20),
            PrinterField(f).Text
        );
        f.Close();

        // Windows only knows one, and that one is off
        setScannerLast("");
        Knows("Weg", "localhost:18962");
        f = OpenSettings(SectionGeneral);
        Ok("only one that is off: red dot, even without looking", await Until(() => MenuEntry(f, "Scannen") != null, 15));
        f.Close();
        hp.CanPause = 0;
    }

    void setScannerLast(string value)
    {
        typeof(Editor)
            .GetField("scannerLast", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .SetValue(this, value);
    }

    void SetScannerText(string choice)
    {
        var a = Current();
        a.Printer = choice;
        Apply(a);
    }

    async Task ScannerMainWindowTest(string o)
    {
        Knows(Hp, "localhost:18960", Brother, "localhost:18961");
        SetScannerText("");
        typeof(Editor)
            .GetField("scannerNames", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .SetValue(this, null); // as on start
        Draw();
        await AskCapabilities();
        var feeder = Buttons(this).First(x => "Einzug scannen".Equals(x.Content));
        var flatbed = Buttons(this).First(x => "Vom Glas scannen".Equals(x.Content));
        Ok(
            "name on hover",
            ((string)feeder.ToolTip).StartsWith("Scannt mit " + Hp + "\n")
                && ((string)flatbed.ToolTip).StartsWith("Scannt mit " + Hp + "\n"),
            feeder.ToolTip
        );
        Ok("several: arrow for switching", scannerButton.IsVisible);
        Photo(this, o + @"\s6.png");
        var m = ScannerMenu();
        var points = m.Items.OfType<MenuItem>().ToArray();
        Ok(
            "choice: automatic and all",
            points.Length == 3 && points[0].IsChecked && ((string)points[0].Header) == "Automatisch: " + Hp,
            string.Join("|", points.Select(x => x.Header))
        );
        await ChangeScanner(Brother);
        Ok("switched, saved at once", Choice == Brother && File.ReadAllText(ConfigFile).Contains("drucker=" + Brother), Choice);
        Ok(
            "only flatbed: name on the flatbed button",
            ((string)flatbed.ToolTip).StartsWith("Scannt mit Brother"),
            flatbed.ToolTip
        );
        await ChangeScanner("");
        await AskCapabilities();
        hp.Pause = 1500;
        hp.Paper.Clear();
        hp.Paper.Add(o + @"\v1.jpg");
        var t = ScanFeeder();
        Ok("the name is shown while scanning", await Until(() => UpStatus() == "Scannt mit " + Hp + " …", 10), UpStatus());
        Photo(this, o + @"\s7.png");
        await t;
        WriteConfig(Current());
        Ok(
            "the used one is remembered",
            File.ReadAllText(ConfigFile).Contains("scannerzuletzt=localhost:18960|" + Hp),
            File.ReadAllText(ConfigFile)
        );
        Unsaved = false;
        Clear();
        Knows(Hp, "localhost:18960");
        typeof(Editor)
            .GetField("scannerNames", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .SetValue(this, null);
        Draw();
        UpdateLayout();
        Ok("only one: no arrow", !scannerButton.IsVisible);
        Automatic = false;
        Knows();
    }

    // ---------- Paperless ----------

    FakePaperless home;
    FakePaperless test;

    static string Lines(Window f)
    {
        f.UpdateLayout();
        return string.Join(
            "|",
            Children<RadioButton>(f)
                .Where(x => x.IsVisible)
                .Select(x => (x.IsChecked == true ? "*" : "") + AutomationProperties.GetName(x))
        );
    }

    static void From(Window f, string address, string token, string name)
    {
        if (address != null)
            With<TextBox>(f, "Adresse").Text = address;
        if (token != null)
            Children<PasswordBox>(f).First().Password = token;
        if (name != null)
            With<TextBox>(f, "Name").Text = name;
    }

    async Task Merge(Window f)
    {
        var button = WithText(f, "Verbinden");
        PressButton(button);
        await Until(() => !f.IsVisible || "Verbinden".Equals(button.Content), 30);
        f.UpdateLayout();
    }

    async Task ConnectTest(string o)
    {
        home = new FakePaperless(18963) { Token = "token-z", Title = "Zuhause" };
        test = new FakePaperless(18964) { Token = "token-t" };
        SavingIsMain = true;
        WriteConfig(Current());
        Draw();
        var e = OpenSettings(SectionPaperless);
        Ok(
            "no connection: only a sentence and the button",
            Lines(e) == ""
                && Shows(e, "Verbinde dein Paperless")
                && WithText(e, "Paperless verbinden").IsVisible
                && MenuEntry(e, "Paperless") == null,
            Visible(e)
        );
        Photo(e, o + @"\t1.png");
        Click(e, "Paperless verbinden");
        var f = Preview;
        Ok("a window of its own", f != e && f.Title == "Paperless verbinden", f.Title);
        f.UpdateLayout();
        string statuses = Statuses(f);
        Photo(f, o + @"\t2.png");
        var nevertheless = WithText(f, "Trotzdem speichern");
        Ok("„Trotzdem speichern“ only after an error", !nevertheless.IsVisible);

        await Merge(f);
        Ok(
            "empty address: shown at the field",
            Shows(f, "Die Paperless-Adresse stimmt nicht") && !nevertheless.IsVisible,
            Visible(f)
        );
        From(f, "ht tp:/x", "x", null);
        await Merge(f);
        Ok(
            "wrong address: shown at the field",
            Shows(f, "Die Paperless-Adresse stimmt nicht") && !nevertheless.IsVisible,
            Visible(f)
        );
        From(f, home.Url, "", null);
        Click(f, "Token holen");
        Ok("„Token holen“ opens the entered Paperless", browser == home.Url, browser);
        await Merge(f);
        Ok("without a token: shown at the token", Shows(f, "Bitte noch den Token eintragen."), Visible(f));
        From(f, null, "falsch", null);
        await Merge(f);
        Ok(
            "wrong token: shown at the token",
            Shows(f, "Der Paperless-Token ist ungültig.") && nevertheless.IsVisible,
            Visible(f)
        );
        Photo(f, o + @"\t3.png");
        Ok("nothing jumps", statuses.Split(' ').All(x => Statuses(f).Contains(x)), statuses + "\n" + Statuses(f));
        home.Omitted = true;
        From(f, null, "token-z", null);
        await Merge(f);
        Ok("server off: shown at the address", Shows(f, "Paperless ist gerade nicht bereit (Fehler 503)."), Visible(f));
        Photo(f, o + @"\t4.png");
        home.Omitted = false;
        Ok("nothing saved up to here", NoneYetText() && !File.Exists(Service.FilePath));
        await Merge(f);
        Ok(
            "connected: name from Paperless, window closed",
            !f.IsVisible && Connections.All.Length == 1 && Connections.Active.Name == "Zuhause" && Service.Ready,
            Connections.Active.Name + Visible(f)
        );
        Ok(
            "saved at once, the id stays",
            Connections.Active.Id == Connection.First && File.ReadAllText(ConfigFile).Contains(home.Url)
        );
        Ok("the overview shows it", Lines(e) == "*Zuhause, verbunden", Lines(e));
        Photo(e, o + @"\t5.png");
        e.Close();
        Ok("first connection: the large button sends", !SavingIsMain);
        Draw();
        Ok("name on the button", Children<Button>(this).Any(x => "An Zuhause senden".Equals(x.Content)));
        Ok("address on hover", ((string)sendButton.ToolTip).Contains(home.Url), sendButton.ToolTip);

        // second one, server off: save anyway
        e = OpenSettings(SectionPaperless);
        Click(e, "Paperless verbinden");
        f = Preview;
        test.Omitted = true;
        From(f, test.Url, "token-t", "Zuhause");
        await Merge(f);
        Ok("same name: shown at the name", Shows(f, "So heißt schon eine andere Verbindung."), Visible(f));
        From(f, null, null, "");
        await Merge(f);
        Click(f, "Trotzdem speichern");
        Ok(
            "saved anyway, without a name the address",
            !f.IsVisible && Connections.All.Length == 2 && Connections.All[1].DisplayName == "localhost:18964"
        );
        test.Omitted = false;

        // Paperless without a title or without the right to see it
        test.TitleSecret = true;
        Ok("title not visible: connected, no name", CheckConnection(new ConnectionInput(Connections.All[1])).Title == "");
        test.TitleSecret = false;
        Ok("no title of its own: no name", CheckConnection(new ConnectionInput(Connections.All[1])).Title == "");
        test.Title = "Zuhause";
        Click(e, "Bearbeiten"); // the first one
        f = Preview;
        f.UpdateLayout();
        Ok(
            "edit: token „gespeichert“, never in plain text",
            f.Title == "Verbindung bearbeiten"
                && Shows(f, "gespeichert")
                && Children<PasswordBox>(f).First().Password == ""
                && !Visible(f).Contains("token-z"),
            Visible(f)
        );
        Photo(f, o + @"\t6.png");
        test.Seen.Clear();
        From(f, test.Url, null, null);
        Ok(
            "other address: token no longer valid",
            !Shows(f, "gespeichert.") && Shows(f, "Neue Adresse: Bitte auch den Token eintragen."),
            Visible(f)
        );
        await Merge(f);
        Ok("the old token does not go to the new address", f.IsVisible && test.Seen.Count == 0, string.Join(",", test.Seen));
        From(f, home.Url, null, null);
        Ok("back: valid again", Shows(f, "gespeichert"));

        // hangs: canceling works, the window stays usable
        home.Hanging = true;
        PressButton(WithText(f, "Verbinden"));
        await Task.Delay(300);
        Ok(
            "during the check",
            Shows(f, "") && WithText(f, "Wird geprüft …").IsEnabled == false && WithText(f, "Abbrechen").IsEnabled
        );
        Photo(f, o + @"\t7.png");
        f.Close();
        home.Hanging = false;
        await Task.Delay(300);
        Ok("canceled: nothing changed", Connections.All[0].Name == "Zuhause" && Connections.All[0].Service.Url == home.Url);

        // self-signed certificate
        var s = new FakeHttps(18965);
        Click(e, "Paperless verbinden");
        f = Preview;
        From(f, s.Url, "token-s", "Eigenes Zertifikat");
        Answer.Enqueue(false);
        await Merge(f);
        Ok(
            "certificate declined: shown at the address, no token sent",
            Shows(f, "Dem Zertifikat wird nicht vertraut") && s.Seen.Count == 0,
            Visible(f)
        );
        Answer.Enqueue(true);
        await Merge(f);
        Ok(
            "confirmed: connected",
            !f.IsVisible
                && Connections.All.Length == 3
                && Connections.All[2].Service.Certificate == Paperless.Fingerprint(s.Certificate),
            Visible(f)
        );
        e.Close();
    }

    bool NoneYetText()
    {
        return Connections.All.Length == 1 && Service.Url == "" && !Service.HasToken;
    }

    async Task OverviewTest(string o)
    {
        // Status by itself, without waiting
        Automatic = true;
        foreach (var x in Connections.All)
        {
            x.Service.Lists = null;
            x.Service.Status.Restart();
        }
        home.Hanging = true;
        test.Token = "anders";
        var clock = Stopwatch.StartNew();
        var e = OpenSettings(SectionPaperless);
        Ok("the window does not wait for Paperless", clock.ElapsedMilliseconds < 1500, clock.ElapsedMilliseconds);
        Ok("being checked", Lines(e).StartsWith("*Zuhause, wird geprüft …"), Lines(e));
        string statuses = Statuses(e);
        Photo(e, o + @"\t8.png");
        home.Hanging = false;
        Ok(
            "every row with its status",
            await Until(
                () => Lines(e) == "*Zuhause, verbunden|localhost:18964, Token ungültig|Eigenes Zertifikat, verbunden",
                30
            ),
            Lines(e)
        );
        Ok("red dot with a reason", MenuEntry(e, "Paperless") == "localhost:18964: Token ungültig", MenuEntry(e, "Paperless"));
        Ok("nothing jumps", Statuses(e) == statuses, statuses + "\n" + Statuses(e));
        Photo(e, o + @"\t9.png");
        test.Token = "token-t";
        Automatic = false;

        // A click on the row uses it
        Children<RadioButton>(e)
            .ElementAt(1)
            .RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        await Until(() => Lines(e).Contains("|*localhost"), 5);
        Ok("click on the row: is used", Service.Url == test.Url && Lines(e).Contains("|*localhost:18964"), Lines(e));

        // Delete with something waiting
        var second = Connections.All[1];
        Outbox.Pause();
        var waiting = new[]
        {
            new OutboxItem
            {
                Id = "e-1",
                Verbindung = second.Id,
                Verbindungsname = "x",
                Titel = "Wartet",
                Datei = "Wartet.pdf",
                Datum = "",
                Korrespondent = "",
                Typ = "",
                Tags = new string[0],
                Stapel = "e",
            },
        };
        Directory.CreateDirectory(Path.GetDirectoryName(Outbox.PdfOf(waiting[0])));
        File.WriteAllText(Outbox.PdfOf(waiting[0]), "%PDF wartet");
        Outbox.Accept(waiting);
        var crosses = Children<Button>(e).Where(x => "✕".Equals(x.Content) && x.IsVisible).ToArray();
        Answer.Enqueue(false);
        PressButton(crosses[1]);
        Ok(
            "✕ names the connection and the waiting items, canceled everything stays",
            Last.StartsWith("„localhost:18964“ löschen?")
                && Last.Contains(": 1.")
                && Connections.All.Length == 3
                && Outbox.WaitingCount(second.Id) == 1,
            Last
        );
        Show(DialogWindow(Last, "Verbindung löschen", "Abbrechen"));
        Photo(Preview, o + @"\ta.png");
        Preview.Close();
        Answer.Enqueue(true);
        PressButton(crosses[1]);
        Ok(
            "deleted, the first one is used",
            Lines(e).StartsWith("*Zuhause") && Connections.All.Length == 2 && Outbox.All().All(x => x.Kennung != second.Id),
            Lines(e)
        );
        Outbox.Resume();

        // delete the last one
        Answer.Enqueue(true);
        PressButton(Children<Button>(e).Last(x => "✕".Equals(x.Content) && x.IsVisible));
        Answer.Enqueue(true);
        PressButton(Children<Button>(e).Last(x => "✕".Equals(x.Content) && x.IsVisible));
        Ok(
            "last one deleted: only the sentence again",
            Lines(e) == "" && NoneYetText() && Shows(e, "Verbinde dein Paperless"),
            Lines(e)
        );
        Ok("an id is not reused", Connections.Active.Id != Connection.First);
        e.Close();
        var fresh = new T { ConfigFile = ConfigFile };
        fresh.Service.FilePath = o + @"\einst\token.dat";
        fresh.ReadConfig();
        Ok("none after the restart either", fresh.NoneYetText(), fresh.Connections.All.Length);

        // many, with very long names
        var a = Current();
        a.Connections.Clear();
        for (int i = 0; i < 12; i++)
            a.Connections.Add(
                Inputs(
                    i == 0
                        ? "Zuhause"
                        : (i == 1 ? "Verein der Freunde sehr langer Namen in Musterstadt am Beispielsee e. V." : "Nummer " + i),
                    "https://paperless"
                        + i
                        + ".example.com"
                        + (i == 1 ? "/ein/ziemlich/langer/pfad/zu/paperless/hinter/einem/proxy/der/lange/pfade/mag" : ""),
                    i == 3 ? "" : "x"
                )
            );
        a.Active = a.Connections[1].Id;
        Ok("many created", Apply(a) == null && Connections.All.Length == 12);
        Draw();
        e = OpenSettings(SectionPaperless);
        Ok("token missing: red dot", Lines(e).Contains("Nummer 3, Token fehlt") && MenuEntry(e, "Paperless") != null, Lines(e));
        Photo(e, o + @"\tb.png");
        e.Close();
        Photo(this, o + @"\tc.png");
        await Task.Delay(1);
    }

    async Task SectionsTest(string o)
    {
        // Token missing: a click at the top right leads there
        var a = Current();
        a.Connections.RemoveRange(1, 11);
        a.Connections[0].Url = "https://andere.example.com"; // the token is not valid there
        Apply(a);
        Draw();
        Ok("token is missing", DisplayLabel().EndsWith("Token fehlt"), DisplayLabel());
        settingsSection = SectionUpdates;
        Text.Enqueue(null);
        Click();
        Ok("a click on „Token fehlt“ opens Paperless", Text.Count == 0 && settingsSection == SectionPaperless, settingsSection);

        // nothing gets lost
        TargetFolder = o;
        var f = OpenSettings(SectionGeneral);
        string[] all = { "Allgemein", "Scannen", "Speichern", "Paperless", "Vorschläge", "Updates", "Info" };
        Ok("sections", Children<ListBoxItem>(f).Select(AutomationProperties.GetName).SequenceEqual(all));
        Photo(f, o + @"\sa.png");
        With<ComboBox>(f, "Großer Knopf").SelectedIndex = 1;
        Entry(f, "Scannen").IsSelected = true;
        With<ComboBox>(f, "Auflösung").SelectedIndex = 1;
        Children<CheckBox>(f).First(x => "Schiefe Seiten begradigen".Equals(x.Content)).IsChecked = false;
        Entry(f, "Speichern").IsSelected = true;
        f.UpdateLayout();
        With<TextBox>(f, "Ordner").Text = @"C:\Users\Erika\Documents\Scans";
        Photo(f, o + @"\sb.png");
        With<TextBox>(f, "Ordner").Text = o + @"\gibtesnicht";
        Ok(
            "missing folder: reported, red dot",
            await Until(() => Shows(f, "Diesen Ordner gibt es gerade nicht.") && MenuEntry(f, "Speichern") != null, 5)
        );
        Children<CheckBox>(f).First(x => "Ordner nach dem Speichern öffnen".Equals(x.Content)).IsChecked = false;
        Entry(f, "Vorschläge").IsSelected = true;
        f.UpdateLayout();
        Photo(f, o + @"\sc.png");
        NameField(f).Text = "{Datum} {Art}";
        Entry(f, "Updates").IsSelected = true;
        f.UpdateLayout();
        Photo(f, o + @"\sd.png");
        Children<CheckBox>(f).First(x => ((string)x.Content).StartsWith("Auch Beta")).IsChecked = true;
        Click(f, "Übernehmen");
        await Until(() => Last.StartsWith("Den Speicherordner"), 5);
        Ok(
            "missing folder: rejected, the section opens, nothing saved",
            f.IsVisible && Entry(f, "Speichern").IsSelected && !SavingIsMain,
            Last
        );
        With<TextBox>(f, "Ordner").Text = o + @"\einst";
        Entry(f, "Updates").IsSelected = true;
        Click(f, "Übernehmen");
        await Until(() => !f.IsVisible, 5);
        Ok(
            "one „Übernehmen“ for all sections",
            SavingIsMain
                && DpiIndex == 1
                && !Straight
                && TargetFolder == o + @"\einst"
                && namePattern == "{Datum} {Art}"
                && UpdateBetas,
            SavingIsMain + " " + DpiIndex + " " + Straight + " " + TargetFolder + " " + namePattern + " " + UpdateBetas
        );
        var text = File.ReadAllText(ConfigFile);
        Ok("last section remembered, unknown values stay", text.Contains("neueres=bleibt") && settingsSection == SectionUpdates);

        // Log, even if the outbox is empty and invisible
        string logs = Path.GetDirectoryName(Outbox.LogFile);
        if (Directory.Exists(logs))
            Directory.Delete(logs, true);
        f = OpenSettings(SectionPaperless);
        Click(f, "Protokoll öffnen");
        Ok("no log yet: reported", Last.StartsWith("Es gibt noch kein Protokoll") && opened == null, Last);
        Ok("no months yet", !Children<Button>(f).First(x => "Alle Monate".Equals(x.Content)).IsEnabled);
        f.Close();
        Directory.CreateDirectory(logs);
        File.WriteAllText(logs + @"\protokoll-2025-12.csv", "");
        File.WriteAllText(logs + @"\protokoll-2026-01.csv", "");
        f = OpenSettings(SectionPaperless);
        Photo(f, o + @"\z8.png");
        Click(f, "Protokoll öffnen");
        Ok("log: the latest one, even from an earlier month", opened == logs + @"\protokoll-2026-01.csv", opened);
        Click(f, "Alle Monate");
        Ok("all months: the folder", opened == logs, opened);
        f.Close();
        settingsSection = SectionUpdates;

        // Cancel
        f = OpenSettings(SectionGeneral);
        With<ComboBox>(f, "Großer Knopf").SelectedIndex = 0;
        Click(f, "Abbrechen");
        f.Close();
        Ok("canceled: nothing changed", SavingIsMain);

        // A folder that is missing by now does not hold up other things
        TargetFolder = o + @"\gibtesnicht";
        f = OpenSettings(SectionGeneral);
        With<ComboBox>(f, "Großer Knopf").SelectedIndex = 0;
        Click(f, "Übernehmen");
        await Until(() => !f.IsVisible, 5);
        Ok("an unreachable folder does not hold up other things", !SavingIsMain && !f.IsVisible, Last);
        TargetFolder = o;

        // low, all sections
        f = OpenSettings(SectionSuggestions);
        f.Height = f.MinHeight;
        f.Width = f.MinWidth;
        foreach (string x in all)
        {
            Entry(f, x).IsSelected = true;
            f.UpdateLayout();
            var ok = WithText(f, "Übernehmen");
            Ok(
                "low: " + x,
                ok.TranslatePoint(new Point(0, ok.ActualHeight), (UIElement)f.Content).Y
                    <= ((FrameworkElement)f.Content).ActualHeight
                    && Children<ScrollViewer>(f).First(y => y.IsVisible && y.Content is StackPanel).ViewportHeight > 90,
                Children<ScrollViewer>(f).First(y => y.IsVisible && y.Content is StackPanel).ViewportHeight
            );
            if (x == "Vorschläge")
                Photo(f, o + @"\se.png");
        }
        f.Close();
        TargetFolder = o;
        WriteConfig(Current());
        var fresh = new T { ConfigFile = ConfigFile };
        fresh.ReadConfig();
        Ok("section after the restart", fresh.settingsSection == SectionInfo, fresh.settingsSection);

        // older file
        File.WriteAllLines(o + @"\einst\alt.txt", new[] { "ordner=" + o, "drucker=192.0.2.7" });
        fresh = new T { ConfigFile = o + @"\einst\alt.txt" };
        fresh.ReadConfig();
        Ok("older file: starts with Allgemein", fresh.settingsSection == SectionGeneral && fresh.Choice == "192.0.2.7");
        File.WriteAllLines(o + @"\einst\alt.txt", new[] { "ordner=" + o, "einstellungsbereich=neuer" });
        fresh.ReadConfig();
        f = OpenSettings(fresh.settingsSection);
        Ok("section from a newer version: Allgemein", Entry(f, "Allgemein").IsSelected);
        f.Close();
    }
}
