// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Window "Mehrere bearbeiten": enter at the top, see the result right below
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;

public partial class Editor
{
    protected class BulkRow
    {
        public string SoFar { get; set; }
        public string New { get; set; }
        public string Title { get; set; }
        public string Fields { get; set; }
    }

    // With a selection the selected documents, otherwise all. Never those already handed over
    protected Doc[] BulkDocs()
    {
        var pending = Docs.Where(d => !d.IsSent).ToArray();
        return selected.Count == 0 ? pending : pending.Where(d => d.Pages.Any(selected.Contains)).ToArray();
    }

    public void EditSeveral()
    {
        if (busy)
            return;
        var docs = BulkDocs();
        if (docs.Length == 0)
            return;
        if (IsScanning)
            docs = docs.Where(HasBeenRead).ToArray(); // the others follow, see ChangeLaterOnes
        if (docs.Length == 0)
        {
            Report(Lang.T("Still being read, try again in a moment"));
            return;
        }
        BulkEdit what;
        Show(BulkWindow(docs, out what));
    }

    // Edited while scanning: what is still being read or arrives later is changed in the same way
    class LaterOnes
    {
        public BulkEdit What;
        public HashSet<Doc> Done;
        public Doc[] Only; // null = also what still arrives
        public int Number;
    }

    LaterOnes later;

    bool HasBeenRead(Doc d)
    {
        // The newest page is shown before it is queued for reading
        return !IsBeingRead(d) && !(IsScanning && newest != null && newest.Content == null && d.Pages.Contains(newest));
    }

    void ChangeLaterOnes()
    {
        if (later == null)
            return;
        if (!IsScanning && later.Only == null)
            later.Only = Docs.ToArray(); // the next scan is something else
        var pending = Docs.Where(d => !d.IsSent && !later.Done.Contains(d) && (later.Only == null || later.Only.Contains(d)))
            .ToArray();
        var read = pending.Where(HasBeenRead).ToArray();
        foreach (var d in read)
        {
            later.Number++;
            var fresh = later.What.For(d, later.Number, later.Number);
            // what was typed in the meantime stays
            if (d.Name != d.LastSuggestion.Name)
            {
                fresh.Name = d.Name;
                fresh.NameMuster = d.NamePattern;
            }
            if (d.Title != "")
            {
                fresh.Titel = d.Title;
                fresh.TitelMuster = d.TitlePattern;
            }
            d.Fields = fresh;
            later.Done.Add(d);
        }
        if (!IsScanning && read.Length == pending.Length)
            later = null;
    }

    // false = nothing changed
    public bool ChangeSeveral(Doc[] docs, BulkEdit what)
    {
        if (what.Empty || what.Error != null)
            return false;
        Remembered.NumberBlock numbers = null;
        if (what.UsesCounter)
        {
            // First use them up, then enter them: if the editor crashes in between, a number is missing, but none is there twice
            try
            {
                numbers = RememberedValues.Take(docs.Length, what.CounterByHand, what.CounterSeen);
            }
            catch (Exception e)
            {
                Notice(Lang.T("Nothing changed\n\n{0}", e.Message));
                return false;
            }
            if (numbers == null)
            {
                Notice(
                    Lang.T(
                        "The counter has moved on\n\nAnother window has used numbers in the meantime. Please check the next number."
                    )
                );
                return false;
            }
            what.Counter = numbers.Von;
            what.Digits = numbers.Stellen;
        }
        RememberWithFields(Lang.T("Edited many documents"));
        if (numbers != null)
            workspace.Elapsed.Peek().NumberBlock = numbers.Id;
        for (int i = 0; i < docs.Length; i++)
        {
            var fresh = what.For(docs[i], i + 1, docs.Length);
            if (what.Fresh != null)
                docs[i].SetSuggestion(what.Fresh[docs[i]].LastSuggestion, what.Fresh[docs[i]].Presets);
            docs[i].Fields = fresh;
        }
        later = null;
        if (IsScanning && !what.UsesCounter)
        {
            what.Fresh = null;
            later = new LaterOnes
            {
                What = what,
                Done = new HashSet<Doc>(docs),
                Only = selected.Count == 0 || EverythingSelected ? null : BulkDocs(),
                Number = docs.Length,
            };
        }
        Draw();
        Report(
            later != null ? Lang.T("Changed. What is still being read or arrives now is changed in the same way.")
            : docs.Length == 1 ? Lang.T("1 document changed. “Undo” brings back the previous state.")
            : Lang.T("{0} documents changed. “Undo” brings back the previous state.", docs.Length)
        );
        return true;
    }

