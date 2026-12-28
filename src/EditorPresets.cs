// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Section "Vorschläge" of the settings: patterns for name and title, date, fixed values and rules, with the result right below
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

public partial class Editor
{
    // Apply everywhere, the defaults belong to the connection
    protected string namePattern = Presets.InitialName;
    protected string titlePattern = "";
    protected bool nameExact; // see Presets
    protected bool titleExact;
    string dateSource = Presets.DateText;
    Presets presets;

    void ReadPresetConfig()
    {
        namePattern = Value("vorschlagname", Presets.InitialName);
        titlePattern = Value("vorschlagtitel", "");
        var exact = Value("vorschlagzeitraum", "").Split(',');
        nameExact = exact.Contains("name");
        titleExact = exact.Contains("titel");
        dateSource = Value("vorschlagdatum", Presets.DateText);
    }

    void WritePresetConfig(Dictionary<string, string> fresh)
    {
        Action<string, string, string> set = (n, value, atStart) =>
        {
            fresh.Remove(n);
            if (value != atStart)
                fresh[n] = value;
        };
        set("vorschlagname", namePattern, Presets.InitialName);
        set("vorschlagtitel", titlePattern, "");
        set(
            "vorschlagzeitraum",
            string.Join(",", new[] { nameExact ? "name" : "", titleExact ? "titel" : "" }.Where(x => x != "")),
            ""
        );
        set("vorschlagdatum", dateSource, Presets.DateText);
    }

    // Always the same one as long as nothing changes: this is how a document knows whether it needs a new suggestion
    protected Presets CurrentPresets()
    {
        var v = Connections.Active;
        if (
            presets == null
            || presets.Verbindung != v.Id
            || presets.Vorgaben != v.Defaults
            || presets.Gemerkt != LearnedHere()
            || presets.Name != namePattern
            || presets.Titel != titlePattern
            || presets.Datum != dateSource
            || presets.NameGenau != nameExact
            || presets.TitelGenau != titleExact
        )
            presets = new Presets
            {
                Name = namePattern,
                Titel = titlePattern,
                Datum = dateSource,
                NameGenau = nameExact,
                TitelGenau = titleExact,
                Verbindung = v.Id,
                Vorgaben = v.Defaults,
                Gemerkt = LearnedHere(),
            };
        return presets;
    }

    Remembered.Learned[] learned; // as it is in the file for this connection, null = nothing
    string learnedFor; // null = read it again

    // Always the same one as long as nothing changes, see CurrentPresets
    Remembered.Learned[] LearnedHere()
    {
        string id = Connections.Active.Id;
        if (learnedFor != id + ConfigFile)
        {
            learnedFor = id + ConfigFile;
            learned = RememberedValues.AllLearned().Where(x => x.Verbindung == id).ToArray();
            if (learned.Length == 0)
                learned = null;
        }
        return learned;
    }

    // Who the letters were from that are being sent. Applies to documents added from now on, the open ones do not change by themselves
    protected void LearnCorrespondents(IEnumerable<Doc> sent)
    {
        if (Connections.Active.Defaults.KorrespondentArt != Defaults.Text)
            return;
        var fresh = sent.Where(d =>
                d.LastSuggestion.CanLearn(
                    d.Visible.Select(x => x.Content).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? "",
                    d.Correspondent
                )
            )
            .Select(d => new Remembered.Learned
            {
                Verbindung = Connections.Active.Id,
                Art = d.LastSuggestion.Art,
                Korrespondent = d.Correspondent,
            })
            .ToArray();
        if (fresh.Length == 0)
            return;
        RememberedValues.Learn(fresh);
        learnedFor = null;
    }

    void AssignPresets(Doc d)
    {
        if (d.Presets == null || d.Presets.Verbindung != Connections.Active.Id)
            d.Presets = CurrentPresets();
    }

    // What the settings show before it is applied
    public class PresetInput
    {
        public string Name;
        public string Title;
        public string Date;
        public bool NameExact;
        public bool TitleExact;
        public Dictionary<string, Defaults> Defaults; // per id of the connection
        public Remembered.Counter Counter; // where it is now, null = could not be read
        public Remembered.Counter CounterByHand; // the user changed it, otherwise null
        public bool CounterWrong; // what is entered is not a number
        public bool OpenToo; // also for all open documents right away
        public bool OpenTooByHand; // the user set or cleared the check mark
        public Remembered.Learned[] Learned = new Remembered.Learned[0]; // all connections
        public List<Remembered.Learned> Unlearned = new List<Remembered.Learned>(); // deleted by the user
        public Action Show; // Renew the preview as long as the section is open
    }

    public PresetInput PresetsNow()
    {
        return new PresetInput
        {
            Name = namePattern,
            Title = titlePattern,
            Date = dateSource,
            NameExact = nameExact,
            TitleExact = titleExact,
            Defaults = Connections.All.ToDictionary(x => x.Id, x => x.Defaults),
        };
    }

    // Does this differ from what applies right now?
    bool PresetsDiffer(PresetInput a)
    {
        return (a.Name.Trim() == "" ? Presets.InitialName : a.Name.Trim()) != namePattern
            || a.Title.Trim() != titlePattern
            || a.Date != dateSource
            || a.NameExact != nameExact
            || a.TitleExact != titleExact
            || a.Unlearned.Count > 0
            || Connections.All.Any(v =>
                a.Defaults.ContainsKey(v.Id) && a.Defaults[v.Id].Clean().Content() != v.Defaults.Clean().Content()
            );
    }

    // null = fine
    static string PresetError(PresetInput a)
    {
        return Presets.Error(a.Name, false)
            ?? Presets.Error(a.Title, true)
            ?? (a.CounterWrong ? Lang.T("Please enter a number at “Next counter”, for example 0001.") : null)
            ?? a.Defaults.Values.Select(x => x.Clean())
                .SelectMany(x => x.Eigene.Concat(x.Geaendert ?? new Rule[0]))
                .Select(x => x.Error())
                .FirstOrDefault(x => x != null);
    }

