// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Select pages by number or by words, and split before them
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class T
{
    static string Numbers(Page[] all, Page[] found)
    {
        return string.Join(" ", found.Select(x => Array.IndexOf(all, x) + 1));
    }

    void PageRuleLogic()
    {
        var p = Enumerable.Range(0, 7).Select(i => new Page { Content = "" }).ToArray();
        var r = new PageRule();
        Ok("every 2nd page", Numbers(p, r.Find(p)) == "1 3 5 7", Numbers(p, r.Find(p)));
        r.Every = 3;
        r.First = 2;
        Ok("every 3rd page from the 2nd", Numbers(p, r.Find(p)) == "2 5", Numbers(p, r.Find(p)));
        r.First = 9;
        Ok("starts behind the end: nothing", r.Find(p).Length == 0);
        foreach (int wrong in new[] { 0, -1 })
        {
            r.Every = wrong;
            Ok("every " + wrong + ": nothing, no error", r.Error() == "" && r.Find(p).Length == 0 && r.Starts(p).Length == 0);
        }
        r.Every = 2;
        r.First = 1;
        p[2].Omitted = p[4].Omitted = p[5].Omitted = true;
        Ok("left out pages count, the next one starts instead", Numbers(p, r.Starts(p)) == "1 4 7", Numbers(p, r.Starts(p)));
        Ok("  selected is exactly what fits", Numbers(p, r.Find(p)) == "1 3 5 7", Numbers(p, r.Find(p)));

        r.ByWords = true;
        Ok("no word yet: nothing, no error", r.Error() == "" && r.Find(p).Length == 0);
        r.Words = " , ";
        Ok("only a comma: the same", r.Error() == "" && r.Find(p).Length == 0);
        r.Words = "a";
        Ok("word too short: says so", !string.IsNullOrEmpty(r.Error()) && r.Find(p).Length == 0, r.Error());
        p[0].Content = "Ihre Rechnungsnummer: 4711";
        p[1].Content = "Versicherungsschein";
        p[2].Content = "RECHNUNGSNUMMER 12";
        p[3].Content = null; // not read yet
        p[6].Content = "Your invoice\nnumber 5";
        r.Words = "rechnungsnummer";
        Ok("word, capitals do not matter", Numbers(p, r.Find(p)) == "1 3", Numbers(p, r.Find(p)));
        Ok("  left out ones do not start a document", Numbers(p, r.Starts(p)) == "1", Numbers(p, r.Starts(p)));
        r.Words = "Rechnung";
        Ok("the beginning of a word is enough", Numbers(p, r.Find(p)) == "1 3", Numbers(p, r.Find(p)));
        r.Words = "nummer";
        Ok("  not the middle", r.Find(p).Length == 0, Numbers(p, r.Find(p)));
        r.Words = "*nummer; invoice num";
        Ok("  unless with *, and in several words", Numbers(p, r.Find(p)) == "1 3 7", Numbers(p, r.Find(p)));
        r.Words = "a, rechnung";
        Ok("  too short: names what was typed", r.Error().Contains("a") && !r.Error().Contains("*"), r.Error());
        r.How = PageRule.Search.Whole;
        r.Words = "Rechnung, Versicherungsschein";
        Ok("whole words only", Numbers(p, r.Find(p)) == "2", Numbers(p, r.Find(p)));
        r.How = PageRule.Search.Anywhere;
        r.Words = "nummer, voice";
        Ok("anywhere in a word", Numbers(p, r.Find(p)) == "1 3 7", Numbers(p, r.Find(p)));
        r.How = PageRule.Search.Regex;
        r.Words = @"nummer:?\s*\d{2}$";
        Ok("regex", Numbers(p, r.Find(p)) == "3", Numbers(p, r.Find(p)));
        r.Words = "^number [4,5]$";
        p[6].Content = "Your invoice\r\nnumber 5\r\nof today";
        Ok("  comma belongs to it, ^ and $ are the line", Numbers(p, r.Find(p)) == "7", Numbers(p, r.Find(p)));
        r.Words = "rechnungsnummer";
        Ok("  capitals do not matter", Numbers(p, r.Find(p)) == "1 3", Numbers(p, r.Find(p)));
        r.Words = "(?-i)RECHNUNGSNUMMER";
        Ok("  unless wanted", Numbers(p, r.Find(p)) == "3", Numbers(p, r.Find(p)));
        r.Words = "nummer(";
        Ok("  not complete: says so", !string.IsNullOrEmpty(r.Error()) && r.Find(p).Length == 0, r.Error());
        r.Words = "";
        Ok("  empty: nothing, no error", r.Error() == "" && r.Find(p).Length == 0);
        r.Words = "(a+)+$";
        var many = Enumerable.Range(0, 50).Select(i => new Page { Content = new string('a', 40) + "!" }).ToArray();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Ok("  never ends: stops after the first page", r.Find(many).Length == 0 && clock.ElapsedMilliseconds < 2000);
        Ok("    says so", !string.IsNullOrEmpty(r.Error()), r.Error());
        r.How = PageRule.Search.Beginning;
        p[6].Content = "Your invoice\nnumber 5";
        r.Words = "Versicher*, invoice number";
        Ok("several words, any ending, across lines", Numbers(p, r.Find(p)) == "2 7", Numbers(p, r.Find(p)));
    }

    async Task PageRuleTest(string o)
    {
        PageRuleLogic();
        await Open(o + @"\letters.pdf", ImportKind.Finished);
        await Open(o + @"\v.pdf", ImportKind.Finished);
        await WaitFor(() => !images.Pending(workspace.Pages) && !texts.Pending(workspace.Pages));
        SelectNothing();
        var all = workspace.Pages.ToArray();
        Func<Window> open = () =>
        {
            Preview = null;
            SelectByRule();
            Preview.UpdateLayout();
            return Preview;
        };
        Func<Window, int, TextBox> field = (w, i) => Children<TextBox>(w).ElementAt(i);
        Func<Window, string, bool> says = (w, t) => Children<TextBlock>(w).Any(x => x.Text == t);

        var menu = RuleMenu(this);
        Click(this, "Alle markieren");
        Ok("select all: every page of every document", Selection.Length == all.Length, Selection.Length);
        Click(this, "Alle markieren");
        Ok("  second click: nothing selected", Selection.Length == 0, Selection.Length);
        SelectBox(Docs[0]);
        Click(this, "Alle markieren");
        Ok("  one document selected first: still everything", Selection.Length == all.Length, Selection.Length);
        menu.IsOpen = true;
        await Task.Delay(300);
        MenuPhoto(menu, o + @"\y7.png");
        menu.IsOpen = false;
        menuOpen = false; // Closed only comes later
        SelectNothing();
        Omit(all[1]);
        Width = 900;
        UpdateLayout();
        var imports = Children<ScrollViewer>(filterBar).First();
        var button = Buttons(filterBar).First(x => "Alle markieren".Equals(x.Content));
        double left = button.TranslatePoint(new Point(), this).X;
        double endOfFilter = filterChoice.TranslatePoint(new Point(filterChoice.ActualWidth, 0), this).X;
        Ok(
            "narrow and with filter: buttons fit, imports stay visible",
            filterChoice.IsVisible && left >= endOfFilter + 150 && left + button.ActualWidth < ActualWidth,
            left + " " + endOfFilter + " " + imports.ScrollableWidth
        );
        Photo(this, o + @"\y0.png");
        Width = 1240;
        Undo();

        var f = open();
        Ok("window: every 2nd page, 4 fit", says(f, "4 Seiten passen"));
        Photo(f, o + @"\y8.png");
        Click(f, "Markieren");
        Ok("select: each document on its own", Numbers(all, Selection) == "1 3 4 6" && !f.IsVisible, Numbers(all, Selection));
        SelectNothing();

        selected.Add(all[4]);
        Preview = null;
        var perDoc = DocMenu(this, Docs[0]).Items.OfType<MenuItem>().First(x => "Seiten markieren …".Equals(x.Header));
        perDoc.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        f = Preview;
        f.UpdateLayout();
        Ok("menu of a document: only this one", says(f, "Nur in Dokument 1.") && says(f, "2 Seiten passen"));
        Photo(f, o + @"\ya.png");
        Click(f, "Markieren");
        Ok("  the selection in the other one stays", Numbers(all, Selection) == "1 3 5", Numbers(all, Selection));
        SelectNothing();

        f = open();
        field(f, 0).Text = "x";
        Ok("no number: buttons off", Buttons(f).Count(x => x.IsEnabled) == 1);
        field(f, 0).Text = "2";
        Click(f, "Davor trennen");
        Ok("split before every 2nd page", string.Join(" ", Docs.Select(d => d.Pages.Count)) == "2 1 2 1", Docs.Count);
        Ok("  says how many", status.Text.Contains("2 Dokumente mehr"), status.Text);
        Undo();
        Ok("  one undo takes everything back", Docs.Count == 2 && workspace.Pages.SequenceEqual(all), Docs.Count);

        f = open();
        field(f, 2).Text = "Rechnungsnummer";
        Ok("typing a word chooses the words", pageRule.ByWords && says(f, "1 Seite passt"));
        field(f, 2).Text = "Rechnungsnu";
        Ok("  found while typing", says(f, "1 Seite passt") && pageRule.Words == "Rechnungsnu");
        var how = Children<ComboBox>(f).Single();
        how.SelectedIndex = 1;
        Ok("  whole word: no longer", says(f, "0 Seiten passen"));
        how.SelectedIndex = 3;
        field(f, 2).Text = "Rechnungsnummer(";
        Ok("  regex not complete: buttons off", Buttons(f).Count(x => x.IsEnabled) == 1);
        Photo(f, o + @"\yb.png");
        field(f, 2).Text = @"Rechnungsnummer\W+\d";
        Ok("  regex", says(f, "1 Seite passt"));
        how.SelectedIndex = 0;
        field(f, 2).Text = "Rechnungsnu";
        f.UpdateLayout();
        Photo(f, o + @"\y9.png");
        Click(f, "Davor trennen");
        Ok("split before the word", Docs.Count == 3 && Docs[1].Pages[0] == all[2], Docs.Count);
        Undo();

        selected.Add(all[4]);
        f = open();
        Ok("only documents with selected pages: no word there", says(f, "0 Seiten passen"));
        f.Close();
        SelectNothing();
        menuOpen = true;
        SetView(true);
        FillRows(false);
        Ok("list chosen while a menu is open: no crash", asList);
        menuOpen = false;
        SetView(true);
        f = open();
        Click(f, "Markieren");
        Ok("from the list: changes to the pages", !asList && Numbers(all, Selection) == "3", Numbers(all, Selection));
        pageRule.ByWords = false;
        SelectNothing();
        foreach (var d in Docs)
            d.Sent = d.Visible;
        Preview = null;
        SelectByRule();
        Ok("everything sent: no window", Preview == null);
    }
}
