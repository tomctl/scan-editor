// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Suggestions for name, date, correspondent, type and tags from sample texts
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

partial class T
{
    static IEnumerable<System.Windows.Controls.TextBox> Fields(System.Windows.DependencyObject x)
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(x); i++)
        {
            var c = System.Windows.Media.VisualTreeHelper.GetChild(x, i);
            var b = c as System.Windows.Controls.TextBox;
            if (b != null)
                yield return b;
            else
                foreach (var y in Fields(c))
                    yield return y;
        }
    }

    string duplicateOf(Page s)
    {
        return Duplicate(s);
    }

    async Task WaitFor(Func<bool> f)
    {
        for (int i = 0; i < 200 && (!f() || DrawDue); i++)
            await Task.Delay(100);
    }

    static string N(string t)
    {
        var v = Suggestion.Make(
            new[] { t },
            new[] { "Netto", "Erika Muster" },
            new[] { "Vertrag", "Abrechnung", "Bescheid" },
            new[] { "Wohnung", "Steuern", "Rechnung" }
        );
        return v.Name + "|" + v.Datum + "|" + v.Korrespondent + "|" + v.Typ + "|" + string.Join(",", v.Tags);
    }

    static void EnglishTest(string o)
    {
        var presets = new Presets { Name = "{Datum} {Korrespondent} {Art} {Zeitraum}", NameGenau = true };
        Func<string, string> en = t =>
        {
            var v = Suggestion.Make(
                new[] { t },
                new[] { "Example Energy" },
                new[] { "Vertrag", "Invoice", "Statement" },
                new[] { "Wohnung", "Invoice", "Bank" },
                presets,
                1,
                "",
                false
            );
            return v.Name + "|" + v.Datum + "|" + v.Typ + "|" + string.Join(",", v.Tags);
        };
        foreach (
            var z in new[]
            {
                new[]
                {
                    "Example Energy Ltd\nInvoice date: March 5, 2025\nDue date: March 19, 2025\nInvoice for the period February 1, 2025 to February 28, 2025\nThe total amount",
                    "2025-03-05 Example Energy Invoice 2025-02|05.03.2025|Invoice|Invoice",
                },
                new[]
                {
                    "Dear Mr Sample,\nthis is your bank statement\nStatement date 5th April 2025\nPeriod: 1 March to 31 March 2025",
                    "2025-04-05 Bank statement 2025-03|05.04.2025|Statement|Bank",
                },
                new[]
                {
                    "Tenancy agreement between the landlord and the tenant (born 1 Feb 1980), starting on 1 March 2019",
                    "Lease agreement|||",
                },
                new[] { "Invoice\nDate: 2025-03-05\nPlease pay by 2025-03-19", "2025-03-05 Invoice|05.03.2025|Invoice|Invoice" },
                new[]
                {
                    "Invoice\nDate: 03/05/2025\nPayment due by 03/25/2025, please note the number",
                    "2025-03-05 Invoice|05.03.2025|Invoice|Invoice",
                },
                new[]
                {
                    "Invoice\nDate: 03/05/2025\nPayment due by 25/05/2025, please note the number",
                    "2025-05-03 Invoice|03.05.2025|Invoice|Invoice",
                },
                new[] { "We may contact you in March, and the rest is up to you", "|||" },
            }
        )
        {
            string got = en(z[0]);
            if (z[1].StartsWith("Lease"))
                Ok(
                    "English: contract, no wrong date",
                    got.StartsWith("Lease agreement") && got.EndsWith("||Vertrag|Wohnung"),
                    got
                );
            else
                Ok("English: " + z[0].Split('\n')[0] + " " + z[1].Split('|')[0], got == z[1], got);
        }
        Ok(
            "English: ambiguous date follows the region",
            EnglishLetters.MonthFirst("03/05/2025", new System.Globalization.CultureInfo("en-US"))
                && !EnglishLetters.MonthFirst("03/05/2025", new System.Globalization.CultureInfo("en-GB"))
        );
        Ok(
            "English: German letter with some English",
            !EnglishLetters.Is("Sehr geehrte Damen und Herren, Ihre Rechnung für das Produkt The Best of Date")
        );
        string text = Suggestion.Read(o + @"\e1.jpg");
        Ok(
            "English: read from a picture",
            en(text) == "2025-03-05 Example Energy Invoice 2025-02|05.03.2025|Invoice|Invoice",
            en(text) + " / " + text
        );
    }

    async Task NameTest(string o)
    {
        try
        {
            TargetFolder = o + @"\target1";
            string x;
            try
            {
                x = Suggestion.Read(o + @"\b1.jpg");
                Console.WriteLine("READ " + x.Replace("\n", " / "));
            }
            catch (Exception e)
            {
                Console.WriteLine("LESEFEHLER " + e.GetBaseException());
            }
            x = N(
                "Max und Erika Muster\nDatum: 05.12.2023\nBetreff: Nebenkostenabrechnung 2022\nBetrag spätestens bis zum 22.12.2023"
            );
            Ok("letter", x == "2023-12-05 Erika Muster Nebenkostenabrechnung 2022|05.12.2023|Erika Muster|Abrechnung|Wohnung", x);
            Ok(
                "title: date and sender gone",
                FileNames.ShortTitle("2023-12-05 Erika Muster Nebenkostenabrechnung 2022", "05.12.2023", "Erika Muster")
                    == "Nebenkostenabrechnung 2022"
            );
            Ok(
                "title: other date, other sender stay",
                FileNames.ShortTitle("2023-12-05 Erika Muster Brief", "06.12.2023", "Netto") == "2023-12-05 Erika Muster Brief"
                    && FileNames.ShortTitle("2023-12-05 Erika Muster Brief", "05.12.2023", "") == "Erika Muster Brief"
                    && FileNames.ShortTitle("Nettoeinkommen", "", "Netto") == "Nettoeinkommen"
            );
            Ok(
                "title: never empty",
                FileNames.ShortTitle("2023-12-05 Netto", "05.12.2023", "Netto") == "Netto"
                    && FileNames.ShortTitle("2023-12-05", "05.12.2023", "") == "2023-12-05"
                    && FileNames.ShortTitle("Scan 2026-12-25 10-00-00", "", "") == "Scan 2026-12-25 10-00-00"
            );
            x = N("Mietvertrag\nzwischen A und B, geb. 01.02.1980\nMietbeginn ab 01.03.2019");
            Ok("contract: no wrong date", x == "Mietvertrag|||Vertrag|Wohnung", x);
            x = N("Bescheid für 2020 über Einkommensteuer\nMusterstadt, den 3. Mai 2021");
            Ok(
                "tax assessment",
                x.StartsWith("2021-05-03") && x.Contains("Einkommensteuerbescheid") && x.EndsWith("Bescheid|Steuern"),
                x
            );
            EnglishTest(o);
            x = N("Elektro Muster\nMusterstadt, 6. März 2025\nEinladung zum Sommerfest");
            Ok("kind unknown: at least the date", x == "|06.03.2025|||", x);
            x = N("Musterschule\n12345 Musterstadt\nMusterstadt, 6. März 2025\nEinladung zum Sommerfest\nSehr geehrte Eltern,");
            Ok("kind unknown: the line above the salutation", x == "2025-03-06 Einladung zum Sommerfest|06.03.2025|||", x);
            x = N("Datum: 06.03.2025\nBetreff: Abrechnung Ihrer Karte\nGuten Tag");
            Ok("kind unknown: the subject", x == "2025-03-06 Abrechnung Ihrer Karte|06.03.2025|||", x);
            foreach (string above in new[] { "12345 Musterstadt", "Kundennummer 40185", "Musterweg 1", "Herrn Max Beispiel" })
            {
                x = N("Musterstadt, 6. März 2025\n" + above + "\nSehr geehrter Herr Beispiel,");
                Ok("no heading: " + above, x == "|06.03.2025|||", x);
            }
            x = N("Netto\nMusterstadt, 6. März 2025");
            Ok("kind unknown: date and correspondent", x == "2025-03-06 Netto|06.03.2025|Netto||", x);
            x = N("Elektro Muster\nMusterstadt, 6. März 2025\nGarantiekarte Waschmaschine");
            Ok("warranty card", x == "2025-03-06 Garantie|06.03.2025|||", x);
            x = N("Belege und Rechnungen können eingesehen werden. nettoeinkommen");
            Ok("nothing recognized = no suggestion", x == "||||", x);
            await Open(o + @"\letters.pdf", ImportKind.Finished);
            await WaitFor(() => Docs[0].Pages.All(s => s.Content != null));
            Split(Docs[0].Pages[2]);
            Ok(
                "text recognition letter 1",
                Docs[0].Name == "2024-12-16 Nebenkostenabrechnung 2023 OG Links" && Docs[0].Date == "16.12.2024",
                Docs[0].Name + " / " + Docs[0].Date + " / " + Docs[0].Pages[0].Content
            );
            Ok(
                "text recognition letter 2",
                Docs[1].Name == "2025-03-05 Rechnung",
                Docs[1].Name + " / " + Docs[1].Pages[0].Content
            );
            Photo(this, o + @"\h1.png");
            Docs[1].Name = "Eigener Name";
            Move(Docs[0].Pages[1], Docs[1], null);
            Ok(
                "own name stays, the suggestion adapts",
                Docs[1].Name == "Eigener Name" && Docs[0].Name == "2024-12-16 Nebenkostenabrechnung 2023",
                Docs[0].Name + " / " + Docs[1].Name
            );
            Service.Lists = new[] { "tags", "document_types", "correspondents" }.ToDictionary(
                k => k,
                k => new SortedDictionary<string, int>()
            );
            Omit(Docs[0].Pages[0]);
            Undo();
            UpdateLayout();
            Func<string, System.Windows.Controls.TextBox> field = w =>
                Fields(view)
                    .First(b =>
                        b.Tag is Tuple<Doc, string>
                        && ((Tuple<Doc, string>)b.Tag).Item1 == Docs[0]
                        && ((Tuple<Doc, string>)b.Tag).Item2 == w
                    );
            Ok("the date is in the field", field("datum").Text == "16.12.2024", field("datum").Text);
            Ok("the title for Paperless is there", field("titel").Text.Equals("Nebenkostenabrechnung 2023"), field("titel").Text);
            field("datum").Text = "17.12.2024";
            Ok(
                "title follows the date",
                field("titel").Text.Equals("2024-12-16 Nebenkostenabrechnung 2023"),
                field("titel").Text
            );
            field("datum").Text = "16.12.2024";
            Docs[0].DateByHand = false;
            field("name").Text = "Mein anderer Name";
            Ok("title follows the name", field("titel").Text.Equals("Mein anderer Name"), field("titel").Text);
            field("titel").Text = "Eigener Titel";
            field("name").Text = "Noch ein Name";
            Ok(
                "own title stays",
                field("titel").Text == "Eigener Titel"
                    && FileNames.TitleOf(Docs[0], "") == "Eigener Titel"
                    && Docs[0].Name == "Noch ein Name"
            );
            Draw();
            UpdateLayout();
            Ok("own title after redrawing", field("titel").Text == "Eigener Titel");
            field("titel").Text = "";
            field("name").Text = "Mein anderer Name";
            Ok(
                "cleared = automatic again",
                field("titel").Text == "Mein anderer Name" && Docs[0].Title == "",
                field("titel").Text
            );
            Ok(
                "a name without a date leaves the date alone",
                Docs[0].Date == "16.12.2024" && field("datum").Text == "16.12.2024",
                Docs[0].Date
            );
            field("name").Text = "";
            Ok("name cleared, date stays", Docs[0].Date == "16.12.2024", Docs[0].Date);
            field("name").Text = "2023-05-04 Neu";
            Ok(
                "date in the name is taken over",
                Docs[0].Date == "04.05.2023" && field("datum").Text == "04.05.2023",
                Docs[0].Date
            );
            field("datum").Text = "01.02.2020";
            field("name").Text = "2022-01-01 Neu";
            Ok("date by hand stays", Docs[0].Date == "01.02.2020", Docs[0].Date);
            Docs[0].Correspondent = "Falsch";
            Docs[0].Title = "Falsch";
            foreach (var p in Docs[0].Pages)
                p.Content = null;
            Answer.Enqueue(false);
            await ReadOutAgain(Docs[0]);
            Ok("reading again asks first", Docs[0].Correspondent == "Falsch" && Last.Contains("von Hand"));
            Answer.Enqueue(true);
            await ReadOutAgain(Docs[0]);
            Ok(
                "read again",
                Docs[0].Name == "2024-12-16 Nebenkostenabrechnung 2023"
                    && Docs[0].Date == "16.12.2024"
                    && Docs[0].Correspondent == ""
                    && Docs[0].Title == ""
                    && Docs[1].Name == "Eigener Name",
                Docs[0].Name + Docs[0].Date + Docs[0].Correspondent
            );
            Last = "";
            await ReadOutAgain(Docs[0]);
            Ok("no question without changes", Last == "", Last);
            Clear();
            at = new FakeScanner(18994);
            Device = new Scanner { BaseUrl = at.BaseUrl };
            Put(o, "b1", "b3", "b1", "b3", "b1", "b3", "b1", "b3");
            at.Pause = 700;
            await ScanFeeder();
            await WaitFor(() => Docs[0].Pages.All(s => s.Content != null));
            int forward = at.Fetched;
            Answer.Enqueue(true);
            Last = "";
            Put(o, "b1", "b3", "b1", "b3", "b1", "b3", "b1", "b3");
            await ScanBacks();
            await WaitFor(() => Last != "");
            Ok(
                "not flipped: paused and removed",
                Last.Contains("nicht umgedreht")
                    && Docs[0].Pages.Count == 8
                    && Fronts.Count == 8
                    && Backs == 0
                    && at.Fetched - forward < 8,
                Last + " " + Docs[0].Pages.Count + " geholt " + (at.Fetched - forward)
            );
            at.Paper.Clear();
            Last = "";
            at.Pause = 50;
            Put(o, "b2", "b1", "b2", "b1", "b2", "b1", "b2", "b2");
            await ScanBacks();
            await WaitFor(() => Docs[0].Pages.All(s => s.Content != null));
            await Task.Delay(300);
            Ok("right backs: no question", Last == "" && Docs[0].Pages.Count == 16 && Fronts.Count == 0, Last);
            Clear();
            at.Paper.Clear();
            Rotation.Rotate(o + @"\b1.jpg", o + @"\k1.jpg", 180);
            Rotation.Rotate(o + @"\b3.jpg", o + @"\k3.jpg", 90);
            Put(o, "k1", "k3", "b2", "v1");
            await ScanFeeder();
            await WaitFor(() => Docs[0].Pages.All(s => s.Content != null));
            var header = Docs[0].Pages;
            Ok(
                "upside down and sideways: set upright",
                header[0].Content.Contains("Nebenkostenabrechnung")
                    && header[1].Content.Contains("Stadtwerke")
                    && header[1].Image.PixelHeight > header[1].Image.PixelWidth,
                header[0].Content + " / " + header[1].Content
            );
            Ok(
                "right ones stay as they are",
                !System.IO.Path.GetFileName(header[2].Jpg).StartsWith("d")
                    && !System.IO.Path.GetFileName(header[3].Jpg).StartsWith("d"),
                header[2].Jpg + header[3].Jpg
            );
            bool done = false;
            Rotate(header[2], 90, () => done = true);
            await WaitFor(() => done);
            Ok("rotated by hand", header[2].Image.PixelWidth > header[2].Image.PixelHeight);
            using (var q = new System.Drawing.Bitmap(o + @"\b1.jpg"))
            using (var n = new System.Drawing.Bitmap(q.Width, q.Height))
            {
                n.SetResolution(300, 300);
                using (var g = System.Drawing.Graphics.FromImage(n))
                {
                    g.Clear(System.Drawing.Color.White);
                    g.TranslateTransform(25, 40);
                    g.RotateTransform(1.3f);
                    g.DrawImage(q, 0, 0, q.Width, q.Height);
                }
                Rotation.Jpeg(n, o + @"\b1s.jpg");
            }
            Clear();
            at.Paper.Clear();
            Put(o, "b1", "b3", "b4", "v1", "b1s");
            await ScanFeeder();
            await WaitFor(() => Docs[0].Pages.All(s => s.Content != null));
            Split(Docs[0].Pages[3]);
            Ok(
                "same sheet again: recognized",
                Duplicates == 1 && duplicateOf(Docs[1].Pages[1]) == "Doppelt? Wie Dokument 1, Seite 1",
                Duplicates + " " + duplicateOf(Docs[1].Pages[1])
            );
            Photo(this, o + @"\h9.png");
            Omit(Docs[1].Pages[1]);
            Ok("omitted = no longer a duplicate", Duplicates == 0);
            var s1 = new Page
            {
                Content = "Allgemeine Bedingungen für den Vertrag mit dem Kunden über die Lieferung Seite 3 von 8",
            };
            Ok(
                "other printed page number = not a duplicate",
                !s1.Matches(new Page { Content = s1.Content.Replace("3 von", "4 von") })
                    && s1.Matches(new Page { Content = s1.Content })
            );
            Ok(
                "a similar invoice is not a duplicate",
                !Docs[0].Pages[1].Matches(Docs[0].Pages[2])
                    && Docs[0].Pages[1].Content.Contains("4711")
                    && Docs[0].Pages[2].Content.Contains("4892"),
                Docs[0].Pages[2].Content
            );
            Clear();
            at.Paper.Clear();
            Straight = false;
            Put(o, "b1s", "b3", "b4", "b2", "v1");
            await ScanFeeder();
            await WaitFor(() => Docs[0].Pages.All(s => s.Content != null));
            var wa = Docs[0].Pages.ToArray();
            Fronts.Clear();
            Draw();
            Ok("option off: nothing straightened", wa.All(sx => sx.Before == null && !sx.Checked));
            string before = wa[0].Jpg;
            bool present = false;
            Straighten(wa, false, () => present = true);
            await WaitFor(() => present);
            Ok(
                "straightened later",
                wa[0].Before == before
                    && wa[0].Jpg != before
                    && !Rotation.Straighten(wa[0].Jpg, o + @"\egal.jpg")
                    && wa.All(sx => sx.Checked)
            );
            present = false;
            Straighten(new[] { wa[0] }, true, () => present = true);
            await WaitFor(() => present);
            Ok("straightening undone", wa[0].Jpg == before && wa[0].Before == null);
            Straight = true;
            Choose(wa[1], false);
            Choose(wa[3], true);
            Ok("selection with Shift", Selection.SequenceEqual(new[] { wa[1], wa[2], wa[3] }));
            Choose(wa[2], false);
            Photo(this, o + @"\h8.png");
            IntoNew(Selection);
            Ok(
                "selection as a new document",
                Docs.Count == 2
                    && Docs[0].Pages.SequenceEqual(new[] { wa[0], wa[2], wa[4] })
                    && Docs[1].Pages.SequenceEqual(new[] { wa[1], wa[3] })
                    && Selection.Length == 0
            );
            SelectAll(Docs[1]);
            int a1 = Selection.Length;
            SelectAll(Docs[1]);
            Ok("Ctrl+A: box, then everything", a1 == 2 && Selection.Length == 5, a1 + " " + Selection.Length);
            SelectNothing();
            SelectBox(Docs[1]);
            int a2 = Selection.Length;
            SelectBox(Docs[1]);
            Ok("select all and clear", a2 == 2 && Selection.Length == 0);
            SelectAll(Docs[1]);
            Omit(Selection);
            Ok("several omitted, one step", Docs[1].Pages.All(sx => sx.Omitted));
            Undo();
            Ok("and back", Docs[1].Pages.All(sx => !sx.Omitted));
            Move(wa[3], Docs[0], wa[2]);
            Ok(
                "selection moved together",
                Docs.Count == 1 && Docs[0].Pages.SequenceEqual(new[] { wa[0], wa[1], wa[3], wa[2], wa[4] })
            );
            SelectNothing();
            OpenPreview(wa[0]);
            Photo(Preview, o + @"\h7.png");
            Preview.Close();
            SetUpright = false;
            Clear();
            at.Paper.Clear();
            Put(o, "k1");
            await ScanFeeder();
            await WaitFor(() => Docs[0].Pages[0].Content != null);
            Ok(
                "switched off: stays upside down",
                !Docs[0].Pages[0].Content.Contains("Nebenkostenabrechnung"),
                Docs[0].Pages[0].Content
            );
            SetUpright = true;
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
}
