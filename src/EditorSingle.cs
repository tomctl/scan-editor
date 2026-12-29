// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// File single documents already, keep working on the rest
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

public partial class Editor
{
    bool savesSingle; // same as the large button; without Paperless always save
    ImportKind loadingKind; // what is being loaded
    readonly Dictionary<Doc, TextBox> nameBoxes = new Dictionary<Doc, TextBox>(); // view "Seiten"

    // Everything at once only works when idle, single documents also while a PDF is loading
    bool CanFile(ICollection<Doc> only)
    {
        return !busy && (!IsScanning || only != null && loading != null);
    }

    // Why this document cannot go yet; null = it can
    protected string Obstacle(Doc d)
    {
        if (IsScanning && loading == null)
            return Lang.T("Only after scanning");
        // while loading, new pages always come after the last one, but backs go anywhere in between
        if (IsScanning && (newest == null || loadingKind != ImportKind.Finished || d.Pages.Contains(newest)))
            return Lang.T("Still loading");
        if (IsScanning && WaitsForPdf(d))
            return Lang.T("Still loading");
        if (Backs > 0 && d.Pages.Any(Fronts.Contains))
            return Lang.T("Back pages are still missing");
        if (d.Pages.All(x => x.Omitted))
            return Lang.T("All pages are left out");
        return null;
    }

    protected bool IsBeingRead(Doc d)
    {
        return images.Pending(d.Pages) || texts.Pending(d.Pages);
    }

    void LabelFileButtons(Button button, string send, string saveThem, string tip)
    {
        button.Content = savesSingle ? saveThem : send;
        button.ToolTip = tip;
    }

    string FileTip(Doc d)
    {
        return Obstacle(d)
            ?? (
                savesSingle
                    ? Lang.T("Save only this document as PDF (Ctrl+Enter)")
                        + "\n"
                        + FileText(d)
                        + "\n"
                        + Lang.T("Folder: {0}", TargetFolder)
                    : Lang.T("Send only this document to Paperless (Ctrl+Enter)")
            );
    }

    // With Paperless the list shows the title, but the file is named after the name
    static string FileText(Doc d)
    {
        string name = FileNames.FileName(d.Name, "");
        return name != ""
            ? Lang.T("File name: {0}", name + ".pdf")
            : Lang.T("Without a name the file is called “Scan” plus date and time");
    }

    // On the right in the box of a document
    void FileButton(DockPanel line, Doc d)
    {
        var button = AddButton(line, "", null, async () => await FileSingle(new[] { d }, false));
        LabelFileButtons(button, Lang.T("Send"), Lang.T("Save"), FileTip(d));
        WithIcon(button, savesSingle ? "\uE74E" : "\uE724");
        button.Padding = new Thickness(12, 3, 12, 3);
        button.MinHeight = 30;
        // a light tint: easy to find, but quieter than the main button at the top
        button.Background = Hue("#EDF3FE");
        button.BorderBrush = Hue("#B5CAF2");
        button.Foreground = Hue("#2456B4");
        button.Focusable = false;
        button.IsEnabled = Obstacle(d) == null;
        button.Visibility = d.IsSent ? Visibility.Hidden : Visibility.Visible;
        ToolTipService.SetShowOnDisabled(button, true);
        DockPanel.SetDock(button, Dock.Right);
        button.Margin = new Thickness(0, 0, 2, 0);
        var more = AddButton(line, null, Lang.T("More for this document, also with a right click"), null);
        more.Click += (s, e) => DocMenu(more, d).IsOpen = true;
        WithIcon(more, "\uE712");
        AutomationProperties.SetName(more, (string)more.ToolTip);
        more.Padding = new Thickness(6, 3, 6, 3);
        more.Margin = new Thickness(0);
        more.MinHeight = 30;
        more.Focusable = false;
        DockPanel.SetDock(more, Dock.Right);
        line.Children.Remove(more);
        line.Children.Insert(line.Children.IndexOf(button), more); // outside
    }

