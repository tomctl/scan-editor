// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Window of the settings: sections on the left, content on the right, one "Übernehmen" for everything at the bottom.
// Every field writes straight into the input, so nothing is lost when switching. Only connections are saved at once
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Shapes;
using System.Windows.Threading;

public partial class Editor
{
    public const string SectionGeneral = "allgemein";
    public const string SectionScanning = "scannen";
    public const string SectionSaving = "speichern";
    public const string SectionPaperless = "paperless";
    public const string SectionSuggestions = "vorschlaege";
    public const string SectionUpdates = "updates";
    public const string SectionInfo = "info";
    protected string settingsSection = SectionGeneral; // last open

    // A section: the entry on the left, the page on the right, maybe with something below that stays when scrolling
    class SettingsSection
    {
        public readonly string Id;
        public readonly string Name;
        public readonly ListBoxItem Entry;
        public readonly StackPanel Page = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        public readonly DockPanel Space = new DockPanel { Visibility = Visibility.Collapsed };
        public Action Build; // when shown for the first time
        readonly ScrollViewer scroller;
        readonly Ellipse menuItem = new Ellipse
        {
            Width = 8,
            Height = 8,
            Fill = Hue("#B8323F"),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Hidden,
        };

        public SettingsSection(string id, string name)
        {
            Id = id;
            Name = name;
            var line = new DockPanel();
            DockPanel.SetDock(menuItem, Dock.Right);
            line.Children.Add(menuItem);
            line.Children.Add(new TextBlock { Text = name });
            Entry = new ListBoxItem { Content = line, Style = (Style)Application.Current.FindResource("bereich") };
            AutomationProperties.SetName(Entry, name);
            scroller = new ScrollViewer { Content = Page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Space.Children.Add(scroller);
        }

        public FrameworkElement Footer
        {
            set
            {
                Space.Children.Clear();
                DockPanel.SetDock(value, Dock.Bottom);
                Space.Children.Add(value);
                Space.Children.Add(scroller);
            }
        }

        // null = everything fine
        public void Problem(string reason)
        {
            menuItem.Visibility = reason == null ? Visibility.Hidden : Visibility.Visible;
            Entry.ToolTip = reason;
            AutomationProperties.SetHelpText(Entry, reason ?? "");
        }

        public void Show(bool on)
        {
            if (on && Build != null)
            {
                var b = Build;
                Build = null;
                b();
            }
            Space.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    // A row of the scanner choice. Properties, because WPF can only display those
    public class ScannerRow : INotifyPropertyChanged
    {
        public string Choice; // empty = automatic
        string text = "";
        string suffix = "";
        public event PropertyChangedEventHandler PropertyChanged;

        public string Text
        {
            get { return text; }
            set { Set(ref text, value, "Text"); }
        }
        public string Suffix // address, or that it does not answer
        {
            get { return suffix; }
            set { Set(ref suffix, value, "Suffix"); }
        }

        void Set(ref string field, string value, string name)
        {
            if (field == value)
                return;
            field = value;
            var p = PropertyChanged;
            if (p != null)
                p(this, new PropertyChangedEventArgs(name));
        }
    }

    // ---------- Building blocks ----------

    // Short explanation below a field. lines: this much space stays free, so nothing jumps when the text changes
    static TextBlock BoxNotice(Panel box, string text, int lines = 1)
    {
        var t = new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            FontSize = 12,
            Foreground = Hue("#5B6472"),
            Margin = new Thickness(PresetsLeft, -4, 0, 10),
            LineHeight = 17,
            MinHeight = 17 * lines,
        };
        box.Children.Add(t);
        return t;
    }

    static CheckBox BoxCheck(Panel box, string text, bool on, Action<bool> setter)
    {
        var c = new CheckBox
        {
            Content = text,
            IsChecked = on,
            Margin = new Thickness(PresetsLeft, 0, 0, 8),
        };
        c.Checked += (s, e) => setter(true);
        c.Unchecked += (s, e) => setter(false);
        box.Children.Add(c);
        return c;
    }

    static ComboBox BoxChoice(Panel box, string name, string[] texts, int number, Action<int> setter)
    {
        var c = new ComboBox
        {
            ItemsSource = texts,
            SelectedIndex = number,
            Padding = new Thickness(5),
        };
        c.SelectionChanged += (s, e) => setter(c.SelectedIndex);
        AutomationProperties.SetName(c, name);
        BoxRow(box, name, c);
        return c;
    }

    // Field with a button to the right of it
    Button WithButton(Panel box, string name, FrameworkElement field, string text, Action action)
    {
        var line = new DockPanel();
        var button = AddButton(line, text, null, action);
        button.Padding = new Thickness(10, 4, 10, 4);
        button.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(button, Dock.Right);
        line.Children.Add(field);
        BoxRow(box, name, line);
        AutomationProperties.SetName(field, name);
        return button;
    }

    // Only when nothing has come for a moment, for example while typing
    static Action Delayed(int ms, Action action)
    {
        var clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        clock.Tick += (s, e) =>
        {
            clock.Stop();
            action();
        };
        return () =>
        {
            clock.Stop();
            clock.Start();
        };
    }

    // ---------- Window ----------

    public Window SettingsWindow()
    {
        StackPanel gone;
        WrapPanel buttons;
        var window = Window(Lang.T("Settings (version {0})", AppVersion.Own), out gone, out buttons);
        gone.Children.Remove(buttons);
        window.SizeToContent = SizeToContent.Manual;
        window.ResizeMode = ResizeMode.CanResize;
        var space = SystemParameters.WorkArea;
        window.Width = Math.Min(space.Width, 1060);
        window.Height = Math.Min(space.Height, 760);
        window.MinWidth = Math.Min(space.Width, 940);
        window.MinHeight = Math.Min(space.Height, 480);

        var fresh = Current();
        var suggestions = PresetsNow();
        var general = new SettingsSection(SectionGeneral, Lang.T("General"));
        var scanning = new SettingsSection(SectionScanning, Lang.T("Scanning"));
        var saveThem = new SettingsSection(SectionSaving, Lang.T("Save"));
        var paperless = new SettingsSection(SectionPaperless, "Paperless");
        var suggestion = new SettingsSection(SectionSuggestions, Lang.T("Suggestions"));
        var updates = new SettingsSection(SectionUpdates, Lang.T("Updates"));
        var info = new SettingsSection(SectionInfo, Lang.T("Info"));
        var all = new[] { general, scanning, saveThem, paperless, suggestion, updates, info };

        var list = new ListBox
        {
            Width = 160,
            Margin = new Thickness(0, 0, 16, 0),
            Background = null,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        var content = new Grid();
        foreach (var x in all)
        {
            list.Items.Add(x.Entry);
            content.Children.Add(x.Space);
        }
        list.SelectionChanged += (s, e) =>
        {
            if (e.OriginalSource != list || list.SelectedIndex < 0)
                return;
            foreach (var x in all)
                x.Show(x.Entry == list.SelectedItem);
            settingsSection = all[list.SelectedIndex].Id;
        };
        Action<string> show = id => list.SelectedItem = (all.FirstOrDefault(x => x.Id == id) ?? general).Entry;

        var chooseMain = GeneralSection(general, fresh);
        ReportBox(general, fresh);
        ResetBox(general, window);
        ScanningSection(scanning, fresh, window);
        SavingSection(saveThem, fresh);
        Action buildSuggestion = () => PresetsSection(suggestion, suggestions);
        suggestion.Build = buildSuggestion;
        PaperlessSection(
            paperless,
            window,
            () =>
            {
                chooseMain();
                if (suggestions.Show == null)
                    return; // not looked at yet
                if (suggestion.Space.IsVisible)
                    suggestions.Show(); // do not replace it under the user's hands, they may be typing
                suggestion.Build = buildSuggestion; // when shown next time
            }
        );
        UpdateSection(updates, fresh, window);
        InfoSection(info, window);

        buttons.Margin = new Thickness(0, 14, 0, -6);
        Button ok = null;
        ok = AddButton(
            buttons,
            Lang.T("Apply"),
            null,
            async () =>
            {
                Action<string, string> wrong = (id, reason) =>
                {
                    show(id);
                    Notice(reason);
                };
                string x = PresetError(suggestions);
                if (x != null)
                {
                    wrong(SectionSuggestions, x);
                    return;
                }
                fresh.Folder = CleanFolder(fresh.Folder);
                if (fresh.Folder != TargetFolder) // a network drive may only answer after seconds
                {
                    string folder = fresh.Folder;
                    ok.IsEnabled = false;
                    fresh.FolderExists = await Task.Run(() => FolderIsThere(folder));
                    ok.IsEnabled = true;
                    if (!window.IsVisible)
                        return; // canceled in the meantime
                }
                var what = FindInvalid(fresh);
                if (what != null)
                {
                    wrong(what.Item1, what.Item2);
                    return;
                }
                x = TakeCounter(suggestions);
                if (x != null)
                {
                    wrong(SectionSuggestions, x);
                    return;
                }
                fresh.Connections = Current().Connections; // already saved
                fresh.Active = Connections.Active.Id;
                x = Apply(fresh);
                if (x == null)
                {
                    Report(Lang.T("Settings saved."));
                    if (suggestions.OpenToo || PresetsDiffer(suggestions))
                        x = TakePresets(suggestions, suggestions.OpenToo);
                }
                if (x != null)
                {
                    Notice(x);
                    return;
                }
                window.Tag = true;
                window.Close();
            }
        );
        AsMainButton(ok);
        AddButton(buttons, Lang.T("Cancel"), null, window.Close).IsCancel = true;

        var everything = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Bottom);
        DockPanel.SetDock(list, Dock.Left);
        everything.Children.Add(buttons);
        everything.Children.Add(list);
        everything.Children.Add(content);
        ((Border)window.Content).Child = everything;
        show(settingsSection);
        window.Loaded += (s, e) => ((ListBoxItem)list.SelectedItem).Focus();
        return window;
    }

    // Returns what to do after a change to the connections: with the first one the large button sends
    Action GeneralSection(SettingsSection b, SettingsInput fresh)
    {
        var box = Box(b.Page, b.Name);
        bool before = fresh.SavingIsMain;
        var choice = BoxChoice(
            box,
            Lang.T("Big button"),
            new[] { Lang.T("Send to Paperless"), Lang.T("Save") },
            fresh.SavingIsMain ? 1 : 0,
            number => fresh.SavingIsMain = number == 1
        );
        BoxNotice(
            box,
            Lang.T(
                "What you usually do at the end, no matter which Paperless. The other one stays next to it as a small button. Also applies to the button at each document."
            )
        );
        var codes = new[] { "" }.Concat(Lang.All.OrderBy(Lang.NameOf)).ToArray();
        BoxChoice(
            box,
            Lang.T("Language"),
            codes.Select(x => x == "" ? Lang.T("Automatic (like Windows)") : Lang.NameOf(x)).ToArray(),
            Math.Max(0, Array.IndexOf(codes, fresh.Language)),
            number => fresh.Language = codes[number]
        );
        return () =>
        {
            if (fresh.SavingIsMain == before)
                choice.SelectedIndex = SavingIsMain ? 1 : 0;
            before = SavingIsMain;
        };
    }

    void SavingSection(SettingsSection b, SettingsInput fresh)
    {
        var box = Box(b.Page, b.Name);
        var folder = new TextBox { Text = fresh.Folder, Padding = new Thickness(5) };
        WithButton(
            box,
            Lang.T("Folder"),
            folder,
            Lang.T("Choose …"),
            () =>
            {
                string x = ChooseFolder(Lang.T("Where should the PDFs be saved?"), folder.Text);
                if (x != null)
                    folder.Text = x;
            }
        );
        var notice = BoxNotice(box, "");
        notice.Foreground = Hue("#B8323F");
        Action mark = () => b.Problem(notice.Text != "" ? notice.Text : fresh.Properties.Error());
        int round = 0;
        Action lookUp = async () =>
        {
            int r = ++round;
            string which = CleanFolder(fresh.Folder);
            bool present = await Task.Run(() => FolderIsThere(which));
            if (r != round)
                return;
            notice.Text = present ? "" : Lang.T("This folder is not there right now.");
            mark();
        };
        var same = Delayed(400, lookUp);
        folder.TextChanged += (s, e) =>
        {
            fresh.Folder = folder.Text;
            round++; // what is still on the way no longer counts
            same();
        };
        lookUp();
        BoxCheck(box, Lang.T("Open the folder after saving"), fresh.Open, on => fresh.Open = on);
        BoxCheck(box, Lang.T("When sending to Paperless, also keep a copy here"), fresh.Copy, on => fresh.Copy = on);
        PropertiesBox(b, fresh, mark);
    }

    // What is written into the PDF itself. The fields are only there once it is on
    void PropertiesBox(SettingsSection b, SettingsInput fresh, Action mark)
    {
        var p = fresh.Properties;
        var box = Box(b.Page, Lang.T("PDF properties"));
        var details = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        Action show = null;
        Action switched = () =>
        {
            if (p.On && details.Children.Count == 0)
                PropertyFields(details, p, show);
            details.Visibility = p.On ? Visibility.Visible : Visibility.Collapsed;
            show();
        };
        BoxCheck(
            box,
            Lang.T("Write title, date and more into saved PDFs"),
            p.On,
            on =>
            {
                p.On = on;
                switched();
            }
        );
        BoxNotice(
            box,
            Lang.T(
                "Other programs show and find them, for example under “Properties”. Whoever gets the file can read them, too. Paperless does not need them."
            )
        );
        show = PropertyPreview(box, p, mark);
        box.Children.Add(details);
        switched();
    }

    // Fields and placeholders
    void PropertyFields(Panel details, PdfProperties p, Action show)
    {
        TextBox last = null;
        Action<string, string, Action<string>> row = (name, value, setter) =>
        {
            var field = new TextBox { Text = BulkEdit.Shown(value), Padding = new Thickness(5, 4, 5, 4) };
            AutomationProperties.SetName(field, name);
            BoxRow(details, name, WithHint(field, Lang.T("empty")));
            field.TextChanged += (s, e) =>
            {
                setter(BulkEdit.Saved(field.Text));
                show();
            };
            field.GotKeyboardFocus += (s, e) => last = field;
            last = last ?? field;
        };
        row(Lang.T("Title"), p.Title, t => p.Title = t);
        row(Lang.T("Author"), p.Author, t => p.Author = t);
        row(Lang.T("Subject"), p.Subject, t => p.Subject = t);
        row(Lang.T("Keywords"), p.Keywords, t => p.Keywords = t);
        row(Lang.T("Program"), p.Program, t => p.Program = t);
        var buttonsFor = new Dictionary<string, Button>();
        BoxRow(
            details,
            Lang.T("Insert"),
            PlaceholderButtons(
                PdfProperties.Placeholders,
                x =>
                {
                    last.Focus();
                    return last;
                },
                buttonsFor
            )
        );
        foreach (var x in buttonsFor)
            x.Value.ToolTip = PlaceholderTip(x.Key.Trim('{', '}'), false);
        var dates = new[] { PdfProperties.DateText, PdfProperties.DateScan, PdfProperties.DateEmpty };
        BoxChoice(
            details,
            Lang.T("Created on"),
            new[] { Lang.T("Date of the document"), Lang.T("Day it was scanned or opened"), Lang.T("Leave empty") },
            Math.Max(0, Array.IndexOf(dates, p.Date)),
            number =>
            {
                p.Date = dates[number];
                show();
            }
        );
    }

    // What the PDF will contain, also while it is off: then only the name of the program. Returns what renews it
    Action PropertyPreview(Panel box, PdfProperties p, Action mark)
    {
        var d = PreviewDoc();
        string header = d == null ? Lang.T("Preview with a sample letter") : Lang.T("Preview: document {0}", Docs.IndexOf(d) + 1);
        if (d == null)
        {
            d = ExampleDoc();
            d.Presets = CurrentPresets();
            d.RenewSuggestion(
                List("correspondents").Concat(new[] { "Stadtwerke Musterstadt" }).ToArray(),
                List("document_types"),
                List("tags"),
                Service.Url == ""
            );
        }
        var preview = new StackPanel();
        box.Children.Add(
            new Border
            {
                Background = Hue("#E8F0FD"),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(14, 8, 14, 8),
                Margin = new Thickness(0, 0, 0, 12),
                Child = preview,
            }
        );
        var title = new TextBlock
        {
            Text = header,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 4),
        };
        preview.Children.Add(title);
        var results = new Dictionary<string, TextBlock>();
        foreach (
            var x in new[]
            {
                Tuple.Create("Title", Lang.T("Title")),
                Tuple.Create("Author", Lang.T("Author")),
                Tuple.Create("Subject", Lang.T("Subject")),
                Tuple.Create("Keywords", Lang.T("Keywords")),
                Tuple.Create("CreationDate", Lang.T("Created on")),
                Tuple.Create("Producer", Lang.T("Program")),
            }
        )
        {
            var line = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
            var label = FieldLabel(x.Item2);
            label.Width = PresetsLeft - 8;
            line.Children.Add(label);
            results[x.Item1] = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
            line.Children.Add(results[x.Item1]);
            preview.Children.Add(line);
        }
        return () =>
        {
            mark();
            string error = p.Error();
            title.Text = error ?? header;
            title.Foreground = Hue(error == null ? "#1B2430" : "#B8323F");
            if (error != null)
                return; // the last valid preview stays
            var values =
                p.For(d, "Scan", Service.Url == "")
                ?? new Dictionary<string, string> { { "Producer", PdfProperties.OwnProgram } };
            foreach (var x in results)
            {
                string value;
                bool present = values.TryGetValue(x.Key, out value) && value != "";
                if (present && x.Key == "CreationDate")
                    value = DateTime.Parse(value).ToString(Lang.DateFormat, System.Globalization.CultureInfo.InvariantCulture);
                x.Value.Text = present ? value : Lang.T("empty");
                x.Value.Foreground = Hue(present ? "#1B2430" : "#8A93A1");
                x.Value.ToolTip = present ? value : null;
            }
        };
    }

