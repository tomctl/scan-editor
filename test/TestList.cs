// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// List view: columns, preview, editing in the row, many documents
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

partial class T
{
    static void ColumnsTest()
    {
        Func<Columns, bool, string> shows = (s, p) => string.Join(",", s.Shown(p).Select(x => x.Key));
        var a = new Columns();
        Ok("columns: default with Paperless", shows(a, true) == "titel,datum,korrespondent,typ,tags,seiten", a);
        Ok("columns: default without Paperless", shows(a, false) == "name,datum,seiten", a);
        a.Of("korrespondent").On = a.Of("typ").On = false;
        a.Move("tags", "titel");
        a.Move("seiten", "datum");
        Ok("columns: order", shows(a, true) == "tags,titel,seiten,datum", a);
        Ok("columns: without Paperless", shows(a, false) == "name,seiten,datum", a);
        var b = Columns.Read(a.ToString());
        Ok("columns: remembered", b.ToString() == a.ToString() && b.All.Count == 9, b);
        var g = a.Shown(true);
        a.Drag(g, 0, 30); // left of the title: only this one
        a.Drag(g, 1, 10); // edge of the title: the neighbor gives way
        a.Drag(g, 2, 20); // right of it two share the space
        Ok("columns: width", a.Of("tags").Width == 150 && a.Of("seiten").Width == 68 && a.Of("datum").Width == 70, a);
        a.Drag(g, 2, 5000);
        a.Drag(g, 0, -5000);
        Ok("columns: never completely closed", a.Of("datum").Width == 40 && a.Of("tags").Width == 40, a);
        Func<int, string> fits = i => string.Join(",", Columns.AtEdge(g, i).Select(x => x.Key));
        Ok("fit: main column gives the neighbor", fits(0) == "tags" && fits(1) == "seiten", fits(0) + " " + fits(1));
        Ok("fit: the last one joins in", fits(2) == "seiten,datum", fits(2));
        a.Fit(a.Of("tags"), 5000);
        Ok("fit: never endless", a.Of("tags").Width == 900, a);
        // From the time when the name was always the main column
        foreach (
            var x in new[]
            {
                Tuple.Create("name:0,-titel:200,datum:90,korrespondent:130", "titel,datum,korrespondent"),
                Tuple.Create("tags:150,name:0,datum:90,titel:300,-typ:100", "tags,titel,datum"),
                Tuple.Create("titel:200,name:200,datum:90", "titel,name,datum"),
                Tuple.Create("datum:90,-name:200,titel:200", "datum,titel"),
            }
        )
            Ok("columns: saved choice " + x.Item1, shows(Columns.Read(x.Item1), true) == x.Item2, Columns.Read(x.Item1));
        Ok("columns: saved one without Paperless", shows(Columns.Read("name:0,-titel:200,datum:90"), false) == "name,datum");
        foreach (var x in new[] { "", "quatsch", ":::,-,name", "-name:5,neu:3,seiten:NaN,seiten:7,datum:99999" })
        {
            var s = Columns.Read(x);
            Ok(
                "columns: unreadable does no harm: " + x,
                s.All.Count == 9 && s.Of("titel").On && s.All.All(y => y.Width >= 40 && y.Width <= 900),
                s
            );
        }
    }

    static void SpaceTest()
    {
        var a = new Columns();
        var g = a.Shown(true);
        Func<string> widths = () => string.Join(" ", g.Where(x => !x.Main).Select(x => x.Straight));
        Ok("space: plenty", a.Distribute(g, 1000) == 1000 && widths() == "90 130 100 120 58", widths());
        a.Distribute(g, 740);
        Ok("space: tags give way first", widths() == "90 130 100 102 58", widths());
        Ok("space: then type", a.Distribute(g, 600) == 600 && widths() == "90 130 70 70 58", widths());
        Ok("space: main column never too small", a.Distribute(g, 400) == 598, a.Distribute(g, 400));
        a.Of("tags").Width = 200;
        a.Distribute(g, 600);
        Ok("space: set by hand stays", widths() == "90 130 70 200 58", widths());

        var c = new Columns();
        g = c.Shown(true);
        c.Of("titel").Fitted = 400;
        c.Of("datum").Fitted = 80;
        c.Of("korrespondent").Fitted = 200;
        c.Of("tags").Fitted = 300;
        c.Distribute(g, 1200);
        Ok("start: as wide as the contents", widths() == "80 200 100 300 58", widths());
        c.Distribute(g, 1000);
        Ok("start: the title is more important than wide tags", widths() == "80 200 100 162 58", widths());
        c.Distribute(g, 600);
        Ok("start: narrow as before", widths() == "80 130 70 70 58", widths());
        c.Of("korrespondent").Width = 90;
        c.Distribute(g, 1200);
        Ok("start: set by hand stays", widths() == "80 90 100 300 58", widths());

        var tags = new[] { "Steuern", "Wohnung", "Auto" };
        Func<double, string> shortText = space => Columns.Shorten(tags, space, t => t.Length);
        Ok("tags: all", shortText(30) == "Steuern, Wohnung, Auto", shortText(30));
        Ok("tags: +1", shortText(20) == "Steuern, Wohnung +1", shortText(20));
        Ok("tags: +2", shortText(12) == "Steuern +2", shortText(12));
        Ok("tags: first one shortened", shortText(8) == "Steu… +2", shortText(8));
        Ok("tags: none", Columns.Shorten(new string[0], 10, t => t.Length) == "");
    }

