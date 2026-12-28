// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Adjustable presets: patterns, fixed values, own rules, open documents, restart, without Paperless, two connections
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

partial class T
{
    const string InvoiceLetter =
        "Stadtwerke Musterstadt\nMusterstadt, 05.03.2025\nBetreff: Ihre Rechnung 4711\nKundennummer 9912";
    static readonly string[] VKorr = { "Stadtwerke Musterstadt", "Erika Muster" };
    static readonly string[] ContractTypes = { "Rechnung", "Vertrag", "Abrechnung" };
    static readonly string[] VTags = { "Rechnung", "Haushalt", "Wohnung", "Garantie" };

    static Suggestion V(string text, Presets w, bool withoutPaperless = false)
    {
        var empty = new string[0];
        return withoutPaperless
            ? Suggestion.Make(new[] { text }, empty, empty, empty, w, 2, "24.12.2025", true)
            : Suggestion.Make(new[] { text }, VKorr, ContractTypes, VTags, w, 2, "24.12.2025", false);
    }

    static string ConnName(string text, string pattern)
    {
        return V(text, new Presets { Name = pattern }).Name;
    }

    static Presets With(Defaults v)
    {
        return new Presets { Vorgaben = v };
    }

    static string Fields(Suggestion v)
    {
        return string.Join("|", v.Name, v.Datum, v.Korrespondent, v.Typ, string.Join(",", v.Tags));
    }