    // ---------- Scanning ----------

    protected static string Can(Scanner.Capabilities k)
    {
        return k == null
            ? ""
            : string.Join(
                ", ",
                new[]
                {
                    k.Feeder ? Lang.T("feeder") : null,
                    k.Duplex ? Lang.T("both sides") : null,
                    k.Flatbed ? Lang.T("glass") : null,
                }.Where(x => x != null)
            );
    }

    // Do not ask "192.168" while still typing
    static bool AddressDone(string a)
    {
        string host = Regex.Replace(a, @"^https?://|(?<=[^/])/[^/].*$|/$", "");
        return Scanner.IsAddress(a) && Regex.IsMatch(host, @"^\d+(\.\d+){3}(:\d+)?$|[A-Za-z].*[.:]\w+$");
    }

    static DataTemplate ScannerTemplate()
    {
        Func<string, FrameworkElementFactory> text = field =>
        {
            var t = new FrameworkElementFactory(typeof(TextBlock));
            t.SetBinding(TextBlock.TextProperty, new Binding(field));
            t.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            return t;
        };
        var suffix = text("Suffix");
        suffix.SetValue(TextBlock.ForegroundProperty, Hue("#5B6472"));
        suffix.SetValue(FrameworkElement.MarginProperty, new Thickness(16, 0, 0, 0));
        suffix.SetValue(DockPanel.DockProperty, Dock.Right);
        var line = new FrameworkElementFactory(typeof(DockPanel));
        line.AppendChild(suffix);
        line.AppendChild(text("Text"));
        return new DataTemplate { VisualTree = line };
    }