    // Documents from the pages of a loaded PDF, without reading them again
    void ManyDocs(int figure, Func<int, string> name)
    {
        var template = workspace.Pages.Where(x => !x.Omitted).ToArray();
        Docs.Clear();
        for (int i = 0; i < figure; i++)
        {
            var pages = Enumerable
                .Range(0, 1 + i % 3)
                .Select(k =>
                {
                    var v = template[(i + k) % template.Length];
                    return new Page
                    {
                        Jpg = v.Jpg,
                        Pdf = v.Pdf,
                        Image = v.Image,
                        Text = "Seite " + (k + 1),
                        Source = "1. PDF",
                        Content = "",
                        Checked = true,
                    };
                })
                .ToList();
            var d = new Doc { Pages = pages };
            d.RenewSuggestion(Lists("correspondents"), Lists("document_types"), Lists("tags"));
            d.Name = name(i);
            d.Date = FileNames.DateFrom(d.Name);
            Docs.Add(d);
        }
        Unsaved = true;
    }

    string[] Lists(string what)
    {
        return Service.Lists == null ? new string[0] : Service.Lists[what].Keys.ToArray();
    }

    void SetLists()
    {
        Service.Lists = new[] { "tags", "document_types", "correspondents" }.ToDictionary(
            x => x,
            x => new SortedDictionary<string, int>(StringComparer.CurrentCultureIgnoreCase)
        );
        Service.Lists["tags"]["Steuern"] = 1;
        Service.Lists["tags"]["Wohnung"] = 2;
        Service.Lists["document_types"]["Rechnung"] = 1;
        Service.Lists["document_types"]["Vertrag"] = 2;
        Service.Lists["correspondents"]["Erika Muster"] = 1;
        Service.Lists["correspondents"]["Stadtwerke Musterstadt"] = 2;
    }

    async Task Calm()
    {
        UpdateLayout();
        for (int i = 0; i < 3; i++)
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        UpdateLayout();
    }

    ListRow[] Lines()
    {
        return ((Panel)view.Content).Children.OfType<Border>().Select(x => x.Tag as ListRow).Where(x => x != null).ToArray();
    }

    // Document and field with the caret: "3 name"
    string Mark()
    {
        var x = Keyboard.FocusedElement as FrameworkElement;
        while (x != null && !(x.Tag is Tuple<Doc, string>))
            x = (x.TemplatedParent ?? x.Parent) as FrameworkElement;
        if (x == null)
            return "nirgends";
        var t = (Tuple<Doc, string>)x.Tag;
        return (Docs.IndexOf(t.Item1) + 1) + " " + t.Item2;
    }

    async Task<string> Press(Key pressKey, bool back = false)
    {
        var z = Lines().First(x => x.Edge.IsKeyboardFocusWithin);
        RowKey(z, pressKey, back);
        await Calm();
        return Mark();
    }

    string CellContent(int number, string column)
    {
        var t = Lines()[number].Cells[column].Child as TextBlock;
        return t == null ? "(offen)" : t.Text;
    }