    // What is only needed sometimes. below = null: at the mouse
    protected ContextMenu DocMenu(UIElement below, Doc d, Page page = null)
    {
        var menu = Menu(below);
        bool calmly = !IsScanning && !busy;
        if (page != null && d.Pages.Contains(page) && !(page.IsSeparator && page.Omitted))
        {
            // Right click on one of several selected pages means all of them
            var pages = selected.Contains(page) ? Selection : new[] { page };
            SeparatorMenuItem(menu, pages, calmly && !d.IsSent);
            menu.Items.Add(new Separator());
        }
        if (Service.Ready)
        {
            bool saveThem = !savesSingle;
            DocMenuItem(
                menu,
                saveThem ? "\uE74E" : "\uE724",
                saveThem ? Lang.T("Save as PDF") : Lang.T("Send to Paperless"),
                !d.IsSent && Obstacle(d) == null,
                async () => await FileSingle(new[] { d }, false, saveThem)
            );
        }
        DocMenuItem(
            menu,
            "\uE72C",
            Lang.T("Read again"),
            calmly && !d.IsSent && d.Visible.Length > 0,
            async () => await ReadOutAgain(d)
        );
        if (!FlipMenuItem(menu, d))
            InterleaveMenuItem(menu, SingleInterleavable(d), () => Interleave(SingleInterleavable(d)));
        int number = Docs.IndexOf(d);
        if (asList && number > 0)
        {
            DocMenuItem(menu, "\uE71B", Lang.T("Join with document {0}", number), !IsScanning, () => AppendAtEnd(d));
            BacksMenuItem(menu, d);
        }
        if (!asList)
        {
            DocMenuItem(
                menu,
                "\uE8B3",
                WhollySelected(d) ? Lang.T("Clear selection") : Lang.T("Select all pages"),
                !IsScanning,
                () => SelectBox(d)
            );
            DocMenuItem(menu, "\uE721", Lang.T("Select pages") + " …", calmly, () => SelectByRule(d)).ToolTip = Lang.T(
                "Every second page, for example, or all with certain words in the text"
            );
        }
        menu.Items.Add(new Separator());
        var toDelete = DocMenuItem(menu, "\uE74D", Lang.T("Delete document"), calmly, () => Delete(d.Pages.ToArray()));
        if (calmly)
            toDelete.Foreground = Hue("#B8323F");
        return menu;
    }

    // A PDF with all fronts first, then all backs
    Page[] SingleInterleavable(Doc d)
    {
        return IsScanning || d.IsSent || d.Pages.Select(x => x.Source).Distinct().Count() > 2
            ? null
            : workspace.Interleavable(d.Pages);
    }

    // The one beside the list
    Page ShownPage(Doc d)
    {
        var pages = d == listDoc && previewOn ? Shown(d) : new Page[0];
        return listPage < pages.Length ? pages[listPage] : null;
    }

    void SeparatorMenuItem(ContextMenu menu, Page[] pages, bool works)
    {
        DocMenuItem(
            menu,
            "\uE8C6",
            pages.Length == 1 ? Lang.T("Use as separator sheet") : Lang.T("Use as separator sheets"),
            works,
            async () => await UseAsSeparator(pages)
        ).ToolTip = Lang.T("A new document starts after it, and the sheet itself is left out");
    }

    MenuItem DocMenuItem(ContextMenu menu, string icon, string text, bool works, Action action)
    {
        var menuItem = MenuEntry(
            menu,
            text,
            () =>
            {
                menuOpen = false; // Closed only comes later, until then nothing would be redrawn
                action();
            }
        );
        menuItem.IsEnabled = works;
        menuItem.Icon = new TextBlock
        {
            Text = icon,
            FontFamily = Icons,
            Width = 26,
        };
        return menuItem;
    }

    // Right click on a box or row. Text boxes have their own menu
    void WithDocMenu(FrameworkElement area, Doc d, Action before)
    {
        area.MouseRightButtonUp += (s, e) =>
        {
            for (var x = e.OriginalSource as DependencyObject; x != null && x != area; x = ParentOf(x))
                if (x is TextBoxBase || x is ComboBox)
                    return;
            e.Handled = true;
            if (before != null)
                before();
            DocMenu(null, d, asList ? ShownPage(d) : pageUnderMouse).IsOpen = true;
        };
    }

    static DependencyObject ParentOf(DependencyObject x)
    {
        return x is Visual ? VisualTreeHelper.GetParent(x) : LogicalTreeHelper.GetParent(x);
    }

    // The one being typed in, otherwise the one under the mouse
    protected Doc CurrentDoc()
    {
        if (asList)
            return listDoc;
        var selection = OpenField();
        var field = selection ?? Keyboard.FocusedElement as FrameworkElement;
        var here = field == null ? null : field.Tag as Tuple<Doc, string>;
        var d = here != null ? here.Item1 : underMouse;
        return d != null && Docs.Contains(d) ? d : null;
    }