    // Without a window
    void PresetsLogic()
    {
        // Every built-in rule, just as the suggestions were before the settings existed
        var always = new[]
        {
            "Nebenkostenabrechnung=Nebenkostenabrechnung|Abrechnung|Wohnung",
            "Betriebskostenabrechnung=Nebenkostenabrechnung|Abrechnung|Wohnung",
            "Heizkostenabrechnung=Heizkostenabrechnung|Abrechnung|Wohnung",
            "Stromabrechnung=Stromabrechnung|Abrechnung|Wohnung",
            "Lohnabrechnung=Gehaltsabrechnung|Abrechnung|Arbeit",
            "Verdienstabrechnung=Gehaltsabrechnung|Abrechnung|Arbeit",
            "Abrechnung der Brutto/Netto-Bezüge=Gehaltsabrechnung|Abrechnung|Arbeit",
            "Abrechnung der Brutto / Netto - Bezüge=Gehaltsabrechnung|Abrechnung|Arbeit",
            "Meldebescheinigung zur Sozialversicherung=Meldebescheinigung Sozialversicherung|Bescheinigung|Arbeit",
            "Meldung zur Sozialversicherung=Meldebescheinigung Sozialversicherung|Bescheinigung|Arbeit",
            "Jahresabrechnung=Jahresabrechnung|Abrechnung|",
            "Mietvertrag=Mietvertrag|Vertrag|Wohnung",
            "Arbeitsvertrag=Arbeitsvertrag|Vertrag|Arbeit",
            "Kaufvertrag=Kaufvertrag|Vertrag|",
            "Versicherungsschein=Versicherungsschein|Vertrag|Versicherung",
            "Beitragsrechnung=Beitragsrechnung||Versicherung,Rechnung",
            "Einkommensteueränderungsbescheid=Einkommensteuerbescheid|Bescheid|Steuern",
            "Bescheid über die Einkommensteuer=Einkommensteuerbescheid|Bescheid|Steuern",
            "Lohnsteuerbescheinigung=Lohnsteuerbescheinigung|Bescheinigung|Steuern",
            "Kindergeld=Kindergeld|Bescheid|Kindergeld",
            "Rentenbescheid=Rentenbescheid|Bescheid|Rente",
            "Renteninformation=Renteninformation||Rente",
            "KONTOAUSZUG 3=Kontoauszug|Kontoauszug|Bank",
            "Arbeitszeugnis=Arbeitszeugnis|Zeugnis|Arbeit",
            "Geburtsurkunde=Urkunde|Urkunde|Standesamt",
            "Zeugnis=Zeugnis|Zeugnis|Schule",
            "Kündigungsbestätigung=Kündigung|Kündigung|",
            "Mahnung=Mahnung||",
            "Rechnung=Rechnung||Rechnung",
            "Angebot=Angebot||",
            "Bescheid=Bescheid|Bescheid|",
            "Rechnungen=||",
        }
            .Select(x => x.Split('='))
            .ToArray();
        var allTypes = always.Select(x => x[1].Split('|')[1]).Where(x => x != "").ToArray();
        var allTags = always.SelectMany(x => x[1].Split('|')[2].Split(',')).Where(x => x != "").ToArray();
        var different = always
            .Where(x =>
            {
                var v = Suggestion.Make(new[] { "Brief\n" + x[0] }, new string[0], allTypes, allTags);
                return v.Name + "|" + v.Typ + "|" + string.Join(",", v.Tags) != x[1];
            })
            .Select(x => x[0])
            .ToArray();
        Ok("without settings as always", different.Length == 0, string.Join(", ", different));

        // The recipient is not the sender, even with the longer name
        Func<string, string, string, string> sender = (text, a, b) =>
            Suggestion.Make(new[] { text }, new[] { a, b }, new string[0], new string[0]).Korrespondent;
        const string Me = "Erika Mustermann";
        Ok(
            "recipient: not the correspondent",
            sender("Muster AG\nFrau\nErika Mustermann\nRechnung", Me, "Muster AG") == "Muster AG"
        );
        Ok("  with a title", sender("Muster AG\nFrau Dr. Erika Mustermann\nRechnung", Me, "Muster AG") == "Muster AG");
        Ok("  on its own as before", sender("Frau\nErika Mustermann\nRechnung", Me, "Muster AG") == Me);
        Ok("  as the sender as before", sender("Erika Mustermann\nMuster AG\nRechnung", Me, "Muster AG") == Me);

        const string Town = "\nMusterweg 1\n12345 Musterstadt\n";
        Ok("  only the address", sender("Muster AG, Postfach 1\n" + Me + Town + "Rechnung", Me, "Muster AG") == "Muster AG");
        Ok("  letterhead first: stays the sender", sender(Me + Town + "Rechnung\nMuster AG", Me, "Muster AG") == Me);

        // patterns
        string n = ConnName(InvoiceLetter, "{Datum} {Korrespondent} {Art}");
        Ok("pattern: name", n == "2025-03-05 Stadtwerke Musterstadt Rechnung", n);
        n = ConnName(InvoiceLetter, "{jahr}/{MONAT} - {Art} ({Korrespondent}), {Seiten} S.");
        Ok("pattern: all placeholders, case does not matter", n == "2025/03 - Rechnung (Stadtwerke Musterstadt), 2 S.", n);
        n = ConnName("Nebenkostenabrechnung 2023\nMieter 2. OG links", "{Art} {Zeitraum}, {Lage}");
        Ok("pattern: period and location", n == "Nebenkostenabrechnung 2023, 2. OG Links", n);
        n = ConnName("Mahnung", "{Datum} - {Korrespondent} - {Art} - {Zeitraum}");
        Ok("missing values: no dashes at the edge", n == "Mahnung", n);
        n = ConnName("Musterstadt, 05.03.2025\nMahnung", "{Datum} - {Korrespondent} - {Art} ({Zeitraum})");
        Ok("missing values: no double dashes, no empty brackets", n == "2025-03-05 - Mahnung", n);
        n = ConnName("Erika Muster\nMusterstadt, 05.03.2025\nHallo", "{Datum} {Art} {Korrespondent}");
        Ok("no kind recognized: the rest of the name anyway", n == "2025-03-05 Erika Muster", n);
        n = ConnName("Musterstadt, 05.03.2025\nHallo", "{Datum} {Art} {Korrespondent}");
        Ok("a date alone is not a name", n == "", n);
        n = ConnName("Erika Muster\nMusterstadt, 05.03.2025\nHallo", "{Datum} {Korrespondent}");
        Ok("without {Art} it also works for unknown letters", n == "2025-03-05 Erika Muster", n);

        // Wrong placeholders
        Func<string, bool, string> f = (m, title) => Presets.Error(m, title) ?? "";
        Ok(
            "unknown placeholder",
            f("{Datum} {Foo}", false).StartsWith("Den Platzhalter {Foo} gibt es nicht. Möglich sind: {Datum}")
        );
        Ok("{Nr} only in bulk edit", f("{Nr}", false).Contains("Mehrere bearbeiten"), f("{Nr}", false));
        Ok(
            "{Name} only in the title",
            f("{Name}", false).Contains("nur im Titel") && f("{Name} {art}", true) == "",
            f("{Name}", false)
        );
        Ok("bracket forgotten", f("{Datum {Art}", false).Contains("Klammer") && f("Art}", false).Contains("Klammer"));
        Ok("everything right: no message", f(Presets.InitialName, false) == "" && f("", true) == "");
        Ok("a wrong pattern from a file does not crash", ConnName(InvoiceLetter, "{Neues} {Art} {") == "Rechnung {");

        // Date
        var v1 = V(InvoiceLetter, new Presets { Datum = Presets.DateScan });
        Ok("date: day of the scan", v1.Datum == "24.12.2025" && v1.Name.StartsWith("2025-12-24 "), Fields(v1));
        v1 = V(InvoiceLetter, new Presets { Datum = Presets.DateEmpty });
        Ok("date: empty", v1.Datum == "" && v1.Name == "Stadtwerke Musterstadt Rechnung", Fields(v1));

        // Fixed values
        v1 = V(
            InvoiceLetter,
            With(
                new Defaults
                {
                    KorrespondentArt = Defaults.Fixed,
                    Korrespondent = "Neuer Absender",
                    TypArt = Defaults.Fixed,
                    Typ = "vertrag",
                    TagsImmer = new[] { "Eingang", "haushalt", "rechnung" },
                }
            )
        );
        Ok(
            "fixed values, also new ones; existing ones in their spelling",
            Fields(v1) == "2025-03-05 Neuer Absender Rechnung|05.03.2025|Neuer Absender|Vertrag|Rechnung,Eingang,Haushalt",
            Fields(v1)
        );
        v1 = V(
            InvoiceLetter,
            With(
                new Defaults
                {
                    KorrespondentArt = Defaults.Empty,
                    TypArt = Defaults.Empty,
                    TagsArt = Defaults.Empty,
                }
            )
        );
        Ok("leave empty", Fields(v1) == "2025-03-05 Rechnung|05.03.2025|||", Fields(v1));
        v1 = V("", With(new Defaults { TagsImmer = new[] { "Haushalt" } }));
        Ok("tags always, even if nothing can be read", Fields(v1) == "||||Haushalt", Fields(v1));

        // Own rules
        var rules = new Defaults
        {
            Eigene = new[]
            {
                new Rule
                {
                    Wort = "Kundennummer 9912, Zählernummer",
                    Tags = new[] { "Haushalt", "Gibt es nicht" },
                    Typ = "Gibt es nicht",
                },
                new Rule
                {
                    Wort = "Garantie*",
                    Art = "Garantie",
                    Korrespondent = "Erika Muster",
                    Tags = new[] { "Garantie" },
                },
                new Rule { Wort = "Stadtwerke … Rechnung", Art = "Strom" },
            },
        };
        v1 = V(InvoiceLetter.Replace("\nMusterstadt, 05.03.2025\nBetreff: Ihre", " Ihre"), With(rules));
        Ok(
            "own rule with … comes first, tags are added",
            v1.Name == "Stadtwerke Musterstadt Strom" && v1.Tags.SequenceEqual(new[] { "Haushalt" }),
            Fields(v1)
        );
        v1 = V(InvoiceLetter, With(rules));
        Ok(
            "own rule without a kind: the rest as usual, only existing ones",
            Fields(v1) == "2025-03-05 Stadtwerke Musterstadt Rechnung|05.03.2025|Stadtwerke Musterstadt||Haushalt,Rechnung",
            Fields(v1)
        );
        v1 = V("Garantieschein\nStadtwerke Musterstadt\nBetreff: Rechnung 1", With(rules));
        Ok(
            "own rule before the subject, correspondent from the rule",
            v1.Name == "Erika Muster Garantie"
                && v1.Korrespondent == "Erika Muster"
                && v1.Tags.SequenceEqual(new[] { "Garantie" }),
            Fields(v1)
        );
        Ok(
            "whole words",
            !new Rule { Wort = "Garantie" }.Fits("Garantieschein") && !new Rule { Wort = "9912" }.Fits("Nr. 49912")
        );
        Ok(
            "special characters are only characters",
            new Rule { Wort = "A+B (C)" }.Fits("Firma a+b  (c) GmbH") && !new Rule { Wort = "A.B" }.Fits("AxB")
        );
        Ok(
            "a word that is too short never matches",
            new Rule { Wort = "*" }.Error() != null && !new Rule { Wort = "*" }.Fits("alles")
        );
        var without = V("Garantie", With(rules), true);
        Ok(
            "without Paperless: the correspondent from the rule is only in the name",
            without.Name == "Erika Muster Garantie" && without.Korrespondent == "",
            Fields(without)
        );

        // Built-in ones changed
        var own = Rule.BuiltIn().Where(x => x.Wort != "rechnung").ToArray();
        v1 = V("Rechnung", With(new Defaults { Geaendert = own }));
        Ok("built-in rule deleted", Fields(v1) == "||||", Fields(v1));
        Ok(
            "unchanged = nothing to save",
            new Defaults { Geaendert = Rule.BuiltIn(), Eigene = new[] { new Rule() } }
                .Clean()
                .AsAtStart()
        );

        // Title from a pattern, follows the document
        var d = new Doc { Pages = { new Page { Content = InvoiceLetter } } };
        d.Presets = new Presets { Titel = "{Art} {Korrespondent} {Jahr}" };
        d.RenewSuggestion(VKorr, ContractTypes, VTags);
        Ok(
            "title from a pattern",
            FileNames.TitleOf(d, "") == "Rechnung Stadtwerke Musterstadt 2025" && d.Title == "",
            FileNames.TitleOf(d, "")
        );
        d.Correspondent = "Erika Muster";
        Ok(
            "title follows the changed correspondent",
            FileNames.TitleOf(d, "") == "Rechnung Erika Muster 2025",
            FileNames.TitleOf(d, "")
        );
        d.Title = "Eigener";
        Ok("own title stays", FileNames.TitleOf(d, "") == "Eigener");
        d = new Doc
        {
            Name = "2025-03-05 Brief",
            Date = "05.03.2025",
            Presets = d.Presets,
        };
        Ok(
            "title pattern needs a kind: otherwise from the name as always",
            FileNames.TitleOf(d, "") == "Brief",
            FileNames.TitleOf(d, "")
        );

        // Corrupt content in the file
        var js = new JavaScriptSerializer();
        Func<string, Defaults> toRead = x => Defaults.Read(js.DeserializeObject(x));
        Ok(
            "unreadable values count as at the start",
            toRead("5").AsAtStart()
                && toRead("null").AsAtStart()
                && toRead("{\"Eigene\":null,\"TypArt\":null,\"Neu\":[1]}").AsAtStart()
        );
        Ok("unknown kind = from the text", V("Mietvertrag", With(toRead("{\"TypArt\":\"ki\"}"))).Typ == "Vertrag");
    }

