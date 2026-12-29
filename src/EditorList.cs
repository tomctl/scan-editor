// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Bar above the documents (filter, view) and the large page beside the list. The rows: EditorTable.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

public partial class Editor
{
    public enum Filter
    {
        All,
        WithoutOmitted,
        OnlyOmitted,
        Duplicates,
    }

    protected Filter filter;
    protected bool asList;
    Filter filterBefore; // back there when there is nothing omitted or duplicate any more
    protected DockPanel filterBar; // filter on the left, imports on the right
    StackPanel imports;
    ScrollViewer importScroller;
    protected StackPanel filterChoice;
    bool showNeeded; // since it was last cleared there was something to filter
    StackPanel viewChoice; // in the footer
    StackPanel imageSize; // beside it, only in the view "Seiten"
    protected StackPanel previewChoice; // in the same place, only in the list
    StackPanel group; // toggles that belong together
    protected Border filterFrame;
    protected Border pageImageView; // to the right of the list
    Doc listDoc; // the document whose name is being edited
    int listPage;

    void BuildFilterBar()
    {
        // Fixed height: neither the filter nor further imports push the pages around
        filterBar = new DockPanel { Height = 36, LastChildFill = false };
        filterChoice = new StackPanel { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed };
        filterBar.Children.Add(filterChoice);
        imports = new StackPanel { Orientation = Orientation.Horizontal };
        var scroll = importScroller = new ScrollViewer
        {
            Content = imports,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalAlignment = VerticalAlignment.Top,
            Focusable = false,
        };
        scroll.PreviewMouseWheel += (s, e) =>
        {
            scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - e.Delta / 2);
            e.Handled = true;
        };
        // On the far right, so it stays in place no matter how many imports there are
        ruleButton = AddButton(filterBar, null, Lang.T("Select pages by number or by words"), null);
        ruleButton.Click += (s, e) => RuleMenu(ruleButton).IsOpen = true;
        WithIcon(ruleButton, "\uE70D").FontSize = 11;
        AutomationProperties.SetName(ruleButton, (string)ruleButton.ToolTip);
        allButton = AddButton(
            filterBar,
            Lang.T("Select all"),
            Lang.T("All pages of all documents (Ctrl+A twice)"),
            ToggleEverything
        );
        foreach (var x in new[] { ruleButton, allButton })
        {
            Flat(x).Padding = new Thickness(6, 0, 6, 0);
            x.Height = 28;
            x.Margin = new Thickness(0);
            x.VerticalAlignment = VerticalAlignment.Top;
            DockPanel.SetDock(x, Dock.Right);
        }
        DockPanel.SetDock(scroll, Dock.Right);
        filterBar.Children.Add(scroll);
        filterFrame = new Border { Padding = new Thickness(18, 8, 18, 0), Child = filterBar };
        DockPanel.SetDock(filterFrame, Dock.Top);
        frame.Children.Add(filterFrame);
        pageImageView = new Border { Background = Brushes.White, Visibility = Visibility.Collapsed };
        DockPanel.SetDock(pageImageView, Dock.Right);
        frame.Children.Add(pageImageView);
        BuildSplitter();
        BuildTableHeader();
        frame.SizeChanged += (s, e) => PreviewWidth();
    }

    public void SetFilter(Filter fresh)
    {
        filter = fresh;
        if (fresh == Filter.All || fresh == Filter.WithoutOmitted)
            filterBefore = fresh;
        selected.Clear();
        Draw();
        view.ScrollToTop();
    }

    public void SetView(bool list)
    {
        asList = list;
        listDoc = null;
        Draw();
        if (list)
            FocusMain(Docs.FirstOrDefault(DocShown));
    }

    // While scanning and loading everything is always visible, to make clear that every page arrived
    protected bool Hidden(Page s)
    {
        if (IsScanning)
            return false;
        return filter == Filter.WithoutOmitted ? s.Omitted
            : filter == Filter.OnlyOmitted ? !s.Omitted
            : filter == Filter.Duplicates && (s.Omitted || !duplicate.ContainsKey(s));
    }

    // Whoever filters for something specific does not want to see the other documents
    bool DocShown(Doc d)
    {
        return IsScanning || filter == Filter.All || filter == Filter.WithoutOmitted || d.Pages.Any(x => !Hidden(x));
    }

    void ShowFilterBar()
    {
        int all = workspace.Pages.Count();
        int gone = workspace.Pages.Count(x => x.Omitted);
        int duplicates = duplicate.Keys.Count(x => !x.Omitted);
        if (filter == Filter.OnlyOmitted && gone == 0 || filter == Filter.Duplicates && duplicates == 0)
            filter = filterBefore; // nothing left, for example just deleted
        filterFrame.Visibility = all > 0 ? Visibility.Visible : Visibility.Collapsed;
        ruleButton.Visibility = allButton.Visibility = asList ? Visibility.Collapsed : Visibility.Visible;
        importScroller.Visibility = asList ? Visibility.Collapsed : Visibility.Visible; // pages get marked, there the source is in a column
        filterFrame.Padding = new Thickness(18, asList ? 3 : 8, 18, 0);
        viewChoice.Visibility = filterFrame.Visibility;
        viewChoice.Children.Clear();
        Group(viewChoice, null);
        Switcher(Lang.T("Pages"), Lang.T("All pages as images (Ctrl+L)"), !asList, () => SetView(false));
        Switcher(
            Lang.T("List"),
            Lang.T("All documents one below the other. Tab or Enter = next document (Ctrl+L)"),
            asList,
            () => SetView(true)
        );
        ShowPreviewChoice();
        ShowImports();
        // Once there, the filter stays until everything is cleared. In the list it is always there
        showNeeded = all > 0 && (showNeeded || gone + duplicates > 0);
        filterChoice.Visibility = showNeeded || asList ? Visibility.Visible : Visibility.Collapsed;
        filterChoice.Children.Clear();
        if (filterChoice.Visibility != Visibility.Visible)
            return;
        Group(filterChoice, Lang.T("Show"));
        FilterButton(Lang.T("All"), all, null, Filter.All);
        FilterButton(Lang.T("Without left out"), all - gone, Lang.T("Hide empty and left out pages"), Filter.WithoutOmitted);
        FilterButton(Lang.T("Left out"), gone, Lang.T("To check, keep or delete"), Filter.OnlyOmitted);
        FilterButton(
            Lang.T("Maybe duplicate"),
            duplicates,
            Lang.T("Only the second version, the first one stays"),
            Filter.Duplicates
        );
        if (asList)
            return; // only what is visible as an image gets deleted
        var shown = Docs.SelectMany(Shown).ToArray();
        bool works = !IsScanning && (filter == Filter.OnlyOmitted || filter == Filter.Duplicates);
        var toDelete = AddButton(
            filterChoice,
            Lang.T("Delete shown"),
            Lang.N(
                "Remove {0} page completely, “Undo” brings it back",
                "Remove {0} pages completely, “Undo” brings them back",
                shown.Length
            ),
            () => Delete(shown)
        );
        toDelete.Height = 28;
        toDelete.Padding = new Thickness(10, 0, 10, 0);
        toDelete.Margin = new Thickness(0);
        toDelete.VerticalAlignment = VerticalAlignment.Top;
        toDelete.Visibility = works ? Visibility.Visible : Visibility.Collapsed; // what is on the right stays there anyway
    }

    void FilterButton(string text, int total, string tip, Filter value)
    {
        var button = Switcher(text + " " + total, tip, filter == value, () => SetFilter(value));
        button.IsEnabled = !IsScanning && (total > 0 || value == Filter.All || value == Filter.WithoutOmitted);
    }

    // Toggles of which one applies lie together on a gray area
    void Group(Panel destination, string name)
    {
        var everything = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 18, 6) };
        if (name != null)
        {
            var text = FieldLabel(name);
            everything.Children.Add(text);
        }
        group = new StackPanel { Orientation = Orientation.Horizontal };
        everything.Children.Add(
            new Border
            {
                Background = Hue("#E6E9EF"),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(2),
                Child = group,
            }
        );
        destination.Children.Add(everything);
    }

    Button Switcher(string text, string tip, bool on, Action action)
    {
        var button = AddButton(group, text, tip, action);
        Flat(button).Padding = new Thickness(10, 3, 10, 3);
        button.Margin = new Thickness(0);
        button.Focusable = false;
        if (on)
        {
            button.Background = Brushes.White;
            button.BorderBrush = Hue("#D5DAE1");
            button.Foreground = Hue("#2F6FDE");
        }
        return button;
    }

    // ---------- List ----------

    // Name by hand: a date in it also applies to the date field
    void NameChanged(Doc d, string name)
    {
        d.Name = name;
        Unsaved = true;
        string date = FileNames.DateFrom(name);
        if (date != "" && !d.DateByHand)
            d.Date = date;
    }

    void TurnListPage(int direction)
    {
        if (!previewOn)
            return; // nothing to see
        int total = listDoc == null ? 0 : Shown(listDoc).Length;
        listPage = Math.Max(0, Math.Min(total - 1, listPage + direction));
        ShowPageImage();
    }

    // The page of the document whose name currently has the caret
    void ShowPageImage()
    {
        bool present = asList && Docs.Count > 0;
        headerFrame.Visibility = present ? Visibility.Visible : Visibility.Collapsed;
        separator.Visibility = present && previewOn ? Visibility.Visible : Visibility.Collapsed;
        pageImageView.Visibility = present && previewOn && !atEdge ? Visibility.Visible : Visibility.Collapsed;
        if (!present)
        {
            pageImageView.Child = null;
            return;
        }
        if (listDoc == null || !Docs.Contains(listDoc) || !DocShown(listDoc))
            listDoc = Docs.FirstOrDefault(DocShown);
        var pages = listDoc == null ? new Page[0] : Shown(listDoc);
        if (pages.Length == 0 || !previewOn)
        {
            pageImageView.Child = null;
            return;
        }
        listPage = Math.Max(0, Math.Min(pages.Length - 1, listPage));
        var s = pages[listPage];
        bool splittable = Splittable(listDoc, s);
        var key = Tuple.Create(
            Tuple.Create(s, s.Jpg, s.Omitted, s.Before != null, splittable),
            Docs.IndexOf(listDoc),
            listPage,
            pages.Length
        );
        if (pageImageView.Child != null && key.Equals(pageImageView.Tag))
            return; // is already there
        pageImageView.Tag = key;
        bool sharp = s.Jpg == sharpOf;
        var content = new DockPanel { Margin = new Thickness(12, 8, 12, 10) };
        var top = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        DockPanel.SetDock(top, Dock.Top);
        content.Children.Add(top);
        var back = AddButton(top, "◀", Lang.T("Previous page (Page Up)"), () => TurnListPage(-1));
        var position = Position();
        position.Text = Lang.T("Document {0}, page {1} of {2}", Docs.IndexOf(listDoc) + 1, listPage + 1, pages.Length);
        top.Children.Add(position);
        var forward = AddButton(top, "▶", Lang.T("Next page (Page Down)"), () => TurnListPage(1));
        back.IsEnabled = listPage > 0;
        forward.IsEnabled = listPage < pages.Length - 1;
        back.Focusable = forward.Focusable = false;
        content.Children.Add(PageTools(s, splittable));
        var image = new Image
        {
            Source = sharp ? sharpImage : s.Image,
            Opacity = s.Omitted ? 0.35 : 1,
            Stretch = Stretch.Fill,
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        listText = new TextSelection(Cursors.Hand) { ToolTip = Lang.T("View large and edit (Shift+F3). Drag to select text") };
        listText.Clicked += () => PageLarge(listDoc);
        CopyMenu(listText);
        var both = new Grid { Width = s.Image.PixelWidth, Height = s.Image.PixelHeight };
        both.Children.Add(image);
        both.Children.Add(listText);
        content.Children.Add(new Viewbox { VerticalAlignment = VerticalAlignment.Top, Child = both });
        pageImageView.Child = content;
        // Only load the sharp image after a short pause, and on the side: tabbing through quickly stays smooth
        if (!sharp)
            Dispatcher.BeginInvoke(
                DispatcherPriority.ContextIdle,
                new Action(async () => await LoadSharp(content, image, s.Jpg))
            );
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(async () => await LoadListText(content, both, s.Jpg)));
    }

    // What can be done with the page beside the list. The caret stays in the row meanwhile
    Grid PageTools(Page s, bool splittable)
    {
        var tools = new Grid { MaxWidth = 440, Margin = new Thickness(0, 0, 0, 4) };
        DockPanel.SetDock(tools, Dock.Top);
        Action<double, string, string, bool, Action> tool = (share, text, tip, on, action) =>
        {
            // Shares instead of measured widths: nothing jumps when a text changes
            tools.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(share, GridUnitType.Star) });
            var button = AddButton(tools, text, tip, action);
            button.FontSize = 12;
            button.Padding = new Thickness(2, 4, 2, 4);
            button.Margin = new Thickness(2, 0, 2, 6);
            button.Focusable = false;
            button.IsEnabled = on;
            Grid.SetColumn(button, tools.ColumnDefinitions.Count - 1);
        };
        tool(
            1,
            Lang.T("✂ Split"),
            Lang.T("This page becomes the first one of a new document (Ctrl+T)"),
            splittable,
            () => SplitInList(s)
        );
        tool(0.9, Lang.T("Rotate"), Lang.T("Rotate right"), true, () => Rotate(s, 90, null));
        tool(
            1.2,
            s.Before != null ? Lang.T("Crooked again") : Lang.T("Straighten"),
            s.Before != null ? Lang.T("Undo straightening") : Lang.T("Set a page straight that was fed in crooked"),
            true,
            () => StraightenSelection(new[] { s }, null)
        );
        tool(
            1,
            s.Omitted ? Lang.T("Keep") : Lang.T("Leave out"),
            s.Omitted ? Lang.T("Keep page") : Lang.T("Leave page out"),
            true,
            () => Omit(s)
        );
        return tools;
    }

    // Goes on with the new document: the page stays in view, and its title is next
    void SplitInList(Page s)
    {
        if (!Splittable(workspace.DocOf(s), s))
            return;
        Split(s);
        FocusMain(workspace.DocOf(s));
    }

    // Ctrl+T in the list
    void SplitShownPage()
    {
        var pages = listDoc == null || !previewOn ? new Page[0] : Shown(listDoc);
        if (listPage < pages.Length)
            SplitInList(pages[listPage]);
    }

    protected TextSelection listText;

    // Only what is there already: tabbing through must not start reading
    async Task LoadListText(UIElement content, Grid both, string jpg)
    {
        if (pageImageView.Child != content)
            return;
        var p = await Task.Run(() => PageText.Load(jpg));
        if (pageImageView.Child != content || p == null)
            return;
        both.Width = p.Width; // the same proportions, so nothing moves
        both.Height = p.Height;
        listText.Page = p;
    }

    protected int SharpLoaded; // for the tests
    BitmapSource sharpImage;
    string sharpOf;

    async Task LoadSharp(UIElement content, Image image, string jpg)
    {
        if (pageImageView.Child != content)
            return;
        SharpLoaded++;
        BitmapSource b;
        try
        {
            b = await Task.Run(() => PageImage.Load(jpg, 1100));
        }
        catch (Exception)
        {
            return; // then the small one stays
        }
        if (pageImageView.Child != content)
            return;
        image.Source = sharpImage = b;
        sharpOf = jpg;
    }
}