    // Ctrl+Enter
    public async Task FileCurrent()
    {
        var selection = OpenField();
        if (selection != null)
            selection.IsDropDownOpen = false;
        var d = CurrentDoc();
        if (d == null)
        {
            // do not send what the user may not mean at all
            FocusField(Docs.FirstOrDefault(x => DocShown(x) && !x.IsSent));
            if (Docs.Count > 0)
                Report(Lang.T("Ctrl+Enter applies to the document you are typing in."));
        }
        else if (d.IsSent)
            FocusField(NextInLine(new[] { d }));
        else
            await FileSingle(new[] { d }, true);
    }

    // The next open document after it, otherwise the last one before it
    Doc NextInLine(ICollection<Doc> gone)
    {
        int last = Docs.FindLastIndex(gone.Contains);
        Func<Doc, bool> pending = x => !gone.Contains(x) && !x.IsSent && DocShown(x);
        return Docs.Skip(last + 1).FirstOrDefault(pending) ?? Docs.Take(last + 1).LastOrDefault(pending);
    }

    public async Task FileSingle(Doc[] what, bool jump, bool? saveThem = null)
    {
        if (!CanFile(what) || what.Length == 0)
            return;
        DrawIfDue();
        foreach (var d in what)
        {
            string reason = Obstacle(d) ?? (IsBeingRead(d) ? Lang.T("Still being read, try again in a moment") : null);
            if (reason == null)
                continue;
            Report(Lang.T("Document {0}: {1}", Docs.IndexOf(d) + 1, reason), true);
            return;
        }
        var afterwards = NextInLine(what);
        if (saveThem ?? savesSingle)
            await Save(what);
        else
            await Send(what);
        if (afterwards != null && (jump || asList) && !what.Any(Docs.Contains))
            FocusField(afterwards);
    }

    void FocusField(Doc d)
    {
        TextBox field;
        if (asList)
            FocusMain(d);
        else if (d != null && nameBoxes.TryGetValue(d, out field))
        {
            field.Focus();
            field.BringIntoView();
        }
    }

    // Take it out of the window without changing anything else: open stack, selection, history and page position stay
    void TakeOut(ICollection<Doc> gone, string text)
    {
        double scroll = ScrollWithout(gone);
        Remember(Lang.N("{0} document filed", "{0} documents filed", gone.Count));
        workspace.ForgetStack(gone.SelectMany(d => d.Pages).ToArray());
        Docs.RemoveAll(gone.Contains);
        // Leftovers in which everything is omitted disappear with the last document, as with the large button
        if (!IsScanning && Backs == 0 && Docs.All(d => d.Visible.Length == 0))
        {
            Docs.Clear();
            Fronts.Clear();
        }
        Unsaved = Docs.Any(d => !d.IsSent);
        if (Docs.Count == 0)
            done = "✓ " + text;
        Draw();
        view.UpdateLayout();
        view.ScrollToVerticalOffset(scroll);
    }

    // What drops out above the visible part is subtracted: the rest stays in place, the next document moves up
    double ScrollWithout(ICollection<Doc> gone)
    {
        double workspace = view.VerticalOffset;
        double fresh = workspace;
        var shown = Docs.Where(DocShown).ToArray();
        for (int i = 0; i < shown.Length && i < list.Children.Count; i++)
            if (gone.Contains(shown[i]))
            {
                var space = LayoutInformation.GetLayoutSlot((FrameworkElement)list.Children[i]);
                fresh -= Math.Max(0, Math.Min(workspace - space.Top, space.Height));
            }
        return Math.Max(0, fresh);
    }

    // Before filing, back up under which number it goes into the outbox. If the editor crashes meanwhile, it is clear afterwards where the document is
    SavedState RememberOnTheWay(List<Doc> what, List<OutboxItem> outboxView)
    {
        for (int i = 0; i < what.Count; i++)
            what[i].OnTheWay = outboxView[i].Id;
        return workspace.Accept(runNumber, false); // it has to be quick; the timer backs up the history again right afterwards
    }

    // On start, after state and outbox have been read
    void ResolveOnTheWay()
    {
        if (outbox == null || Docs.All(d => d.OnTheWay == null))
            return;
        if (workspace.ResolveOnTheWay(new HashSet<string>(outbox.All().Select(x => x.Id))) == 0)
            return;
        Backup();
        Draw();
    }
}