    void ReadCounter(PresetInput a)
    {
        try
        {
            a.Counter = RememberedValues.State();
        }
        catch (Exception)
        {
            a.Counter = null;
        }
    }

    // The counter is the same for all windows and "Edit many". null = applied or unchanged, otherwise what is wrong
    string TakeCounter(PresetInput a)
    {
        if (a.CounterByHand == null)
            return null;
        try
        {
            if (!RememberedValues.GoOnWith(a.CounterByHand, a.Counter == null ? 0 : a.Counter.Next))
            {
                ReadCounter(a);
                a.Show();
                return Lang.T(
                    "The counter has moved on\n\nAnother window has used numbers in the meantime. Please check the next number."
                );
            }
        }
        catch (Exception e)
        {
            return Lang.T("The settings could not be saved: {0}", e.Message);
        }
        a.Counter = a.CounterByHand;
        a.CounterByHand = null;
        return null;
    }

    // null = applied and saved, otherwise what is wrong. openToo: also for all open documents right away
    public string TakePresets(PresetInput a, bool openToo)
    {
        string error = PresetError(a);
        if (error != null)
            return error;
        var before = PresetsNow();
        Action<PresetInput> set = x =>
        {
            namePattern = x.Name.Trim() == "" ? Presets.InitialName : x.Name.Trim();
            titlePattern = x.Title.Trim();
            dateSource = x.Date;
            nameExact = x.NameExact && namePattern != Presets.InitialName;
            titleExact = x.TitleExact && titlePattern != "";
            foreach (var v in Connections.All.Where(v => x.Defaults.ContainsKey(v.Id)))
                v.Defaults = x.Defaults[v.Id].Clean();
        };
        set(a);
        try
        {
            var everything = Current();
            Connections.Apply(everything.Connections, ConnectionsPath, () => WriteConfig(everything));
            if (a.Unlearned.Count > 0)
            {
                RememberedValues.Unlearn(a.Unlearned);
                a.Unlearned.Clear();
                learnedFor = null;
            }
        }
        catch (Exception e)
        {
            set(before);
            return Lang.T("The settings could not be saved: {0}", e.Message);
        }
        if (openToo)
            ApplyPresets();
        return null;
    }

    Doc[] OpenDocs()
    {
        return Docs.Where(x => !x.IsSent).ToArray();
    }

    // What was changed by hand stays, "Rückgängig" brings everything back
    void ApplyPresets()
    {
        var pendingOnes = OpenDocs();
        if (pendingOnes.Length == 0)
            return;
        RememberWithFields(Lang.T("Suggestions applied"));
        foreach (var d in pendingOnes)
            d.Presets = null;
        Draw();
        Report(Lang.T("Suggestions renewed. What you changed by hand stays. “Undo” brings back the old ones."));
    }

    // ---------- Settings ----------

    const double PresetsLeft = 120; // this is how wide the labels are

    static StackPanel Box(Panel destination, string title)
    {
        var inner = new StackPanel();
        destination.Children.Add(
            new TextBlock
            {
                Text = title,
                FontSize = 17,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 6),
            }
        );
        destination.Children.Add(
            new Border
            {
                Background = Brushes.White,
                BorderBrush = Hue("#D7DAE0"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(14, 12, 14, 8),
                Margin = new Thickness(0, 0, 0, 14),
                Child = inner,
            }
        );
        return inner;
    }

    static void BoxRow(Panel box, string name, FrameworkElement content)
    {
        var line = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        line.Children.Add(
            new TextBlock
            {
                Text = name,
                Width = PresetsLeft,
                VerticalAlignment = VerticalAlignment.Center,
            }
        );
        line.Children.Add(content);
        box.Children.Add(line);
    }