    // ---------- Numbers of {Zähler} ----------

    // Before saving and sending: from now on they are also outside, "Rückgängig" no longer gives them back.
    // Back up at once, otherwise they would be free again after a crash
    void NumbersUsed()
    {
        var steps = workspace.Elapsed.Where(x => x.NumberBlock != null).ToArray();
        if (steps.Length == 0)
            return;
        foreach (var x in steps)
            x.NumberBlock = null;
        Backup();
    }

    // Suggestions only contain {Zähler}. The number comes here, right before saving or sending: splitting and moving use up none,
    // and if something goes wrong afterwards, the document keeps its number. false = not possible
    bool GiveNumbers(ICollection<Doc> what, bool titleToo)
    {
        var pending = what.Where(d => BulkEdit.HasCounter(d.Name) || titleToo && BulkEdit.HasCounter(FileNames.TitleOf(d, "")))
            .ToArray();
        if (pending.Length == 0)
            return true;
        Remembered.NumberBlock numbers;
        try
        {
            numbers = RememberedValues.Take(pending.Length);
        }
        catch (Exception e)
        {
            Notice(Lang.T("Nothing saved or sent\n\n{0}", e.Message));
            return false;
        }
        for (int i = 0; i < pending.Length; i++)
        {
            var d = pending[i];
            string number = (numbers.Von + i).ToString().PadLeft(numbers.Stellen, '0');
            d.Name = BulkEdit.WithCounter(d.Name, number);
            string title = FileNames.TitleOf(d, "");
            if (BulkEdit.HasCounter(title))
                d.Title = BulkEdit.WithCounter(title, number);
        }
        Backup();
        Draw();
        return true;
    }

    // First back up, then release: otherwise they would still be in the documents after a crash and be given out again
    void ReturnNumbers(string numberBlock)
    {
        try
        {
            if (Backup())
                RememberedValues.GiveBack(numberBlock);
        }
        catch (Exception) { } // then a gap remains
    }

    bool RetakeNumbers(string numberBlock)
    {
        try
        {
            if (RememberedValues.TakeAgain(numberBlock))
                return true;
        }
        catch (Exception e)
        {
            Notice(Lang.T("Nothing changed\n\n{0}", e.Message));
            return false;
        }
        Notice(Lang.T("These numbers are taken by now\n\nAnother window has used them. Use “Edit many” to get new ones."));
        return false;
    }

    // ---------- Placeholders, also for "Vorschläge anpassen" ----------

    // Buttons that put a placeholder at the caret. fieldFor: which field it goes into
    WrapPanel PlaceholderButtons(IEnumerable<string> names, Func<string, TextBox> fieldFor, Dictionary<string, Button> remember)
    {
        var space = new WrapPanel();
        foreach (var x in names)
        {
            string p = "{" + x + "}";
            string shown = BulkEdit.Shown(p);
            var button = AddButton(
                space,
                BulkEdit.ShownName(x.Replace(" ausgelesen", "")),
                "",
                () =>
                {
                    var field = fieldFor(p);
                    field.SelectedText = shown;
                    field.CaretIndex = field.SelectionStart + shown.Length;
                }
            );
            button.Height = 26;
            button.MinHeight = 0;
            button.FontSize = 13;
            button.Padding = new Thickness(6, 0, 6, 0);
            button.Margin = new Thickness(0, 0, 3, 2);
            button.Focusable = false;
            AutomationProperties.SetName(button, shown);
            remember[p] = button;
        }
        return space;
    }

