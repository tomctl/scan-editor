// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Window "Help": keys, placeholders and tips for many documents
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

public partial class Editor
{
    // Each line: key, meaning
    static string[,] HelpKeys
    {
        get
        {
            return new[,]
            {
                { "F5", Lang.T("the big blue button at the top") },
                { "F6", Lang.T("scan feeder") },
                { "F7", Lang.T("scan from glass") },
                { Lang.T("Ctrl+O"), Lang.T("open PDF") },
                { Lang.T("Ctrl+H"), Lang.T("append the opened PDF") },
                { Lang.T("Ctrl+R"), Lang.T("use the opened PDF as back pages") },
                { Lang.T("Ctrl+T"), Lang.T("split before this page") },
                { Lang.T("Ctrl+J"), Lang.T("join with the document before") },
                { Lang.T("Ctrl+Shift+J"), Lang.T("same, but as its back pages") },
                { Lang.T("Ctrl+← →"), Lang.T("rotate page or selection") },
                { Lang.T("Ctrl+D"), Lang.T("compare duplicates") },
                { Lang.T("Ctrl+click"), Lang.T("add or remove a page") },
                { Lang.T("Shift+click"), Lang.T("all pages up to here") },
                { Lang.T("Ctrl+F"), Lang.T("select every so many pages, or by words") },
                { Lang.T("Ctrl+A"), Lang.T("whole document, again = all") },
                { "Esc", Lang.T("clear selection") },
                { Lang.T("Del"), Lang.T("leave selected pages out") },
                { Lang.T("Shift+Del"), Lang.T("delete selected pages") },
                { Lang.T("Ctrl+Z / Ctrl+Y"), Lang.T("undo / redo") },
                { Lang.T("Ctrl+E"), Lang.T("edit many documents") },
                { Lang.T("Ctrl+L"), Lang.T("pages or list") },
                { Lang.T("Ctrl+mouse wheel"), Lang.T("image size") },
                { Lang.T("Ctrl+Enter"), Lang.T("send document, go to the next") },
                { Lang.T("Ctrl+S"), Lang.T("save all as PDF") },
                { Lang.T("Ctrl+1 to 9"), Lang.T("choose the Paperless, if there are several") },
                { Lang.T("Tab or Enter"), Lang.T("list: next document") },
                { Lang.T("Page Up / Down"), Lang.T("list: turn page") },
                { "F2", Lang.T("list: edit next field") },
                { "F3", Lang.T("list: preview on/off") },
                { Lang.T("Shift+F3"), Lang.T("list: view page large") },
                { "← →   T", Lang.T("large view: turn page, split") },
                { "F1", Lang.T("this help") },
            };
        }
    }
    static string[,] HelpPlaceholders
    {
        get
        {
            return new[,]
            {
                { BulkEdit.Shown("{Name}"), Lang.T("name as it is now") },
                { BulkEdit.Shown("{Titel}"), Lang.T("title as it is now") },
                { BulkEdit.Shown("{Datum}"), "2024-12-16" },
                { BulkEdit.Shown("{Jahr} {Monat} {Tag}"), Lang.T("year, month and day") },
                { BulkEdit.Shown("{Korrespondent}"), Lang.T("correspondent") },
                { BulkEdit.Shown("{Typ}"), Lang.T("document type") },
                {
                    BulkEdit.Shown("{Name ausgelesen}"),
                    Lang.T("name from the text, never doubles; also {0} etc.", BulkEdit.Shown("{Datum ausgelesen}")),
                },
                { BulkEdit.Shown("{Nr}"), Lang.T("running number from 1") },
                { BulkEdit.Shown("{Zähler}"), Lang.T("counts on, even after a restart") },
                { BulkEdit.Shown("{Seiten}"), Lang.T("number of pages") },
                { BulkEdit.Shown("{Von} {Bis}"), Lang.T("first and last page in the PDF") },
            };
        }
    }

    static string[,] HelpSuggestions
    {
        get
        {
            return new[,]
            {
                { BulkEdit.Shown("{Art}"), Lang.T("kind: invoice, contract, bank statement …") },
                { BulkEdit.Shown("{Zeitraum}"), Lang.T("period: 2025-01 for a month, else 2025") },
                { BulkEdit.Shown("{Zeitraum Jahr}"), Lang.T("only its year") },
                { BulkEdit.Shown("{Zeitraum Monat}"), Lang.T("only its month") },
                { BulkEdit.Shown("{Lage}"), Lang.T("position of the flat") },
                { BulkEdit.Shown("{Zähler}"), Lang.T("next number, given out when saving or sending") },
            };
        }
    }