    static void Click(Window f, string text)
    {
        Children<Button>(f).First(x => text.Equals(x.Content)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    }

    static bool Has(Window f, string text)
    {
        return Children<TextBlock>(f).Any(x => x.Text.Contains(text) && x.IsVisible);
    }

    static TextBox Field(Window f, string value)
    {
        return Children<TextBox>(f).First(x => x.Text == value);
    }

    void PaperlessLists(Connection v, params string[] types)
    {
        Func<string[], SortedDictionary<string, int>> l = x => new SortedDictionary<string, int>(
            x.ToDictionary(y => y, y => 1),
            StringComparer.CurrentCultureIgnoreCase
        );
        v.Service.Lists = new Dictionary<string, SortedDictionary<string, int>>
        {
            { "correspondents", l(VKorr) },
            { "document_types", l(types) },
            { "tags", l(VTags) },
        };
    }

    // As after closing and opening
    T ConnRestart(string o, bool workspace)
    {
        var t = new T
        {
            ConfigFile = ConfigFile,
            OutboxFolder = o + @"\ausgang-vorschlag2",
            Left = -9000,
            ShowInTaskbar = false,
            ShowActivated = false,
        };
        t.ReadConfig();
        if (workspace)
        {
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            t.workspace.BringBack(
                js.Deserialize<SavedState>(js.Serialize(this.workspace.Accept(1))),
                FolderName(),
                global::PageImage.Small
            );
        }
        return t;
    }

    string FolderName()
    {
        return Path.GetDirectoryName(workspace.Pages.First().Jpg);
    }

    async Task PresetsTest(string o)
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        try
        {
            PresetsLogic();
            await PresetsWindowTest(o);
        }
        catch (Exception e)
        {
            failures++;
            Console.WriteLine("ABORTED " + e);
        }
        Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        Unsaved = false;
        Close();
        Environment.Exit(0); // the windows never shown cannot be closed properly
    }