    static TextBox CounterField(Panel destination)
    {
        var label = FieldLabel(Lang.T("Next counter"));
        label.Margin = new Thickness(14, 0, 8, 2);
        destination.Children.Add(label);
        var field = new TextBox
        {
            Width = 92,
            MinHeight = 26,
            Height = 26,
            MaxLength = 9,
            Margin = new Thickness(0, 0, 0, 2),
            ToolTip = Lang.T(
                "{0} goes on with this. The leading zeros set how many digits it has: 0001 or 1",
                BulkEdit.Shown("{Zähler}")
            ),
        };
        destination.Children.Add(field);
        return field;
    }

    static string PlaceholderTip(string x, bool read)
    {
        switch (x)
        {
            case "Name":
                return read
                    ? Lang.T(
                        "The name as suggested from the text. With it you can apply a pattern as often as you like without anything being repeated"
                    )
                    : Lang.T("The name as it is now, even if changed by hand or by a pattern");
            case "Titel":
                return read ? Lang.T("The title as suggested from the text") : Lang.T("The title as it is now");
            case "Datum":
                return read
                    ? Lang.T("The date from the text, for example 2024-12-16")
                    : Lang.T("The date in the field, for example 2024-12-16");
            case "Jahr":
                return Lang.T("Only the year of the date");
            case "Monat":
                return Lang.T("Only the month of the date, for example 02");
            case "Tag":
                return Lang.T("Only the day of the date, for example 25");
            case "Korrespondent":
                return read ? Lang.T("The correspondent from the text") : Lang.T("The correspondent in the field");
            case "Typ":
                return read
                    ? Lang.T("The type according to the rules. Empty if it does not exist in Paperless")
                    : Lang.T("The type in the field");
            case "Art":
                return Lang.T("What kind of document it is, according to the rules: invoice, contract, bank statement …");
            case "Zeitraum":
                return Lang.T(
                    "The period of a bill, invoice or bank statement, as exact as it was read: 2025-01 for a month, 2025 for a year. Not clear = empty"
                );
            case "Zeitraum Jahr":
                return Lang.T("Only the year of the period");
            case "Zeitraum Monat":
                return Lang.T(
                    "Only the month of the period: 01 for a January bill, even if the letter is from February. Empty if the period is longer"
                );
            case "Lage":
                return Lang.T("Position of the flat, for example “OG Links”. Only for rules with a kind and the tag “Wohnung”");
            case "Nr":
                return Lang.T("Running number in the order below, starts at 1 every time");
            case "Zähler":
                return read
                    ? Lang.T(
                        "Keeps counting, also after a restart. The number is only given out when saving or sending, until then {0} stays in the name",
                        BulkEdit.Shown("{Zähler}")
                    )
                    : Lang.T("Keeps counting, also next time and after a restart. No number is used twice");
            case "Tags":
                return Lang.T("All tags, separated by commas");
            case "Seiten":
                return Lang.T("Number of pages");
            case "Von":
                return Lang.T("First page in the original PDF, for a scan the sheet. Empty if the pages come from several");
            case "Bis":
                return Lang.T("Last page in the original PDF, for a scan the sheet. Empty if the pages come from several");
        }
        return "";
    }

    static string ValueText(string where, BulkEdit what, string x, bool read, Doc d, int number, int origin)
    {
        bool suffix = read && !BulkEdit.Numbers.Contains(x);
        string value = what.Value(suffix ? BulkEdit.ReadOut(x) : x, d, number, origin);
        return where + ": " + (value == "" ? Lang.T("empty") : value);
    }