    void ScanningSection(SettingsSection b, SettingsInput fresh, Window window)
    {
        var box = Box(b.Page, b.Name);
        var choice = new ComboBox
        {
            IsEditable = true,
            IsTextSearchEnabled = false,
            Padding = new Thickness(5),
            ItemTemplate = ScannerTemplate(),
        };
        TextSearch.SetTextPath(choice, "Text");
        AutomationProperties.SetName(choice, Lang.T("Printer"));
        BoxRow(box, Lang.T("Printer"), choice);
        var condition = BoxNotice(box, "", 2);
        BoxChoice(
            box,
            Lang.T("Resolution"),
            new[] { Lang.T("300 dpi (recommended)"), "200 dpi", Lang.T("150 dpi (small files)") },
            fresh.Dpi,
            number => fresh.Dpi = number
        );
        BoxChoice(
            box,
            Lang.T("Color"),
            new[] { Lang.T("Color"), Lang.T("Grayscale") },
            fresh.Color,
            number => fresh.Color = number
        );
        BoxCheck(box, Lang.T("Straighten crooked pages"), fresh.Straight, on => fresh.Straight = on);
        BoxCheck(
            box,
            Lang.T("Turn pages upright that are upside down or sideways"),
            fresh.SetUpright,
            on => fresh.SetUpright = on
        );
        var sheet = new WrapPanel();
        AddButton(sheet, Lang.T("Open to print"), null, () => OpenSeparatorSheet(fresh.SeparatorMarks)).Margin = new Thickness(0);
        BoxRow(box, Lang.T("Separator sheet"), sheet);
        BoxNotice(
            box,
            Lang.T(
                "Put one between the documents of a stack: the editor splits there by itself and leaves the sheet out. Can be used again and again."
            ),
            2
        ).Margin = new Thickness(PresetsLeft, 0, 0, 10);
        var marks = new TextBox
        {
            Text = string.Join("\n", fresh.SeparatorMarks),
            AcceptsReturn = true,
            MinLines = 2,
            MaxLines = 5,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(5, 4, 5, 4),
        };
        AutomationProperties.SetName(marks, Lang.T("Own separators"));
        BoxRow(box, Lang.T("Own separators"), marks);
        string help = Lang.T(
            "For separator sheets you already have: what is on them, one per line. Text (at least 4 characters) or the content of a barcode or QR code, not its kind. Easier: right-click such a page → “Use as separator sheet”."
        );
        var notice = BoxNotice(box, help, 2);
        Action check = () =>
        {
            string tooShort = fresh.SeparatorMarks.FirstOrDefault(x => !SeparatorSheet.LongEnough(x));
            notice.Text =
                tooShort == null
                    ? help
                    : Lang.T("“{0}” is too short for text, it only counts if it is exactly the content of a code.", tooShort);
            notice.Foreground = Hue(tooShort == null ? "#5B6472" : "#B8323F");
        };
        marks.TextChanged += (s, e) =>
        {
            fresh.SeparatorMarks = SeparatorSheet.Lines(marks.Text);
            check();
        };
        check();
        // At the very bottom and with a fixed space: whether the scanner can do it may only be known later
        var both = BoxCheck(box, Lang.T("Scan both sides"), fresh.BothSides, on => fresh.BothSides = on);
        both.ToolTip = Lang.T("Front and back in one pass, blank pages do not go into the PDF. Off = front pages only");

        // Asking happens in the background, every answer shows at once
        bool pending = true;
        window.Closed += (s, e) => pending = false;
        Action show = null;
        Action listAll = null;
        var search = new ScannerSearch(() =>
            InWindow(() =>
            {
                if (!pending)
                    return;
                listAll();
                show();
            })
        );
        Action searching = () =>
        {
            if (!AskScannerByItself)
                return;
            search.Start(Choice == "" && Device != null ? Device.Badge : scannerLast);
            if (AddressDone(fresh.Printer) && search.Closed(fresh.Printer).Length == 0)
                search.Add(fresh.Printer);
        };

        string auto = Lang.T("Automatic");
        bool fills = false; // the program writes into the field, not the user
        var lines = new ScannerRow[0];
        listAll = () =>
        {
            var names = Scanner.Listed().Select(x => x.Item1).Distinct().ToArray();
            if (lines.Skip(1).Select(x => x.Choice).SequenceEqual(names) && lines.Length > 0)
                return;
            string soFar =
                lines.Length == 0
                    ? fresh.Printer == ""
                        ? auto
                        : fresh.Printer
                    : choice.Text;
            lines = new[] { "" }.Concat(names).Select(x => new ScannerRow { Choice = x, Text = x == "" ? auto : x }).ToArray();
            fills = true;
            choice.ItemsSource = lines;
            choice.SelectedItem = lines.FirstOrDefault(x => x.Choice == fresh.Printer);
            choice.Text = soFar;
            fills = false;
        };
        show = () =>
        {
            bool done;
            foreach (var z in lines)
            {
                var present = search.Result(z.Choice, out done);
                bool asked = search.Closed(z.Choice).Length > 0;
                if (z.Choice != "")
                    z.Suffix =
                        present != null ? present.Address
                        : asked && done ? Lang.T("does not answer")
                        : "";
                else if (AskScannerByItself)
                    z.Text =
                        auto
                        + ": "
                        + (
                            present != null ? present.DisplayName
                            : done ? Lang.T("none found")
                            : Lang.T("searching …")
                        );
            }
            if (fresh.Printer == "" && choice.Text.StartsWith(auto) && choice.Text != lines[0].Text)
            {
                fills = true;
                choice.Text = lines[0].Text;
                fills = false;
            }
            var g = search.Result(fresh.Printer, out done);
            bool known = search.Closed(fresh.Printer).Length > 0;
            string color = "#5B6472";
            string text;
            if (!AskScannerByItself || !known && fresh.Printer != "")
                text = Lang.T("Choose from the list or enter the IP address, for example 192.168.1.20.");
            else if (g != null)
            {
                color = "#1E8E5A";
                bool addressOnly = fresh.Printer != "" && fresh.Printer != g.Name;
                text = string.Join(
                    "   ·   ",
                    new[] { addressOnly && g.Name != "" ? g.Name : Lang.T("Ready"), g.Address, Can(g.Can) }.Where(x => x != "")
                );
            }
            else if (!done)
                text = Lang.T("searching …");
            else if (fresh.Printer == "")
            {
                // Whoever only edits PDFs may not have one at all
                color = known || scannerLast != "" ? "#B8323F" : color;
                text = Lang.T(
                    "None found. Is the scanner switched on and on the Wi-Fi, and is the VPN off? Otherwise enter its IP address here."
                );
            }
            else
            {
                color = "#B8323F";
                text = Lang.T("Does not answer. Is it switched on and on the Wi-Fi, and is the VPN off?");
            }
            condition.Inlines.Clear();
            condition.Inlines.Add(new Run("●  ") { Foreground = Hue(color) });
            condition.Inlines.Add(new Run(text));
            condition.ToolTip = text;
            b.Problem(color == "#B8323F" ? text : null);
            var k =
                g != null && g.Can != null ? g.Can
                : fresh.Printer == Choice ? can
                : null;
            both.Visibility = k != null && k.Duplex ? Visibility.Visible : Visibility.Hidden;
        };

        var askAgain = Delayed(
            600,
            () =>
            {
                if (!pending)
                    return;
                searching();
                show();
            }
        );
        choice.SelectionChanged += (s, e) =>
        {
            var z = choice.SelectedItem as ScannerRow;
            if (fills || z == null)
                return;
            fresh.Printer = z.Choice;
            show();
        };
        choice.AddHandler(
            TextBoxBase.TextChangedEvent,
            new TextChangedEventHandler(
                (s, e) =>
                {
                    if (fills || lines.Any(x => x.Text == choice.Text && x == choice.SelectedItem))
                        return;
                    var z = lines.FirstOrDefault(x => x.Text == choice.Text);
                    fresh.Printer = z != null ? z.Choice : Printer(choice.Text);
                    if (z == null && choice.SelectedItem != null)
                    {
                        // Otherwise the same row could not be chosen again afterwards
                        var field = (TextBox)e.OriginalSource;
                        string typed = field.Text;
                        int position = field.CaretIndex;
                        fills = true;
                        choice.SelectedItem = null;
                        choice.Text = typed;
                        field.CaretIndex = position;
                        fills = false;
                    }
                    show();
                    if (AddressDone(fresh.Printer))
                        askAgain();
                }
            )
        );
        // Switched on in the meantime? Whoever has already answered is not asked again
        choice.DropDownOpened += (s, e) =>
        {
            searching();
            listAll();
            show();
        };
        listAll();
        searching();
        show();
    }

    public virtual bool ShowSettings()
    {
        var window = SettingsWindow();
        window.ShowDialog();
        return true.Equals(window.Tag);
    }

    // section = null: the one last open
    public async Task Settings(string section = null)
    {
        if (IsScanning || busy)
            return;
        settingsSection = section ?? settingsSection;
        string languageBefore = language;
        var separators = SeparatorSheet.Own;
        bool applied = ShowSettings();
        if (ToReset != Resettable.Nothing)
        {
            CloseToReset();
            return;
        }
        if (applied)
        {
            Draw();
            if (language != languageBefore)
                ChangeLanguage();
            if (can == null)
                await AskCapabilities();
            var added = SeparatorSheet.Own.Except(separators).ToArray();
            if (added.Length > 0)
                await SeparateOpen(added);
        }
        await LoadConnections();
    }
}