    async Task PresetsWindowTest(string o)
    {
        // Without Paperless
        string url = Service.Url;
        Service.Url = "";
        var f = OpenSettings(SectionSuggestions);
        await Task.Delay(200);
        Ok(
            "without Paperless: only name, date and rules",
            !Has(f, "Titel") && !Has(f, "Korrespondent, Typ und Tags") && Has(f, "Beispielbrief")
        );
        Ok("without documents no check mark for open ones", OpenToo(f) == null);
        Photo(f, o + @"\w1.png");
        Field(f, Presets.InitialName).Text = "{Jahr} {Art}";
        Ok("without Paperless: preview at once", Has(f, "2024 Jahresabrechnung"));
        Click(f, "Übernehmen");
        Ok("saved and closed", !f.IsVisible && File.ReadAllText(ConfigFile).Contains("vorschlagname={Jahr} {Art}"));
        var fresh = ConnRestart(o, false);
        Ok("without Paperless: survives a restart", fresh.CurrentPresets().Name == "{Jahr} {Art}");
        var a = PresetsNow();
        a.Name = "";
        Ok(
            "empty = as at the start again",
            TakePresets(a, false) == null && !File.ReadAllText(ConfigFile).Contains("vorschlagname")
        );

        // With Paperless and three documents, one changed by hand
        Service.Url = url;
        PaperlessLists(Connections.Active, ContractTypes);
        await Open(o + @"\v.pdf", ImportKind.Finished);
        await WaitFor(() => Docs[0].Pages.All(s => s.Content != null));
        selected.UnionWith(workspace.Pages);
        SplitUp(Selection);
        selected.Clear();
        string[] letters =
        {
            InvoiceLetter,
            "Erika Muster\nMusterstadt, 01.02.2024\nMietvertrag",
            "Garantieschein\nMusterstadt, 03.04.2024",
        };
        for (int i = 0; i < 3; i++)
        {
            Docs[i].Pages[0].Content = letters[i];
            Docs[i].Pages[0].Scanned = "24.12.2025";
        }
        Draw();
        Docs[1].Name = "Von Hand";
        Docs[1].Tags = new List<string> { "Haushalt" };
        Draw();
        string before = Everything();
        Ok(
            "before as always",
            Docs[0].Name == "2025-03-05 Stadtwerke Musterstadt Rechnung" && Docs[2].Name == "2024-04-03 Garantie",
            before
        );

        f = OpenSettings(SectionSuggestions);
        await Task.Delay(200);
        Ok(
            "preview on the open document",
            Has(f, "Vorschau: Dokument 1") && Has(f, "2025-03-05 Stadtwerke Musterstadt Rechnung")
        );
        Photo(f, o + @"\w2.png");
        var name = Field(f, Presets.InitialName);
        name.Text = "{Datum} {Absender}";
        var started = OpenToo(f);
        Ok("wrong placeholder reported at once", Has(f, "Den Platzhalter {Absender} gibt es nicht"));
        Click(f, "Übernehmen");
        Ok(
            "wrong placeholder is not applied",
            f.IsVisible && Last.StartsWith("Den Platzhalter {Absender}") && namePattern == Presets.InitialName,
            Last
        );
        Photo(f, o + @"\w3.png");
        name.Text = "{Art} {Jahr}";
        Ok("right again", started.IsChecked == true && !Has(f, "gibt es nicht") && Has(f, "Rechnung 2025"));
        Children<TextBox>(f).Where(x => x.IsVisible).ElementAt(1).Text = "{Art} von {Korrespondent}";
        Click(f, "Neue Regel");
        f.UpdateLayout();
        Children<TextBox>(f).First(x => x.ToolTip is string && ((string)x.ToolTip).StartsWith("Zum Beispiel: Garantie")).Text =
            "Garantie*";
        Ok("an unfinished rule does no harm", PresetErrorIn(f) == null, PresetErrorIn(f));
        Children<TextBox>(f).First(x => x.ToolTip is string && ((string)x.ToolTip).StartsWith("Kommt als")).Text = "Garantie";
        Children<ComboBox>(f).First(x => x.Items.Contains("Immer dasselbe")).SelectedIndex = 1;
        Children<ComboBox>(f).First(x => x.IsEditable && x.IsVisible).Text = "Neuer Absender";
        Click(f, "→");
        Click(f, "→");
        await Task.Delay(100);
        Ok(
            "another document in the preview",
            Has(f, "Vorschau: Dokument 3") && Has(f, "Garantie von Neuer Absender") && Has(f, "Garantie* → Garantie")
        );
        Click(f, "←");
        Ok("the preview says what is by hand", Has(f, "von Hand geändert und bleibt so: Name, Tags"));
        Click(f, "Mitgelieferte Regeln (28) ▾");
        f.UpdateLayout();
        Ok("built-in ones visible", Children<TextBox>(f).Any(x => x.Text == "kontoauszug"));
        await Task.Delay(100);
        Photo(f, o + @"\w4.png");
        var scroller = Children<ScrollViewer>(f).First(x => x.IsVisible && x.Content is StackPanel);
        scroller.ScrollToVerticalOffset(520);
        await Task.Delay(100);
        Photo(f, o + @"\w5.png");
        f.Height = 480;
        f.Width = 940;
        scroller.ScrollToVerticalOffset(0);
        await Task.Delay(100);
        Photo(f, o + @"\w6.png");
        Ok(
            "low window: buttons and preview visible, the part above scrolls",
            scroller.ScrollableHeight > 0
                && scroller.ViewportHeight > 120
                && started.TranslatePoint(new Point(0, started.ActualHeight), (UIElement)f.Content).Y
                    <= ((FrameworkElement)f.Content).ActualHeight,
            scroller.ViewportHeight
        );
        Ok("nothing is changed up to here", Everything() == before);
        ApplySettings(f, true);
        string later = Everything();
        Ok(
            "applied to open ones, what was changed by hand stays",
            Docs[0].Name == "Rechnung 2025"
                && Docs[1].Name == "Von Hand"
                && Docs[1].Tags.SequenceEqual(new[] { "Haushalt" })
                && Docs[2].Name == "Garantie 2024"
                && Docs.All(d => d.Correspondent == "Neuer Absender")
                && FileNames.TitleOf(Docs[2], "") == "Garantie von Neuer Absender",
            later + FileNames.TitleOf(Docs[2], "")
        );
        Photo(this, o + @"\w7.png");
        Undo();
        Ok(
            "one undo brings everything back",
            Everything() == before && FileNames.TitleOf(Docs[0], "") == "Rechnung",
            Everything()
        );
        Draw();
        Ok("and it stays that way", Everything() == before && !Docs[0].Changed, Everything());
        Redo();
        Ok("„Wiederherstellen“", Everything() == later, Everything());

        // Restart: settings, open documents and history
        fresh = ConnRestart(o, true);
        PaperlessLists(fresh.Connections.Active, ContractTypes);
        fresh.Service.Url = url;
        fresh.Draw();
        Ok("restart: documents the same", fresh.Everything() == later, fresh.Everything());
        Ok(
            "restart: settings the same",
            fresh.CurrentPresets().Vorgaben.Content() == CurrentPresets().Vorgaben.Content() && fresh.titlePattern == titlePattern
        );
        fresh.Undo();
        Ok("restart: undo still works", fresh.Everything() == before && !fresh.Docs[0].Changed, fresh.Everything());

        // Only for new ones
        f = OpenSettings(SectionSuggestions);
        Field(f, "{Art} {Jahr}").Text = "{Art} neu";
        ApplySettings(f, false);
        Draw();
        Ok("only for new ones: open ones stay", Everything() == later, Everything());
        fresh = ConnRestart(o, true);
        PaperlessLists(fresh.Connections.Active, ContractTypes);
        fresh.Draw();
        Ok("also after a restart", fresh.Everything() == later && fresh.namePattern == "{Art} neu", fresh.Everything());
        var latest = new Doc
        {
            Pages =
            {
                new Page
                {
                    Content = InvoiceLetter,
                    Text = "Seite 1",
                    Jpg = Docs[0].Pages[0].Jpg,
                    Image = Docs[0].Pages[0].Image,
                },
            },
        };
        Docs.Add(latest);
        Draw();
        Ok("a new document gets the new ones", latest.Name == "Rechnung neu", latest.Name);
        Docs.Remove(latest);
        await LearnedTest(o);
        await PresetsTwo(o, url);
    }