    // The value right on the button, small and gray behind the name
    static TextBlock ValueOnButton(Button button)
    {
        var value = new TextBlock
        {
            FontSize = 12,
            Foreground = Hue("#6B7482"),
            Margin = new Thickness(5, 0, 0, 0),
            MaxWidth = 130,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var both = new StackPanel { Orientation = Orientation.Horizontal };
        both.Children.Add(new TextBlock { Text = (string)button.Content, VerticalAlignment = VerticalAlignment.Center });
        both.Children.Add(value);
        button.Content = both;
        return value;
    }

    static string PlaceholderValue(BulkEdit what, string placeholder, Doc d, int number, int origin)
    {
        string value = what.Value(placeholder.Trim('{', '}'), d, number, origin);
        return value == "" ? "–" : value;
    }

    // ---------- Window ----------

    // As freshly read, with the settings of now
    Dictionary<Doc, Doc> ReadAgain(Doc[] docs)
    {
        var correspondents = List("correspondents");
        var types = List("document_types");
        var tags = List("tags");
        return docs.ToDictionary(
            d => d,
            d =>
            {
                var latest = new Doc { Pages = d.Pages, Presets = CurrentPresets() };
                latest.RenewSuggestion(correspondents, types, tags, Service.Url == "");
                return latest;
            }
        );
    }

    protected Window BulkWindow(Doc[] docs, out BulkEdit result)
    {
        const double links = 84; // this is how wide the labels are
        bool paperless = Service.Lists != null;
        var what = result = new BulkEdit { Default = CurrentPresets() };
        what.Name = RememberedValues.List(Remembered.Names).FirstOrDefault() ?? BulkEdit.NameStays;
        if (paperless)
            what.Title = RememberedValues.List(Remembered.Title).FirstOrDefault() ?? BulkEdit.TitleStays;

        StackPanel content;
        WrapPanel buttons;
        var window = Window(Lang.T("Edit many"), out content, out buttons);
        content.Children.Remove(buttons);
        window.Width = 900;
        window.SizeToContent = SizeToContent.Manual;
        window.Height = Math.Min(SystemParameters.WorkArea.Height, 780);
        window.MinWidth = 760;
        window.MinHeight = 460;
        window.ResizeMode = ResizeMode.CanResize;
        Action show = () => { };
        Action newValues = () => { };
        string reported = null; // stays at the bottom until the next change

        // header, to the right of it "Neu auslesen"
        var header = new DockPanel();
        content.Children.Add(header);
        string readOutAgain = Lang.T("Read again");
        string notNew = Lang.T("Do not read again");
        Button fresh = null;
        fresh = AddButton(
            header,
            readOutAgain,
            Lang.T(
                "Fills in name, title, date, correspondent, type and tags from the text again, even what you changed by hand. You see the result below first"
            ),
            () =>
            {
                what.Fresh = what.Fresh == null ? ReadAgain(docs) : null;
                fresh.Content = what.Fresh == null ? readOutAgain : notNew;
                show();
                newValues();
            }
        );
        fresh.VerticalAlignment = VerticalAlignment.Top;
        fresh.Margin = new Thickness(12, 0, 0, 0);
        DockPanel.SetDock(fresh, Dock.Right);
        var headerText = new StackPanel();
        header.Children.Add(headerText);
        Heading(
            headerText,
            docs.Length == 1 ? Lang.T("Edit 1 document") : Lang.T("Edit {0} documents", docs.Length),
            (
                selected.Count > 0
                    ? Lang.T("The selected ones.")
                    : Lang.T("All open ones. Select pages first = only these documents.")
            )
                + " "
                + Lang.T("What you do not change stays as it is in each document.")
                + (
                    !IsScanning ? ""
                    : selected.Count == 0 || EverythingSelected
                        ? " " + Lang.T("Documents that are still being read or arrive later are changed in the same way.")
                    : ""
                )
        );

        // patterns
        Action<string, FrameworkElement, double> line = (name, field, top) =>
        {
            var z = new DockPanel { Margin = new Thickness(0, top, 0, 0) };
            var text = FieldLabel(name);
            text.Width = links - 8;
            z.Children.Add(text);
            z.Children.Add(field);
            content.Children.Add(z);
        };
        TextBox lastValue = null;
        var showLater = new List<Action>();
        Func<string, string, string, string, Action<string>, TextBox> pattern = (name, value, list, stays, setter) =>
        {
            bool title = list == Remembered.Title;
            var field = new TextBox { Text = BulkEdit.Shown(value), Padding = new Thickness(5, 4, 5, 4) };
            var right = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(right, Dock.Right);
            var rememberedOnes = RememberedValues.List(list);
            Func<string> preferred = () =>
                !title ? namePattern
                : titlePattern != "" ? titlePattern
                : "{" + BulkEdit.ReadOut("Titel") + "}";
            Action<string> insert = x =>
            {
                field.Text = BulkEdit.Shown(x);
                field.Focus();
                field.CaretIndex = field.Text.Length;
            };
            Button last = null;
            last = AddButton(
                right,
                Lang.T("Recent") + " ▾",
                Lang.T("Recently used patterns"),
                () =>
                {
                    var menu = Menu(last);
                    foreach (var x in rememberedOnes.Concat(new[] { stays }).Distinct())
                    {
                        string m = x;
                        MenuEntry(menu, BulkEdit.Shown(m).Replace("_", "__"), () => insert(m));
                    }
                    menu.IsOpen = true;
                }
            );
            var toDefault = AddButton(right, Lang.T("Default"), "", () => insert(preferred()));
            var asDefault = AddButton(
                right,
                Lang.T("Save as default"),
                "",
                () =>
                {
                    var a = PresetsNow();
                    string x = BulkEdit.AsSuggestion(BulkEdit.Saved(field.Text), title);
                    if (title)
                    {
                        a.Title = x;
                        a.TitleExact = true;
                    }
                    else
                    {
                        a.Name = x;
                        a.NameExact = true;
                    }
                    reported = TakePresets(a, false) ?? Lang.T("✓ Saved as default. Applies to documents added from now on.");
                    what.Default = CurrentPresets();
                    show();
                    reported = null;
                }
            );
            foreach (Button b in right.Children)
            {
                b.Padding = new Thickness(9, 0, 9, 0);
                b.Height = 30;
                b.Margin = new Thickness(4, 0, 0, 0);
                ToolTipService.SetShowOnDisabled(b, true);
            }
            showLater.Add(() =>
            {
                string current = BulkEdit.Saved(field.Text.Trim());
                string x = BulkEdit.AsSuggestion(current, title);
                string wrong =
                    current == "" || !title && current == stays ? Lang.T("Enter a pattern first") : Presets.Error(x, title);
                toDefault.IsEnabled = current != preferred();
                toDefault.ToolTip =
                    Lang.T("Use the pattern from “Settings” → “Suggestions”") + ":\n" + BulkEdit.Shown(preferred());
                asDefault.IsEnabled = wrong == null && x != (title ? titlePattern : namePattern);
                asDefault.ToolTip =
                    wrong
                    ?? Lang.T(
                        "Use this pattern in “Settings” → “Suggestions”. New documents are then named like this right away"
                    );
            });
            field.TextChanged += (s, e) =>
            {
                setter(BulkEdit.Saved(field.Text));
                show();
            };
            field.GotKeyboardFocus += (s, e) => lastValue = field;
            var both = new DockPanel();
            both.Children.Add(right);
            both.Children.Add(field);
            line(name, both, title ? 5 : 10);
            return field;
        };
        var nameField = pattern(Lang.T("Name"), what.Name, Remembered.Names, BulkEdit.NameStays, x => what.Name = x);
        lastValue = nameField;
        if (paperless)
            pattern(Lang.T("Title"), what.Title, Remembered.Title, BulkEdit.TitleStays, x => what.Title = x);

        // placeholders in groups
        var buttonsFor = new Dictionary<string, Button>();
        Func<string, bool> exists = x => paperless || x != "Titel" && x != "Korrespondent" && x != "Typ";
        Func<IEnumerable<string>, WrapPanel> group = names =>
            PlaceholderButtons(
                names,
                p =>
                {
                    lastValue.Focus();
                    return lastValue;
                },
                buttonsFor
            );
        line(Lang.T("Current"), group(BulkEdit.Current.Where(exists)), 7);
        line(Lang.T("From text"), group(BulkEdit.Current.Where(exists).Concat(BulkEdit.OnlyReadOut).Select(BulkEdit.ReadOut)), 1);
        var numbers = group(BulkEdit.Numbers);
        line(Lang.T("Numbers"), numbers, 1);
        var counter = CounterField(numbers);
        var valuesOn = buttonsFor.ToDictionary(x => x.Key, x => ValueOnButton(x.Value));
        int chosen = 0; // row in the preview, its values are on the buttons
        Action showValues = () =>
        {
            int i = chosen;
            foreach (var k in buttonsFor)
            {
                string full = k.Key.Trim('{', '}');
                string x = full.Replace(" ausgelesen", "");
                valuesOn[k.Key].Text = PlaceholderValue(what, k.Key, docs[i], i + 1, docs.Length);
                k.Value.ToolTip =
                    PlaceholderTip(x, full != x)
                    + "\n\n"
                    + ValueText(Lang.T("Selected document"), what, x, full != x, docs[i], i + 1, docs.Length);
            }
        };
        // Room for the longest value: otherwise the buttons shift with every row that is clicked
        Action fixValues = () =>
        {
            foreach (var k in valuesOn)
            {
                k.Value.MinWidth = 0;
                k.Value.Text = docs.Select((d, i) => PlaceholderValue(what, k.Key, d, i + 1, docs.Length))
                    .OrderByDescending(x => x.Length)
                    .First();
                k.Value.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                k.Value.MinWidth = Math.Min(k.Value.MaxWidth, Math.Ceiling(k.Value.DesiredSize.Width - k.Value.Margin.Left));
            }
            showValues();
        };
        bool byItself = false;
        Action readCounter = () =>
        {
            if (what.CounterByHand != null)
                return;
            Remembered.Counter z = null;
            try
            {
                z = RememberedValues.State();
            }
            catch (Exception) { }
            what.CounterSeen = z == null ? 0 : z.Next;
            if (z != null)
            {
                what.Counter = z.Next;
                what.Digits = z.Digits;
            }
            byItself = true;
            counter.Text = z == null ? "" : z.ToString();
            byItself = false;
        };
        readCounter();
        counter.TextChanged += (s, e) =>
        {
            if (byItself)
                return;
            what.CounterByHand = Remembered.Counter.FromText(counter.Text);
            if (what.CounterByHand != null)
            {
                what.Counter = what.CounterByHand.Next;
                what.Digits = what.CounterByHand.Digits;
            }
            show();
        };

        // common fields
        var fields = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        Action<string, FrameworkElement> common = (name, field) =>
        {
            var x = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 6) };
            x.Children.Add(FieldLabel(name));
            x.Children.Add(field);
            fields.Children.Add(x);
        };
        if (paperless)
        {
            var date = new TextBox
            {
                Width = 92,
                Padding = new Thickness(4, 3, 4, 3),
                ToolTip = Lang.T("YYYY-MM-DD. Empty = no change"),
            };
            date.TextChanged += (s, e) =>
            {
                what.Date = date.Text;
                show();
            };
            common(Lang.T("Date"), date);
            Func<string, int, Action<string>, ComboBox> choice = (list, width, setter) =>
            {
                var c = NameBox(
                    List(list),
                    "",
                    x =>
                    {
                        setter(x);
                        show();
                    }
                );
                c.Width = width;
                c.ToolTip = Lang.T("Empty = no change");
                return c;
            };
            common(Lang.T("Correspondent"), choice("correspondents", 190, x => what.Correspondent = x));
            common(Lang.T("Type"), choice("document_types", 140, x => what.Type = x));
            Action<string, List<string>> tags = (name, list) =>
            {
                TextBox inputBox;
                common(name, TagField(new Doc { Tags = list }, 260, () => show(), out inputBox)); // the field works on a document
            };
            tags(Lang.T("Add tags"), what.TagsToAdd);
            tags(Lang.T("Remove tags"), what.TagsToRemove);
            content.Children.Add(fields);
        }

