// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Change many documents at once: placeholders, preview, undo, restart
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

public partial class T
{
    // Typing in a field with names narrows its list down
    void NarrowTest(string o)
    {
        string set = "";
        var c = NameBox(new[] { "Baur", "Musterbank", "Muster GmbH", "Stadtwerke" }, "", x => set = x);
        c.Width = 190;
        c.VerticalAlignment = VerticalAlignment.Top;
        var w = new Window
        {
            Width = 300,
            Height = 300,
            Content = c,
            Resources = Resources,
        };
        Show(w);
        w.Activate();
        w.UpdateLayout();
        try
        {
            c.ApplyTemplate();
            var field = (TextBox)c.Template.FindName("PART_EditableTextBox", c);
            field.Focus();
            Action<string> type = letters =>
            {
                foreach (char x in letters)
                    field.RaiseEvent(
                        new TextCompositionEventArgs(
                            Keyboard.PrimaryDevice,
                            new TextComposition(InputManager.Current, field, x.ToString())
                        )
                        {
                            RoutedEvent = TextCompositionManager.TextInputEvent,
                        }
                    );
            };
            Func<string> state = () =>
                field.Text + "|" + set + "|" + (c.IsDropDownOpen ? string.Join(",", c.Items.Cast<string>()) : "closed");
            type("must");
            Ok("typing narrows the list", state() == "must|must|Musterbank,Muster GmbH", state());
            type("er g");
            Ok("  the next letters go on behind it", state() == "muster g|muster g|Muster GmbH", state());
            c.SelectedIndex = 0;
            Ok("  choosing takes the name", state() == "Muster GmbH|Muster GmbH|Muster GmbH", state());
            c.IsDropDownOpen = false;
            c.IsDropDownOpen = true;
            Ok("  opened again it shows all", c.Items.Count == 4 && field.Text == "Muster GmbH", state());
            field.CaretIndex = field.Text.Length;
            type("x");
            Ok("  nothing fits: closed, the text stays", state() == "Muster GmbHx|Muster GmbHx|closed", state());
            field.SelectAll();
            type("BAUR");
            Ok("  typed completely: nothing left to choose", state() == "BAUR|BAUR|closed", state());
            c.IsDropDownOpen = true;
            field.SelectAll();
            type("werk");
            Ok("  also in the middle of the name", state() == "werk|werk|Stadtwerke", state());
            c.IsDropDownOpen = false;
        }
        finally
        {
            w.Close(); // an open window would keep the test from ending
        }
    }

