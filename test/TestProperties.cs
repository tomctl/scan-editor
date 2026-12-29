// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Properties of saved PDFs: what is written, that everything else in the file stays the same, and the settings for it
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

partial class T
{
    static string Latin(string pdf)
    {
        return Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(pdf));
    }

    // Reads the way a PDF program does: from the end to the latest table, from there to the properties. null = broken
    static Dictionary<string, string> PropertiesIn(string pdf)
    {
        string t = Latin(pdf);
        var end = Regex.Match(t, @"/Prev (\d+)>>\nstartxref\n(\d+)\n%%EOF\n$");
        if (!end.Success)
            return null;
        var table = new Regex(@"\Gxref\n3 1\n(\d{10}) 00000 n \ntrailer\n").Match(t, int.Parse(end.Groups[2].Value));
        if (!table.Success || string.CompareOrdinal(t, int.Parse(end.Groups[1].Value), "xref\n0 ", 0, 7) != 0)
            return null;
        var info = new Regex(@"\G3 0 obj\n<<(.*)>>\nendobj\n").Match(t, int.Parse(table.Groups[1].Value));
        return Regex
            .Matches(info.Groups[1].Value, @"/(\w+)(?:\(([^)]*)\)|<FEFF([0-9A-F]*)>)")
            .Cast<Match>()
            .ToDictionary(
                m => m.Groups[1].Value,
                m =>
                    m.Groups[2].Success
                        ? m.Groups[2].Value
                        : Encoding.BigEndianUnicode.GetString(
                            Enumerable
                                .Range(0, m.Groups[3].Length / 2)
                                .Select(i => Convert.ToByte(m.Groups[3].Value.Substring(i * 2, 2), 16))
                                .ToArray()
                        )
            );
    }

    static string Shown(Dictionary<string, string> p)
    {
        return p == null
            ? "none"
            : string.Join("|", p.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + "=" + x.Value));
    }

    async Task PropertiesTest(string o)
    {
        await Finale(async () =>
        {
            PropertiesConfig();
            string z = o + @"\target_properties";
            Directory.CreateDirectory(z);
            var a = Current();
            a.Folder = z;
            a.Open = false;
            a.SavingIsMain = true;
            Ok("off at the start", !a.Properties.On && Apply(a) == null);
            await ThreeLetters(o);
            Func<Task<string>> save = async () =>
            {
                foreach (var x in Directory.GetFiles(z))
                    File.Delete(x);
                await Save(new[] { Docs[0] });
                Undo();
                return Directory.GetFiles(z, "*.pdf").Single();
            };
            var d = Docs[0];
            d.Name = "Vertrag";
            d.Title = "Prüfung (1) \\ 日本 €";
            d.Date = "16.12.2024";
            d.Correspondent = "Müller & Söhne";
            d.Type = "Vertrag";
            d.Tags = new List<string> { "Wohnung", "Büro" };
            Draw(); // otherwise the fields on screen write their old content back
            string pdf = await save();
            string plain = Latin(pdf);
            string expected = o + @"\plain.pdf";
            Pdf.Write(
                Docs[0].Visible.Select(x => Tuple.Create(x.Jpg, x.Dpi)).ToList(),
                expected,
                Docs[0].Visible.Select(x => PageText.Of(x.Jpg)).ToArray()
            );
            Ok("off: the file as always", plain == Latin(expected) && PropertiesIn(pdf) == null);

            Properties.On = true;
            pdf = await save();
            Ok(
                "switched on: nothing is filled in by itself",
                Shown(PropertiesIn(pdf)) == "Producer=Scan-Editor",
                Shown(PropertiesIn(pdf))
            );
            Properties = Filled();
            Properties.Keywords = "{Tags}";
            pdf = await save();
            string all = Shown(PropertiesIn(pdf));
            Ok(
                "on: all fields, with every character",
                all
                    == "Author=Müller & Söhne|CreationDate=D:20241216000000|Keywords=Wohnung, Büro|Producer=Scan-Editor|"
                        + "Subject=Vertrag|Title=Prüfung (1) \\ 日本 €",
                all
            );
            Ok(
                "the pages stay exactly the same, the rest is only appended",
                Latin(pdf).StartsWith(plain, StringComparison.Ordinal)
            );
            using (var file = new PdfReader(pdf))
                Ok("Windows opens it", file.Count == 1, file.Count);

            Properties.Title = "{Jahr} {Titel} {Lage}";
            Properties.Author = "";
            Properties.Subject = "{Typ} - {Zeitraum}";
            Properties.Date = PdfProperties.DateScan;
            Docs[0].Title = "Miete";
            Docs[0].Tags = new List<string>();
            all = Shown(PropertiesIn(await save()));
            Ok(
                "patterns, empty ones are left out",
                all.StartsWith("CreationDate=D:20251224000000|Producer=Scan-Editor|Subject=Vertrag")
                    && all.EndsWith("|Title=2024 Miete"),
                all
            );
            Properties.Program = "";
            Ok("program empty: left out", !PropertiesIn(await save()).ContainsKey("Producer"));
            Properties.Program = "Archiv {Jahr} ä";
            pdf = await save();
            Ok("program changed", PropertiesIn(pdf)["Producer"] == "Archiv 2024 ä", Shown(PropertiesIn(pdf)));
            using (var file = new PdfReader(pdf))
                Ok("  Windows opens it", file.Count == 1, file.Count);
            Properties = Filled();
            RememberedValues.Take(1);
            Docs[0].Title = "Akte {Zähler}";
            pdf = await save();
            Ok(
                "a counter in the title becomes a number, even if the name has none",
                Regex.IsMatch(PropertiesIn(pdf)["Title"], @"^Akte \d+$"),
                PropertiesIn(pdf)["Title"]
            );

            // Without Paperless there are no fields for it, but the rules know something
            var without = new Doc();
            without.Pages.Add(new Page { Content = "Stadtwerke Musterstadt\n16.12.2024\nJahresabrechnung 2023" });
            without.Presets = new Presets
            {
                Vorgaben = new Defaults
                {
                    Eigene = new[]
                    {
                        new Rule
                        {
                            Wort = "Jahresabrechnung",
                            Art = "Jahresabrechnung",
                            Korrespondent = "Stadtwerke",
                            Typ = "Abrechnung",
                            Tags = new[] { "Strom" },
                        },
                    },
                },
            };
            without.RenewSuggestion(new string[0], new string[0], new string[0], true);
            var filled = Filled();
            filled.Keywords = "{Tags}";
            var p = filled.For(without, "x", true);
            Ok(
                "without Paperless from the rules",
                p["Author"] == "Stadtwerke"
                    && p["Subject"] == "Abrechnung"
                    && p["Keywords"] == "Strom"
                    && p["CreationDate"] == "2024-12-16",
                Shown(p)
            );
            Ok("no name: the name of the file", Filled().For(new Doc(), "Scan 1", true)["Title"] == "Scan 1");

            // A copy when sending: the PDF for Paperless must stay the same, or duplicates are not recognized
            string waiting = o + @"\waiting.pdf";
            File.Copy(expected, waiting, true);
            string name = Pdf.PutDown(waiting, z, "Kopie", new Dictionary<string, string> { { "Title", "ä" } });
            Ok(
                "copy with properties, the original without",
                Latin(waiting) == plain
                    && PropertiesIn(Path.Combine(z, name))["Title"] == "ä"
                    && PropertiesIn(Path.Combine(z, name))["Producer"] == "Scan-Editor"
            );
            File.WriteAllText(waiting, "half");
            Ok(
                "a broken PDF leaves nothing behind",
                Throws(() => Pdf.PutDown(waiting, z, "Halb", new Dictionary<string, string>())) && !File.Exists(z + @"\Halb.pdf")
            );
            PropertiesWindow(o);
        });
    }

    static PdfProperties Filled()
    {
        return new PdfProperties
        {
            On = true,
            Title = "{Titel}",
            Author = "{Korrespondent}",
            Subject = "{Typ}",
            Date = PdfProperties.DateText,
        };
    }

    static void PropertiesConfig()
    {
        // Switched on with an older version, where unchanged fields are not in the file
        var old = PdfProperties.Read(new Dictionary<string, string> { { "pdfeigenschaften", "1" }, { "pdfautor", "" } });
        Ok(
            "already on before 1.3.2: stays as it was",
            old.Title == "{Titel}"
                && old.Author == ""
                && old.Subject == "{Typ}"
                && old.Date == PdfProperties.DateText
                && old.Program == "Scan-Editor"
        );
        var config = new Dictionary<string, string> { { "ordner", "x" } };
        new PdfProperties().Write(config);
        Ok("nothing in the settings file as long as nothing is changed", config.Count == 1);
        new PdfProperties
        {
            On = true,
            Author = "",
            Title = " {Name} ",
            Date = PdfProperties.DateScan,
            Program = "",
        }.Write(config);
        var p = PdfProperties.Read(config);
        Ok(
            "written and read, an empty field stays empty",
            p.On
                && p.Author == ""
                && p.Title == "{Name}"
                && p.Subject == ""
                && p.Date == PdfProperties.DateScan
                && p.Program == ""
                && config.Count == 8,
            string.Join("|", config)
        );
        config["pdfdatum"] = "neuer";
        Ok("unknown value from a newer version", PdfProperties.Read(config).Date == PdfProperties.DateEmpty);
        p.Title = "{Nr}";
        Ok("unknown placeholder", p.Error() != null && p.Error().Contains("{Nr}"));
        p.Title = "{Titel";
        Ok("stray bracket", p.Error() != null);
        p.On = false;
        Ok("does not matter while it is off", p.Error() == null);
    }

    void PropertiesWindow(string o)
    {
        Properties = new PdfProperties();
        Docs[0].Title = "Mietvertrag";
        Docs[0].Tags = new List<string> { "Wohnung" };
        var f = OpenSettings(SectionSaving);
        Func<string, TextBox> field = n => Children<TextBox>(f).First(x => AutomationProperties.GetName(x) == n);
        var on = Children<CheckBox>(f).First(x => ((string)x.Content).StartsWith("Titel, Datum"));
        Ok("off: only the check box", Children<TextBox>(f).All(x => AutomationProperties.GetName(x) != "Verfasser"));
        Ok("off: the preview shows what is in every PDF", Has(f, "Scan-Editor") && Has(f, "leer") && !Has(f, "Mietvertrag"));
        Photo(f, o + @"\z-properties-off.png");
        on.IsChecked = true;
        f.UpdateLayout();
        Ok(
            "on: the fields are empty, only the program is there",
            new[] { "Titel", "Verfasser", "Thema", "Stichwörter" }.All(x => field(x).Text == "")
                && field("Programm").Text == "Scan-Editor"
                && !Has(f, "Mietvertrag")
        );
        Photo(f, o + @"\z-properties-empty.png");
        field("Titel").Text = "{Titel}";
        field("Verfasser").Text = "{Korrespondent}";
        field("Programm").Text = "Mein Archiv";
        f.UpdateLayout();
        Ok(
            "filled in: preview of the open document",
            field("Verfasser").IsVisible && Has(f, "Mietvertrag") && Has(f, "Müller & Söhne") && Has(f, "Mein Archiv")
        );
        Photo(f, o + @"\z-properties.png");
        field("Verfasser").Text = "{Nr}";
        f.UpdateLayout();
        Ok(
            "wrong placeholder: red dot and the reason",
            MenuEntry(f, "Speichern") != null && Has(f, "{Nr}"),
            MenuEntry(f, "Speichern")
        );
        Click(f, "Übernehmen");
        Ok("and it is not applied", f.IsVisible && !Properties.On);
        field("Verfasser").Text = "Erika ";
        var insert = Space(f, "{Jahr}");
        field("Verfasser").Focus();
        field("Verfasser").CaretIndex = 6;
        Ok("valid again", MenuEntry(f, "Speichern") == null && Has(f, "Erika"));
        Ok(
            "every placeholder is explained",
            PdfProperties.Placeholders.All(x => !string.IsNullOrEmpty((string)Space(f, "{" + x + "}").ToolTip))
        );
        Click(f, "Übernehmen");
        var again = WithFile(ConfigFile).Properties;
        Ok(
            "applied and saved",
            insert != null
                && !f.IsVisible
                && Properties.On
                && again.On
                && again.Author == "Erika"
                && again.Program == "Mein Archiv",
            again.Author
        );
    }
}