        // preview
        var columns = new GridView();
        var shares = new List<double>();
        Action<string, string, double> column = (name, field, share) =>
        {
            var cell = new FrameworkElementFactory(typeof(TextBlock));
            cell.SetBinding(TextBlock.TextProperty, new Binding(field));
            cell.SetBinding(FrameworkElement.ToolTipProperty, new Binding(field));
            cell.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            columns.Columns.Add(
                new GridViewColumn
                {
                    Header = name,
                    CellTemplate = new DataTemplate { VisualTree = cell },
                }
            );
            shares.Add(share);
        };
        column(Lang.T("Before"), "SoFar", 1);
        column(Lang.T("New name"), "New", 1.1);
        if (paperless)
        {
            column(Lang.T("New title"), "Title", 0.85);
            column(Lang.T("New fields"), "Fields", 0.95);
        }
        var table = new ListView
        {
            View = columns,
            Margin = new Thickness(0, 6, 0, 0),
            SelectionMode = SelectionMode.Single,
            ItemContainerStyle = (Style)Application.Current.FindResource("vorschauzeile"),
        };
        bool filling = false;
        table.SelectionChanged += (s, e) =>
        {
            if (filling || table.SelectedIndex < 0)
                return;
            chosen = table.SelectedIndex;
            showValues();
        };
        table.SizeChanged += (s, e) =>
        {
            double space = Math.Max(200, table.ActualWidth - 30); // scroll bar and margin
            for (int i = 0; i < shares.Count; i++)
                columns.Columns[i].Width = Math.Floor(space * shares[i] / shares.Sum());
        };