    async Task ListTest(string o)
    {
        try
        {
            ColumnsTest();
            SpaceTest();
            await Open(o + @"\letters.pdf", ImportKind.Finished);
            await Task.Run(() =>
            {
                images.Wait();
                texts.Wait();
            });
            await Calm();
            string[] names =
            {
                "2024-12-16 Erika Muster Nebenkostenabrechnung 2023 mit einem wirklich sehr langen Zusatz, der nirgends hineinpasst",
                "2025-03-05 Stadtwerke Musterstadt Rechnung",
                "2025-02-01 Vertrag",
                "Kontoauszug Januar",
                "2025-01-31 Kontoauszug",
                "",
            };
            ManyDocs(6, i => names[i]);
            SetView(true);
            await Calm();
            Ok("list: first name ready", Mark() == "1 name", Mark());
            Ok(
                "without Paperless only name, date and pages, the button saves",
                Lines()[0].Cells.Keys.SequenceEqual(new[] { "datum", "seiten" })
                    && ((string)Lines()[0].File.ToolTip).StartsWith("Nur dieses Dokument als PDF speichern"),
                string.Join(",", Lines()[0].Cells.Keys)
            );
            foreach (var s in columns.All)
                ShowColumn(s.Key, true);
            await Calm();
            Ok(
                "chosen Paperless columns stay away without Paperless",
                Lines()[0].Cells.Keys.SequenceEqual(new[] { "datum", "seiten", "status", "quelle" })
                    && Lines()[5].Empty.IsVisible
                    && Lines()[5].Empty.Text == "Ohne Namen",
                string.Join(",", Lines()[0].Cells.Keys)
            );
            Photo(this, o + @"\k1.png");

            // Paperless connects while someone is typing: only rebuild when the field is left
            var writes = (TextBox)Keyboard.FocusedElement;
            writes.CaretIndex = 7;
            SetLists();
            SavingIsMain = false;
            Draw();
            await Calm();
            Ok(
                "connected while typing: field and caret stay",
                Keyboard.FocusedElement == writes && writes.CaretIndex == 7 && Mark() == "1 name",
                Mark()
            );
            Keyboard.ClearFocus();
            await WaitFor(() => Lines()[0].Main.Tag.Equals(Tuple.Create(Docs[0], "titel")));
            Ok("field left: title is the main column", Lines()[0].Main.Text == FileNames.TitleOf(Docs[0], ""));
            FocusCell(Lines()[0], "titel");
            writes = (TextBox)Keyboard.FocusedElement;
            writes.Text = "Halb getippt";
            writes.CaretIndex = 4;
            var lists = Service.Lists;
            Service.Lists = null;
            Draw();
            await Calm();
            Ok(
                "connection gone while typing: field and caret stay",
                Keyboard.FocusedElement == writes && writes.CaretIndex == 4 && Mark() == "1 titel",
                Mark()
            );
            Keyboard.ClearFocus();
            await WaitFor(() => Lines()[0].Main.Tag.Equals(Tuple.Create(Docs[0], "name")));
            Ok("then the name again, title remembered", Lines()[0].Main.Text == Docs[0].Name && Docs[0].Title == "Halb getippt");
            Docs[0].Title = "";
            Service.Lists = lists;
            Draw();
            FocusMain(Docs[0]);
            await Calm();
            columns = new Columns();
            Docs[0].Correspondent = "Erika Muster";
            Docs[0].Type = "Rechnung";
            Docs[0].Tags.AddRange(new[] { "Steuern", "Wohnung", "Noch ein ziemlich langer Tag" });
            Docs[2].Date = "31.02.2025";
            Draw();
            await Calm();
            Photo(this, o + @"\k2.png");
            Ok("focus stays with new columns", Mark() == "1 titel", Mark());
            Ok("recognizable without name and title", Lines()[5].Empty.IsVisible && Lines()[5].Empty.Text == "Ohne Titel");
            await TitleTest();
            Ok(
                "default with Paperless, everything without scrolling",
                Lines()[0].Cells.Keys.SequenceEqual(new[] { "datum", "korrespondent", "typ", "tags", "seiten" })
                    && view.ScrollableWidth < 1
                    && Lines()[0].Main.ActualWidth >= 170,
                Lines()[0].Main.ActualWidth
            );
            Ok("tags short, complete in the tooltip", CellContent(0, "tags").EndsWith("+2"), CellContent(0, "tags"));
            Ok("pages only as a number", CellContent(1, "seiten") == "2", CellContent(1, "seiten"));
            Func<int, bool> box = i =>
                ((System.Windows.Media.SolidColorBrush)Lines()[i].Main.BorderBrush).Color
                != System.Windows.Media.Colors.Transparent;
            Ok("box only in the active row", box(0) && !box(1) && !box(5));
            Func<int, string> boxes = i =>
                string.Join(
                    ",",
                    Lines()[i]
                        .Cells.Where(x =>
                            ((System.Windows.Media.SolidColorBrush)x.Value.BorderBrush).Color
                            != System.Windows.Media.Colors.Transparent
                        )
                        .Select(x => x.Key)
                );
            Ok("the other fields as well, not the pages", boxes(0) == "datum,korrespondent,typ,tags" && boxes(1) == "", boxes(0));
            FocusCell(Lines()[0], "datum");
            await Calm();
            Ok("the open field has its own box", boxes(0) == "korrespondent,typ,tags", boxes(0));
            FocusCell(Lines()[1], "titel");
            await Calm();
            Ok("the boxes move along", boxes(0) == "" && boxes(1) == "datum,korrespondent,typ,tags", boxes(0) + "|" + boxes(1));
            FocusCell(Lines()[0], "titel");
            await Calm();
            Width = 1600;
            await Calm();
            Photo(this, o + @"\m1.png");
            Width = 1240;
            foreach (var s in columns.All.Where(x => !x.Main && x.Key != "seiten"))
                s.On = false;
            Draw();
            await Calm();

            // Keys as before
            string ways = await Press(Key.Enter);
            ways += "|" + await Press(Key.Down);
            ways += "|" + await Press(Key.Up);
            Ok("Enter and arrows go through the titles", ways == "2 titel|3 titel|2 titel", ways);
            await Press(Key.PageDown);
            Ok("Page Down turns pages", Texts(this).Any(x => x == "Dokument 2, Seite 2 von 2"));
            Ok("without fields: F2 stays in the title", await Press(Key.F2) == "2 titel", Mark());

            foreach (var s in new[] { "name", "datum", "korrespondent", "typ", "tags", "status" })
                ShowColumn(s, true);
            Width = 1900;
            await Calm();
            Photo(this, o + @"\k3.png");
            Ok("title from the name", Lines()[1].Main.Text == "Stadtwerke Musterstadt Rechnung", Lines()[1].Main.Text);
            Ok("name as a column of its own", CellContent(1, "name") == names[1], CellContent(1, "name"));
            Ok(
                "the status names what is missing",
                CellContent(2, "status") == "Datum prüfen"
                    && CellContent(5, "status") == "Ohne Titel"
                    && CellContent(1, "status") == "",
                CellContent(2, "status")
            );
            ways = await Press(Key.F2);
            ways += "|" + await Press(Key.Tab);
            ((TextBox)Keyboard.FocusedElement).Text = "07.03.2025";
            Ok("date by hand", Docs[1].Date == "07.03.2025" && Docs[1].DateByHand, Docs[1].Date);
            ways += "|" + await Press(Key.F2);
            ((TextBox)Keyboard.FocusedElement).Text = "Stadtwerke Musterstadt";
            await Calm();
            Photo(this, o + @"\k4.png");
            Ok(
                "correspondent applied, title follows",
                Docs[1].Correspondent == "Stadtwerke Musterstadt" && Lines()[1].Main.Text == FileNames.TitleOf(Docs[1], ""),
                Docs[1].Correspondent + " / " + Lines()[1].Main.Text
            );
            ways += "|" + await Press(Key.Enter);
            ways += "|" + await Press(Key.Tab);
            ways += "|" + await Press(Key.Tab, true);
            ways += "|" + await Press(Key.Up);
            Ok(
                "F2 and Tab through the fields, Enter stays in the column",
                ways == "2 name|2 datum|2 correspondents|3 correspondents|3 document_types|3 correspondents|2 correspondents",
                ways
            );
            Ok("only ever one field open", Lines().Sum(z => z.Cells.Values.Count(c => !(c.Child is TextBlock))) == 1);
            ((TextBox)Keyboard.FocusedElement).Text = "vertippt";
            Ok(
                "Esc brings back the old value",
                await Press(Key.Escape) == "2 titel" && Docs[1].Correspondent == "Stadtwerke Musterstadt",
                Mark() + " " + Docs[1].Correspondent
            );
            // Results from the background must not disturb typing
            await Press(Key.F2);
            writes = (TextBox)Keyboard.FocusedElement;
            writes.Text = "2025-03-05 Eigener Name";
            Draw();
            await Calm();
            Ok(
                "redrawing leaves the open field alone",
                Keyboard.FocusedElement == writes
                    && Docs[1].Name == "2025-03-05 Eigener Name"
                    && Lines()[1].Main.Text == FileNames.TitleOf(Docs[1], "")
            );
            Ok("Enter at the end stays there", await EnterAtEnd() == "6 titel", Mark());
            await TypeName(1, "2025-04-01 Rechnung");
            Ok("the name only changes the date if it is not by hand", Docs[1].Date == "07.03.2025", Docs[1].Date);
            await TypeName(3, "2025-04-02 Kontoauszug");
            Ok("date from the name", CellContent(3, "datum") == "02.04.2025", CellContent(3, "datum"));

            // Menus
            columnsButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            await Task.Delay(200);
            Ok("columns menu open", lastMenu.IsOpen && lastMenu.Items.Count == 10, lastMenu.Items.Count);
            lastMenu.IsOpen = false;
            await Calm();
            FocusCell(Lines()[4], "tags");
            await Task.Delay(200);
            Ok("tags open the field", tagPopup.IsOpen);
            tagPopup.IsOpen = false;
            await Calm();
            await Task.Delay(100);
            Ok("then back in the title", Mark() == "5 titel", Mark());
            Action<RoutedEvent> mouse = what =>
                Lines()[3]
                    .Cells["tags"]
                    .RaiseEvent(
                        new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                        {
                            RoutedEvent = what,
                        }
                    );
            mouse(MouseLeftButtonDownEvent);
            await Task.Delay(100);
            Ok(
                "click on tags: not open before the button is released, that would close it",
                !tagPopup.IsOpen && Mark() == "4 titel",
                Mark()
            );
            mouse(MouseLeftButtonUpEvent);
            await Task.Delay(200);
            Ok(
                "  then open and ready to type",
                tagPopup.IsOpen && Children<TextBox>(tagPopup.Child).Any(x => x.IsKeyboardFocused)
            );
            tagPopup.IsOpen = false;
            await Calm();
            await Task.Delay(100);
            mouse(MouseLeftButtonUpEvent);
            Ok("  releasing alone opens nothing", !tagPopup.IsOpen);
            FocusCell(Lines()[4], "titel");

            // Drag columns by the header
            Ok("order before", Lines()[0].Cells.Keys.First() == "name");
            var date = columns.Of("datum");
            DragColumn(date, ColumnLeft(columns.Of("name")) + 5);
            Ok("column moved", Lines()[0].Cells.Keys.First() == "datum", columns);
            double width = Lines()[0].Main.ActualWidth;
            double name = columns.Of("name").Straight;
            double dateBefore = date.Straight;
            DragEdge(1, 25); // between date and name
            UpdateLayout();
            Ok(
                "width changed, the title keeps its width",
                date.Width == dateBefore + 25
                    && columns.Of("name").Width == name - 25
                    && Math.Abs(Lines()[0].Main.ActualWidth - width) < 1,
                columns
            );
            var header = tableHeader.Children.OfType<TextBlock>().Select(x => x.TranslatePoint(new Point(), this).X).ToArray();
            var cell = Lines()[0].Cells.Values.Select(x => x.TranslatePoint(new Point(), this).X).ToArray();
            Ok(
                "header exactly above the columns",
                header.Skip(1).Zip(cell, (x, y) => Math.Abs(x - 7 - y) < 1.5).All(x => x),
                string.Join(" ", header) + " / " + string.Join(" ", cell)
            );

            // Double-click on the edge: everything readable, also for a row far below
            var tagColumn = columns.Of("tags");
            double tagWidth = tagColumn.Width;
            var far = Docs[Docs.Count - 1];
            var farTags = far.Tags;
            far.Tags = new[] { "Steuern", "Wohnung", "Nebenkosten", "Hausverwaltung" }.ToList();
            Action<Column> doubleClick = s =>
                tableHeader
                    .Children.OfType<System.Windows.Controls.Primitives.Thumb>()
                    .First(x => Grid.GetColumn(x) == Array.IndexOf(columns.Shown(true), s) + 1)
                    .RaiseEvent(
                        new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                        {
                            RoutedEvent = Control.MouseDoubleClickEvent,
                        }
                    );
            doubleClick(tagColumn);
            string color;
            string shown = CellText(far, "tags", null, out color);
            double ideal = tagColumn.Width;
            Ok("double-click: all tags readable", shown == string.Join(", ", far.Tags) && ideal > tagWidth, shown + " " + ideal);
            tagColumn.Width = ideal - 2;
            AdjustWidths();
            Ok("double-click: not wider than needed", CellText(far, "tags", null, out color) != shown);
            UpdateLayout();
            Photo(this, o + @"\k7.png");
            far.Tags = farTags;
            doubleClick(tagColumn);
            Ok("double-click: narrower again", tagColumn.Width < ideal, tagColumn.Width);
            tagColumn.Width = tagWidth;
            AdjustWidths();
            UpdateLayout();

            // preview
            double whole = ((FrameworkElement)Content).ActualWidth;
            DragPreview(whole * 0.7);
            await Calm();
            Ok("preview moved", Math.Abs(previewShare - 0.3) < 0.01, previewShare);
            Photo(this, o + @"\k5.png");
            DragPreview(-50);
            UpdateLayout();
            Ok("the list stays usable", view.ActualWidth > 300, view.ActualWidth);
            DragPreview(whole * 0.7);
            Width = 900;
            Height = 560;
            await Calm();
            Photo(this, o + @"\k6.png");
            Ok(
                "too narrow: scroll sideways instead of cutting off",
                view.ScrollableWidth > 0 && Lines()[0].Main.ActualWidth >= 150,
                view.ScrollableWidth + " " + Lines()[0].Main.ActualWidth
            );
            view.ScrollToRightEnd();
            await Calm();
            Photo(this, o + @"\k7.png");
            header = tableHeader.Children.OfType<TextBlock>().Select(x => x.TranslatePoint(new Point(), this).X).ToArray();
            cell = Lines()[0].Cells.Values.Select(x => x.TranslatePoint(new Point(), this).X).ToArray();
            Ok("the header scrolls along", header.Skip(1).Zip(cell, (x, y) => Math.Abs(x - 7 - y) < 1.5).All(x => x));
            ShowPreview(false);
            await Calm();
            Ok("preview gone", !separator.IsVisible && view.ActualWidth > 850, view.ActualWidth);
            Photo(this, o + @"\k8.png");

            await WithoutPreview(o);

            // Restart
            WriteConfig(Current());
            var fresh = new T
            {
                Left = -9000,
                ShowInTaskbar = false,
                ShowActivated = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                ConfigFile = ConfigFile,
                OutboxFolder = o + @"\ausgang-liste-neu",
            };
            fresh.Service.FilePath = Service.FilePath; // never the real token
            fresh.ReadConfig();
            fresh.Continue();
            Ok(
                "as before after the restart",
                fresh.columns.ToString() == columns.ToString()
                    && !fresh.previewOn
                    && Math.Abs(fresh.previewShare - previewShare) < 0.001,
                fresh.columns + " " + fresh.previewShare
            );
            string saved = File.ReadAllText(ConfigFile);
            Func<string, double> shareFrom = x =>
            {
                File.WriteAllText(
                    ConfigFile,
                    string.Join("\r\n", saved.Split('\n').Select(y => y.Trim()).Where(y => !y.StartsWith("vorschaubreite="))) + x
                );
                fresh.ReadConfig();
                return fresh.previewShare;
            };
            double without = shareFrom("\r\nvorschaubreite=\r\n");
            double oldDefault = shareFrom("\r\nvorschaubreite=0.4000\r\n");
            double byHand = shareFrom("\r\nvorschaubreite=0.5500\r\n");
            Ok(
                "preview starts small, a width set by hand stays",
                without == 0.01 && oldDefault == 0.01 && byHand == 0.55,
                without + " " + oldDefault + " " + byHand
            );
            File.WriteAllText(ConfigFile, saved);
            fresh.Close();
            ShowPreview(true);
            previewShare = without;
            Draw();
            DragPreview(((FrameworkElement)Content).ActualWidth); // to the edge and back again
            ReleasePreview();
            ShowPreview(true);
            await Calm();
            Ok(
                "smallest preview is visible",
                separator.IsVisible && Math.Abs(pageImageView.ActualWidth - 340) < 1,
                pageImageView.ActualWidth
            );

            // Default, narrow and wide
            columns = new Columns();
            previewShare = without;
            Draw();
            await Calm();
            Photo(this, o + @"\k9.png");
            Width = 1240;
            Height = 860;
            await Calm();

            FocusCell(Lines()[0], "titel");
            await Calm();
            await PageToolsTest(o);
            await ManyTest(o);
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

    async Task TypeName(int number, string name)
    {
        FocusCell(Lines()[number], "name");
        ((TextBox)Keyboard.FocusedElement).Text = name;
        await Calm();
    }

    // Title as the main column: same rules as in the box of the document
    async Task TitleTest()
    {
        var d = Docs[1];
        string name = d.Name;
        FocusCell(Lines()[1], "titel");
        var field = (TextBox)Keyboard.FocusedElement;
        string automatic = field.Text;
        field.Text = "Mein Titel ";
        Ok(
            "typing the title leaves the name alone",
            d.Title == "Mein Titel" && d.Name == name && field.Text == "Mein Titel ",
            d.Title + " / " + d.Name
        );
        d.Name = "2025-03-05 Anderer Name";
        Draw();
        Ok("own title stays when the name changes", d.Title == "Mein Titel" && field.Text == "Mein Titel ", field.Text);
        d.Name = name;
        field.Text = "";
        Draw();
        Ok(
            "cleared: stays empty while typing",
            field.Text == "" && d.Title == "" && Keyboard.FocusedElement == field,
            field.Text
        );
        await Press(Key.Enter);
        Ok("then automatic again", Lines()[1].Main.Text == automatic && automatic != "", Lines()[1].Main.Text);
        FocusCell(Lines()[5], "titel");
        Lines()[5].Main.Text = "x";
        Ok("the hint is gone as soon as something is there", !Lines()[5].Empty.IsVisible && Docs[5].Name == "");
        Lines()[5].Main.Text = "";
        FocusCell(Lines()[0], "titel");
        await Calm();
    }

    Button Tool(string text)
    {
        return Buttons((Panel)pageImageView.Child).FirstOrDefault(b => text.Equals(b.Content));
    }

    void UseTool(string text)
    {
        Tool(text).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    }

    // Changing the page beside the list
    async Task PageToolsTest(string o)
    {
        int total = Docs.Count;
        await Press(Key.Enter);
        Ok("first page: nothing to split", Mark() == "2 titel" && !Tool("✂ Trennen").IsEnabled, Mark());
        await Press(Key.PageDown);
        var s = Docs[1].Pages[1];
        UseTool("Weglassen");
        await Calm();
        Ok("left out beside the list, the caret stays", s.Omitted && Tool("Behalten") != null && Mark() == "2 titel", Mark());
        UseTool("Behalten");
        await Calm();
        Ok("kept again", !s.Omitted && Tool("Weglassen") != null);
        Photo(this, o + @"\m3.png");
        string jpg = s.Jpg;
        UseTool("Drehen");
        await WaitFor(() => s.Jpg != jpg);
        await Task.Run(() => images.Wait());
        await Calm();
        Ok("rotated beside the list, the caret stays", Mark() == "2 titel", Mark());
        Undo();
        await Calm();
        UseTool("✂ Trennen");
        await Calm();
        Ok(
            "split beside the list: on in the new title, same page",
            Docs.Count == total + 1
                && Docs[2].Pages[0] == s
                && Mark() == "3 titel"
                && Texts(this).Any(x => x == "Dokument 3, Seite 1 von 1"),
            Mark()
        );
        Undo();
        await Calm();
        FocusCell(Lines()[1], "titel");
        await Calm();
        await Press(Key.PageDown);
        SplitHere();
        await Calm();
        Ok("Ctrl+T does the same", Docs.Count == total + 1 && Mark() == "3 titel", Mark());
        Undo();
        await Calm();
        FocusCell(Lines()[0], "titel");
        await Calm();
        await WaitFor(() => Docs.All(d => !IsBeingRead(d))); // the rotated page is read again
        Ok("everything as before", Docs.Count == total && Mark() == "1 titel", Mark());
    }

    Button PreviewButton()
    {
        return Buttons(previewChoice).First();
    }

    async Task WithoutPreview(string o)
    {
        view.ScrollToLeftEnd();
        FocusCell(Lines()[1], MainColumn);
        await Calm();
        double button = PreviewButton().TranslatePoint(new Point(), this).X;
        double share = previewShare;
        PreviewButton().RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        await Calm();
        Ok("the button shows it, the caret stays", previewOn && separator.IsVisible && Mark() == "2 titel", Mark());
        PreviewKey(ModifierKeys.None);
        await Calm();
        Ok("F3 hides it, the caret stays", !previewOn && !separator.IsVisible && Mark() == "2 titel", Mark());
        double afterwards = PreviewButton().TranslatePoint(new Point(), this).X;
        Ok("the toggle stays in its place", Math.Abs(afterwards - button) < 1, button + " " + afterwards);

        // View a page anyway
        int pending = OwnedWindows.Count;
        PreviewKey(ModifierKeys.Shift);
        await Calm();
        var large = OwnedWindows.Cast<Window>().LastOrDefault();
        Ok("Shift+F3 shows the page large", OwnedWindows.Count == pending + 1 && large.Title.StartsWith("Dokument 2, "), large);
        large.Close();
        Lines()[2]
            .Cells["seiten"]
            .RaiseEvent(
                new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = MouseLeftButtonUpEvent }
            );
        await Calm();
        large = OwnedWindows.Cast<Window>().LastOrDefault();
        Ok("a click on the page number, too", large != null && large.Title.StartsWith("Dokument 3, "), large);
        large.Close();
        Ok("the preview stays off meanwhile", !previewOn && !separator.IsVisible);

        // Drag to the edge
        ShowPreview(true);
        await Calm();
        double whole = ((FrameworkElement)Content).ActualWidth;
        shareBefore = previewShare;
        DragPreview(whole - 20);
        DragPreview(whole - 400);
        ReleasePreview();
        await Calm();
        Ok("dragged back from the edge: stays on", previewOn && Math.Abs(previewShare * whole - 400) < 2, previewShare * whole);
        previewShare = shareBefore = share;
        DragPreview(whole - 20);
        ReleasePreview();
        await Calm();
        Ok("dragged to the edge: off", !previewOn && !separator.IsVisible && view.ActualWidth > 850, view.ActualWidth);
        Ok("previous width remembered", Math.Abs(previewShare - share) < 0.001, previewShare);

        Width = 1240;
        Height = 860;
        await Calm();
        Photo(this, o + @"\k0.png");
        SetView(false);
        await Calm();
        Ok("view Pages: image size instead of preview", size.IsVisible && !previewChoice.IsVisible);
        // Ctrl + mouse wheel
        double sizeBefore = size.Value;
        size.Value = 200;
        view.ScrollToVerticalOffset(view.ScrollableHeight / 2);
        await Calm();
        var there = workspace.Pages.First(x => PartOfTile(x, 200) >= 0 && PartOfTile(x, 200) <= 1);
        double part = PartOfTile(there, 200);
        Zoom(120, there, 200);
        Zoom(120, there, 200);
        await Calm();
        Ok("two notches: larger", size.Value == 240, size.Value);
        Ok(
            "  the page under the mouse stays there",
            Math.Abs(PartOfTile(there, 200) - part) < 0.02,
            PartOfTile(there, 200) + " " + part
        );
        Zoom(-240, there, 200);
        await Calm();
        Ok("  and back", size.Value == 200 && Math.Abs(PartOfTile(there, 200) - part) < 0.02, PartOfTile(there, 200));
        Zoom(-12000, null, 200);
        await Calm();
        Ok("  not smaller than the smallest", size.Value == size.Minimum, size.Value);
        size.Value = sizeBefore;
        await Calm();
        SetView(true);
        await Calm();
        Ok("list: preview instead of image size", !size.IsVisible && previewChoice.IsVisible && !previewOn);
        Width = 900;
        Height = 560;
        await Calm();
    }

    async Task<string> EnterAtEnd()
    {
        FocusCell(Lines().Last(), MainColumn);
        await Calm();
        return await Press(Key.Enter);
    }

    class ListSpeed
    {
        public double Open;
        public double Draw;
        public double Enter; // 9 out of 10 are faster
        public string Mark;
    }

    // List with all columns: open, redraw, step through with Enter
    async Task<ListSpeed> MeasureList(int figure)
    {
        foreach (var s in columns.All)
            s.On = true;
        SetView(false);
        ManyDocs(figure, i => "2024-12-16 Rechnung " + (i + 1));
        SetView(true);
        await Calm();
        var t = new ListSpeed
        {
            Open = double.MaxValue,
            Draw = double.MaxValue,
            Enter = double.MaxValue,
        };
        // The best of three rounds, as with Measure. The PC is sometimes throttled for seconds, then even a calculation
        // without the editor stalls: in that case one more round follows. A slow editor still stands out in every one
        calculating.Clear();
        int disturbed = 0;
        for (int k = 0; k < 3 + disturbed && k < 12; k++)
        {
            int ab = calculating.Count;
            t.Open = Math.Min(
                t.Open,
                Measure(
                    1,
                    () =>
                    {
                        TearDownTable();
                        Redraw();
                    }
                )
            );
            t.Draw = Math.Min(t.Draw, Measure(5, Redraw));
            t.Enter = Math.Min(t.Enter, await MeasureEnter(Math.Min(figure - 1, Many(150, 40))));
            if (calculating.Skip(ab).OrderBy(x => x).ElementAt((calculating.Count - ab) * 9 / 10) > 4 * calculating.Min())
                disturbed++;
        }
        t.Mark = Mark();
        Console.WriteLine(
            string.Format(
                "  List with {0} documents: build {1:0} ms, redraw {2:0.0} ms, Enter {3:0.0} ms{4}",
                figure,
                t.Open,
                t.Draw,
                t.Enter,
                disturbed > 0 ? ", PC gedrosselt in " + disturbed + " Durchgängen" : ""
            )
        );
        return t;
    }

    readonly List<double> calculating = new List<double>(); // how long calculating took
    static double computed;

    static void Calculate()
    {
        for (int i = 0; i < 50000; i++)
            computed = computed * 0.999 + i;
    }

    // Enter this many times from the first document; 9 out of 10 are faster than the result
    async Task<double> MeasureEnter(int times)
    {
        FocusMain(Docs[0]);
        await Calm();
        var timesList = new List<double>();
        for (int i = 0; i < times; i++)
        {
            calculating.Add(Measure(1, Calculate));
            var clock = Stopwatch.StartNew();
            RowKey(Lines().First(x => x.Edge.IsKeyboardFocusWithin), Key.Enter, false);
            UpdateLayout();
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Loaded);
            timesList.Add(clock.Elapsed.TotalMilliseconds);
        }
        timesList.Sort();
        return timesList[timesList.Count * 9 / 10];
    }