    // Without a window: who a kind of letter was from before
    static void LearnedLogic()
    {
        Func<string, string, Remembered.Learned> entry = (kind, from) =>
            new Remembered.Learned
            {
                Verbindung = "a",
                Art = kind,
                Korrespondent = from,
                Anzahl = 1,
            };
        string[] known = { "Muster AG", "Stadtwerke", "Erika Muster" };
        Func<string, Remembered.Learned[], string> from2 = (text, before) =>
            Suggestion
                .Make(new[] { text }, known, new string[0], new string[0], new Presets { Gemerkt = before }, 1, "", false)
                .Korrespondent;
        var one = new[] { entry("Gehaltsabrechnung", "Muster AG"), entry("Stromabrechnung", "Weg GmbH") };
        Ok("remembered: used if nobody is in the text", from2("Gehaltsabrechnung", one) == "Muster AG");
        Ok("  the text comes first", from2("Stadtwerke\nGehaltsabrechnung", one) == "Stadtwerke");
        Ok("  other kinds stay empty", from2("Mietvertrag", one) == "");
        Ok("  not if it no longer exists in Paperless", from2("Stromabrechnung", one) == "");
        Ok(
            "  not if there were several",
            from2("Gehaltsabrechnung", one.Concat(new[] { entry("Gehaltsabrechnung", "Stadtwerke") }).ToArray()) == ""
        );
        Func<string, string, bool> learns = (text, from) =>
            Suggestion.Make(new[] { text }, known, new string[0], new string[0]).CanLearn(text, from);
        Ok("is remembered", learns("Gehaltsabrechnung", "Muster AG"));
        Ok("  not without a correspondent", !learns("Gehaltsabrechnung", ""));
        Ok("  not an invoice, it comes from everybody", !learns("Rechnung", "Muster AG"));
        Ok("  not a subject of its own", !learns("Unser Sommerfest\n\nSehr geehrte Damen und Herren", "Muster AG"));
        Ok("  not the recipient", !learns("Gehaltsabrechnung\nErika Muster\nMusterweg 1\n12345 Musterstadt", "Erika Muster"));
    }

