// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// "Seiten markieren …" (Ctrl+F): select pages by a rule, or split before them right away. What fits: PageRule.cs
using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

public partial class Editor
{
    protected readonly PageRule pageRule = new PageRule(); // stays until the program is closed
    Button allButton;
    Button ruleButton; // the arrow beside it

    protected ContextMenu RuleMenu(UIElement below)
    {
        var menu = Menu(below);
        var byRule = DocMenuItem(menu, "\uE721", Lang.T("By number or words …"), true, SelectByRule);
        byRule.InputGestureText = Lang.T("Ctrl+F");
        byRule.ToolTip = RuleTip();
        return menu;
    }

    static string RuleTip()
    {
        return Lang.T("Every second page, for example, or all with certain words in the text") + " (" + Lang.T("Ctrl+F") + ")";
    }

    public void SelectByRule()
    {
        if (IsScanning || busy)
            return;
        if (BulkDocs().Length == 0)
            Report(Lang.T("There are no pages here yet."));
        else
            Show(PageRuleWindow());
    }

    // From the menu of a document: only this one
    void SelectByRule(Doc d)
    {
        if (!IsScanning && !busy && Docs.Contains(d))
            Show(PageRuleWindow(d));
    }

    // Only what is visible can be selected
    protected Page[] RulePages(Doc[] docs)
    {
        return docs.SelectMany(d => pageRule.Find(d.Pages)).Where(x => !Hidden(x)).ToArray();
    }

    protected Page[] RuleStarts(Doc[] docs)
    {
        return docs.SelectMany(d => pageRule.Starts(d.Pages).Where(x => Splittable(d, x))).ToArray();
    }

    // only: what is selected in the other documents stays, so it works for one after another. null = everywhere
    void SelectPages(Page[] pages, Doc only)
    {
        if (asList)
            SetView(false); // in the list nobody would see them
        if (only == null)
            selected.Clear();
        else
            selected.ExceptWith(only.Pages);
        selected.UnionWith(pages);
        last = pages.FirstOrDefault();
        Draw();
    }