    // Gray text as long as the field is empty
    static Grid WithHint(TextBox field, string text)
    {
        var empty = new TextBlock
        {
            Text = text,
            Foreground = Hue("#8A93A1"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(9, 0, 9, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
            IsHitTestVisible = false,
        };
        Action show = () => empty.Visibility = field.Text == "" ? Visibility.Visible : Visibility.Hidden;
        field.TextChanged += (s, e) => show();
        show();
        var both = new Grid();
        both.Children.Add(field);
        both.Children.Add(empty);
        return both;
    }

    // Typing narrows the list down to what fits; opened with the arrow it shows everything
    protected static ComboBox NameBox(string[] list, string value, Action<string> setter)
    {
        list = list.ToArray(); // the filter belongs to the list, so every field needs its own
        var c = new ComboBox
        {
            IsEditable = true,
            IsTextSearchEnabled = false,
            StaysOpenOnEdit = true,
            ItemsSource = list,
            Text = value,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        bool filtering = false;
        c.AddHandler(
            TextBoxBase.TextChangedEvent,
            new TextChangedEventHandler(
                (s, e) =>
                {
                    if (filtering)
                        return;
                    var field = e.OriginalSource as TextBox;
                    // not if it was filled in or chosen from the list
                    if (field != null && field.IsKeyboardFocused && !c.Text.Equals(c.SelectedItem))
                    {
                        filtering = true;
                        Narrow(c, field, list);
                        filtering = false;
                    }
                    setter(c.Text.Trim());
                }
            )
        );
        c.DropDownOpened += (s, e) =>
        {
            if (!filtering)
                c.Items.Filter = null; // with the arrow: everything
        };
        c.DropDownClosed += (s, e) =>
        {
            if (!c.IsDropDownOpen) // comes late, the next letter may have opened it again
                c.Items.Filter = null;
        };
        return c;
    }

    static void Narrow(ComboBox c, TextBox field, string[] list)
    {
        string text = field.Text;
        int caret = field.CaretIndex;
        string part = text.Trim();
        Predicate<object> fits = x => part == "" || ((string)x).IndexOf(part, StringComparison.CurrentCultureIgnoreCase) >= 0;
        c.SelectedIndex = -1; // otherwise the field is emptied when the chosen one no longer fits
        c.Items.Filter = fits;
        c.IsDropDownOpen =
            part == "" ? c.IsDropDownOpen : list.Any(x => fits(x) && !x.Equals(part, StringComparison.CurrentCultureIgnoreCase));
        // Opening selects the text and the next letter would replace it
        field.Text = text;
        field.Select(caret, 0);
    }

    // Box(…) has just created this one: button to the right of its heading
    static void SideTitle(Panel destination, StackPanel box, Button button)
    {
        int position = destination.Children.IndexOf((UIElement)box.Parent) - 1;
        var title = (FrameworkElement)destination.Children[position];
        destination.Children.RemoveAt(position);
        var line = new DockPanel { Margin = title.Margin };
        title.Margin = new Thickness(0);
        title.VerticalAlignment = VerticalAlignment.Center;
        ((Panel)button.Parent).Children.Remove(button);
        button.Padding = new Thickness(10, 4, 10, 4);
        button.Margin = new Thickness(0);
        ToolTipService.SetShowOnDisabled(button, true);
        DockPanel.SetDock(button, Dock.Right);
        line.Children.Add(button);
        line.Children.Add(title);
        destination.Children.Insert(position, line);
    }

    // Typing as on the document. What does not exist in this connection is gray with this note; null = may be new
    FrameworkElement ChooseTags(Connection v, string[] tags, double width, string missingText, Action<string[]> setter)
    {
        var d = new Doc { Tags = tags.ToList() }; // the field works on a document
        TextBox inputBox;
        var field = TagField(
            d,
            width,
            () => setter(d.Tags.ToArray()),
            out inputBox,
            all: () => v.Service.Lists == null ? new string[0] : v.Service.Lists["tags"].Keys.ToArray(),
            missingText: missingText
        );
        return field;
    }

    // Rows of a list of rules; changes go straight into the rules
    static Remembered.Learned[] Remaining(PresetInput input, Connection v)
    {
        return input.Learned.Where(x => x.Verbindung == v.Id && !input.Unlearned.Contains(x)).ToArray();
    }

    // Button and list: which correspondent was sent with which kind, to look at and delete
    void LearnedRows(Panel buttons, Panel destination, PresetInput input, Connection v, Action show)
    {
        var list = new StackPanel { Margin = new Thickness(0, 4, 0, 0), Visibility = Visibility.Collapsed };
        destination.Children.Add(list);
        Button expand = null;
        Action fill = null;
        fill = () =>
        {
            var all = Remaining(input, v);
            expand.Content =
                Lang.T("Remembered correspondents ({0})", all.Length) + (list.Visibility == Visibility.Visible ? " ▴" : " ▾");
            list.Children.Clear();
            list.Children.Add(
                new TextBlock
                {
                    Text = Lang.T(
                        "If no correspondent is found in the text, the editor takes the one you sent this kind with before. Only if it was always the same one, and not for invoices and other letters that come from everybody."
                    ),
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Hue("#5B6472"),
                    Margin = new Thickness(0, 0, 0, 8),
                }
            );
            foreach (var x in all.OrderBy(x => x.Art, StringComparer.CurrentCultureIgnoreCase))
            {
                var one = x;
                bool several = all.Count(y => string.Equals(y.Art, x.Art, StringComparison.CurrentCultureIgnoreCase)) > 1;
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
                var delete = new Button
                {
                    Content = "✕",
                    ToolTip = Lang.T("Forget"),
                    Width = 28,
                    Padding = new Thickness(0, 4, 0, 4),
                    Background = Brushes.Transparent,
                    BorderBrush = Brushes.Transparent,
                };
                AutomationProperties.SetName(delete, Lang.T("Forget") + ": " + x.Art + " → " + x.Korrespondent);
                delete.Click += (s, e) =>
                {
                    input.Unlearned.Add(one);
                    fill();
                    show();
                };
                DockPanel.SetDock(delete, Dock.Right);
                row.Children.Add(delete);
                row.Children.Add(
                    new TextBlock
                    {
                        Text =
                            x.Art
                            + " → "
                            + x.Korrespondent
                            + "  ·  "
                            + x.Anzahl
                            + "×"
                            + (several ? "  ·  " + Lang.T("several, so none is suggested") : ""),
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        VerticalAlignment = VerticalAlignment.Center,
                    }
                );
                list.Children.Add(row);
            }
            if (all.Length == 0)
                list.Children.Add(
                    new TextBlock { Text = Lang.T("Nothing remembered yet. This fills up by itself when sending.") }
                );
            else
                AddButton(
                    list,
                    Lang.T("Forget all"),
                    "",
                    () =>
                    {
                        input.Unlearned.AddRange(all);
                        fill();
                        show();
                    }
                ).HorizontalAlignment = HorizontalAlignment.Left;
        };
        expand = AddButton(
            buttons,
            "",
            Lang.T("View and delete"),
            () =>
            {
                list.Visibility = list.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
                fill();
            }
        );
        fill();
    }

    void RuleRows(StackPanel destination, List<Rule> rules, Connection v, bool paperless, Action show, int focus = -1)
    {
        var same = StringComparer.CurrentCultureIgnoreCase;
        Func<string, string[]> names = l => v.Service.Lists == null ? new string[0] : v.Service.Lists[l].Keys.ToArray();
        Func<string, string, bool> missing = (l, n) => n != "" && v.Service.Lists != null && !names(l).Contains(n, same);
        string missingText = Lang.T("Does not exist in this Paperless, so it is not suggested");
        double[] widths = paperless ? new[] { 1.8, 1.7, 1.35, 1.2, 1.4 } : new[] { 2.0, 1.7, 1.4 };
        Func<Grid> grid = () =>
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            foreach (var b in widths)
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(b, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
            return g;
        };
        Action<Grid, FrameworkElement, int> into = (g, x, column) =>
        {
            Grid.SetColumn(x, column);
            x.VerticalAlignment = VerticalAlignment.Top; // several tags make the row higher, but not the other fields
            g.Children.Add(x);
        };
        destination.Children.Clear();
        if (rules.Count == 0)
            return;
        var header = grid();
        var headings = new[]
        {
            Lang.T("Found in the text"),
            Lang.T("Kind"),
            Lang.T("Correspondent"),
            Lang.T("Type"),
            Lang.T("Tags"),
        };
        for (int i = 0; i < widths.Length; i++)
            into(
                header,
                new TextBlock
                {
                    Text = headings[i],
                    FontSize = 12,
                    Foreground = Hue("#5B6472"),
                },
                i
            );
        destination.Children.Add(header);
        for (int i = 0; i < rules.Count; i++)
        {
            int number = i;
            var r = rules[i];
            var g = grid();
            var edge = new Thickness(0, 0, 6, 0);
            var word = new TextBox
            {
                Text = r.Wort,
                Padding = new Thickness(5, 4, 5, 4),
                Margin = edge,
                ToolTip = Lang.T(
                    "For example: warranty, guarantee\n\nSeparated by commas, one of them is enough. Upper and lower case do not matter.\n* stands for the rest of a word: insur* also finds “insurance”\n… stands for a few words in between: notice … tax"
                ),
            };
            word.TextChanged += (s, e) =>
            {
                r.Wort = word.Text;
                show();
            };
            into(g, word, 0);
            var kind = new TextBox
            {
                Text = r.Art,
                Padding = new Thickness(5, 4, 5, 4),
                Margin = edge,
                ToolTip = Lang.T(
                    "Used as {0} in name and title, for example “Warranty” or “Medical report”. Empty = the rule only fills in the rest",
                    BulkEdit.Shown("{Art}")
                ),
            };
            kind.TextChanged += (s, e) =>
            {
                r.Art = kind.Text;
                show();
            };
            into(g, kind, 1);
            Func<string, string, Action<string>, ComboBox> choice = (l, value, setter) =>
            {
                ComboBox c = null;
                Action colorize = () =>
                {
                    bool gone = missing(l, c.Text.Trim());
                    c.Foreground = Hue(gone ? "#8A93A1" : "#1B2430");
                    c.ToolTip = gone ? missingText : Lang.T("Empty = this rule leaves it as it is");
                };
                c = NameBox(
                    names(l),
                    value,
                    t =>
                    {
                        setter(t);
                        colorize();
                        show();
                    }
                );
                c.Margin = edge;
                colorize();
                return c;
            };
            into(g, choice("correspondents", r.Korrespondent, t => r.Korrespondent = t), 2);
            if (paperless)
            {
                into(g, choice("document_types", r.Typ, t => r.Typ = t), 3);
                var tags = ChooseTags(
                    v,
                    r.Tags,
                    120,
                    missingText,
                    x =>
                    {
                        r.Tags = x;
                        show();
                    }
                );
                tags.Width = double.NaN; // as wide as the column
                tags.Margin = edge;
                into(g, tags, 4);
            }
            var atEnd = new StackPanel { Orientation = Orientation.Horizontal };
            Action<string, string, bool, Action> small = (t, tip, on, run) =>
            {
                var b = AddButton(
                    atEnd,
                    t,
                    tip,
                    () =>
                    {
                        run();
                        RuleRows(destination, rules, v, paperless, show);
                        show();
                    }
                );
                Flat(b).Padding = new Thickness(0);
                b.Width = b.Height = 28;
                b.MinHeight = 0;
                b.Margin = new Thickness(0);
                b.IsEnabled = on;
            };
            small(
                "↑",
                Lang.T("Move up. If several rules match, the upper one counts"),
                number > 0,
                () =>
                {
                    rules.RemoveAt(number);
                    rules.Insert(number - 1, r);
                }
            );
            small("✕", Lang.T("Delete rule"), true, () => rules.RemoveAt(number));
            var further = RuleDetails(r, paperless, show);
            further.Visibility =
                !string.IsNullOrEmpty(r.Ersatz) || !string.IsNullOrEmpty(r.Titel) ? Visibility.Visible : Visibility.Collapsed;
            var expand = AddButton(
                atEnd,
                "⋯",
                Lang.T("What to do without a period, title of its own"),
                () => further.Visibility = further.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible
            );
            Flat(expand).Padding = new Thickness(0);
            expand.Width = expand.Height = 28;
            expand.MinHeight = 0;
            expand.Margin = new Thickness(0);
            into(g, atEnd, widths.Length);
            destination.Children.Add(g);
            destination.Children.Add(further);
            if (number == focus)
                word.Loaded += (s, e) => word.Focus();
        }
    }

    // Second line of a rule, only there if it is used or opened
    FrameworkElement RuleDetails(Rule r, bool paperless, Action show)
    {
        var line = new WrapPanel { Margin = new Thickness(12, 0, 0, 8) };
        var values = new[] { "", Rule.MonthOfDate, Rule.MonthBefore, Rule.YearOfDate };
        var instead = new ComboBox
        {
            ItemsSource = new[]
            {
                Lang.T("Leave empty"),
                Lang.T("Month of the date"),
                Lang.T("Month before the date"),
                Lang.T("Year of the date"),
            },
            SelectedIndex = Math.Max(0, Array.IndexOf(values, r.Ersatz ?? "")),
            Width = 190,
            Margin = new Thickness(0, 0, 16, 0),
            ToolTip = Lang.T(
                "For {0}, if the letter does not say clearly which period it is for. “Month before the date” fits if the bill always comes a month later",
                BulkEdit.Shown("{Zeitraum}")
            ),
        };
        AutomationProperties.SetName(instead, Lang.T("If no period is found"));
        instead.SelectionChanged += (s, e) =>
        {
            r.Ersatz = values[instead.SelectedIndex];
            show();
        };
        line.Children.Add(FieldLabel(Lang.T("If no period is found")));
        line.Children.Add(instead);
        if (!paperless)
            return line; // there are no titles then
        var title = new TextBox
        {
            Text = BulkEdit.Shown(r.Titel ?? ""),
            Width = 230,
            Padding = new Thickness(5, 4, 5, 4),
            ToolTip = Lang.T(
                "Instead of the title pattern above, for example {0}. Empty = as above",
                BulkEdit.Shown("{Art} {Zeitraum Jahr} {Lage}")
            ),
        };
        AutomationProperties.SetName(title, Lang.T("Title of its own"));
        title.TextChanged += (s, e) =>
        {
            r.Titel = BulkEdit.Saved(title.Text);
            show();
        };
        line.Children.Add(FieldLabel(Lang.T("Title of its own")));
        line.Children.Add(title);
        return line;
    }

    // The document the preview starts with: the one being typed in, the marked one or the topmost visible one
    protected Doc PreviewDoc()
    {
        var pendingOnes = OpenDocs();
        var d = CurrentDoc() ?? pendingOnes.FirstOrDefault(x => x.Pages.Any(selected.Contains));
        if (d == null && !asList)
        {
            var shown = Docs.Where(DocShown).ToArray();
            for (int i = 0; d == null && i < shown.Length && i < list.Children.Count; i++)
            {
                var space = LayoutInformation.GetLayoutSlot((FrameworkElement)list.Children[i]);
                if (space.Bottom > view.VerticalOffset + 60)
                    d = shown[i];
            }
        }
        return pendingOnes.Contains(d) ? d : pendingOnes.FirstOrDefault();
    }

    static Doc ExampleDoc()
    {
        return new Doc
        {
            Pages =
            {
                new Page
                {
                    Content =
                        "Stadtwerke Musterstadt\nMusterstadt, 16.12.2024\nBetreff: Jahresabrechnung 2023\n"
                        + "Sehr geehrte Damen und Herren, anbei erhalten Sie Ihre Rechnung.",
                },
            },
        };
    }

    // Only changes the input. Can be called again if there are other connections or lists
    void PresetsSection(SettingsSection b, PresetInput input)
    {
        var content = b.Page;
        content.Children.Clear();
        input.Defaults = Connections.All.ToDictionary(
            x => x.Id,
            x => (input.Defaults.ContainsKey(x.Id) ? input.Defaults[x.Id] : x.Defaults).Clean() // a copy of its own for editing
        );
        var v = Connections.Active;
        bool paperless = Connections.All.Any(x => x.Service.Url != "");
        Action show = () => { };

        // name, title, date
        var box = Box(content, paperless ? Lang.T("Name, title and date") : Lang.T("Name"));
        Func<string, string, string, Action<string>, TextBox> patternField = (name, value, empty, setter) =>
        {
            var field = new TextBox { Text = BulkEdit.Shown(value), Padding = new Thickness(5, 4, 5, 4) };
            BoxRow(box, name, WithHint(field, empty));
            field.TextChanged += (s, e) =>
            {
                setter(BulkEdit.Saved(field.Text));
                show();
            };
            return field;
        };
        var nameField = patternField(
            Lang.T("Name"),
            input.Name,
            Lang.T("Empty = {0}", BulkEdit.Shown(Presets.InitialName)),
            t =>
            {
                input.Name = t;
                input.NameExact = nameExact || t.Trim() != namePattern;
            }
        );
        var lastValue = nameField;
        nameField.GotKeyboardFocus += (s, e) => lastValue = nameField;
        TextBox titleField = null;
        if (paperless)
        {
            titleField = patternField(
                Lang.T("Title"),
                input.Title,
                Lang.T("Empty = taken from the name, without date and correspondent"),
                t =>
                {
                    input.Title = t;
                    input.TitleExact = titleExact || t.Trim() != titlePattern;
                }
            );
            titleField.ToolTip = Lang.T("Title in Paperless. Follows by itself when you change something in the document");
            titleField.GotKeyboardFocus += (s, e) => lastValue = titleField;
        }
        var buttonsFor = new Dictionary<string, Button>(); // placeholder -> button
        Func<string, IEnumerable<string>, WrapPanel> group = (title, names) =>
        {
            var row = PlaceholderButtons(
                names,
                x =>
                {
                    var field = x == "{Name}" ? titleField : lastValue;
                    field.Focus();
                    return field;
                },
                buttonsFor
            );
            BoxRow(box, title, row);
            return row;
        };
        group(
            Lang.T("From text"),
            new[] { "Name" }.Concat(Presets.ForName.Except(BulkEdit.Numbers)).Where(x => paperless || x != "Typ" && x != "Name")
        );
        var counter = CounterField(group(Lang.T("Numbers"), Presets.ForName.Intersect(BulkEdit.Numbers)));
        if (input.CounterByHand == null)
            ReadCounter(input);
        input.Learned = RememberedValues.AllLearned();
        input.CounterWrong = false;
        var nextCounter = input.CounterByHand ?? input.Counter;
        counter.Text = nextCounter == null ? "" : nextCounter.ToString();
        counter.TextChanged += (s, e) =>
        {
            input.CounterByHand = Remembered.Counter.FromText(counter.Text);
            input.CounterWrong = input.CounterByHand == null;
            if (input.Counter != null && counter.Text.Trim() == input.Counter.ToString())
                input.CounterByHand = null;
            show();
        };
        var dateValues = new[] { Presets.DateText, Presets.DateScan, Presets.DateEmpty };
        var date = new ComboBox
        {
            ItemsSource = new[] { Lang.T("From the text"), Lang.T("Day it was scanned or opened"), Lang.T("Leave empty") },
            SelectedIndex = Math.Max(0, Array.IndexOf(dateValues, input.Date)),
            Padding = new Thickness(5),
        };
        date.SelectionChanged += (s, e) =>
        {
            input.Date = dateValues[date.SelectedIndex];
            show();
        };
        BoxRow(box, Lang.T("Date"), date);
        Action recommend = null;
        var recommended = AddButton(
            new StackPanel(),
            paperless ? Lang.T("Recommended for Paperless") : Lang.T("Recommended"),
            (
                paperless
                    ? Lang.T(
                        "Sets name and title to the recommended patterns and everything else to “From the text”. The title leaves out date and correspondent, because Paperless has its own fields for them. Rules and “Always add” stay"
                    )
                    : Lang.T("Sets the name to the recommended pattern and the date to “From the text”")
            )
                + "\n\n"
                + Lang.T("Name")
                + ": "
                + BulkEdit.Shown(Presets.RecommendedName)
                + (paperless ? "\n" + Lang.T("Title") + ": " + BulkEdit.Shown(Presets.RecommendedTitle) : ""),
            () => recommend()
        );
        SideTitle(content, box, recommended);

        // per connection
        var perConnection = new StackPanel();
        List<Rule> own = null;
        List<Rule> builtInRules = null; // null = not expanded yet
        Action remember = () =>
        {
            var x = input.Defaults[v.Id];
            x.Eigene = own.ToArray();
            if (builtInRules != null)
                x.Geaendert = builtInRules.ToArray();
        };
        Action fill = null;
        if (Connections.Several)
        {
            var choice = new ComboBox
            {
                ItemsSource = Connections.All.Select(x => x.DisplayName).ToArray(),
                SelectedIndex = Array.IndexOf(Connections.All, v),
                Padding = new Thickness(5),
                Width = 320,
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            choice.SelectionChanged += (s, e) =>
            {
                v = Connections.All[choice.SelectedIndex];
                fill();
                show();
            };
            BoxRow(content, Lang.T("The following applies to"), choice);
            ((TextBlock)((DockPanel)choice.Parent).Children[0]).Width = 150;
        }
        content.Children.Add(perConnection);
        fill = () =>
        {
            perConnection.Children.Clear();
            var x = input.Defaults[v.Id];
            Func<string, string[]> names = l => v.Service.Lists == null ? new string[0] : v.Service.Lists[l].Keys.ToArray();
            if (paperless)
            {
                var fields = Box(perConnection, Lang.T("Correspondent, type and tags"));
                var kinds = new[] { Defaults.Text, Defaults.Fixed, Defaults.Empty };
                Action<string, string, string, string, Action<string>, Action<string>> field = (
                    name,
                    l,
                    sourceText,
                    value,
                    setSource,
                    setValue
                ) =>
                {
                    var fixedValue = NameBox(
                        names(l),
                        value,
                        t =>
                        {
                            setValue(t);
                            show();
                        }
                    );
                    fixedValue.Margin = new Thickness(8, 0, 0, 0);
                    fixedValue.ToolTip = Lang.T("Choose or type. New names are created when sending, after asking you");
                    var choice = new ComboBox
                    {
                        ItemsSource = new[] { Lang.T("Suggest from the text"), Lang.T("Always the same"), Lang.T("Leave empty") },
                        SelectedIndex = Math.Max(0, Array.IndexOf(kinds, sourceText)),
                        Padding = new Thickness(5),
                        Width = 250,
                    };
                    Action visible = () =>
                        fixedValue.Visibility = choice.SelectedIndex == 1 ? Visibility.Visible : Visibility.Hidden;
                    visible();
                    choice.SelectionChanged += (s, e) =>
                    {
                        setSource(kinds[choice.SelectedIndex]);
                        visible();
                        if (choice.SelectedIndex == 1)
                            fixedValue.Focus();
                        show();
                    };
                    var line = new DockPanel();
                    line.Children.Add(choice);
                    line.Children.Add(fixedValue);
                    BoxRow(fields, name, line);
                };
                field(
                    Lang.T("Correspondent"),
                    "correspondents",
                    x.KorrespondentArt,
                    x.Korrespondent,
                    t => x.KorrespondentArt = t,
                    t => x.Korrespondent = t
                );
                field(Lang.T("Type"), "document_types", x.TypArt, x.Typ, t => x.TypArt = t, t => x.Typ = t);
                var tagKinds = new[] { Defaults.Text, Defaults.Empty };
                var tagChoice = new ComboBox
                {
                    ItemsSource = new[] { Lang.T("Suggest from the text"), Lang.T("Do not suggest") },
                    SelectedIndex = Math.Max(0, Array.IndexOf(tagKinds, x.TagsArt)),
                    Padding = new Thickness(5),
                    Width = 250,
                };
                tagChoice.SelectionChanged += (s, e) =>
                {
                    x.TagsArt = tagKinds[tagChoice.SelectedIndex];
                    show();
                };
                var always = ChooseTags(
                    v,
                    x.TagsImmer,
                    300,
                    null,
                    t =>
                    {
                        x.TagsImmer = t;
                        show();
                    }
                );
                always.HorizontalAlignment = HorizontalAlignment.Left;
                var tagRow = new DockPanel();
                tagRow.Children.Add(tagChoice);
                var alwaysText = FieldLabel(Lang.T("Always add"));
                alwaysText.Margin = new Thickness(14, 0, 8, 0);
                tagRow.Children.Add(alwaysText);
                tagRow.Children.Add(always);
                BoxRow(fields, Lang.T("Tags"), tagRow);
            }

            var rules = Box(perConnection, Lang.T("Rules"));
            own = x.Eigene.ToList();
            builtInRules = null;
            Action changed = () =>
            {
                remember();
                show();
            };
            rules.Children.Add(
                new TextBlock
                {
                    Text = Lang.T("If a word is on the first page, the editor fills in the rest. Your own rules come first."),
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Hue("#5B6472"),
                    Margin = new Thickness(0, 0, 0, 8),
                }
            );
            var ownRows = new StackPanel();
            rules.Children.Add(ownRows);
            RuleRows(ownRows, own, v, paperless, changed);
            var bottom = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            rules.Children.Add(bottom);
            AddButton(
                bottom,
                Lang.T("New rule"),
                Lang.T("For example: if “warranty” is in the text, use the kind “Warranty” and the tag “Household”"),
                () =>
                {
                    own.Insert(0, new Rule());
                    RuleRows(ownRows, own, v, paperless, changed, 0);
                    changed();
                }
            );
            var list = new StackPanel { Margin = new Thickness(0, 4, 0, 0), Visibility = Visibility.Collapsed };
            rules.Children.Add(list);
            Button expand = null;
            Button back = null;
            Action label = () =>
            {
                bool open = list.Visibility == Visibility.Visible;
                int total = builtInRules != null ? builtInRules.Count : x.CurrentBuiltIn().Length;
                expand.Content = Lang.T("Built-in rules ({0})", total) + (open ? " ▴" : " ▾");
                back.Visibility = x.Clean().Geaendert != null ? Visibility.Visible : Visibility.Hidden;
            };
            Action withChanged = () =>
            {
                changed();
                label();
            };
            expand = AddButton(
                bottom,
                "",
                Lang.T("View and change"),
                () =>
                {
                    if (builtInRules == null)
                    {
                        builtInRules = x.CurrentBuiltIn().Select(r => r.Copy()).ToList();
                        RuleRows(list, builtInRules, v, paperless, withChanged);
                    }
                    list.Visibility = list.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
                    label();
                }
            );
            if (paperless)
                LearnedRows(bottom, rules, input, v, show);
            back = AddButton(
                bottom,
                Lang.T("Reset built-in rules"),
                Lang.T("Back to default. Your own rules stay"),
                () =>
                {
                    x.Geaendert = null;
                    builtInRules = x.CurrentBuiltIn().Select(r => r.Copy()).ToList();
                    RuleRows(list, builtInRules, v, paperless, withChanged);
                    withChanged();
                }
            );
            foreach (Button k in bottom.Children)
                k.Padding = new Thickness(10, 4, 10, 4);
            label();
        };
        fill();
        recommend = () =>
        {
            remember();
            nameField.Text = BulkEdit.Shown(Presets.RecommendedName);
            input.NameExact = true;
            date.SelectedIndex = 0;
            if (paperless)
            {
                titleField.Text = BulkEdit.Shown(Presets.RecommendedTitle);
                input.TitleExact = true;
                var x = input.Defaults[v.Id];
                x.KorrespondentArt = x.TypArt = x.TagsArt = Defaults.Text;
                fill();
            }
            show();
        };
        Func<bool> isRecommended = () =>
        {
            var x = input.Defaults[v.Id];
            return input.Name.Trim() == Presets.RecommendedName
                && input.NameExact
                && input.Date == Presets.DateText
                && (
                    !paperless
                    || input.Title.Trim() == Presets.RecommendedTitle
                        && input.TitleExact
                        && new[] { x.KorrespondentArt, x.TypArt, x.TagsArt }.All(y => y == Defaults.Text)
                );
        };

        // Fixed at the bottom: the preview
        var footer = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
        var pendingOnes = OpenDocs();
        var shown = PreviewDoc();
        var example = ExampleDoc();
        var preview = new StackPanel();
        footer.Children.Add(
            new Border
            {
                Background = Hue("#E8F0FD"),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(14, 8, 14, 8),
                Child = preview,
            }
        );
        var headerLine = new DockPanel { LastChildFill = false, Height = 28 };
        preview.Children.Add(headerLine);
        var headerText = new TextBlock { FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        headerLine.Children.Add(headerText);
        if (pendingOnes.Length > 1)
            foreach (int direction in new[] { 1, -1 })
            {
                int r = direction;
                var k = AddButton(
                    headerLine,
                    r > 0 ? "→" : "←",
                    r > 0 ? Lang.T("Next document") : Lang.T("Previous document"),
                    () =>
                    {
                        shown = pendingOnes[(Array.IndexOf(pendingOnes, shown) + r + pendingOnes.Length) % pendingOnes.Length];
                        show();
                    }
                );
                DockPanel.SetDock(k, Dock.Right);
                Flat(k).Padding = new Thickness(0);
                k.Width = 32;
                k.Height = 26;
                k.MinHeight = 0;
                k.Margin = new Thickness(0);
            }
        Func<string, TextBlock> lineText = name =>
        {
            var z = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
            var n = FieldLabel(name);
            n.Width = PresetsLeft - 8;
            z.Children.Add(n);
            var t = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
            z.Children.Add(t);
            preview.Children.Add(z);
            return t;
        };
        var suggestedName = lineText(Lang.T("Name"));
        suggestedName.FontWeight = FontWeights.SemiBold;
        var suggestedTitle = paperless ? lineText(Lang.T("Title")) : null;
        var suggestedFields = lineText(paperless ? Lang.T("Fields") : Lang.T("Date"));
        var suggestedByRule = lineText(Lang.T("Rule"));
        var notice = new TextBlock
        {
            Height = 20,
            Margin = new Thickness(0, 8, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        footer.Children.Add(notice);

        CheckBox also = null;
        bool byItself = false;
        if (pendingOnes.Length > 0)
        {
            also = new CheckBox
            {
                Content =
                    pendingOnes.Length == 1
                        ? Lang.T("Also for the open document")
                        : Lang.T("Also for the {0} open documents", pendingOnes.Length),
                ToolTip = Lang.T("What you changed by hand stays. “Undo” brings back the old suggestions"),
                IsChecked = input.OpenToo,
                Margin = new Thickness(0, 4, 0, 0),
            };
            RoutedEventHandler switched = (s, e) =>
            {
                input.OpenToo = also.IsChecked == true;
                input.OpenTooByHand |= !byItself;
            };
            also.Checked += switched;
            also.Unchecked += switched;
            footer.Children.Add(also);
        }
        b.Footer = footer;

        show = () =>
        {
            string error = PresetError(input);
            recommended.IsEnabled = !isRecommended();
            b.Problem(error);
            if (also != null && !input.OpenTooByHand)
            {
                byItself = true;
                also.IsChecked = PresetsDiffer(input);
                byItself = false;
            }
            notice.Foreground = Hue(error != null ? "#B8323F" : "#5B6472");
            if (error != null)
            {
                notice.Text = error;
                notice.ToolTip = error;
                return; // the last valid preview stays
            }
            var d = shown ?? example;
            var trial = new Doc
            {
                Pages = d.Pages,
                Presets = new Presets
                {
                    Name = input.Name.Trim() == "" ? Presets.InitialName : input.Name.Trim(),
                    Titel = input.Title.Trim(),
                    Datum = input.Date,
                    NameGenau = input.NameExact,
                    TitelGenau = input.TitleExact,
                    Vorgaben = input.Defaults[v.Id].Clean(),
                    Gemerkt = Remaining(input, v),
                },
            };
            Func<string, string[]> names = l => v.Service.Lists == null ? new string[0] : v.Service.Lists[l].Keys.ToArray();
            trial.RenewSuggestion(
                shown == null
                    ? names("correspondents").Concat(new[] { "Stadtwerke Musterstadt" }).ToArray()
                    : names("correspondents"),
                names("document_types"),
                names("tags"),
                v.Service.Url == ""
            );
            var s = trial.LastSuggestion;
            var next = input.CounterByHand ?? input.Counter;
            Func<string, string> withNumber = t => next == null ? t : BulkEdit.WithCounter(t, next.ToString());
            var values = new BulkEdit();
            if (next != null)
            {
                values.Counter = next.Next;
                values.Digits = next.Digits;
            }
            foreach (var k in buttonsFor)
            {
                string x = k.Key.Trim('{', '}');
                string tip = PlaceholderTip(x, true);
                if (x == "Zeitraum" && !(input.NameExact && input.TitleExact))
                    tip += "\n" + Lang.T("Earlier patterns keep using only the year of a bill until you change them");
                // without Paperless a correspondent from a rule is only in the name
                k.Value.ToolTip =
                    v.Service.Url == "" && (x == "Korrespondent" || x == "Typ")
                        ? tip
                        : tip + "\n\n" + ValueText(Lang.T("In the preview"), values, x, true, trial, 1, 1);
            }
            headerText.Text =
                shown == null ? Lang.T("Preview with a sample letter") : Lang.T("Preview: document {0}", Docs.IndexOf(shown) + 1);
            Action<TextBlock, string, string> set = (t, value, empty) =>
            {
                t.Text = value != "" ? value : empty;
                t.Foreground = Hue(value != "" ? "#1B2430" : "#8A93A1");
                t.ToolTip = value != "" ? value : null;
            };
            string noName =
                Presets.NeedsKind(trial.Presets.Name) && s.Art == ""
                    ? Lang.T("No suggestion, because no rule with a kind matches")
                    : Lang.T("No suggestion");
            set(suggestedName, withNumber(trial.Name), noName);
            if (suggestedTitle != null)
                set(suggestedTitle, withNumber(FileNames.TitleOf(trial, "")), Lang.T("No suggestion"));
            set(
                suggestedFields,
                string.Join(
                    "   ·   ",
                    new[] { FileNames.DateShown(trial.Date), trial.Correspondent, trial.Type, string.Join(", ", trial.Tags) }
                        .Take(paperless ? 4 : 1)
                        .Where(x => x != "")
                ),
                Lang.T("All empty")
            );
            set(
                suggestedByRule,
                string.Join("   ·   ", s.Regeln.Select(x => x.Art == "" ? x.Wort : x.Wort + " → " + x.Art)),
                Lang.T("None matches")
            );
            notice.Text = "";
            notice.ToolTip = null;
            var stays = shown == null ? new string[0] : ByHand(shown);
            if (input.CounterByHand != null && input.Counter != null && input.CounterByHand.Next < input.Counter.Next)
                notice.Text = Lang.T("Numbers below {0} may already be used.", input.Counter.Next);
            else if (stays.Length > 0)
                notice.Text = Lang.T("Changed by hand in this document and stays: {0}", string.Join(", ", stays));
            else if (paperless && v.Service.Lists == null)
                notice.Text = Lang.T(
                    "Not connected to Paperless right now, so correspondent, type and tags are missing in the preview."
                );
        };
        input.Show = show;
        show();
    }

    // Which fields no longer match the suggestion
    static string[] ByHand(Doc d)
    {
        var v = d.LastSuggestion;
        return new[]
        {
            d.Name != v.Name ? Lang.T("Name") : null,
            d.Title != "" ? Lang.T("Title") : null,
            d.Date != v.Datum ? Lang.T("Date") : null,
            d.Correspondent != v.Korrespondent ? Lang.T("Correspondent") : null,
            d.Type != v.Typ ? Lang.T("Type") : null,
            !d.Tags.SequenceEqual(v.Tags) ? Lang.T("Tags") : null,
        }
            .Where(x => x != null)
            .ToArray();
    }
}
