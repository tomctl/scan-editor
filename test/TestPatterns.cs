// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// "Mehrere bearbeiten" and suggestions: remembered patterns, groups, period, reading again,
// recommendation for new installations, counter, save folder
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

partial class T
{
    const string Payroll = "Beispiel GmbH\nMusterstadt, 05.02.2025\nGehaltsabrechnung Januar 2025";

    static string Zr(string text)
    {
        return V(text, new Presets()).PeriodExact();
    }

    void PeriodLogic()
    {
        var cases = new[]
        {
            "Gehaltsabrechnung Januar 2025=2025-01",
            "Gehaltsabrechnung für den Monat März 2025=2025-03",
            "Gehaltsabrechnung 01/2025=2025-01",
            "Abrechnung der Brutto/Netto-Bezüge für Januar 2025=2025-01",
            "Abrechnung der Brutto/Netto-Bezüge\nfür Januar 2025=2025-01",
            "Meldebescheinigung zur Sozialversicherung\nBeschäftigungszeit vom 01.01.2024 bis 31.12.2024=2024",
            "Abrechnung der Brutto/Netto-Bezüge für Auqust 2025=2025-08",
            "Abrechnung der Brutto/Netto-Bezüge für Apri1 2025=2025-04",
            "Abrechnung der Brutto/Netto-Bezüge fur Septernber 2025=2025-09",
            "Abrechnung der Brutto/Netto-Bezüge für Augenblick 2025=",
            "Abrechnung der Brutto/Netto-Bezüge\nfür Au gst 2025\n1 Blatt=2025-08",
            "Abrechnung der Brutto/Netto-Bezüge\nfür Au qst 2025\n1 Blatt=", // two mistakes in a short name
            "Abrechnung der Brutto/Netto-Bezüge\nPersonal-Nr.\nGeburtsdatum\nfür Sep tember 2025\n1 Blatt=2025-09",
            "Abrechnung der Brutto/Netto-Bezüge\nPersonal-Nr.\nfür A\nBlatt 1\nril 2025\nSteuerklasse=2025-04",
            "Abrechnung der Brutto/Netto-Bezüge\nPersonal-Nr.\nfür die Zukunft 2025\nSteuerklasse=",
            "Abrechnung der Brutto/Netto-Bezüge fur September 2025=2025-09",
            "Abrechnung der Brutto/Netto-Bezüge für Juii 2025=", // June or July
            "Meldebescheinigung der Stadt=", // of the residents' office, no rule
            "Rechnung\nAbrechnungszeitraum: 01.01.2025 bis 31.01.2025=2025-01",
            "Rechnung\nAbrechnungszeitraum 01.01.2025 - 31.03.2025=2025",
            "Nebenkostenabrechnung 2023=2023",
            "Nebenkostenabrechnung\nvom 01.01.2023 bis 31.12.2023=2023",
            "Stromabrechnung\n01.07.2023 bis 30.06.2024=", // over two years
            "KONTOAUSZUG 3/2025=2025-03|2025|",
            "Gehaltsabrechnung Januar 2025\nAbrechnungszeitraum: Februar 2025=", // contradicts itself
            "Musterstadt, 05.02.2025\nRechnung=", // the date of the letter is not a period
            "Musterstadt, 05.02.2025\nMahnung=",
            "Gehaltsabrechnung 13/2025=",
            "Lohn- und Gehaltsabrechnung 03.2018\nBitte aufbewahren. Gilt als Verdienstbescheinigung!=2018-03",
            "Lohn- und Gehaltsabrechnung 122018\nBitte aufbewahren. Gilt als Verdienstbescheinigung!=2018-12", // the dot got lost
            "Lohn- und Gehaltsabrechnung 09,2018\nBitte aufbewahren.=2018-09",
            "Lohn- und Gehaltsabrechnung 5.2018\nBitte aufbewahren.=2018-05",
            "Gehaltsabrechnung 5/2018=2018-05",
            "Lohn- und Gehaltsabrechnung 052018\nBitte aufbewahren.=2018-05",
            "Gehaltsabrechnung 52018=", // a number
            "Gehaltsabrechnung 132018=",
            "Gehaltsabrechnung 0120189=", // a number
            "Gehaltsabrechnung 122099=",
            "Rechnung 122018=",
            "Rechnung Nr. 01/2025=",
        };
        foreach (var x in cases)
        {
            string text = x.Split('=')[0];
            string actual = Zr(text);
            Ok("period: " + text.Replace("\n", " / "), x.Split('=')[1].Split('|').Contains(actual), actual);
        }
        // Tables are read column by column: the birthday and the entry into the company stand alone in a line
        Func<string, string> dated = text => Suggestion.Make(new[] { text }, new string[0], new string[0], new string[0]).Datum;
        const string Table =
            "Abrechnung der Brutto/Netto-Bezüge\nfür September 2025\nGeburtsdatum\nEintritt\n12.03.1980\n01.04.2015\n";
        Ok(
            "payslip: not the birthday, not the entry",
            dated(Table + "19.09.2025\n1 Blatt") == "19.09.2025",
            dated(Table + "19.09.2025")
        );
        Ok("  from the end of the month before", dated(Table + "29.08.2025") == "29.08.2025");
        Ok("  printed again later", dated(Table + "15.01.2026") == "15.01.2026");
        Ok("  none printed: the last day of the month", dated(Table) == "30.09.2025", dated(Table));
        const string Beside = "\nGeburtsdatum Eintrittsdatum\n12.03.1980 01.09.2017\nMonat\n1.234,56";
        string none = dated("Lohn- und Gehaltsabrechnung 022018" + Beside);
        Ok("  birthday and entry in one line, month without a dot", none == "28.02.2018", none);
        none = dated("Lohn- und Gehaltsabrechnung unlesbar" + Beside);
        Ok("  month unreadable: better no date than the entry", none == "", none);
        none = dated("Lohn- und Gehaltsabrechnung unlesbar" + Beside.Replace("12.03.1980", "12 03.1980"));
        Ok("  also if the birthday is misread", none == "", none);
        Ok(
            "  the date as it should be stays",
            dated("Lohn- und Gehaltsabrechnung unlesbar" + Beside + "\n20.12.2018") == "20.12.2018"
        );
        Ok(
            "  an old one keeps its date",
            dated("Gehaltsabrechnung\nfür Mai 2009\nGeburtsdatum\n12.03.1980\n20.05.2009") == "20.05.2009"
        );
        Ok("  another letter with a birthday", dated("Bescheid\nGeburtsdatum\n12.03.1980\n20.05.2019") == "20.05.2019");
        Ok("  without a birthday old letters count as before", dated("Mitteilung\n12.03.1980\nseit 2010") == "12.03.1980");

        // Only the recipient is known: better nobody than the wrong one
        Func<string, string> from = text =>
            Suggestion.Make(new[] { text }, new[] { "Erika Muster", "Stadtwerke" }, new string[0], new string[0]).Korrespondent;
        const string Address = "Erika Muster\nMusterweg 1\n12345 Musterstadt\n";
        Ok("payslip: the recipient is not the correspondent", from("Abrechnung der Brutto/Netto-Bezüge\n" + Address) == "");
        Ok("  nor in the certificate for the tax", from("Lohnsteuerbescheinigung 2024\n" + Address) == "");
        Ok("  nor after Frau", from("Gehaltsabrechnung\nFrau Erika Muster\nMusterweg 1\n12345 Musterstadt") == "");
        Ok("  a letterhead still counts", from(Address + "\nRechnung") == "Erika Muster");
        Ok("  the company counts", from("Stadtwerke\nGehaltsabrechnung\n" + Address) == "Stadtwerke");

        // Letters and digits that look the same, as the text recognition likes to confuse them
        Func<string, string, string> known = (text, name) =>
            Suggestion.Make(new[] { text }, new[] { "Erika Muster", name }, new string[0], new string[0]).Korrespondent;
        const string Certificate = "Ausdruck der elektronischen Lohnsteuerbescheinigung für 2018\n";
        Ok("misread company: found", known("Beispie15 GmbH\nRechnung", "Beispiel5 GmbH") == "Beispiel5 GmbH");
        Ok("  another number is another company", known("Beispiel6 GmbH\nRechnung", "Beispiel5 GmbH") == "");
        Ok("  short names only exactly", known("O1i\nRechnung", "Oli") == "");
        const string Employer = "Anschrift des Arbeitgebers:\nBeispie15 GmbH\nWerkstraße 27\n12345 Musterstadt";
        string both = known(Certificate + Address + Employer, "Beispiel5 GmbH");
        Ok("  tax certificate: the employer, although with an address as well", both == "Beispiel5 GmbH", both);
        both = known(Certificate + "Erika Muster\nMusterweg 1\nI 2345 Musterstadt\n" + Employer, "Beispiel5 GmbH");
        Ok("  also if the postcode of the recipient is misread", both == "Beispiel5 GmbH", both);
        both = from(Certificate + "Erika Muster\nMusterweg 1\nI 2345 Musterstadt");
        Ok("  and nobody if only the recipient is known", both == "", both);
        both = from("Erika Muster\nMusterstadt, 05.02.2025\nGehaltsabrechnung");
        Ok("  town and date are not a street", both == "Erika Muster", both);
        // Tax office: a couple as the recipient, the heading widely spaced
        const string Couple = "Herrn und Frau\nMax und Erika Muster\nMusterweg 1\n12345 Musterstadt\n";
        const string Heading =
            "Bescheid\nfür 2024\nüber\nE i n k o m m e n s t e u e r,\nSolidaritätszuschlag und\nKirchensteuer\n";
        both = from("Finanzamt\n" + Couple + Heading);
        Ok("notice to a couple: neither is the correspondent", both == "", both);
        both = known("Finanzamt\n" + Couple + Heading, "Max Muster");
        Ok("  also not the one whose surname is further away", both == "", both);
        both = from("Finanzamt\nHerrn\nErika\nMuster\nMusterweg 1\n" + Heading + "Erika Muster");
        Ok("  also with the name on two lines", both == "", both);
        both = known("Finanzamt\nMusterstadt\n" + Couple + Heading, "Finanzamt Musterstadt");
        Ok("  the tax office, although its name is on two lines", both == "Finanzamt Musterstadt", both);
        both = known("Frau Beispiel\nFinanzamt Musterstadt\n" + Couple + Heading, "Finanzamt Musterstadt");
        Ok("  also below a contact", both == "Finanzamt Musterstadt", both);
        both = from(Address + "Finanzamt Musterstadt\nEinspruch gegen den Bescheid für 2024");
        Ok("  an objection is from oneself", both == "Erika Muster", both);
        Func<string, string> art = text => Suggestion.Make(new[] { text }, new string[0], new string[0], new string[0]).Art;
        Ok("  widely spaced: income tax", art("Finanzamt\n" + Couple + Heading) == "Einkommensteuerbescheid", art(Heading));
        Ok("  with a single gap", art("Der Bescheid\nüber\nEinkommensteue r,") == "Einkommensteuerbescheid");
        Ok("  another notice stays one", art("Bescheid\nüber\nGrundsteuer") != "Einkommensteuerbescheid");
        string yearEnd = dated(Certificate + "Geburtsdatum:\n12.03.1980\n01.01. -31.12.");
        Ok("tax certificate without a date: the last day of the year", yearEnd == "31.12.2018", yearEnd);
        Ok("  a printed one counts", dated(Certificate + "Datum:\n12.03.1980\n14.12.2018") == "14.12.2018");
        Ok("  its year is the period", Zr(Certificate + "vom - bis\n01.01. -31.12.") == "2018");

        // No period in the text: the rule decides
        Func<string, string, string, string> without = (text, instead, pattern) =>
            V(
                text,
                new Presets
                {
                    NameGenau = true,
                    Name = pattern,
                    Vorgaben = new Defaults
                    {
                        Eigene =
                            instead == null
                                ? new Rule[0]
                                : new[]
                                {
                                    new Rule
                                    {
                                        Wort = "Abrechnung",
                                        Art = "Abrechnung",
                                        Ersatz = instead,
                                    },
                                },
                    },
                }
            ).Name;
        const string Unclear = "Musterstadt, 25.09.2025\nGehaltsabrechnung";
        const string Bill = "Musterstadt, 05.01.2025\nAbrechnung";
        const string All = "{Art} {Zeitraum} {Zeitraum Jahr} {Zeitraum Monat}";
        Ok(
            "payslip without a period: month of the date",
            without(Unclear, null, All) == "Gehaltsabrechnung 2025-09 2025 09",
            without(Unclear, null, All)
        );
        Ok(
            "  a period in the text comes first",
            without(Payroll, null, All) == "Gehaltsabrechnung 2025-01 2025 01",
            without(Payroll, null, All)
        );
        Ok(
            "  without a date nothing",
            without("Gehaltsabrechnung", null, All) == "Gehaltsabrechnung",
            without("Gehaltsabrechnung", null, All)
        );
        Ok("rule: leave empty", without(Bill, "", All) == "Abrechnung", without(Bill, "", All));
        Ok(
            "  month before, also over the year",
            without(Bill, Rule.MonthBefore, All) == "Abrechnung 2024-12 2024 12",
            without(Bill, Rule.MonthBefore, All)
        );
        Ok("  year", without(Bill, Rule.YearOfDate, All) == "Abrechnung 2025 2025", without(Bill, Rule.YearOfDate, All));
        Ok("day of the date", without(Bill, "", "{Art} {Tag}") == "Abrechnung 05", without(Bill, "", "{Art} {Tag}"));
        var titled = new Presets
        {
            Titel = "{Art} {Zeitraum}",
            TitelGenau = true,
            Vorgaben = new Defaults
            {
                Eigene = new[]
                {
                    new Rule
                    {
                        Wort = "Abrechnung",
                        Art = "Abrechnung",
                        Titel = "Meine {Art} {Jahr}",
                    },
                },
            },
        };
        Func<string, Doc> docFor = text =>
        {
            var x = new Doc { Presets = titled, Pages = { new Page { Content = text } } };
            x.RenewSuggestion(VKorr, new string[0], new string[0], false);
            return x;
        };
        var own = docFor(Bill);
        Ok("rule: title of its own", FileNames.TitleOf(own, "") == "Meine Abrechnung 2025", FileNames.TitleOf(own, ""));
        Ok(
            "  others as before",
            FileNames.TitleOf(docFor(Payroll), "") == "Gehaltsabrechnung 2025-01",
            FileNames.TitleOf(docFor(Payroll), "")
        );
        var several = new BulkEdit { Title = "{Art} {Zeitraum}", Default = titled };
        Ok(
            "  also with the default in Edit many",
            several.TitleAfterwards(own, several.For(own, 1, 1)) == "Meine Abrechnung 2025"
        );
        several.Title = "{Art} {Datum}";
        Ok(
            "  not with another pattern",
            several.TitleAfterwards(own, several.For(own, 1, 1)) == "Abrechnung 2025-01-05",
            several.TitleAfterwards(own, several.For(own, 1, 1))
        );
        var slip = docFor(Unclear);
        several.Title = "{Art} {Zeitraum}";
        Ok(
            "Edit many knows where the period is from the date",
            several.PeriodFromDate(slip, several.For(slip, 1, 1))
                && !several.PeriodFromDate(docFor(Payroll), docFor(Payroll).Fields)
        );
        several.Date = "2025-08-14";
        Ok(
            "  a corrected date counts",
            several.TitleAfterwards(slip, several.For(slip, 1, 1)) == "Gehaltsabrechnung 2025-08",
            several.TitleAfterwards(slip, several.For(slip, 1, 1))
        );
        Ok("rule: wrong title is reported", new Rule { Wort = "Abrechnung", Titel = "{Quatsch}" }.Error() != null);
        var kept = new Defaults
        {
            Eigene = new[]
            {
                new Rule
                {
                    Wort = "Abrechnung",
                    Ersatz = Rule.MonthBefore,
                    Titel = "{Art}",
                },
            },
        };
        var again = Defaults.Read(new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(kept.Content()));
        Ok(
            "rule: both are saved",
            again.Eigene[0].Ersatz == Rule.MonthBefore && again.Eigene[0].Titel == "{Art}",
            again.Content()
        );

        var fresh = new Presets { NameGenau = true };
        Func<string, string, string> n = (m, text) =>
        {
            fresh.Name = m;
            return V(text, fresh).Name;
        };
        Ok(
            "the month belongs to the period, not to the letter",
            n("{Zeitraum Jahr}/{Zeitraum Monat} {Monat}", Payroll) == "2025/01 02",
            n("{Zeitraum Jahr}/{Zeitraum Monat} {Monat}", Payroll)
        );
        string quarter = "Musterstadt, 05.04.2025\nRechnung\nAbrechnungszeitraum: 01.01.2025 bis 31.03.2025";
        Ok(
            "longer than a month: month empty",
            n("{Art} {Zeitraum Jahr}-{Zeitraum Monat}", quarter) == "Rechnung 2025",
            n("{Art} {Zeitraum Jahr}-{Zeitraum Monat}", quarter)
        );
        string old = V(Payroll, new Presets()).Name;
        Ok("built-in pattern: name as before without the month", old == "2025-02-05 Gehaltsabrechnung", old);
        old = V("Nebenkostenabrechnung 01.01.2023 bis 31.01.2023", new Presets { Name = "{Art} {Zeitraum}" }).Name;
        Ok("own pattern from before: only the year", old == "Nebenkostenabrechnung 2023", old);

        // Recommendation
        var recommended = new Presets
        {
            Name = Presets.RecommendedName,
            Titel = Presets.RecommendedTitle,
            NameGenau = true,
            TitelGenau = true,
        };
        var d = new Doc { Presets = recommended, Pages = { new Page { Content = Payroll.Replace("Beispiel GmbH", VKorr[0]) } } };
        d.RenewSuggestion(VKorr, ContractTypes, VTags);
        Ok(
            "recommendation: name and title",
            d.Name == "2025-02-05 Stadtwerke Musterstadt Gehaltsabrechnung 2025-01"
                && FileNames.TitleOf(d, "") == "Gehaltsabrechnung 2025-01",
            d.Name + "|" + FileNames.TitleOf(d, "")
        );
        d = new Doc
        {
            Presets = recommended,
            Name = "2025-03-05 Brief",
            Date = "05.03.2025",
        };
        Ok(
            "recommendation without a recognized kind: title as today, never empty",
            FileNames.TitleOf(d, "") == "Brief",
            FileNames.TitleOf(d, "")
        );
        Ok(
            "recommendation is valid",
            Presets.Error(recommended.Name, false) == null && Presets.Error(recommended.Titel, true) == null
        );
    }