    public Window PageRuleWindow(Doc only = null)
    {
        StackPanel content;
        WrapPanel buttons;
        var window = Window(Lang.T("Select pages"), out content, out buttons);
        window.Width = 520;
        var docs = only == null ? BulkDocs() : new[] { only };
        var box = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
        content.Children.Insert(0, box);
        Heading(
            content,
            Lang.T("Select pages"),
            only != null ? Lang.T("Only in document {0}.", Docs.IndexOf(only) + 1)
                : selected.Count > 0 ? Lang.T("Only in the documents with selected pages. Each document is counted on its own.")
                : Lang.T("In all open documents. Each document is counted on its own.")
        );

        var byNumber = new RadioButton { Content = Lang.T("By number"), IsChecked = !pageRule.ByWords };
        var byWords = new RadioButton { Content = Lang.T("By words in the text"), IsChecked = pageRule.ByWords };
        var numbers = new WrapPanel { Margin = new Thickness(22, 8, 0, 14) };
        Func<string, int, TextBox> numberField = (label, value) =>
        {
            numbers.Children.Add(FieldLabel(label));
            var field = new TextBox
            {
                Text = value > 0 ? value.ToString() : "",
                Width = 52,
                MaxLength = 4,
                Padding = new Thickness(5),
                Margin = new Thickness(0, 0, 20, 0),
            };
            AutomationProperties.SetName(field, label);
            numbers.Children.Add(field);
            return field;
        };
        var every = numberField(Lang.T("Every how many pages"), pageRule.Every);
        var first = numberField(Lang.T("From page"), pageRule.First);
        var words = new TextBox { Text = pageRule.Words, Padding = new Thickness(5) };
        AutomationProperties.SetName(words, Lang.T("By words in the text"));
        var how = new ComboBox
        {
            ItemsSource = new[] { Lang.T("Start of word"), Lang.T("Whole word"), Lang.T("Anywhere"), Lang.T("Regex") },
            SelectedIndex = (int)pageRule.How,
            Width = 130,
            Margin = new Thickness(8, 0, 0, 0),
        };
        AutomationProperties.SetName(how, Lang.T("How to search"));
        var wordRow = new DockPanel { Margin = new Thickness(22, 8, 0, 4) };
        DockPanel.SetDock(how, Dock.Right);
        wordRow.Children.Add(how);
        wordRow.Children.Add(words);
        var example = new TextBlock
        {
            FontSize = 12,
            Foreground = Hue("#5B6472"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(22, 0, 0, 0),
        };
        var result = new TextBlock { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 16, 0, 0) };
        var hint = new TextBlock
        {
            Foreground = Hue("#5B6472"),
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 38, // two lines, so the buttons do not jump
        };
        foreach (var x in new UIElement[] { byNumber, numbers, byWords, wordRow, example, result, hint })
            box.Children.Add(x);

        Action<Action> after = action =>
        {
            window.Close();
            if (!IsScanning && !busy)
                action();
        };
        var select = AddButton(buttons, Lang.T("Select them"), null, () => after(() => SelectPages(RulePages(docs), only)));
        AsMainButton(select);
        var split = AddButton(
            buttons,
            Lang.T("Split before them"),
            Lang.T("Each of these pages becomes the first page of a new document"),
            () => after(() => SplitBefore(RuleStarts(docs)))
        );
        AddButton(buttons, Lang.T("Cancel"), null, () => { }).IsCancel = true;

        Action show = () =>
        {
            example.Text =
                pageRule.How == PageRule.Search.Regex
                    ? Lang.T("For example: {0}. With (?-i) in front, capitals matter", @"\bRE-?\d{4,}")
                    : Lang.T("For example: invoice number, insurance. One of them is enough");
            int pages = RulePages(docs).Length;
            string error = pageRule.Error();
            result.Text = error != null ? error : Lang.N("{0} page fits", "{0} pages fit", pages);
            int unread = docs.SelectMany(d => d.Pages).Count(x => texts.Pending(new[] { x }));
            hint.Text =
                pageRule.ByWords ? (unread > 0 ? Lang.T("Text is still being read, {0} pages to go.", unread) : "")
                : BacksExpected ? Lang.T("The back pages of this stack are still missing, only the front pages are counted.")
                : docs.Any(d => d.Pages.Any(x => x.Omitted)) ? Lang.T("Left out pages are counted, too.")
                : "";
            select.IsEnabled = pages > 0;
            split.IsEnabled = RuleStarts(docs).Length > 0;
        };
        Action changed = () =>
        {
            int n;
            pageRule.ByWords = byWords.IsChecked == true;
            pageRule.Every = int.TryParse(every.Text.Trim(), out n) ? n : 0;
            pageRule.First = int.TryParse(first.Text.Trim(), out n) ? n : 0;
            pageRule.Words = words.Text;
            pageRule.How = (PageRule.Search)how.SelectedIndex;
            show();
        };
        // Whoever types into a field means it
        Action<TextBox, RadioButton> belongsTo = (field, choice) =>
        {
            field.TextChanged += (s, e) =>
            {
                choice.IsChecked = true;
                changed();
            };
            field.GotKeyboardFocus += (s, e) => field.SelectAll();
        };
        belongsTo(every, byNumber);
        belongsTo(first, byNumber);
        belongsTo(words, byWords);
        how.SelectionChanged += (s, e) =>
        {
            byWords.IsChecked = true;
            changed();
        };
        byNumber.Checked += (s, e) => changed();
        byWords.Checked += (s, e) => changed();
        show();
        var clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        int before = -1;
        clock.Tick += (s, e) =>
        {
            int unread = docs.SelectMany(d => d.Pages).Count(x => texts.Pending(new[] { x }));
            if (unread != before)
                show();
            before = unread;
        };
        window.Loaded += (s, e) =>
        {
            (pageRule.ByWords ? words : every).Focus();
            clock.Start();
        };
        window.Closed += (s, e) => clock.Stop();
        return window;
    }
}