    // Look at it and delete it in the settings
    async Task LearnedTest(string o)
    {
        LearnedLogic();
        var before = Connections.Active.Defaults;
        Connections.Active.Defaults = new Defaults();
        string sender = VKorr[0];
        Func<string, Doc> letter = text => new Doc
        {
            Pages =
            {
                new Page
                {
                    Content = text,
                    Text = "Seite 1",
                    Jpg = Docs[0].Pages[0].Jpg,
                    Image = Docs[0].Pages[0].Image,
                },
            },
        };
        Func<string, Doc> added = text =>
        {
            var d = letter(text);
            Docs.Add(d);
            Draw();
            return d;
        };
        var first = added("Gehaltsabrechnung");
        var lease = added("Mietvertrag");
        Ok("nothing remembered: empty", first.Correspondent == "" && lease.Correspondent == "");
        first.Correspondent = lease.Correspondent = sender;
        LearnCorrespondents(new[] { first, first, lease });
        var second = added("Gehaltsabrechnung");
        Ok("after sending the next one gets it", second.Correspondent == sender, second.Correspondent);
        Ok(
            "  counted, also for other windows",
            new Remembered(Remembered.FileFor(ConfigFile)).AllLearned().Any(x => x.Art == "Gehaltsabrechnung" && x.Anzahl == 2)
        );

        var f = OpenSettings(SectionSuggestions);
        Click(f, "Gemerkte Korrespondenten (2) ▾");
        f.UpdateLayout();
        Ok("settings show it", Has(f, "Gehaltsabrechnung → " + sender + "  ·  2×") && Has(f, "Mietvertrag → " + sender));
        Children<ScrollViewer>(f).First(x => x.IsVisible && x.Content is StackPanel).ScrollToEnd();
        await Task.Delay(100);
        Photo(f, o + @"\z-learned.png");
        Action deleteFirst = () =>
        {
            Children<Button>(f)
                .First(x => x.IsVisible && AutomationProperties.GetName(x).StartsWith("Vergessen: Gehaltsabrechnung"))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            f.UpdateLayout();
        };
        deleteFirst();
        Ok("deleted from the list", !Has(f, "Gehaltsabrechnung → ") && Has(f, "Mietvertrag → " + sender));
        Click(f, "Abbrechen");
        Ok("  only once it is applied", RememberedValues.AllLearned().Length == 2);
        f = OpenSettings(SectionSuggestions);
        Click(f, "Gemerkte Korrespondenten (2) ▾");
        f.UpdateLayout();
        deleteFirst();
        ApplySettings(f, false);
        Ok("  then it is gone", RememberedValues.AllLearned().Single().Art == "Mietvertrag");
        var third = added("Gehaltsabrechnung");
        Ok("  and no longer suggested", third.Correspondent == "" && second.Correspondent == sender);
        f = OpenSettings(SectionSuggestions);
        Click(f, "Gemerkte Korrespondenten (1) ▾");
        f.UpdateLayout();
        Click(f, "Alle vergessen");
        ApplySettings(f, false);
        Ok("all forgotten", RememberedValues.AllLearned().Length == 0);
        foreach (var d in new[] { first, lease, second, third })
            Docs.Remove(d);
        Connections.Active.Defaults = before;
        Draw();
    }

