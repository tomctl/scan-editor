// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Bar for selected pages: replaces the buttons at the top, nothing jumps
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class T
{
    int SelectionRows()
    {
        UpdateLayout();
        return Buttons(selectionBar)
            .Where(x => x.IsVisible)
            .Select(x => (int)x.TranslatePoint(new Point(), selectionBar).Y / 20)
            .Distinct()
            .Count();
    }

    double PageTop()
    {
        UpdateLayout();
        return view.TranslatePoint(new Point(), this).Y;
    }

    static void MenuPhoto(ContextMenu m, string file)
    {
        m.UpdateLayout();
        var r = new RenderTargetBitmap(
            (int)Math.Ceiling(m.ActualWidth),
            (int)Math.Ceiling(m.ActualHeight),
            96,
            96,
            PixelFormats.Pbgra32
        );
        r.Render(m);
        var e = new PngBitmapEncoder();
        e.Frames.Add(BitmapFrame.Create(r));
        using (var f = File.Create(file))
            e.Save(f);
    }

    async Task SelectionTest(string o)
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        try
        {
            await Open(o + @"\v.pdf", ImportKind.Finished);
            await Open(o + @"\v.pdf", ImportKind.Finished);
            foreach (int width in new[] { 1240, 1080, 1079, 900 })
            {
                Width = width;
                SelectNothing();
                double before = PageTop();
                Photo(this, o + @"\y" + (width == 900 ? 3 : 1) + ".png");
                selected.UnionWith(workspace.Pages.Take(2));
                Draw();
                int rows = SelectionRows();
                Photo(this, o + @"\y" + (width == 900 ? 4 : 2) + ".png");
                Ok(width + ": buttons in one row", rows == 1, rows);
                Ok("the pages do not jump", Math.Abs(PageTop() - before) < 1, before + " " + PageTop());
            }
            Func<string> shown = () =>
                string.Join(
                    ",",
                    Buttons(selectionBar).Where(x => x.IsVisible).Select(x => x.Content as string).Where(x => x != null)
                );
            Func<bool> singleInMenu = () =>
                SelectionMenu(this).Items.OfType<MenuItem>().Any(x => "In einzelne Dokumente".Equals(x.Header));
            Ok("narrow: single documents are in the menu", !shown().Contains("In einzelne") && singleInMenu(), shown());
            Width = 1240;
            UpdateLayout();
            Ok("wide: not in the menu as well", !singleInMenu());
            Ok("bar", shown() == "✕,Drehen,Zu einem Dokument,In einzelne Dokumente,Weglassen,Löschen", shown());
            foreach (int width in new[] { 1240, 900 })
            {
                Width = width;
                IsScanning = true;
                Draw();
                int rows = SelectionRows();
                Ok(width + ": while scanning in one row", rows == 1, rows);
                Ok("  only what moves no pages, and stop", shown() == "Anhalten,✕,Drehen,Begradigen,Weglassen", shown());
                Photo(this, o + @"\y" + (width == 900 ? 9 : 8) + ".png");
                IsScanning = false;
                Draw();
            }
            IsScanning = true;
            Draw();
            Click(this, "Weglassen");
            Ok("  leaving out while scanning", Selection.Length == 2 && Selection.All(x => x.Omitted));
            Click(this, "Behalten");
            Ok("  and keeping", Selection.All(x => !x.Omitted));
            stopRequested = false;
            Buttons(selectionBar).First(x => "Anhalten".Equals(x.Content)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Ok("  stop works in the bar, too", stopRequested);
            stopRequested = false;
            IsScanning = false;
            Draw();
            Width = 1240;
            selected.UnionWith(workspace.Pages);
            Draw();
            UpdateLayout();
            Photo(this, o + @"\y5.png");
            var more = SelectionMenu(this);
            more.IsOpen = true;
            await Task.Delay(300);
            MenuPhoto(more, o + @"\y7.png");
            more.IsOpen = false;
            selected.Clear();
            selected.Add(workspace.Pages.First());
            Draw();
            int beforeDelete = workspace.Pages.Count();
            Click("Löschen");
            Ok("„Löschen“ deletes the selected page", workspace.Pages.Count() == beforeDelete - 1, workspace.Pages.Count());
            Undo();
            Ok("  undo brings it back", workspace.Pages.Count() == beforeDelete, workspace.Pages.Count());

            // ⋯ on the document
            Func<Doc, string, MenuItem> menuItem = (d, text) =>
                DocMenu(null, d).Items.OfType<MenuItem>().FirstOrDefault(x => text.Equals(x.Header));
            Action<MenuItem> started = x => x.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            await WaitFor(() => !images.Pending(workspace.Pages) && !texts.Pending(workspace.Pages));
            Ok(
                "⋯ without Paperless: no sending",
                menuItem(Docs[0], "An Paperless senden") == null && menuItem(Docs[0], "Als PDF speichern") == null
            );
            SelectNothing();
            started(menuItem(Docs[1], "Alle Seiten markieren"));
            Ok("⋯ selects exactly this document", selected.SetEquals(Docs[1].Pages), selected.Count);
            started(menuItem(Docs[1], "Auswahl aufheben"));
            Ok("  and clears it again", selected.Count == 0);
            var stays = Docs[0];
            started(menuItem(Docs[1], "Dokument löschen"));
            Ok("⋯ only deletes this document", Docs.Count == 1 && Docs[0] == stays, Docs.Count);
            Undo();
            Ok("  undo brings it back", Docs.Count == 2, Docs.Count);
            SetView(true);
            UpdateLayout();
            lastMenu = null;
            var line = Children<Border>(this).First(x => x.Tag is ListRow && ((ListRow)x.Tag).Doc == Docs[1]);
            line.RaiseEvent(
                new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Right)
                {
                    RoutedEvent = UIElement.MouseRightButtonUpEvent,
                }
            );
            Ok(
                "right click in the list: menu without page selection",
                lastMenu != null
                    && lastMenu.IsOpen
                    && lastMenu.Items.OfType<MenuItem>().All(x => !"Alle Seiten markieren".Equals(x.Header))
            );
            if (lastMenu != null)
            {
                await Task.Delay(300);
                MenuPhoto(lastMenu, o + @"\y6.png");
                lastMenu.IsOpen = false;
            }
            SetView(false);
            selected.UnionWith(workspace.Pages);
            Draw();
            Click(this, "✕");
            Ok("✕ clears the selection", selected.Count == 0 && !selectionBar.IsVisible);
            Clear();
            await PageRuleTest(o);
            await UndoImagesTest(o);
        }
        catch (Exception e)
        {
            failures++;
            Console.WriteLine("ABORTED " + e);
        }
        Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        Unsaved = false;
        Close();
        Environment.Exit(0);
    }
}