    async Task ManyTest(string o)
    {
        // Compared instead of timed: here all parts run at the same time. "speed" checks the real times
        var few = await MeasureList(50);
        var many = await MeasureList(Many(500, 160));
        int built = Lines().Count(z => z.Grid != null);
        Ok("Enter many times", many.Mark == Many(151, 41) + " titel", many.Mark);
        Ok("only visible rows built", built > 10 && built < 90, built);
        Ok(
            "many documents hardly slower than 50",
            many.Open < 4 * few.Open + 50 && many.Draw < 6 * few.Draw + 20 && many.Enter < 4 * few.Enter + 20,
            many.Open + " " + many.Draw + " " + many.Enter
        );
        foreach (var s in new[] { "name", "status", "quelle" })
            ShowColumn(s, false);
        for (int i = 0; i < 40; i++)
        {
            Docs[i].Correspondent = i % 3 == 0 ? "Stadtwerke Musterstadt" : "Erika Muster";
            Docs[i].Type = i % 2 == 0 ? "Rechnung" : "Vertrag";
            Docs[i].Tags.AddRange(new[] { "Steuern", "Wohnung" }.Take(1 + i % 2));
        }
        view.ScrollToTop();
        Draw();
        await Calm();
        Console.WriteLine("  whole rows at 1240 x 860: " + (int)(view.ViewportHeight / RowHeight));
        Photo(this, o + @"\m2.png");
        view.ScrollToEnd();
        await Calm();
        Ok("scrolled to the end: rows are there", Lines().Last().Grid != null && Lines()[20].Grid == null);
        Photo(this, o + @"\l1.png");
        await Task.Delay(500);
        int loaded = SharpLoaded;
        for (int i = 0; i < 5; i++)
            Draw();
        await Calm();
        await Task.Delay(200);
        Ok("page image not loaded again when redrawing", SharpLoaded == loaded && loaded > 0, SharpLoaded - loaded);
    }
}