    // Two connections with different values, plus old files
    async Task PresetsTwo(string o, string url)
    {
        var a = Current();
        a.Connections[0].Name = "Zuhause";
        a.Connections.Add(
            new ConnectionInput
            {
                Id = Connection.NewId(),
                Name = "Verein",
                Url = "https://verein.example.com",
            }
        );
        Ok("second connection", Apply(a) == null);
        PaperlessLists(Connections.All[0], ContractTypes);
        PaperlessLists(Connections.All[1], "Protokoll");
        Draw();
        var f = OpenSettings(SectionSuggestions);
        Children<ComboBox>(f).First(x => x.Items.Contains("Verein")).SelectedIndex = 1;
        f.UpdateLayout();
        Ok(
            "the second one starts with the suggestions from the text",
            !Children<ComboBox>(f).Any(x => x.Text == "Neuer Absender" && x.IsVisible)
        );
        Children<ComboBox>(f).Where(x => x.Items.Contains("Immer dasselbe")).ElementAt(1).SelectedIndex = 1;
        f.UpdateLayout();
        Children<ComboBox>(f).First(x => x.IsEditable && x.IsVisible).Text = "Protokoll";
        await Task.Delay(100);
        Photo(f, o + @"\w8.png");
        ApplySettings(f, true);
        Ok(
            "the active one keeps its values",
            Docs.All(d => d.Correspondent == "Neuer Absender" && d.Type != "Protokoll"),
            Everything()
        );
        await SetConnection(Connections.All[1]);
        Ok(
            "switched: values of the second one",
            Docs[0].Correspondent == "Stadtwerke Musterstadt"
                && Docs.All(d => d.Type == "Protokoll")
                && Docs[1].Name == "Von Hand",
            Everything()
        );
        await SetConnection(Connections.All[0]);
        Ok("and back", Docs.All(d => d.Correspondent == "Neuer Absender" && d.Type != "Protokoll"), Everything());
        // the settings themselves do not know the defaults and must not take them away
        Ok("apply settings", Apply(Current()) == null);
        var fresh = ConnRestart(o, false);
        var all = fresh.Connections.All;
        Ok(
            "restart: each has its own",
            all.Length == 2
                && all[0].Defaults.Korrespondent == "Neuer Absender"
                && all[0].Defaults.Eigene.Length == 1
                && all[1].Defaults.Typ == "Protokoll"
                && all[1].Defaults.Eigene.Length == 0
        );
        TargetFolder = @"C:\Users\Erika\Documents\Scans"; // for the picture
        OpenSettings(SectionSuggestions);
        await Task.Delay(100);
        Ok("is in the settings", Children<TextBox>(Preview).Any(x => x.Text == "{Art} neu"));
        Photo(Preview, o + @"\w9.png");
        Preview.Close();

        // Files from before: without the new keys
        Directory.CreateDirectory(o + @"\valt");
        File.WriteAllLines(o + @"\valt\konf.txt", new[] { "ordner=" + o, "paperless=" + url });
        var old = new T { ConfigFile = o + @"\valt\konf.txt" };
        old.ReadConfig();
        Ok(
            "old settings: as at the start",
            old.namePattern == Presets.InitialName && old.Service.Url == url && old.Connections.Active.Defaults.AsAtStart()
        );
        old.WriteConfig(old.Current());
        Ok("without a change nothing new gets into the file", !File.ReadAllText(o + @"\valt\konf.txt").Contains("vorschlag"));
        Ok("corrupt values in the file: the connection stays", ConnCorrupt(o, url));
    }

    static bool ConnCorrupt(string o, string url)
    {
        string file = o + @"\valt\kaputt.json";
        File.WriteAllText(file, "[{\"Id\":\"1\",\"Name\":\"Zuhause\",\"Vorbelegung\":\"Unsinn\"}]");
        var v = new Connections();
        v.All[0].Service.FilePath = o + @"\valt\token.dat";
        v.Read(file, url, "1");
        return v.All.Length == 1 && v.Active.Name == "Zuhause" && v.Active.Defaults.AsAtStart();
    }
}