    T WithFile(string file)
    {
        var t = new T
        {
            ConfigFile = file,
            Left = -9000,
            ShowInTaskbar = false,
            ShowActivated = false,
        };
        t.ReadConfig();
        return t;
    }

    void InstallTest(string o)
    {
        string dir = o + @"\inst";
        Func<string, string> latest = x =>
        {
            string y = Path.Combine(dir, x);
            Directory.CreateDirectory(y);
            return y;
        };
        string file = Path.Combine(dir, @"gibtsnicht\einstellungen.txt");
        Func<T, bool> recommended = x =>
            x.CurrentPresets().Name == Presets.RecommendedName
            && x.CurrentPresets().Titel == Presets.RecommendedTitle
            && x.CurrentPresets().NameGenau;
        Func<T, bool> asBefore = x =>
            x.CurrentPresets().Name == Presets.InitialName && x.CurrentPresets().Titel == "" && !x.CurrentPresets().NameGenau;
        Ok("newly installed: recommendation", recommended(WithFile(file)));
        Ok("also after a crash on the first time", recommended(WithFile(file)));
        file = Path.Combine(latest("update-da"), "einstellungen.txt");
        latest(@"update-da\update");
        Ok("new, only the folder for updates is already there", recommended(WithFile(file)));
        file = Path.Combine(latest("alt"), "einstellungen.txt");
        File.WriteAllLines(file, new[] { "ordner=C:\\Scans", "ausderzukunft=1" });
        var old = WithFile(file);
        Ok("old settings: as before", asBefore(old));
        old.WriteConfig(old.Current());
        string content = File.ReadAllText(file);
        Ok(
            "unknown keys stay, no new ones added",
            content.Contains("ausderzukunft=1") && !content.Contains("vorschlag"),
            content
        );
        file = Path.Combine(latest("leer-datei"), "einstellungen.txt");
        File.WriteAllText(file, "");
        Ok("empty settings: as before", asBefore(WithFile(file)));
        file = Path.Combine(latest("geloescht"), "einstellungen.txt");
        File.WriteAllText(Path.Combine(dir, @"geloescht\token.dat"), "x");
        Ok("settings gone, but already used: as before", asBefore(WithFile(file)));
        file = Path.Combine(latest("stand-da"), "einstellungen.txt");
        latest(@"stand-da\stand");
        Ok("settings gone, but documents there: as before", asBefore(WithFile(file)));
        file = Path.Combine(latest("muster"), "einstellungen.txt");
        File.WriteAllLines(file, new[] { "vorschlagname={Art} {Zeitraum}", "vorschlagtitel={Art}" });
        old = WithFile(file);
        var w = old.CurrentPresets();
        Ok("own pattern stays including the year", w.Name == "{Art} {Zeitraum}" && !w.NameGenau && w.Titel == "{Art}");
        // A second window does not write its old values back
        var second = WithFile(file);
        var a = old.PresetsNow();
        a.Name = "{Art} neu";
        a.NameExact = true;
        Ok("pattern changed", old.TakePresets(a, false) == null);
        second.WriteConfig(second.Current());
        w = WithFile(file).CurrentPresets();
        Ok("a second window leaves the new pattern alone", w.Name == "{Art} neu" && w.NameGenau, w.Name);
        file = Path.Combine(latest("ohne-ordner"), "einstellungen.txt");
        File.WriteAllText(file, "dpi=1");
        old = WithFile(file);
        second = WithFile(file);
        old.ChangeFolder(dir);
        a = old.PresetsNow();
        a.Date = Presets.DateEmpty;
        old.TakePresets(a, false);
        second.WriteConfig(second.Current());
        w = WithFile(file).CurrentPresets();
        Ok(
            "even if none of it was in the file before",
            WithFile(file).TargetFolder == dir && w.Datum == Presets.DateEmpty,
            WithFile(file).TargetFolder + w.Datum
        );
        a = old.PresetsNow();
        a.Name = "";
        old.TakePresets(a, false);
        Ok("empty = the built-in one, without the month", AsBuiltIn(WithFile(file)));
    }