    async Task BulkTest(string o)
    {
        try
        {
            Answer.Clear();
            await Open(o + @"\v.pdf", ImportKind.Finished);
            selected.UnionWith(workspace.Pages);
            SplitUp(Selection);
            await Task.Run(() => texts.Wait());
            Service.Lists = new[] { "tags", "document_types", "correspondents" }.ToDictionary(
                x => x,
                x => new SortedDictionary<string, int>(StringComparer.CurrentCultureIgnoreCase)
            );
            Service.Lists["tags"]["Wohnung"] = 1;
            Service.Lists["correspondents"]["Stadtwerke"] = 1;
            Draw();
            string[] names = { "2024-12-16 Rechnung Strom", "Vertrag", "2023-01-05 Erika Muster Bescheid.pdf" };
            for (int i = 0; i < 3; i++)
            {
                Docs[i].Forget();
                Docs[i].Name = names[i];
                Docs[i].Date = FileNames.DateFrom(names[i]);
            }
            Docs[2].Correspondent = "Erika Muster";
            Docs[2].Tags.Add("Alt");
            Draw();
            UpdateLayout();
            var nameFields = Children<TextBox>(view)
                .Where(x => x.Tag is Tuple<Doc, string> && ((Tuple<Doc, string>)x.Tag).Item2 == "name");
            var titleFields = Children<TextBox>(view)
                .Where(x => x.Tag is Tuple<Doc, string> && ((Tuple<Doc, string>)x.Tag).Item2 == "titel");
            double width = Width;
            Width = 950;
            await Task.Delay(200);
            Photo(this, o + @"\en.png");
            Ok(
                "narrow: title exactly below the name",
                titleFields
                    .Zip(
                        nameFields,
                        (x, y) => (int)x.ActualWidth == (int)y.ActualWidth && Math.Abs(x.TranslatePoint(new Point(), y).X) < 1
                    )
                    .All(x => x)
            );
            Width = 1240;
            // how long the window takes depends on what else is running
            Func<bool> beside = () =>
                titleFields
                    .Zip(
                        nameFields,
                        (x, y) =>
                            Math.Abs(x.TranslatePoint(new Point(), y).Y) < 1 && x.TranslatePoint(new Point(), y).X > y.ActualWidth
                    )
                    .All(x => x)
                && ConnectButtons().All(x => nameFields.Any(y => Math.Abs(x.TranslatePoint(new Point(), y).Y) < 1));
            for (int i = 0; i < 50 && !beside(); i++)
                await Task.Delay(100);
            Ok("wide: title beside the name, joining on the same line", beside());
            Photo(this, o + @"\ew.png");
            var tagsBefore = Docs[2].Tags.ToArray();
            Docs[2].Tags.AddRange(Enumerable.Range(1, 6).Select(x => "Langes Schlagwort " + x));
            Draw();
            UpdateLayout();
            Ok(
                "several lines of tags: the date stays as high as before",
                Children<TextBox>(view)
                    .Where(x => x.Tag is Tuple<Doc, string> && ((Tuple<Doc, string>)x.Tag).Item2 == "datum")
                    .Select(x => (int)x.ActualHeight)
                    .Distinct()
                    .Count() == 1
            );
            view.ScrollToBottom();
            Photo(this, o + @"\eq.png");
            view.ScrollToTop();
            Docs[2].Tags.Clear();
            Docs[2].Tags.AddRange(tagsBefore);
            Draw();
            Width = width;
            await Task.Delay(200);
            Ok(
                "name fields equally long",
                nameFields.Count() == 3 && nameFields.Select(x => (int)x.ActualWidth).Distinct().Count() == 1,
                string.Join(",", nameFields.Select(x => (int)x.ActualWidth))
            );
            Photo(this, o + @"\e4.png");
            string before = Everything();

            var what = new BulkEdit { Name = "{Datum} {Korrespondent} {Titel} - {Typ}" };
            Func<int, string> name = i => what.For(Docs[i], i + 1, 3).Name;
            Ok("placeholders filled in", name(2) == "2023-01-05 Erika Muster Bescheid", name(2));
            Ok(
                "missing values leave no gaps",
                name(1) == "Vertrag" && name(0) == "2024-12-16 Rechnung Strom",
                name(0) + "|" + name(1)
            );
            what.Name = "{jahr}/{MONAT} {Nr} {Seiten}";
            Ok("upper and lower case do not matter, number", name(0) == "2024/12 1 1", name(0));
            Ok("number with leading zeros", what.For(Docs[0], 7, 120).Name == "2024/12 007 1", what.For(Docs[0], 7, 120).Name);
            what.Name = "{Foo}";
            Ok("unknown placeholder reported", what.Error != null && what.Error.Contains("{Foo}"), what.Error);
            what.Name = "";
            Ok("empty = change nothing", what.Empty && what.Error == null);
            what.Date = "31.02.2024";
            Ok("wrong date reported", what.Error != null);
            what = new BulkEdit { Name = "{Datum} {Korrespondent} {Titel}", Correspondent = "Stadtwerke" };
            what.TagsToAdd.Add("Wohnung");
            what.TagsToRemove.Add("alt");
            Ok(
                "the preview changes nothing",
                what.For(Docs[0], 1, 3).Name == "2024-12-16 Stadtwerke Rechnung Strom" && Everything() == before,
                Everything()
            );

            NarrowTest(o);
            BulkEdit result;
            var f = BulkWindow(BulkDocs(), out result);
            Show(f);
            var fields = Children<TextBox>(f).ToArray();
            fields[0].Text = "{Datum} {Korrespondent} {Titel}";
            Children<ComboBox>(f).First().Text = "Stadtwerke";
            f.UpdateLayout();
            var line = (BulkRow)Children<ListView>(f).First().Items[0];
            Ok(
                "the window shows the result",
                result.Correspondent == "Stadtwerke"
                    && line.New == "2024-12-16 Stadtwerke Rechnung Strom"
                    && line.Title == "Rechnung Strom",
                line.New + " / " + line.Title
            );
            await Task.Delay(200);
            Func<string, string> onButton = x =>
                string.Join(
                    "|",
                    Children<TextBlock>(Children<Button>(f).First(y => AutomationProperties.GetName(y) == "{" + x + "}"))
                        .Select(y => y.Text)
                );
            Ok("values on the buttons: first document", onButton("Datum") == "Datum|2024-12-16", onButton("Datum"));
            Ok("  empty = dash", onButton("Korrespondent") == "Korrespondent|–", onButton("Korrespondent"));
            Photo(f, o + @"\e5.png");
            Func<string> places = () =>
                string.Join(
                    ",",
                    Children<Button>(f).Select(x => (int)x.TranslatePoint(new Point(), f).X + "/" + (int)x.ActualWidth)
                );
            string placesBefore = places();
            var rows = Children<ListView>(f).First();
            rows.SelectedIndex = 2;
            f.UpdateLayout();
            Ok(
                "  clicked document",
                onButton("Datum") == "Datum|2023-01-05" && onButton("Korrespondent") == "Korrespondent|Erika Muster",
                onButton("Datum") + " " + onButton("Korrespondent")
            );
            Ok("  the buttons do not move", places() == placesBefore, placesBefore + " -> " + places());
            fields[0].Text = "{Datum} {Titel}";
            Ok(
                "  typing keeps the document",
                rows.SelectedIndex == 2 && onButton("Datum") == "Datum|2023-01-05",
                rows.SelectedIndex
            );
            f.Close();

            var help = HelpWindow();
            Show(help);
            await Task.Delay(200);
            Photo(help, o + @"\e6.png");
            var texts2 = Children<TextBlock>(help).Select(x => x.Text).ToArray();
            Ok("the help names all placeholders", BulkEdit.Placeholders.All(x => texts2.Any(y => y.Contains("{" + x + "}"))));
            Ok("help in German", texts2.Contains("Tasten") && !texts2.Contains("Shortcuts"));
            var searchField = Children<TextBox>(help).First();
            Func<string> found = () => string.Join("|", Children<TextBlock>(help).Where(x => x.IsVisible).Select(x => x.Text));
            double high = help.ActualHeight;
            searchField.Text = "dreh";
            help.UpdateLayout();
            Ok(
                "help: search finds the key",
                found().Contains("Strg+← →") && found().Contains("Tasten") && !found().Contains("{Nr}"),
                found()
            );
            Photo(help, o + @"\es.png");
            searchField.Text = "gibtesnicht";
            help.UpdateLayout();
            Ok(
                "  nothing found, the window keeps its size",
                found().Contains("Nichts gefunden") && help.ActualHeight == high,
                found()
            );
            searchField.Text = "";
            help.UpdateLayout();
            Ok("  empty: everything again", found().Contains("{Nr}") && !found().Contains("Nichts gefunden"));
            help.Close();

            selected.Clear();
            selected.Add(Docs[1].Pages[0]);
            Ok("only marked documents", BulkDocs().SequenceEqual(new[] { Docs[1] }));
            selected.Clear();
            ChangeSeveral(BulkDocs(), what);
            string later = Everything();
            Ok(
                "all changed",
                Docs.All(d => d.Correspondent == "Stadtwerke" && d.Tags.SequenceEqual(new[] { "Wohnung" }))
                    && Docs[2].Name == "2023-01-05 Stadtwerke Bescheid"
                    && FileNames.TitleOf(Docs[2], "") == "Bescheid",
                later
            );
            // as after a crash: back up, read anew, take back there
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var fresh = new Workspace();
            fresh.BringBack(
                js.Deserialize<SavedState>(js.Serialize(workspace.Accept(1))),
                System.IO.Path.GetDirectoryName(workspace.Pages.First().Jpg),
                global::PageImage.Small
            );
            fresh.Undo();
            Ok(
                "undo also works after a restart",
                fresh.Docs.Select(d => d.Name).SequenceEqual(names),
                string.Join("|", fresh.Docs.Select(d => d.Name))
            );
            Undo();
            Ok("undo brings back all names and fields", Everything() == before, Everything());
            Redo();
            Ok("redo", Everything() == later, Everything());
            Undo();
            // Page steps must not reset typed names
            Omit(new[] { Docs[0].Pages[0] });
            Docs[0].Name = "getippt";
            Undo();
            Ok("other steps leave names alone", Docs[0].Name == "getippt", Docs[0].Name);
            // large batch
            var many = Enumerable
                .Range(0, 2000)
                .Select(i => new Doc { Name = "2024-12-16 Brief " + i, Date = "16.12.2024" })
                .ToArray();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < many.Length; i++)
                what.For(many[i], i + 1, many.Length);
            Ok("preview for 2000 documents is fast", clock.ElapsedMilliseconds < 400, clock.ElapsedMilliseconds);
            Console.WriteLine("  2000 documents: " + clock.ElapsedMilliseconds + " ms");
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

    string Everything()
    {
        return string.Join(" | ", Docs.Select(d => new JavaScriptSerializer().Serialize(d.Fields)));
    }

    static IEnumerable<X> Children<X>(DependencyObject x)
        where X : DependencyObject
    {
        foreach (var y in LogicalTreeHelper.GetChildren(x).OfType<DependencyObject>())
        {
            if (y is X)
                yield return (X)y;
            foreach (var z in Children<X>(y))
                yield return z;
        }
    }
}