        // Fixed at the bottom: notice and buttons. The top scrolls if the window is low: the preview keeps its space
        var notice = new TextBlock
        {
            Height = 38,
            Margin = new Thickness(0, 6, 0, 0),
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var footer = new StackPanel();
        footer.Children.Add(notice);
        footer.Children.Add(buttons);
        buttons.Margin = new Thickness(0, 4, 0, 0);
        ButtonsBelow(window, content, footer);
        var everything = (DockPanel)((Border)window.Content).Child;
        var top2 = (ScrollViewer)everything.Children[1];
        DockPanel.SetDock(top2, Dock.Top);
        everything.Children.Add(table);
        everything.SizeChanged += (s, e) => top2.MaxHeight = Math.Max(90, everything.ActualHeight - footer.ActualHeight - 160);

        Func<int> unread = () => docs.Count(IsBeingRead);
        var ok = AddButton(
            buttons,
            docs.Length == 1 ? Lang.T("Change 1 document") : Lang.T("Change {0} documents", docs.Length),
            null,
            () =>
            {
                if (!ChangeSeveral(docs, what))
                {
                    what.CounterByHand = null;
                    readCounter();
                    show();
                    return;
                }
                Func<string, string, string> used = (x, stays) => x.Trim() == "" ? stays : x.Trim();
                RememberedValues.ToFront(Remembered.Names, used(what.Name, BulkEdit.NameStays));
                if (paperless)
                    RememberedValues.ToFront(Remembered.Title, used(what.Title, BulkEdit.TitleStays));
                window.Close();
            }
        );
        AsMainButton(ok);
        AddButton(buttons, Lang.T("Cancel"), null, window.Close).IsCancel = true;

        show = () =>
        {
            foreach (var x in showLater)
                x();
            int toRead = unread();
            fresh.IsEnabled = toRead == 0;
            string error =
                what.Error
                ?? (
                    what.UsesCounter && Remembered.Counter.FromText(counter.Text) == null
                        ? Lang.T("Please enter a number at “Next counter”, for example 0001.")
                        : null
                );
            bool waiting = toRead > 0 && what.UsesReadOut;
            ok.IsEnabled = error == null && !what.Empty && !waiting;
            Action<string, string> tell = (text, color) =>
            {
                notice.Text = text;
                notice.ToolTip = text == "" ? null : text;
                notice.Foreground = Hue(color);
            };
            if (error != null)
            {
                tell(error, "#B8323F");
                return; // the last valid preview stays
            }
            var afterwards = docs.Select((d, i) => what.For(d, i + 1, docs.Length)).ToArray();
            filling = true;
            table.ItemsSource = docs.Select(
                    (d, i) =>
                    {
                        var f = afterwards[i];
                        return new BulkRow
                        {
                            SoFar = d.Name != "" ? d.Name : Lang.T("Document {0}", Docs.IndexOf(d) + 1),
                            New = f.Name,
                            Title = what.TitleAfterwards(d, f),
                            Fields = string.Join(
                                " · ",
                                new[] { FileNames.DateShown(f.Datum), f.Korrespondent, f.Typ, string.Join(", ", f.Tags) }.Where(
                                    x => x != ""
                                )
                            ),
                        };
                    }
                )
                .ToArray();
            table.SelectedIndex = chosen;
            filling = false;
            showValues();
            var notices = new List<string>();
            if (waiting)
                notices.Add(Lang.T("The text is still being read, just a moment."));
            int duplicate = Enumerable.Range(0, docs.Length).Count(i => what.Duplicate(docs[i], afterwards[i]));
            if (duplicate > 0)
                notices.Add(
                    Lang.T(
                        "Already changed with this pattern: {0} of {1}. It would be applied again, see the preview. With {2} nothing is repeated.",
                        duplicate,
                        docs.Length,
                        BulkEdit.Shown("{Name ausgelesen}")
                    )
                );
            var missing = docs.Select((d, i) => what.Missing(d, afterwards[i], i + 1, docs.Length).ToArray())
                .Where(x => x.Length > 0)
                .ToArray();
            if (missing.Length > 0)
                notices.Add(
                    Lang.T(
                        "Empty in {0} of {1} documents: {2}",
                        missing.Length,
                        docs.Length,
                        string.Join(
                            " ",
                            missing
                                .SelectMany(x => x)
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .Select(x => BulkEdit.Shown("{" + x + "}"))
                        )
                    )
                );
            var fromDate = docs.Where((d, i) => what.PeriodFromDate(d, afterwards[i])).Select(d => Docs.IndexOf(d) + 1).ToArray();
            if (fromDate.Length > 0)
                notices.Add(
                    Lang.T(
                        "No period was read, so it comes from the date. Please check document {0}.",
                        string.Join(", ", fromDate.Take(8)) + (fromDate.Length > 8 ? " …" : "")
                    )
                );
            if (IsScanning && what.UsesCounter)
                notices.Add(
                    Lang.T(
                        "With {0} only these documents are changed, not the ones that arrive later.",
                        BulkEdit.Shown("{Zähler}")
                    )
                );
            if (what.UsesCounter && what.CounterByHand != null && what.CounterByHand.Next < what.CounterSeen)
                notices.Add(Lang.T("Numbers below {0} may already be used.", what.CounterSeen));
            if (reported != null)
                tell(reported, "#5B6472");
            else if (notices.Count > 0)
                tell(string.Join(" ", notices), "#A34E0E");
            else
                tell(
                    what.Fresh == null ? "" : Lang.T("Everything comes from the text again, even what you changed by hand."),
                    "#5B6472"
                );
        };
        show();

        // As long as pages are still being read, the preview fills up
        var clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        int lastUnread = unread();
        clock.Tick += (s, e) =>
        {
            int current = unread();
            if (current != lastUnread)
            {
                show();
                newValues();
            }
            lastUnread = current;
            if (current == 0 && !DrawDue)
            {
                clock.Stop();
                show();
                newValues();
            }
        };
        if (lastUnread > 0 || DrawDue)
            clock.Start();
        window.Closed += (s, e) => clock.Stop();
        // Another window may have given out numbers in the meantime
        window.Activated += (s, e) =>
        {
            int before = what.Counter;
            readCounter();
            if (what.Counter != before)
                show();
        };
        window.Loaded += (s, e) =>
        {
            FixWidth(fresh, readOutAgain, notNew);
            newValues = fixValues;
            newValues();
            nameField.Focus();
            nameField.CaretIndex = nameField.Text.Length;
        };
        return window;
    }
}