    static bool AsBuiltIn(T x)
    {
        return x.CurrentPresets().Name == Presets.InitialName && !x.CurrentPresets().NameGenau;
    }

    static readonly string[] PatternLetters =
    {
        "Stadtwerke Musterstadt\nMusterstadt, 05.02.2025\nGehaltsabrechnung Januar 2025",
        "Erika Muster\nMusterstadt, 01.02.2024\nMietvertrag",
        "Nichts zu erkennen",
    };

    async Task ThreeLetters(string o)
    {
        PaperlessLists(Connections.Active, ContractTypes);
        await Open(o + @"\v.pdf", ImportKind.Finished);
        await WaitFor(() => Docs[0].Pages.All(s => s.Content != null));
        selected.UnionWith(workspace.Pages);
        SplitUp(Selection);
        selected.Clear();
        for (int i = 0; i < 3; i++)
        {
            Docs[i].Pages[0].Content = PatternLetters[i];
            Docs[i].Pages[0].Scanned = "24.12.2025";
        }
        Draw();
    }

    Window Several()
    {
        EditSeveral();
        Preview.UpdateLayout();
        return Preview;
    }

    static TextBox NameField(Window f)
    {
        return Children<TextBox>(f).First(x => x.IsVisible);
    }

    static TextBox TitleFieldIn(Window f)
    {
        return Children<TextBox>(f).Where(x => x.IsVisible).ElementAt(1);
    }

