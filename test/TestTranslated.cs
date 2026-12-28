// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// The program in a made-up language "zz", where every text is in ⟦brackets⟧ (made by windows.sh from de.txt).
// What appears without brackets was not translated. Also shows that one more file is enough for one more language
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class T
{
    // Names, data of this test and what is the same everywhere
    static readonly Regex SameEverywhere = new Regex(
        @"Scan-Editor|Paperless-Inbox|Paperless|GitHub|https?://\S+|[A-Z]:\\[^\n]*|\b\d+\. (PDF|Scan)\b|\bPDF\b|\bdpi\b|Deutsch|English|\bZz\b|localhost"
            + @"|Stadtwerke( Musterstadt)?|Erika Muster|Wohnung|Abrechnung|Jahresabrechnung|Rechnung|Vertrag|\bF\d\b|\bEsc\b|\bT\b"
    );

    static IEnumerable<string> TextsOf(DependencyObject x)
    {
        foreach (var y in new[] { x }.Concat(Children<DependencyObject>(x)))
        {
            var window = y as Window;
            var block = y as TextBlock;
            var content = y as ContentControl;
            var header = y as HeaderedItemsControl;
            var choice = y as ComboBox;
            var element = y as FrameworkElement;
            if (window != null)
                yield return window.Title;
            if (block != null)
                yield return block.Text;
            if (content != null)
                yield return content.Content as string;
            if (header != null)
                yield return header.Header as string;
            if (choice != null && !choice.IsEditable)
                foreach (var z in ((IEnumerable)choice.Items).OfType<string>())
                    yield return z;
            if (element != null)
                yield return element.ToolTip as string;
        }
    }

    static string[] Untranslated(DependencyObject x)
    {
        return TextsOf(x)
            .Where(t => !string.IsNullOrEmpty(t))
            .Where(t =>
            {
                string rest = t;
                for (string before = null; before != rest; )
                {
                    before = rest;
                    rest = Regex.Replace(rest, @"⟦[^⟦⟧]*⟧", "");
                }
                return Regex.IsMatch(SameEverywhere.Replace(rest, ""), @"\p{L}{2,}");
            })
            .Distinct()
            .ToArray();
    }

    void Translated(string what, DependencyObject x)
    {
        var missing = Untranslated(x);
        Ok(what + ": everything translated", missing.Length == 0, string.Join(" | ", missing.Take(12)));
    }

    async Task TranslatedWindow(string what, Window window, string photo)
    {
        if (!window.IsVisible)
            Show(window);
        window.UpdateLayout();
        await Task.Delay(100);
        Translated(what, window);
        Photo(window, photo);
        window.Close();
    }

    async Task TranslatedTest(string o)
    {
        try
        {
            Ok(
                "the made-up language is there and taken from Windows",
                Lang.Code == "zz" && Lang.Setting == "" && Lang.All.Contains("zz")
            );
            Ok("its name", Lang.NameOf("zz") == "Zz" && Lang.NameOf("de") == "Deutsch" && Lang.NameOf("en") == "English");
            Ok("its date", FileNames.DateShown("16.12.2024") == "2024/12/16" && FileNames.DateShown("16.12.") == "16.12.");
            Ok("its date can be typed", FileNames.DateIso("2024/12/16") == "2024-12-16");
            Ok(
                "placeholders: shown in the language, saved in German",
                BulkEdit.Shown("{Datum} x {Zähler}") == "{⟦Date⟧} x {⟦Counter⟧}"
                    && BulkEdit.Saved("{⟦Date⟧} {⟦⟦Title⟧ from text⟧} {Counter} {Name from text} {Lage} {xy}")
                        == "{Datum} {Titel ausgelesen} {Zähler} {Name ausgelesen} {Lage} {xy}"
            );
            Ok(
                "every placeholder there and back",
                BulkEdit
                    .Placeholders.Concat(BulkEdit.Current.Concat(BulkEdit.OnlyReadOut).Select(BulkEdit.ReadOut))
                    .All(x => BulkEdit.Saved(BulkEdit.Shown("{" + x + "}")) == "{" + x + "}")
            );
            Draw();
            UpdateLayout();
            Translated("empty window", this);
            Photo(this, o + @"\y1.png");
            Service.Lists = new[] { "tags", "document_types", "correspondents" }.ToDictionary(
                x => x,
                x => new SortedDictionary<string, int>(StringComparer.CurrentCultureIgnoreCase)
            );
            Service.Lists["tags"]["Wohnung"] = 1;
            await Open(o + @"\v.pdf", ImportKind.Finished);
            Translated("PDF opened", this);
            Ok(
                "saved page names stay German",
                workspace.Pages.First().Text == "Seite 1" && workspace.Pages.First().Label == "⟦Page 1⟧"
            );
            Split(Docs[0].Pages[1]);
            await Open(o + @"\v.pdf", ImportKind.Finished);
            await Task.Run(() =>
            {
                images.Wait();
                texts.Wait();
            });
            await Task.Delay(200);
            Omit(Docs[1].Pages[0]);
            Docs[0].Date = "16.12.2024";
            selected.Add(Docs[0].Pages[0]);
            Draw();
            UpdateLayout();
            Translated("documents", this);
            Photo(this, o + @"\y2.png");
            SetView(true);
            await Task.Delay(300);
            UpdateLayout();
            Translated("list", this);
            Photo(this, o + @"\y3.png");
            SetView(false);
            var page = Docs[0].Pages[0];
            await TranslatedWindow("preview", OpenPreview(page), o + @"\y4.png");
            BulkEdit what;
            await TranslatedWindow("edit many", BulkWindow(BulkDocs(), out what), o + @"\y5.png");
            await TranslatedWindow("select pages", PageRuleWindow(), o + @"\y0.png");
            await TranslatedWindow("help", HelpWindow(), o + @"\y6.png");
            await TranslatedWindow("privacy", PrivacyWindow(this), o + @"\y7.png");
            await TranslatedWindow("glass", FlatbedWindow(), o + @"\y8.png");
            foreach (
                var x in new[]
                {
                    SectionGeneral,
                    SectionScanning,
                    SectionSaving,
                    SectionPaperless,
                    SectionSuggestions,
                    SectionUpdates,
                    SectionInfo,
                }
            )
                await TranslatedWindow("settings, " + x, OpenSettings(x), o + @"\z-" + x + ".png");
            var settings = OpenSettings(SectionGeneral);
            await TranslatedWindow("reset", ResetDialog(settings), o + @"\y9.png");
            settings.Close();
            // from one language to another and back, without a restart
            size.Value = 200;
            filter = Filter.WithoutOmitted;
            Docs[0].Name = "Vertrag";
            selected.Clear();
            selected.Add(page);
            Draw();
            Func<string, bool> change = code =>
            {
                var a = Current();
                a.Language = code;
                bool ok = Apply(a) == null;
                ChangeLanguage();
                UpdateLayout();
                return ok && Lang.Setting == code;
            };
            int count = Docs.Count;
            foreach (bool table in new[] { false, true })
            {
                asList = table;
                Draw();
                Ok("change to German", change("de") && Lang.Code == "de");
                var here = TextsOf(this).Where(x => !string.IsNullOrEmpty(x)).ToArray();
                Ok(
                    "nothing left of the other language",
                    !here.Any(x => x.Contains("⟦")),
                    here.FirstOrDefault(x => x.Contains("⟦"))
                );
                Ok(
                    "the texts are German",
                    here.Contains("Einstellungen") && here.Contains("Liste") && status.Text == "Einstellungen gespeichert."
                );
                Photo(this, o + (table ? @"\yl.png" : @"\yd.png"));
                Ok(
                    "pages, selection, filter, view and size stay",
                    Docs.Count == count
                        && Docs[0].Name == "Vertrag"
                        && selected.SetEquals(new[] { page })
                        && filter == Filter.WithoutOmitted
                        && asList == table
                        && size.Value == 200
                );
                Ok(
                    "change to English",
                    change("en") && TextsOf(this).Contains("Settings") && !TextsOf(this).Contains("Einstellungen")
                );
                Photo(this, o + (table ? @"\ym.png" : @"\ye.png"));
                Ok("back to automatic", change("") && Lang.Code == "zz");
                Translated("after the change", this);
            }
            Ok("remembered", File.ReadAllLines(ConfigFile).Contains("sprache="));
            asList = false;
            filter = Filter.All;
            selected.Clear();
            Delete(new[] { page });
            Translated("page deleted", this);
            Undo();
            Translated("undone", this);
            ClearAll();
            Translated("cleared", this);
            Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        }
        catch (Exception e)
        {
            Console.WriteLine("ABORTED " + e);
        }
        Unsaved = false;
        Close();
    }
}