    public Window HelpWindow()
    {
        StackPanel content;
        WrapPanel buttons;
        var window = Window(Lang.T("Help"), out content, out buttons);
        window.Width = 860;
        var page = new StackPanel();
        content.Children.Insert(0, page);
        Heading(page, Lang.T("Help"), "");
        var search = new TextBox { Padding = new Thickness(5, 3, 5, 3), MinHeight = 30 };
        var searchRow = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
        searchRow.Children.Add(FieldLabel(Lang.T("Search")));
        searchRow.Children.Add(search);
        page.Children.Add(searchRow);
        var nothing = new TextBlock
        {
            Text = Lang.T("Nothing found"),
            Foreground = Hue("#5B6472"),
            Margin = new Thickness(0, 14, 0, 0),
            Visibility = Visibility.Collapsed,
        };
        page.Children.Add(nothing);
        var columns = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        columns.ColumnDefinitions.Add(new ColumnDefinition());
        columns.ColumnDefinitions.Add(new ColumnDefinition());
        var links = new StackPanel { Margin = new Thickness(0, 0, 24, 0) };
        var right = new StackPanel();
        Grid.SetColumn(right, 1);
        columns.Children.Add(links);
        columns.Children.Add(right);
        page.Children.Add(columns);
        HelpTable(links, Lang.T("Shortcuts"), HelpKeys);
        HelpTable(right, Lang.T("Placeholders for “Edit many”"), HelpPlaceholders);
        HelpTable(right, Lang.T("From the text, also for the suggestions"), HelpSuggestions);
        HelpText(
            right,
            Lang.T("Large archives"),
            Lang.T(
                "1. Open several PDFs or scan stack after stack.\n2. Split with ✂, or select pages and use “Into single documents” at the top. Ctrl+F finds the pages, for example every second one.\n3. Ctrl+E: set names by pattern, for example {0}.\n4. Ctrl+L: check titles in the list, Enter for the next one, Ctrl+Enter sends it.\n5. Send the rest. This runs in the background, go on with the next stack.\n\nThe title comes from the pattern under “Suggestions”, otherwise from the name. Saved PDFs are always called like the name.",
                BulkEdit.Shown("{Datum} {Korrespondent} {Titel}")
            )
        );
        HelpText(
            right,
            Lang.T("Another PDF"),
            Lang.T(
                "It becomes its own document. If the last stack has no back pages yet, the editor asks whether it contains them. “Join with document …” appends it or uses it as back pages. Dragged onto a document, it goes to the end of that document."
            )
        );
        search.TextChanged += (s, e) =>
        {
            page.MinHeight = Math.Max(page.MinHeight, page.ActualHeight); // the window keeps its size
            bool any = Search(links, search.Text) | Search(right, search.Text);
            nothing.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
        };
        window.Loaded += (s, e) => search.Focus();
        AddButton(buttons, Lang.T("Close"), null, () => { }).IsCancel = true;
        content.Children.Remove(buttons);
        ButtonsBelow(window, content, buttons); // on low screens it scrolls
        return window;
    }

    // Shows only what contains all words. A heading stays if something below it is left, or shows everything below it if it matches itself
    static bool Search(StackPanel where, string text)
    {
        var words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        Func<string, bool> fits = x => words.All(w => x.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0);
        bool any = false;
        TextBlock header = null;
        bool all = false;
        foreach (FrameworkElement x in where.Children)
        {
            var block = x as TextBlock;
            if (block != null && block.FontWeight == FontWeights.SemiBold)
            {
                header = block;
                all = fits(block.Text);
                block.Visibility = Visibility.Collapsed;
                continue;
            }
            string content =
                block != null ? block.Text : string.Join(" ", ((Panel)x).Children.OfType<TextBlock>().Select(y => y.Text));
            bool on = all || fits(content);
            x.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            if (on)
                header.Visibility = Visibility.Visible;
            any |= on;
        }
        return any;
    }

    static void HelpTable(StackPanel destination, string header, string[,] lines)
    {
        HelpText(destination, header, "");
        for (int i = 0; i < lines.GetLength(0); i++)
        {
            var line = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            line.Children.Add(
                new TextBlock
                {
                    Text = lines[i, 0],
                    Width = 140,
                    FontWeight = FontWeights.SemiBold,
                }
            );
            line.Children.Add(
                new TextBlock
                {
                    Text = lines[i, 1],
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Hue("#5B6472"),
                }
            );
            destination.Children.Add(line);
        }
    }

    static void HelpText(StackPanel destination, string header, string text)
    {
        destination.Children.Add(
            new TextBlock
            {
                Text = header,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, destination.Children.Count > 0 ? 16 : 0, 0, 5),
            }
        );
        if (text != "")
            destination.Children.Add(
                new TextBlock
                {
                    Text = text,
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 21,
                    Foreground = Hue("#5B6472"),
                }
            );
    }
}
