// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Box of a document: name, fields for Paperless and pages
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

public partial class Editor
{
    const double FieldsLeft = 104; // so that "Datum" is below "Name" and "Titel"
    const double FirstColumn = 154; // this is how wide the labels on the left are, so the fields line up

    // From this width on, name and title fit next to each other
    const double WideFrom = 1100;
    bool wide;

    // Called when the window changes its width
    void CheckWidth()
    {
        if (!asList && wide != view.ActualWidth >= WideFrom)
            Draw();
    }

    UIElement DocBox(Doc d, int number, object focus, int caret)
    {
        var color = Colors[number % Colors.Length];
        var inner = new StackPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        inner.Children.Add(header);
        var mark = new DockPanel
        {
            Width = FirstColumn,
            Height = 30,
            VerticalAlignment = VerticalAlignment.Top,
        };
        var nameText = FieldLabel(Lang.T("Name"));
        DockPanel.SetDock(nameText, Dock.Right);
        mark.Children.Add(nameText);
        header.Children.Add(mark);
        bool whole = WhollySelected(d);
        var chip = new Border
        {
            Background = color,
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(9, 4, 9, 4),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand,
            ToolTip = whole ? Lang.T("Clear selection") : Lang.T("Select all pages of this document (Ctrl+A)"),
            Child = new TextBlock
            {
                Text = Lang.T("Document {0}", number + 1),
                Foreground = Brushes.White,
                FontWeight = FontWeights.SemiBold,
            },
        };
        chip.MouseLeftButtonUp += (s, e) =>
        {
            if (!IsScanning)
                SelectBox(d);
        };
        mark.Children.Add(chip);
        // Send and "…" right in the corner, joining beside it. All on one line with the name
        var corner = new DockPanel
        {
            LastChildFill = false,
            Margin = new Thickness(8, 0, -6, 0),
            VerticalAlignment = VerticalAlignment.Top,
        };
        DockPanel.SetDock(corner, Dock.Right);
        header.Children.Add(corner);
        FileButton(corner, d);
        ConnectButton(header, d, number);
        var name = new TextBox
        {
            Text = d.Name,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(5, 3, 5, 3),
            MaxLength = 120,
            ToolTip = Lang.T("Name, e.g. 2024-12-16 Erika Muster Invoice (empty = date of the scan)"),
        };
        name.Tag = Tuple.Create(d, "name");
        nameBoxes[d] = name;
        KeepFocus(name, focus, caret);
        TextBox date = null;
        name.TextChanged += (s, e) =>
        {
            d.Name = name.Text;
            Unsaved = true;
            string fresh = FileNames.DateFrom(d.Name);
            if (fresh != "" && !d.DateByHand)
            {
                d.Date = fresh;
                if (date != null)
                    date.Text = fresh;
            }
        };
        name.VerticalAlignment = VerticalAlignment.Top;
        name.MinHeight = 30;
        if (Service.Lists == null)
            header.Children.Add(name);
        else
        {
            var t = new TextBox
            {
                Text = FileNames.TitleOf(d, ""),
                Padding = new Thickness(5, 3, 5, 3),
                MaxLength = 128,
                Tag = Tuple.Create(d, "titel"),
                ToolTip = Lang.T(
                    "Title in Paperless. Comes from the name, without date and correspondent, because those have their own fields in Paperless. You can change it; empty = automatic again"
                ),
            };
            t.VerticalAlignment = VerticalAlignment.Top;
            t.MinHeight = 30;
            header.Children.Add(NameAndTitle(name, t));
            KeepFocus(t, focus, caret);
            bool itself = false;
            Action showTitle = () =>
            {
                if (d.Title != "" || t.IsKeyboardFocused)
                    return;
                itself = true;
                t.Text = FileNames.TitleOf(d, "");
                itself = false;
            };
            t.TextChanged += (s, e) =>
            {
                if (itself)
                    return;
                TitleChanged(d, t.Text);
            };
            t.LostKeyboardFocus += (s, e) => showTitle();
            var inputs = Inputs(d, focus, caret, out date);
            inputs.Margin = new Thickness(FieldsLeft, 0, 0, 4);
            inner.Children.Add(inputs);
            inner.AddHandler(
                System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent,
                new TextChangedEventHandler(
                    (s, e) =>
                    {
                        if (e.OriginalSource != t)
                            showTitle();
                    }
                )
            );
        }
        var pageBox = new WrapPanel { Background = Brushes.Transparent, AllowDrop = true };
        inner.Children.Add(pageBox);
        pageBox.Drop += (s, e) =>
        {
            var x = e.Data.GetData(typeof(Page)) as Page;
            if (x != null)
            {
                e.Handled = true;
                FileNow(() => Move(x, d, null));
            }
        };
        for (int i = 0; i < d.Pages.Count; i++)
            if (!Hidden(d.Pages[i]))
                pageBox.Children.Add(Tile(d, i));
        if (Shown(d).Length == 0)
            pageBox.Children.Add(
                new TextBlock
                {
                    Text = Lang.T("All pages here are left out. “All” in the bar at the top shows them."),
                    Foreground = Hue("#5B6472"),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 10, 0),
                }
            );
        pageBox.Children.Add(Gap(d, d.Pages.Count, size.Value * 1.4));
        inner.Children.Add(
            new TextBlock
            {
                Text = d.Pages.Any(Hidden)
                    ? Lang.N("{1} of {0} page", "{1} of {0} pages", d.Pages.Count, Shown(d).Length)
                    : Lang.N("{0} page", "{0} pages", d.Pages.Count(x => !x.Omitted)),
                ToolTip = d.Pages.Any(Hidden) ? Lang.N("{0} page hidden", "{0} pages hidden", d.Pages.Count(Hidden)) : null,
                HorizontalAlignment = HorizontalAlignment.Right,
                Foreground = Hue("#5B6472"),
                Margin = new Thickness(0, -6, 4, 4),
            }
        );
        bool identical = wholeDuplicates.ContainsKey(d);
        var box = new Border
        {
            Background = Brushes.White,
            BorderBrush = Hue(identical ? "#C4651B" : "#E1E5EB"),
            BorderThickness = new Thickness(identical ? 2 : 1),
            CornerRadius = new CornerRadius(7),
            Padding = identical ? new Thickness(13, 8, 13, 4) : new Thickness(14, 9, 14, 5),
            Margin = new Thickness(0, 2, 0, 9),
            Tag = d, // a PDF can be dragged here
            Child = inner,
        };
        box.MouseEnter += (s, e) => underMouse = d;
        box.MouseLeave += (s, e) =>
        {
            if (underMouse == d)
                underMouse = null;
        };
        box.MouseLeftButtonDown += (s, e) => Keyboard.Focus(this); // A click beside a field leaves it, so Ctrl+A means the pages
        WithDocMenu(box, d, null);
        return box;
    }

    // Next to each other; in a narrow window the title is below the name, same edge, same length
    Grid NameAndTitle(TextBox name, TextBox title)
    {
        var both = new Grid();
        var label = FieldLabel(Lang.T("Title"));
        label.VerticalAlignment = VerticalAlignment.Center;
        both.Children.Add(name);
        both.Children.Add(label);
        both.Children.Add(title);
        if (wide)
        {
            // The name also contains date and correspondent, so it needs more space
            both.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
            both.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            both.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            label.Margin = new Thickness(14, 0, 8, 0);
            Grid.SetColumn(label, 1);
            Grid.SetColumn(title, 2);
        }
        else
        {
            both.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            both.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            title.Margin = new Thickness(0, 8, 0, 0);
            // Below the label of the name, so to the left of the fields
            label.Width = FirstColumn - 8;
            label.TextAlignment = TextAlignment.Right;
            label.HorizontalAlignment = HorizontalAlignment.Left;
            label.Margin = new Thickness(-FirstColumn, 8, 0, 0);
            Grid.SetRow(label, 1);
            Grid.SetRow(title, 1);
        }
        return both;
    }

    WrapPanel Inputs(Doc d, object focus, int caret, out TextBox date)
    {
        var line = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        Action<string, FrameworkElement> field = (t, c) =>
        {
            var x = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 4) };
            var n = FieldLabel(t);
            // With several lines of tags everything else stays in the first line
            n.VerticalAlignment = c.VerticalAlignment = VerticalAlignment.Top;
            n.Margin = new Thickness(0, 5, 8, 0);
            c.MinHeight = 30;
            x.Children.Add(n);
            x.Children.Add(c);
            line.Children.Add(x);
        };
        var dateField = new TextBox
        {
            Text = FileNames.DateShown(d.Date),
            Width = 92,
            Padding = new Thickness(4, 3, 4, 3),
            ToolTip = Lang.T("YYYY-MM-DD. Empty = Paperless looks for it in the text"),
            Tag = Tuple.Create(d, "datum"),
        };
        KeepFocus(dateField, focus, caret);
        Action checkAll = () => dateField.BorderBrush = FileNames.DateIso(dateField.Text) == null ? Brushes.Red : Hue("#D5DAE1");
        dateField.TextChanged += (s, e) =>
        {
            DateChanged(d, dateField.Text);
            checkAll();
        };
        checkAll();
        date = dateField;
        field(Lang.T("Date"), dateField);
        Func<string, string, int, Action<string>, ComboBox> choice = (list, value, width, setter) =>
        {
            var c = ChoiceField(d, list, value, setter);
            c.Width = width;
            if (c.Tag.Equals(focus))
                c.Loaded += (s, e) =>
                {
                    var x = c.Template.FindName("PART_EditableTextBox", c) as TextBox;
                    if (x != null)
                    {
                        x.Focus();
                        x.CaretIndex = caret;
                    }
                };
            return c;
        };
        field(Lang.T("Correspondent"), choice("correspondents", d.Correspondent, 190, t => d.Correspondent = t));
        field(Lang.T("Type"), choice("document_types", d.Type, 140, t => d.Type = t));
        TextBox tagInput;
        field(Lang.T("Tags"), TagField(d, 300, null, out tagInput));
        KeepFocus(tagInput, focus, 0);
        if (d.IsSent)
            line.Children.Add(
                new TextBlock
                {
                    Text = Lang.T("✓ handed over to Paperless"),
                    Foreground = Hue("#1E8E5A"),
                    FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center,
                }
            );
        return line;
    }

    // Field with the names from Paperless, new ones can be typed in
    ComboBox ChoiceField(Doc d, string list, string value, Action<string> setter)
    {
        var c = new ComboBox
        {
            IsEditable = true,
            IsTextSearchEnabled = false,
            StaysOpenOnEdit = true,
            ItemsSource = List(list),
            Text = value,
            Tag = Tuple.Create(d, list),
            ToolTip = Lang.T("Choose or type. New names are created after asking you"),
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        c.AddHandler(
            System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent,
            new TextChangedEventHandler((s, e) => setter(c.Text.Trim()))
        );
        return c;
    }

    // As suggested automatically = do not hold on to it, then the title keeps following the name
    void TitleChanged(Doc d, string title)
    {
        title = title.Trim();
        d.Title = title == FileNames.AutomaticTitle(d, d.Fields, "") ? "" : title;
        Unsaved = true;
    }

    static void DateChanged(Doc d, string date)
    {
        if (date != d.Date)
            d.DateByHand = date.Trim() != "";
        d.Date = date;
    }

    // When redrawing, the caret stays in the same field
    static void KeepFocus(TextBox field, object focus, int caret)
    {
        if (field.Tag.Equals(focus))
            field.Loaded += (s, e) =>
            {
                field.Focus();
                field.CaretIndex = caret;
            };
    }

    public async Task ReadOutAgain(params Doc[] which)
    {
        int changed = which.Count(d => d.Changed);
        if (
            IsScanning
            || busy
            || which.Length == 0
            || changed > 0
                && !Ask(
                    which.Length == 1
                        ? Lang.T("Fill in all fields again?\n\nWhat you entered by hand for this document will be lost.")
                        : Lang.T(
                            "Fill in all fields again?\n\nIn {0} of {1} documents you entered something by hand, that will be lost.",
                            changed,
                            which.Length
                        ),
                    Lang.T("Fill in again")
                )
        )
            return;
        var s = which.SelectMany(d => d.Visible).ToArray();
        string[] text = null;
        if (
            !await Work(
                Lang.T("Reading again …"),
                () =>
                {
                    images.Wait();
                    if (Service.Ready && Service.Lists != null)
                        try
                        {
                            Service.Merge(null);
                        }
                        catch { }
                    text = s.Select(x => Suggestion.Read(x.Jpg)).ToArray();
                }
            )
        )
            return; // without a connection the previous lists apply
        for (int i = 0; i < s.Length; i++)
            s[i].Content = text[i];
        foreach (var d in which)
        {
            d.Forget();
            d.Sent = null;
        }
        Unsaved = true;
        Draw();
        Report(
            which.Any(d => d.Name != "")
                ? Lang.T("Read again. Please check the fields.")
                : Lang.T("Read again, but no kind of document was recognized. Please enter the name yourself.")
        );
    }
}