    static BulkRow Line(Window f, int number)
    {
        return (BulkRow)Children<ListView>(f).First().Items[number];
    }

    static Button Space(Window f, string placeholders)
    {
        return Children<Button>(f).FirstOrDefault(x => AutomationProperties.GetName(x) == placeholders);
    }

    static Button WithText(Window f, string text, int number = 0)
    {
        return Children<Button>(f).Where(x => text.Equals(x.Content)).ElementAt(number);
    }

    static void PressButton(Button b)
    {
        b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    }

    // Expanded below the button, last opened
    static string[] MenuTexts(ContextMenu m)
    {
        return m.Items.OfType<MenuItem>().Select(x => ((string)x.Header).Replace("__", "_")).ToArray();
    }

    static string Tip(Button b)
    {
        return b.ToolTip as string ?? "";
    }

    static bool Bottom(Window f, FrameworkElement x)
    {
        return x.TranslatePoint(new Point(0, x.ActualHeight), (UIElement)f.Content).Y
            <= ((FrameworkElement)f.Content).ActualHeight;
    }

    async Task Finale(Func<Task> run)
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        try
        {
            await run();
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

    async Task PatternTest(string o)
    {
        await Finale(async () =>
        {
            PeriodLogic();
            InstallTest(o);
            await ThreeLetters(o);
            await PatternWindow(o);
            await ReadOutAgainTest(o);
            await RecommendedWindow(o);
        });
    }

    async Task PatternWindow(string o)
    {
        string start = Everything();
        var f = Several();
        Ok("the very first time {Name} and {Titel}", NameField(f).Text == "{Name}" && TitleFieldIn(f).Text == "{Titel}");
        Ok(
            "groups",
            Has(f, "Aktuell")
                && Has(f, "Ausgelesen")
                && Has(f, "Nummern")
                && BulkEdit.Placeholders.Except(BulkEdit.OnlyReadOut).All(x => Space(f, "{" + x + "}") != null)
                && BulkEdit.Current.Concat(BulkEdit.OnlyReadOut).All(x => Space(f, "{" + x + " ausgelesen}") != null)
        );
        Ok(
            "tooltips explain the difference and show the value",
            Tip(Space(f, "{Name}")).Contains("gerade als Name")
                && Tip(Space(f, "{Name ausgelesen}")).Contains("aus dem Text")
                && Tip(Space(f, "{Zeitraum Monat ausgelesen}")).EndsWith("Ausgewähltes Dokument: 01")
                && Tip(Space(f, "{Typ ausgelesen}")).EndsWith(": Abrechnung")
                && Tip(Space(f, "{Lage ausgelesen}")).EndsWith("leer"),
            Tip(Space(f, "{Zeitraum Monat ausgelesen}")) + Tip(Space(f, "{Typ ausgelesen}"))
        );
        var pages = new BulkEdit { Name = "{Von}-{Bis} von {Seiten}" };
        var together = new Doc { Pages = Docs.SelectMany(d => d.Pages).ToList() };
        Ok(
            "from and to: pages in the original PDF",
            pages.For(Docs[1], 2, 3).Name == "2-2 von 1" && pages.For(together, 1, 1).Name == "1-3 von 3",
            pages.For(Docs[1], 2, 3).Name + "|" + pages.For(together, 1, 1).Name
        );
        together.Pages.Add(
            new Page
            {
                Source = "2. PDF",
                Number = 0,
                Text = "Seite 1",
            }
        );
        Ok("pages from several PDFs: empty", together.FromTo().All(x => x == ""), string.Join("-", together.FromTo()));
        PressButton(Space(f, "{Nr}"));
        Ok("the button inserts at the caret", NameField(f).Text == "{Name}{Nr}", NameField(f).Text);
        NameField(f).Text = "{Datum} nie benutzt";
        Click(f, "Abbrechen");
        f = Several();
        Ok("canceling remembers nothing", NameField(f).Text == "{Name}" && Everything() == start);
        await Task.Delay(100);
        Photo(f, o + @"\p1.png");

        // Doubling
        NameField(f).Text = "{Name} {Nr}";
        TitleFieldIn(f).Text = "{Titel} T";
        Ok("nothing twice: no warning", !Has(f, "Schon mit diesem Muster"));
        Click(f, "3 Dokumente ändern");
        Ok("changed and closed", !f.IsVisible && Docs[1].Name.EndsWith("Mietvertrag 2"), Docs[1].Name);
        string once = Everything();
        f = Several();
        Ok("last used pattern is there", NameField(f).Text == "{Name} {Nr}" && TitleFieldIn(f).Text == "{Titel} T");
        Ok("warning before doubling", Has(f, "Schon mit diesem Muster geändert: 3 von 3"));
        Photo(f, o + @"\p2.png");
        NameField(f).Text = "{Name ausgelesen} {Nr}";
        TitleFieldIn(f).Text = "{Titel}";
        Ok(
            "read from the text: no warning, nothing twice",
            !Has(f, "Schon mit") && Line(f, 1).New.EndsWith("Mietvertrag 2"),
            Line(f, 1).New
        );
        Ok(
            "nothing readable: stays empty, the preview says so",
            Line(f, 2).New == "3" && Has(f, "leer: {Name ausgelesen}"),
            Line(f, 2).New
        );
        Click(f, "3 Dokumente ändern");
        f = Several();
        Click(f, "3 Dokumente ändern");
        Ok("applied three times, still only one number", Docs[1].Name.EndsWith("Mietvertrag 2"), Docs[1].Name);

        // List of recent ones, also after a restart
        var fresh = ConnRestart(o, false);
        Ok(
            "restart: last used ones, newest first",
            string.Join("|", fresh.RememberedValues.List(Remembered.Names)) == "{Name ausgelesen} {Nr}|{Name} {Nr}"
                && string.Join("|", fresh.RememberedValues.List(Remembered.Title)) == "{Titel}|{Titel} T",
            string.Join("|", fresh.RememberedValues.List(Remembered.Names))
        );
        f = Several();
        var last = WithText(f, "Letzte ▾");
        PressButton(last);
        var menu = lastMenu;
        Ok(
            "recent ▾",
            menu != null && MenuTexts(menu).SequenceEqual(new[] { "{Name ausgelesen} {Nr}", "{Name} {Nr}", "{Name}" })
        );
        if (menu != null)
        {
            menu.Items.OfType<MenuItem>().ElementAt(1).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            menu.IsOpen = false;
            Ok("chosen from the list", NameField(f).Text == "{Name} {Nr}", NameField(f).Text);
        }

        // Default
        PressButton(WithText(f, "Standard"));
        Ok("default = pattern from the settings", NameField(f).Text == Presets.InitialName, NameField(f).Text);
        Ok(
            "default gives the same as the suggestion",
            Line(f, 0).New == "2025-02-05 Stadtwerke Musterstadt Gehaltsabrechnung",
            Line(f, 0).New
        );
        Ok("already the default: button gray", !WithText(f, "Als Standard speichern").IsEnabled);
        PressButton(WithText(f, "Standard", 1));
        Ok("title default", TitleFieldIn(f).Text == "{Titel ausgelesen}", TitleFieldIn(f).Text);
        NameField(f).Text = "{Art ausgelesen} {Nr}";
        Ok(
            "the running number cannot be a default, the tooltip says why",
            !WithText(f, "Als Standard speichern").IsEnabled && Tip(WithText(f, "Als Standard speichern")) != ""
        );
        NameField(f).Text = "{Art ausgelesen} {Zeitraum}";
        Ok("with month", Line(f, 0).New == "Gehaltsabrechnung 2025-01", Line(f, 0).New);
        PressButton(WithText(f, "Als Standard speichern"));
        Ok(
            "saved as default",
            namePattern == "{Art} {Zeitraum}"
                && nameExact
                && File.ReadAllText(ConfigFile).Contains("vorschlagname={Art} {Zeitraum}")
                && Has(f, "Als Standard gespeichert"),
            namePattern
        );
        Ok("default applies after a restart", ConnRestart(o, false).CurrentPresets().NameGenau);
        Click(f, "Abbrechen");
        Ok("nothing is remembered meanwhile", RememberedValues.List(Remembered.Names)[0] == "{Name ausgelesen} {Nr}");
        var a = PresetsNow();
        a.Name = "";
        TakePresets(a, false);

        // Low and narrow
        f = Several();
        foreach (var size in new[] { new Size(900, 780), new Size(900, 560), new Size(760, 460) })
        {
            f.Width = size.Width;
            f.Height = size.Height;
            await Task.Delay(100);
            f.UpdateLayout();
            var list = Children<ListView>(f).First();
            var ok = WithText(f, "3 Dokumente ändern");
            Ok(
                "window " + size + ": preview and buttons visible",
                list.ActualHeight >= 120
                    && Bottom(f, ok)
                    && Bottom(f, list)
                    && ok.TranslatePoint(new Point(), list).Y > list.ActualHeight,
                list.ActualHeight
            );
            Photo(
                f,
                o
                    + @"\p"
                    + (
                        size.Height == 780 ? 3
                        : size.Height == 560 ? 4
                        : 5
                    )
                    + ".png"
            );
        }
        // Nothing jumps when something is added at the bottom
        f.Width = 900;
        f.Height = 780;
        f.UpdateLayout();
        var table = Children<ListView>(f).First();
        double before = table.ActualHeight;
        NameField(f).Text = "{Foo}";
        f.UpdateLayout();
        Ok(
            "error at the bottom, nothing jumps",
            Has(f, "{Foo}") && table.ActualHeight == before && !WithText(f, "3 Dokumente ändern").IsEnabled
        );
        f.Close();
        while (workspace.Elapsed.Count > 0 && Everything() != start)
            Undo();
        Ok("everything undone", Everything() == start && once != start);
    }

    async Task ReadOutAgainTest(string o)
    {
        Docs[0].Name = "Von Hand";
        Docs[0].Tags = new List<string> { "Haushalt" };
        Docs[1].Correspondent = "Falsch";
        Draw();
        string byHand = Everything();
        var f = Several();
        NameField(f).Text = "{Name}";
        TitleFieldIn(f).Text = "{Titel}";
        Ok("nothing to change", !WithText(f, "3 Dokumente ändern").IsEnabled);
        double width = WithText(f, "Neu auslesen").ActualWidth;
        Click(f, "Neu auslesen");
        f.UpdateLayout();
        var anyway = WithText(f, "Doch nicht neu auslesen");
        Ok("the button does not get wider", anyway.ActualWidth == width);
        anyway.Width = double.NaN;
        f.UpdateLayout();
        Ok("and cuts nothing off", anyway.ActualWidth <= width, anyway.ActualWidth + " statt " + width);
        anyway.Width = width;
        Ok(
            "read again: the preview shows it, nothing is changed yet",
            Line(f, 0).SoFar == "Von Hand"
                && Line(f, 0).New == "2025-02-05 Stadtwerke Musterstadt Gehaltsabrechnung"
                && Line(f, 1).Fields.Contains("Erika Muster")
                && Everything() == byHand,
            Line(f, 0).New + Line(f, 1).Fields
        );
        await Task.Delay(100);
        Photo(f, o + @"\p6.png");
        Click(f, "Doch nicht neu auslesen");
        Ok("never mind", Line(f, 0).New == "Von Hand");
        Click(f, "Neu auslesen");
        Click(f, "3 Dokumente ändern");
        Ok(
            "read again, including what was changed by hand",
            Docs[0].Name == "2025-02-05 Stadtwerke Musterstadt Gehaltsabrechnung"
                && Docs[1].Correspondent == "Erika Muster"
                && !Docs[0].Tags.Contains("Haushalt"),
            Everything()
        );
        Undo();
        Ok("one undo brings it back", Everything() == byHand, Everything());
        Draw();
        Ok("and it stays that way", Everything() == byHand, Everything());
    }

    async Task RecommendedWindow(string o)
    {
        var f = OpenSettings(SectionSuggestions);
        f.UpdateLayout();
        var button = WithText(f, "Für Paperless empfohlen");
        Ok(
            "presets: groups without „Aktuell“",
            Has(f, "Ausgelesen")
                && Has(f, "Nummern")
                && !Has(f, "Aktuell")
                && Space(f, "{Zähler}") != null
                && Space(f, "{Nr}") == null
                && Space(f, "{Von}") != null
        );
        Ok("tooltip with value", Tip(Space(f, "{Zeitraum Monat}")).EndsWith("01"), Tip(Space(f, "{Zeitraum Monat}")));
        Ok("recommendation can be chosen", button.IsEnabled);
        PressButton(button);
        Ok(
            "one click sets the recommendation",
            NameField(f).Text == Presets.RecommendedName
                && TitleFieldIn(f).Text == Presets.RecommendedTitle
                && !button.IsEnabled
                && Has(f, "Gehaltsabrechnung 2025-01")
        );
        await Task.Delay(100);
        Photo(f, o + @"\p7.png");
        ApplySettings(f, false);
        var w = ConnRestart(o, false).CurrentPresets();
        Ok(
            "recommendation saved",
            w.Name == Presets.RecommendedName && w.Titel == Presets.RecommendedTitle && w.NameGenau && w.TitelGenau
        );
        f = Several();
        PressButton(WithText(f, "Standard"));
        PressButton(WithText(f, "Standard", 1));
        Ok("also in bulk edit through „Standard“", Line(f, 0).Title == "Gehaltsabrechnung 2025-01", Line(f, 0).Title);
        f.Close();

        // Without Paperless
        string url = Service.Url;
        Service.Url = "";
        Service.Lists = null;
        f = OpenSettings(SectionSuggestions);
        Ok("without Paperless: only the name", Children<Button>(f).Any(x => "Empfohlen".Equals(x.Content)) && !Has(f, "Titel"));
        f.Close();
        f = Several();
        Ok("bulk edit without Paperless", !Has(f, "Titel") && Space(f, "{Titel}") == null && Space(f, "{Zähler}") != null);
        Photo(f, o + @"\p8.png");
        f.Close();
        Service.Url = url;
    }

    // ---------- Counter ----------

    async Task CounterTest(string o)
    {
        await Finale(async () =>
        {
            RememberedLogic(o);
            await ThreeLetters(o);
            await CounterWindow(o);
        });
    }

    static bool Throws(Action run)
    {
        try
        {
            run();
            return false;
        }
        catch (Exception)
        {
            return true;
        }
    }

    void RememberedLogic(string o)
    {
        string file = o + @"\zaehl\gemerkt.json";
        var a = new Remembered(file);
        var b = new Remembered(file);
        Ok("starts at 0001", a.State().ToString() == "0001");
        var x = a.Take(3);
        var y = b.Take(2);
        Ok("two windows: never the same", x.Von == 1 && x.Bis == 3 && y.Von == 4 && y.Bis == 5);
        Ok("not the last ones: no giving back", !a.GiveBack(x.Id) && a.State().Next == 6);
        Ok("the last ones: back", b.GiveBack(y.Id) && a.State().Next == 4 && !b.GiveBack(y.Id));
        Ok("taken again", b.TakeAgain(y.Id) && a.State().Next == 6);
        b.GiveBack(y.Id);
        a.Take(1);
        Ok("given out in the meantime: not taken again", !b.TakeAgain(y.Id) && a.State().Next == 5);
        Ok("never given back: still yours", a.TakeAgain(x.Id) && a.State().Next == 5);
        Ok(
            "by hand, but another one was faster",
            a.Take(1, Remembered.Counter.FromText("100"), 4) == null && a.State().Next == 5
        );
        var z = a.Take(1, Remembered.Counter.FromText("00100"), 5);
        Ok("by hand with five digits", z.Von == 100 && b.State().ToString() == "00101", b.State());
        Ok("no old giving back after changing it", !a.GiveBack(x.Id));
        Ok("not numbers", new[] { "", "-1", "1a", "1234567890", "１" }.All(t => Remembered.Counter.FromText(t) == null));
        Ok("at the end", Throws(() => a.Take(5, Remembered.Counter.FromText("999999997"), 101)) && a.State().Next == 101);

        // Many at once
        var all = new System.Collections.Concurrent.ConcurrentBag<int>();
        Task.WaitAll(
            Enumerable
                .Range(0, 8)
                .Select(i =>
                    Task.Run(() =>
                    {
                        var g = new Remembered(file);
                        for (int n = 0; n < 10; n++)
                        {
                            var v = g.Take(2);
                            all.Add(v.Von);
                            all.Add(v.Bis);
                        }
                    })
                )
                .ToArray()
        );
        Ok("eight at once: 160 different ones", all.Distinct().Count() == 160 && a.State().Next == 261, a.State());

        // Somebody else needs longer than usual, for example because the disk is busy
        var slow = new FileStream(file + ".sperre", FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var release = Task.Run(() =>
        {
            System.Threading.Thread.Sleep(3500);
            slow.Dispose();
        });
        Ok("busy for 3.5 s: waits instead of an error", a.Take(1).Von == 261);
        release.Wait();

        // Unknown and corrupt content
        File.WriteAllText(file, "{\"Zaehler\":7,\"Neues\":{\"A\":[1]}}");
        a.ToFront(Remembered.Names, "{Name}");
        Ok("unknown values stay", File.ReadAllText(file).Contains("\"Neues\":{\"A\":[1]}") && a.State().Next == 7);
        for (int i = 0; i < 12; i++)
            a.ToFront(Remembered.Names, "M" + i);
        Ok("only the last eight", a.List(Remembered.Names).Length == 8 && a.List(Remembered.Names)[0] == "M11");
        File.WriteAllText(file, "{\"Zaehler\":7,\"Na");
        Ok(
            "corrupt: does not silently start at 1",
            Throws(() => a.State()) && Throws(() => a.Take(1)) && a.List(Remembered.Names).Length == 0
        );
        Ok(
            "corrupt: continues with an entered number",
            a.Take(1, Remembered.Counter.FromText("0050")).Von == 50 && a.State().Next == 51
        );
        using (new FileStream(file + ".sperre", FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Ok("locked permanently: error instead of a duplicate number", Throws(() => a.Take(1)));
        Ok("continues afterwards", a.Take(1).Von == 51);

        // A long name does not cut off the number
        var d = new Doc { Name = new string('x', 200) };
        var what = new BulkEdit
        {
            Name = "{Name} {Zähler}",
            Counter = 41,
            Digits = 4,
        };
        string n1 = what.For(d, 2, 2).Name;
        Ok("long name: the number stays", n1.Length <= 120 && n1.EndsWith("x 0042"), n1);
    }

    async Task CounterWindow(string o)
    {
        string start = Everything();
        var f = Several();
        NameField(f).Text = "Beleg {Zähler}";
        Ok("the preview counts", Line(f, 0).New == "Beleg 0001" && Line(f, 2).New == "Beleg 0003");
        var figure = Children<TextBox>(f).First(x => x.Text == "0001");
        figure.Text = "";
        Ok("empty: reported", !WithText(f, "3 Dokumente ändern").IsEnabled && Has(f, "Nächster Zähler"));
        figure.Text = "010";
        Ok("digits adjustable", Line(f, 0).New == "Beleg 010", Line(f, 0).New);
        Photo(f, o + @"\p9.png");
        Click(f, "Abbrechen");
        Ok("preview and canceling use up nothing", RememberedValues.State().ToString() == "0001");
        f = Several();
        NameField(f).Text = "Beleg {Zähler}";
        Click(f, "3 Dokumente ändern");
        Ok("given out", Docs[2].Name == "Beleg 0003" && RememberedValues.State().Next == 4, Everything());
        Undo();
        Ok("undo gives them back", Everything() == start && RememberedValues.State().Next == 1);
        Redo();
        Ok("redo takes them again", Docs[2].Name == "Beleg 0003" && RememberedValues.State().Next == 4);

        // Another window
        var second = ConnRestart(o, false);
        second.RememberedValues.Take(2);
        Undo();
        Ok(
            "another window has given some out since: gap instead of duplicates",
            RememberedValues.State().Next == 6,
            RememberedValues.State()
        );
        Redo();
        Ok("own numbers are still free", Docs[0].Name == "Beleg 0001" && RememberedValues.State().Next == 6);
        f = Several();
        NameField(f).Text = "Neu {Zähler}";
        second.RememberedValues.Take(1); // while the window is open
        Click(f, "3 Dokumente ändern");
        Ok(
            "given out in the meantime: the next free ones",
            Docs[0].Name == "Neu 0007" && RememberedValues.State().Next == 10,
            Docs[0].Name
        );
        f = Several();
        NameField(f).Text = "Hand {Zähler}";
        Children<TextBox>(f).First(x => x.Text == "0010").Text = "0050";
        second.RememberedValues.Take(1);
        string before = Everything();
        Click(f, "3 Dokumente ändern");
        Ok(
            "by hand and given out in the meantime: nothing changed, reported",
            f.IsVisible && Everything() == before && Last.Contains("Zähler"),
            Last
        );
        f.Close();
        // Given back, then taken by others
        Undo();
        Ok("gap", RememberedValues.State().Next == 11);
        UsesCounter("Z {Zähler}");
        Ok("11 to 13", Docs[2].Name == "Z 0013", Docs[2].Name);
        Undo();
        second.RememberedValues.Take(1);
        before = Everything();
        Redo();
        Ok("redo refuses if they are given out", Everything() == before && Last.Contains("inzwischen vergeben"), Last);

        // Crash: state backed up, a new window takes it back
        UsesCounter("A {Zähler}");
        int target = RememberedValues.State().Next;
        var fresh = ConnRestart(o, true);
        PaperlessLists(fresh.Connections.Active, ContractTypes);
        (
            (StateStore)typeof(Editor).GetField("stateStore", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(fresh)
        ).Folder = Directory.CreateDirectory(o + @"\zaehlstand").FullName; // otherwise it cannot be backed up, and then a gap remains
        fresh.Undo();
        Ok("restart: undo gives the numbers back", RememberedValues.State().Next == target - 3, RememberedValues.State());
        fresh.Redo();
        Ok("and redo takes them again", RememberedValues.State().Next == target && fresh.Docs[0].Name.StartsWith("A "));

        // Saved: is outside now
        TargetFolder = o + @"\target-counter";
        Directory.CreateDirectory(TargetFolder);
        await Save(new[] { Docs[0] });
        Ok("saved", Directory.GetFiles(TargetFolder, "A *.pdf").Length == 1);
        while (workspace.Elapsed.Count > 0 && Docs.Any(d => d.Name.StartsWith("A ")))
            Undo();
        Ok("after saving, undo releases nothing more", RememberedValues.State().Next == target, RememberedValues.State());
        await CounterInSuggestions(o);
    }

    // {Zähler} in the settings: it stays in the name until saving or sending
    async Task CounterInSuggestions(string o)
    {
        Func<int> now = () => RememberedValues.State().Next;
        Func<Window, TextBox> field = x => Children<TextBox>(x).First(y => y.Text == RememberedValues.State().ToString());
        int start = now();
        var f = OpenSettings(SectionSuggestions);
        f.UpdateLayout();
        NameField(f).Text = "Beleg {Zähler}";
        TitleFieldIn(f).Text = "Nr. {Zähler}";
        var figure = field(f);
        figure.Text = "x";
        Ok("settings, not a number: reported", Has(f, "Nächster Zähler“ eine Nummer"));
        figure.Text = "0500";
        Ok("settings: the preview shows the next number", Has(f, "Beleg 0500") && Has(f, "Nr. 0500"));
        await Task.Delay(100);
        Photo(f, o + @"\pz.png");
        Click(f, "Abbrechen");
        Ok("settings canceled: counter unchanged", now() == start, now());

        f = OpenSettings(SectionSuggestions);
        field(f).Text = "0500";
        RememberedValues.Take(1); // another window
        Click(f, "Übernehmen");
        await Calm();
        Ok("settings: moved on in the meantime, reported", f.IsVisible && now() == start + 1 && Last.Contains("Zähler"), Last);
        NameField(f).Text = "Beleg {Zähler}";
        TitleFieldIn(f).Text = "Nr. {Zähler}";
        Children<CheckBox>(f).Last().IsChecked = true;
        Click(f, "Übernehmen");
        for (int i = 0; i < 100 && f.IsVisible; i++)
            await Task.Delay(20);
        Ok("settings: applied", !f.IsVisible && RememberedValues.State().ToString() == "0500", RememberedValues.State());

        foreach (var d in Docs)
            d.Forget();
        Draw();
        Ok("suggestion: only the placeholder", Docs.All(d => d.Name == "Beleg {Zähler}") && now() == 500, Everything());
        Photo(this, o + @"\pn.png");
        int count = Docs.Count;
        PressButton(Buttons(view).First(x => "Mit Dokument 1 verbinden".Equals(x.Content)));
        Ok("joined", Docs.Count == count - 1 && Docs[0].Name == "Beleg {Zähler}", Docs[0].Name);
        Undo();
        Ok("joining and undo use up nothing", Docs.Count == count && now() == 500, now());

        var first = Docs[0];
        await Save(new[] { first });
        Ok(
            "saved with the number",
            File.Exists(TargetFolder + @"\Beleg 0500.pdf") && now() == 501,
            string.Join("|", Directory.GetFiles(TargetFolder))
        );
        int before = Outbox.All().Length;
        first = Docs[0];
        string folder = TargetFolder;
        Outbox.Pause();
        await Send(new[] { first });
        var item = Outbox.All().Last();
        Ok(
            "sent: name and title with the same number",
            Outbox.All().Length == before + 1 && item.Titel == "Nr. 0501" && item.Datei == "Beleg 0501.pdf" && now() == 502,
            item.Titel + " " + item.Datei + " " + now()
        );

        // Something goes wrong: the document keeps its number
        first = Docs[0];
        first.Name = "Hand {Counter}";
        using (
            new FileStream(
                Remembered.FileFor(ConfigFile) + ".sperre",
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None
            )
        )
            await Save(new[] { first });
        Ok("counter locked: nothing saved", Docs.Contains(first) && first.Name == "Hand {Counter}" && now() == 502, first.Name);
        await Save(new[] { first });
        Ok("typed by hand, in English, too", File.Exists(folder + @"\Hand 0502.pdf") && now() == 503, now());
    }

    void UsesCounter(string pattern)
    {
        var f = Several();
        NameField(f).Text = pattern;
        Click(f, "3 Dokumente ändern");
    }

    // ---------- Save folder ----------

    async Task FolderTest(string o)
    {
        await Finale(async () =>
        {
            string z1 = o + @"\target_1";
            string z2 = o + @"\target_2";
            string z3 = o + @"\target_3";
            foreach (var z in new[] { z1, z2, z3 })
                Directory.CreateDirectory(z);
            var one = Current();
            one.Folder = z1;
            one.SavingIsMain = true;
            one.Open = false;
            Ok("folder from the settings", Apply(one) == null);
            await ThreeLetters(o);
            UpdateLayout();
            Ok(
                "arrow beside save",
                folderButton.IsVisible
                    && Math.Abs(folderButton.TranslatePoint(new Point(), saveButton).X - saveButton.ActualWidth) < 6
            );
            Ok("the tooltip shows the full path", Tip(saveButton).Contains(z1), Tip(saveButton));
            Photo(this, o + @"\q1.png");
            FolderAnswer.Enqueue(z2);
            var m = FolderMenuItems();
            Ok(
                "menu: current one with a check mark, „Anderer Ordner …“ at the bottom",
                MenuTexts(m)[0] == z1
                    && m.Items.OfType<MenuItem>().First().IsChecked
                    && MenuTexts(m).Last() == "Anderer Ordner …",
                string.Join("|", MenuTexts(m))
            );
            Choose(m, "Anderer Ordner …");
            Ok("applies at once", TargetFolder == z2 && Tip(saveButton).Contains(z2));
            Ok("and is saved, the same as in the settings", WithFile(ConfigFile).TargetFolder == z2 && Current().Folder == z2);
            m = FolderMenuItems();
            Ok("the recent folders", MenuTexts(m).Take(2).SequenceEqual(new[] { z2, z1 }), string.Join("|", MenuTexts(m)));
            Choose(m, z1);
            Ok("back with one click", TargetFolder == z1);
            Choose(FolderMenuItems(), "Anderer Ordner …");
            Ok("choice canceled: stays", TargetFolder == z1);
            Last = "";
            await Save(new[] { Docs[0] });
            Ok(
                "single one into the same folder, without asking",
                Directory.GetFiles(z1, "*.pdf").Length == 1 && Last == "",
                Last
            );

            // Folder is missing
            Directory.Delete(z1, true);
            int docs = Docs.Count;
            string everything = Everything();
            await Save();
            Ok(
                "folder missing: asked at once, canceled: nothing lost",
                Last.Contains("Zielordner nicht gefunden: " + z1) && Docs.Count == docs && Everything() == everything && Unsaved,
                Last
            );
            Ok("and not created secretly", !Directory.Exists(z1) && TargetFolder == z1);
            FolderAnswer.Enqueue(o + @"\gibt-es-auch-nicht");
            FolderAnswer.Enqueue(z3);
            await Save();
            Ok(
                "another one chosen: saved there",
                Directory.GetFiles(z3, "*.pdf").Length == docs && TargetFolder == z3 && WithFile(ConfigFile).TargetFolder == z3,
                Directory.GetFiles(z3).Length
            );

            // A second window does not write the old one back
            var second = ConnRestart(o, false);
            ChangeFolder(z2);
            second.WriteConfig(second.Current());
            Ok(
                "a second window leaves the new folder alone",
                WithFile(ConfigFile).TargetFolder == z2,
                WithFile(ConfigFile).TargetFolder
            );
            one = Current();
            one.SavingIsMain = false;
            Apply(one);
            Ok(
                "sending first: save with its arrow after it",
                ((Panel)saveGroup.Parent).Children.IndexOf(saveGroup) > ((Panel)saveGroup.Parent).Children.IndexOf(sendButton)
            );
        });
    }

    ContextMenu FolderMenuItems()
    {
        PressButton(folderButton);
        var m = lastMenu;
        m.IsOpen = false;
        return m;
    }

    static void Choose(ContextMenu m, string text)
    {
        m.Items.OfType<MenuItem>()
            .First(x => ((string)x.Header).Replace("__", "_") == text)
            .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
    }
}
