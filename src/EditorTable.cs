// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// List view: header with the columns and one row per document. The main column is always an input field, the other fields only while editing;
// in the active row they all look like fields.
// Only rows in the visible area are built, so even many hundreds of documents stay smooth
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

public partial class Editor
{
    protected class ListRow
    {
        public Doc Doc;
        public int Number;
        public Border Edge;
        public Grid Grid; // null = not built right now
        public CheckBox Check;
        public TextBlock NumberText;
        public TextBox Main; // title, without Paperless the name
        public TextBlock Empty; // on top of it when it is empty
        public string Typed; // own title after the last key press, null = nothing typed since entering
        public Button File;
        public Dictionary<string, Border> Cells;
    }

    protected const double RowHeight = 28;
    const double NumberWidth = 54; // with the check box before it
    const double FileButtonWidth = 34;
    const double CellMargins = 23; // around the text of a cell
    const double RowMargin = 8;
    const double SmallestList = 330;
    const double SmallestPreview = 340;
    const double DefaultPreview = 0.01; // so always SmallestPreview, until someone drags it
    const double OldDefault = 0.4; // before 1.0.0, saved without anyone having chosen it

    protected Columns columns = new Columns();
    protected bool previewOn = true;
    protected double previewShare = DefaultPreview; // of the window width
    readonly Dictionary<Doc, ListRow> lines = new Dictionary<Doc, ListRow>();
    string tableFrom; // what header and rows were built for
    bool forPaperless; // how the list is arranged right now
    bool rearrange; // at once, even if a field is open right now
    Column[] shownColumns = new Column[0];
    ListRow markedPages;
    ListRow openRow; // a field other than the main column is open here right now
    string openColumn;
    Control openFieldBox;
    bool fillsItself;

    Border headerFrame;
    ScrollViewer headerScroller;
    protected Grid tableHeader;
    protected Button columnsButton;
    protected Thumb separator;
    Column dragged;
    double draggedFrom;
    bool draggingColumn;

    // ---------- Settings ----------

    void ReadListConfig()
    {
        columns = Columns.Read(Value("spalten", ""));
        previewOn = Value("vorschau", "1") == "1";
        double share;
        bool readable = double.TryParse(Value("vorschaubreite", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out share);
        previewShare = readable && share > 0 && share < 1 && share != OldDefault ? share : DefaultPreview;
    }

    void WriteListConfig(Dictionary<string, string> fresh)
    {
        fresh["spalten"] = columns.ToString();
        fresh["vorschau"] = previewOn ? "1" : "0";
        fresh["vorschaubreite"] = previewShare.ToString("0.0000", CultureInfo.InvariantCulture);
    }

    // ---------- Splitter to the preview ----------

    void BuildSplitter()
    {
        separator = new Thumb
        {
            Width = 7,
            Style = (Style)FindResource("trenner"),
            BorderBrush = Hue("#D7DAE0"),
            Background = Brushes.Transparent,
            ToolTip = Lang.T("Drag to resize the preview, all the way right = hide, double-click = half and half"),
            Visibility = Visibility.Collapsed,
        };
        DockPanel.SetDock(separator, Dock.Right);
        frame.Children.Add(separator);
        separator.DragStarted += (s, e) => shareBefore = previewShare;
        separator.DragDelta += (s, e) => DragPreview(Mouse.GetPosition(frame).X);
        separator.DragCompleted += (s, e) => ReleasePreview();
        separator.MouseDoubleClick += (s, e) =>
        {
            previewShare = 0.5;
            PreviewWidth();
        };
    }

    bool atEdge; // dragged so far to the right that the preview disappears on release
    protected double shareBefore; // before dragging

    // Splitter to this position, measured from the left
    protected void DragPreview(double x)
    {
        double whole = frame.ActualWidth;
        if (whole <= 0)
            return;
        previewShare = PreviewAllowed(whole - x) / whole;
        PreviewWidth();
        atEdge = whole - x < SmallestPreview / 2;
        pageImageView.Visibility = atEdge ? Visibility.Collapsed : Visibility.Visible;
    }

    // Only on release: until then it can be dragged back
    protected void ReleasePreview()
    {
        if (!atEdge)
            return;
        atEdge = false;
        previewShare = shareBefore; // this is how wide it comes back
        PreviewWidth();
        ShowPreview(false);
    }

    double PreviewAllowed(double width)
    {
        return Math.Max(SmallestPreview, Math.Min(frame.ActualWidth - SmallestList, width));
    }

    // The remembered share stays, even if the window is too narrow for it right now
    void PreviewWidth()
    {
        if (frame.ActualWidth > 0)
            pageImageView.Width = PreviewAllowed(frame.ActualWidth * previewShare);
    }

    protected void ShowPreview(bool on)
    {
        previewOn = on;
        Draw();
    }

    // In the footer beside "Liste"
    void ShowPreviewChoice()
    {
        bool present = asList && Docs.Count > 0;
        imageSize.Visibility = present ? Visibility.Hidden : Visibility.Visible;
        previewChoice.Visibility = present ? Visibility.Visible : Visibility.Collapsed;
        previewChoice.Children.Clear();
        Group(previewChoice, null);
        previewChoice.Children.Add(columnsButton);
        Switcher(
            Lang.T("Preview"),
            previewOn
                ? Lang.T("Hide the preview, the list gets the full width (F3)")
                : Lang.T("Show the preview next to the list (F3)"),
            previewOn,
            () => ShowPreview(!previewOn)
        );
    }

    protected void PreviewKey(ModifierKeys toAdd)
    {
        if (toAdd == ModifierKeys.None)
            ShowPreview(!previewOn);
        else if (toAdd == ModifierKeys.Shift)
            PageLarge(listDoc);
    }

    // Large view: the page in the preview, otherwise the first
    protected void PageLarge(Doc d)
    {
        if (d == null || !Docs.Contains(d))
            return;
        var pages = Shown(d);
        if (pages.Length == 0)
            pages = d.Pages.ToArray();
        if (pages.Length > 0)
            OpenPreview(pages[d == listDoc && previewOn ? Math.Min(listPage, pages.Length - 1) : 0]);
    }

    // ---------- Header ----------

    static string ColumnName(Column s)
    {
        switch (s.Key)
        {
            case Columns.Name:
                return Lang.T("Name");
            case Columns.Title:
                return Lang.T("Title");
            case Columns.Date:
                return Lang.T("Date");
            case Columns.Correspondent:
                return Lang.T("Correspondent");
            case Columns.Type:
                return Lang.T("Type");
            case Columns.Tags:
                return Lang.T("Tags");
            case Columns.Pages:
                return Lang.T("Pages");
            case Columns.Status:
                return Lang.T("Status");
            default:
                return Lang.T("Source");
        }
    }

    void BuildTableHeader()
    {
        tableFrom = null; // is still empty
        var inner = new DockPanel { Margin = new Thickness(14 + RowMargin, 0, 14 + RowMargin, 0) };
        tableHeader = new Grid
        {
            Background = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 0, 40, 0), // so that it scrolls as far as the rows beside the scroll bar
        };
        tableHeader.MouseRightButtonUp += (s, e) => ColumnsMenu(null);
        headerScroller = new ScrollViewer
        {
            Content = tableHeader,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
        };
        inner.Children.Add(headerScroller);
        headerFrame = new Border
        {
            Child = inner,
            Height = 26,
            BorderBrush = Hue("#D7DAE0"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Visibility = Visibility.Collapsed,
        };
        DockPanel.SetDock(headerFrame, Dock.Top);
        frame.Children.Add(headerFrame);

        // Reorder columns: drag the header
        tableHeader.MouseLeftButtonDown += (s, e) =>
        {
            draggedFrom = e.GetPosition(tableHeader).X;
            dragged = ColumnAt(draggedFrom);
            draggingColumn = false;
            if (dragged != null)
                tableHeader.CaptureMouse();
        };
        tableHeader.MouseMove += (s, e) =>
        {
            if (dragged == null || !tableHeader.IsMouseCaptured)
                return;
            double x = e.GetPosition(tableHeader).X;
            if (!draggingColumn && Math.Abs(x - draggedFrom) < 6)
                return;
            if (!draggingColumn)
            {
                draggingColumn = true;
                tableHeader.Cursor = Cursors.SizeWE;
                DrawHeader();
            }
            DragColumn(dragged, x);
        };
        tableHeader.MouseLeftButtonUp += (s, e) => tableHeader.ReleaseMouseCapture();
        tableHeader.LostMouseCapture += (s, e) =>
        {
            dragged = null;
            tableHeader.Cursor = null;
            if (draggingColumn)
                DrawHeader();
            draggingColumn = false;
        };
    }

    // Swap places as soon as the mouse is past the middle of the other column: this way nothing jumps back and forth
    protected void DragColumn(Column which, double x)
    {
        var target = ColumnAt(x);
        if (target == null || target == which)
            return;
        double center = ColumnLeft(target) + WidthOf(target) / 2;
        bool toRight = Array.IndexOf(shownColumns, target) > Array.IndexOf(shownColumns, which);
        if (toRight ? x < center : x > center)
            return;
        columns.Move(which.Key, target.Key);
        RebuildTable();
        tableHeader.UpdateLayout();
    }

    double WidthOf(Column s)
    {
        return tableHeader.ColumnDefinitions[Array.IndexOf(shownColumns, s) + 1].ActualWidth;
    }

    protected double ColumnLeft(Column s)
    {
        return tableHeader.ColumnDefinitions.Take(Array.IndexOf(shownColumns, s) + 1).Sum(x => x.ActualWidth);
    }

    Column ColumnAt(double x)
    {
        return shownColumns.FirstOrDefault(s => x >= ColumnLeft(s) && x < ColumnLeft(s) + WidthOf(s));
    }

    void DrawHeader()
    {
        tableHeader.Children.Clear();
        SetUpColumns(tableHeader);
        headerCheck = RowCheck();
        headerCheck.HorizontalAlignment = HorizontalAlignment.Left;
        headerCheck.ToolTip = Lang.T("Select all documents (Ctrl+A)");
        headerCheck.Click += (s, e) => ToggleEverything();
        tableHeader.Children.Add(headerCheck);
        ShowHeaderCheck();
        for (int i = 0; i < shownColumns.Length; i++)
        {
            var s = shownColumns[i];
            int number = i;
            var text = new TextBlock
            {
                Text = ColumnName(s),
                FontSize = 13,
                Foreground = Hue(draggingColumn && s == dragged ? "#2F6FDE" : "#5B6472"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextAlignment = s.Key == Columns.Pages ? TextAlignment.Right : TextAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(7, 0, 8, 0),
                ToolTip = HeaderTip(s),
            };
            Grid.SetColumn(text, i + 1);
            tableHeader.Children.Add(text);
            if (i == shownColumns.Length - 1)
                continue;
            var grip = new Thumb
            {
                Width = 9,
                Margin = new Thickness(0, 6, -4, 6),
                HorizontalAlignment = HorizontalAlignment.Right,
                Style = (Style)FindResource("trenner"),
                BorderBrush = Hue("#D7DAE0"),
            };
            grip.DragDelta += (o, e) => DragEdge(number, e.HorizontalChange);
            grip.MouseDoubleClick += (o, e) =>
            {
                FitEdge(number);
                e.Handled = true;
            };
            Grid.SetColumn(grip, i + 1);
            Panel.SetZIndex(grip, 1);
            tableHeader.Children.Add(grip);
        }
    }

    static string HeaderTip(Column s)
    {
        string drag = Lang.T("Drag to move, drag the edge to change the width. Double-click the edge: as wide as the contents");
        if (s.Key == Columns.Title)
            return Lang.T("Title in Paperless. Suggested until you change it; empty = automatic again") + "\n" + drag;
        if (s.Key == Columns.Name)
            return Lang.T("File name when saving as PDF") + "\n" + drag;
        return drag;
    }

    protected void DragEdge(int links, double far)
    {
        columns.Drag(shownColumns, links, far);
        AdjustWidths();
        tableHeader.UpdateLayout(); // otherwise the next mouse move calculates with the old position
    }

    // As wide as the longest text needs, also in rows that are scrolled out of sight
    protected void FitEdge(int links)
    {
        foreach (var s in Columns.AtEdge(shownColumns, links))
            columns.Fit(s, Needed(s));
        AdjustWidths();
    }

    double Needed(Column s)
    {
        double text = Docs.Select(d => TextWidth(s.Main ? MainText(d) : WholeText(d, s.Key))).DefaultIfEmpty(0).Max();
        return Math.Ceiling(Math.Max(text + CellMargins, TextWidth(ColumnName(s)) + 16));
    }

    bool fitDue = true;

    // Once when the list opens and once everything is read, not while working: nothing should jump then
    void FitAtFirst()
    {
        if (IsScanning || stillToRead > 0)
        {
            fitDue = true;
            return;
        }
        if (!fitDue)
            return;
        fitDue = false;
        foreach (var s in shownColumns)
        {
            bool empty = !s.Main && Docs.All(d => WholeText(d, s.Key) == "");
            // Empty ones keep room for typing, the status changes all the time
            s.Fitted =
                empty ? 0
                : s.Key == Columns.Status ? Math.Max(s.Width, Needed(s))
                : Needed(s);
        }
    }

    string WholeText(Doc d, string column)
    {
        string color;
        return column == Columns.Tags
            ? string.Join(", ", d.Tags)
            : CellText(d, column, column == Columns.Status ? Obstacle(d) : null, out color) ?? "";
    }

    // null = at the mouse
    protected void ColumnsMenu(UIElement below)
    {
        var menu = Menu(below);
        if (below != null)
            menu.Placement = PlacementMode.Top;
        foreach (var x in columns.All.Where(x => !x.Main && x.Key != Columns.Title))
        {
            var s = x;
            MenuItem menuItem = null;
            menuItem = MenuEntry(menu, ColumnName(s), () => ShowColumn(s.Key, menuItem.IsChecked));
            menuItem.IsCheckable = menuItem.StaysOpenOnClick = true;
            menuItem.IsChecked = s.On;
            if (s.OnlyPaperless && !forPaperless)
            {
                menuItem.IsEnabled = false;
                menuItem.ToolTip = Lang.T("Only with Paperless, set it up under “Settings”");
                ToolTipService.SetShowOnDisabled(menuItem, true);
            }
        }
        menu.Items.Add(new Separator());
        MenuEntry(menu, Lang.T("Back to default"), () => InWindow(ResetList));
        menu.IsOpen = true;
    }

    protected void ShowColumn(string key, bool on)
    {
        columns.Of(key).On = on;
        RebuildTable();
    }

    void ResetList()
    {
        columns = new Columns();
        RebuildTable();
    }

    bool UsesPaperless
    {
        get { return Service.Lists != null || Service.Ready; }
    }

    protected string MainColumn
    {
        get { return Columns.MainColumn(forPaperless); }
    }

    // If Paperless is added or goes away, do not rebuild while someone is typing: only when nobody is writing in the list any more.
    // If only another window is in front, typing continues in the same field afterwards, so not then either
    void ArrangeList()
    {
        if (forPaperless == UsesPaperless)
            return;
        var focus = Keyboard.FocusedElement;
        bool free = IsActive && !list.IsKeyboardFocusWithin && !(focus is MenuItem || focus is ContextMenu);
        if (lines.Count == 0 || rearrange || free)
            forPaperless = UsesPaperless;
    }

    void LeaveList()
    {
        if (asList && forPaperless != UsesPaperless)
            DrawSoon();
    }

    // ---------- Selection ----------

    protected CheckBox headerCheck;
    Doc lastChosen;

    static CheckBox RowCheck()
    {
        return new CheckBox
        {
            Focusable = false, // typing goes on where it was
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 0, 7, 0),
        };
    }

    // The same selection as in the view "Seiten", only for whole documents
    protected bool DocSelected(Doc d)
    {
        return d.Pages.Any(selected.Contains);
    }

    // range = Shift: everything from the last one up to here
    protected void ChooseDoc(Doc d, bool range)
    {
        var all = Docs.Where(DocShown).ToList();
        int from = range && lastChosen != null ? all.IndexOf(lastChosen) : -1;
        int to = all.IndexOf(d);
        if (from >= 0 && to >= 0)
            foreach (var x in all.Skip(Math.Min(from, to)).Take(Math.Abs(from - to) + 1))
                selected.UnionWith(x.Pages);
        else if (DocSelected(d))
            selected.ExceptWith(d.Pages);
        else
            selected.UnionWith(d.Pages);
        lastChosen = d;
        Draw();
    }

    void ShowHeaderCheck()
    {
        if (headerCheck == null)
            return;
        headerCheck.IsChecked =
            EverythingSelected ? true
            : selected.Count > 0 ? (bool?)null
            : false;
    }

    // ---------- Rows ----------

    void SetUpColumns(Grid grid)
    {
        grid.ColumnDefinitions.Clear();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(NumberWidth) });
        foreach (var s in shownColumns)
            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width = s.Main ? new GridLength(1, GridUnitType.Star) : new GridLength(s.Straight > 0 ? s.Straight : s.Width),
                }
            );
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(FileButtonWidth) });
    }

    // The list is as wide as the space; if that is not enough, it scrolls sideways
    protected void AdjustWidths()
    {
        if (!asList || Docs.Count == 0)
            return;
        double space = view.ViewportWidth - list.Margin.Left - list.Margin.Right;
        if (space <= 0)
            return;
        double fixedValue = 2 * RowMargin + NumberWidth + FileButtonWidth;
        double tags = columns.Of(Columns.Tags).Straight;
        list.Width = fixedValue + columns.Distribute(shownColumns, space - fixedValue);
        tableHeader.Width = list.Width - 2 * RowMargin;
        foreach (var g in lines.Values.Where(z => z.Grid != null).Select(z => z.Grid).Concat(new[] { tableHeader }))
            for (int i = 0; i < shownColumns.Length; i++)
                if (!shownColumns[i].Main && g.ColumnDefinitions[i + 1].Width.Value != shownColumns[i].Straight)
                    g.ColumnDefinitions[i + 1].Width = new GridLength(shownColumns[i].Straight);
        if (tags != columns.Of(Columns.Tags).Straight)
            foreach (var z in lines.Values)
                Refresh(z);
    }

    // In the view "Seiten" and when there is nothing
    protected void TearDownTable()
    {
        list.Children.Clear();
        nameBoxes.Clear();
        lines.Clear();
        markedPages = openRow = null;
        openColumn = null;
        openFieldBox = null;
        list.Width = double.NaN;
        fitDue = true;
        view.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
    }

    // Columns changed: same rows, new content
    void RebuildTable()
    {
        if (!asList || Docs.Count == 0)
            return;
        DrawTable();
    }

    void DrawTable()
    {
        view.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        ArrangeList();
        shownColumns = columns.Shown(forPaperless);
        string from = string.Join(",", shownColumns.Select(s => s.Key));
        bool focus = false;
        if (from != tableFrom)
        {
            tableFrom = from;
            fitDue = true;
            var logical = FocusManager.GetFocusedElement(this) as Visual; // even if the settings are in front right now
            focus = list.IsKeyboardFocusWithin || !IsActive && logical != null && list.IsAncestorOf(logical);
            foreach (var z in lines.Values)
                TearDownRow(z);
            DrawHeader();
        }
        rearrange = false;
        var expected = new List<UIElement>();
        for (int i = 0; i < Docs.Count; i++)
        {
            var d = Docs[i];
            if (!DocShown(d))
                continue;
            ListRow z;
            if (!lines.TryGetValue(d, out z))
                lines[d] = z = NewRow(d);
            z.Number = i;
            expected.Add(z.Edge);
        }
        var stays = new HashSet<UIElement>(expected);
        foreach (var z in lines.Values.Where(z => !stays.Contains(z.Edge)).ToArray())
        {
            TearDownRow(z);
            lines.Remove(z.Doc);
        }
        Align(list.Children, expected, stays);
        FitAtFirst();
        AdjustWidths();
        FillRows(true);
        ListRow here = null;
        if (listDoc != null)
            lines.TryGetValue(listDoc, out here);
        MarkSelection(here);
        if (focus && here != null)
            FocusMain(listDoc);
    }

    // Only change what differs
    static void Align(UIElementCollection actual, List<UIElement> expected, HashSet<UIElement> stays)
    {
        for (int i = actual.Count - 1; i >= 0; i--)
            if (!stays.Contains(actual[i]))
                actual.RemoveAt(i);
        for (int i = 0; i < expected.Count; i++)
        {
            if (i < actual.Count && actual[i] == expected[i])
                continue;
            if (actual.Contains(expected[i]))
                actual.Remove(expected[i]);
            actual.Insert(i, expected[i]);
        }
    }

    ListRow NewRow(Doc d)
    {
        var z = new ListRow
        {
            Doc = d,
            Edge = new Border
            {
                Height = RowHeight,
                Padding = new Thickness(RowMargin, 1, RowMargin, 1),
                CornerRadius = new CornerRadius(4),
                Background = Brushes.Transparent,
            },
        };
        z.Edge.Tag = z;
        TextElement.SetFontSize(z.Edge, 13);
        z.Edge.GotKeyboardFocus += (s, e) => RowSelected(z);
        z.Edge.PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.Control)
            {
                e.Handled = true;
                if (!e.IsRepeat)
                    ChooseDoc(z.Doc, false);
                return;
            }
            RowKey(z, e);
        };
        z.Edge.MouseLeftButtonDown += (s, e) =>
        {
            e.Handled = true;
            FocusCell(z, MainColumn);
        };
        WithDocMenu(z.Edge, d, () => RowSelected(z));
        return z;
    }

    void RowSelected(ListRow z)
    {
        MarkSelection(z);
        if (listDoc == z.Doc)
            return;
        listDoc = z.Doc;
        listPage = 0;
        ShowPageImage();
    }

    void MarkSelection(ListRow z)
    {
        var old = markedPages;
        markedPages = z;
        if (old != null && old != z)
        {
            old.Edge.Background = Brushes.Transparent;
            MainBox(old);
        }
        if (z == null)
            return;
        z.Edge.Background = Hue("#DCE8FC");
        MainBox(z);
    }

    // Only the active row shows its fields as boxes (others under the mouse), but typing works everywhere at once
    void MainBox(ListRow z)
    {
        if (z.Grid == null)
            return;
        z.Main.Background = z == markedPages ? Brushes.White : Brushes.Transparent;
        z.Main.BorderBrush = z == markedPages ? Hue("#D5DAE1") : Brushes.Transparent;
        foreach (var x in z.Cells.Where(x => columns.Of(x.Key).Writable))
            CellBox(z, x.Value);
    }

    void CellBox(ListRow z, Border cell)
    {
        bool box = z == markedPages && cell.Child is TextBlock; // an open field has its own
        cell.Background = box ? Brushes.White : Brushes.Transparent;
        cell.BorderBrush = box ? Hue("#D5DAE1") : Brushes.Transparent;
    }

    // Build rows in the visible area and a bit beyond, take down distant ones again
    protected void FillRows(bool refresh)
    {
        double high = view.ViewportHeight > 0 ? view.ViewportHeight : 800;
        double origin = view.VerticalOffset - high / 2;
        double until = view.VerticalOffset + high * 1.5;
        double top = list.Margin.Top;
        foreach (Border edge in list.Children)
        {
            var z = edge.Tag as ListRow;
            if (z == null)
                return; // still the pages: switched while a menu was open, redrawn when it closes
            bool near = top + RowHeight > origin && top < until;
            top += RowHeight;
            if (near || z == openRow || edge.IsKeyboardFocusWithin)
            {
                if (z.Grid == null)
                    BuildRow(z);
                else if (refresh)
                    Refresh(z);
            }
            else if (z.Grid != null)
                TearDownRow(z);
        }
    }

    void TearDownRow(ListRow z)
    {
        if (z == openRow)
        {
            openRow = null;
            openColumn = null;
            openFieldBox = null;
        }
        z.Edge.Child = null;
        z.Grid = null;
        z.Cells = null;
    }

    void BuildRow(ListRow z)
    {
        var d = z.Doc;
        z.Grid = new Grid();
        SetUpColumns(z.Grid);
        z.NumberText = new TextBlock { FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        z.Check = RowCheck();
        z.Check.Click += (s, e) => ChooseDoc(d, Keyboard.Modifiers == ModifierKeys.Shift);
        var front = new StackPanel { Orientation = Orientation.Horizontal };
        front.Children.Add(z.Check);
        front.Children.Add(z.NumberText);
        z.Grid.Children.Add(front);
        z.Cells = new Dictionary<string, Border>();
        for (int i = 0; i < shownColumns.Length; i++)
        {
            var s = shownColumns[i];
            FrameworkElement cell;
            if (s.Main)
            {
                bool title = s.Key == Columns.Title;
                z.Main = new TextBox
                {
                    Text = MainText(d),
                    Padding = new Thickness(2, 0, 2, 0),
                    MinHeight = 0,
                    Margin = new Thickness(0, 0, 8, 0),
                    MaxLength = title ? 128 : 120,
                    Tag = Tuple.Create(d, s.Key),
                };
                z.Main.TextChanged += (o, e) =>
                {
                    if (fillsItself)
                        return;
                    if (title)
                    {
                        TitleChanged(d, z.Main.Text);
                        z.Typed = d.Title;
                    }
                    else
                        NameChanged(d, z.Main.Text);
                    Refresh(z);
                };
                z.Main.LostKeyboardFocus += (o, e) =>
                {
                    if (z.Typed == null)
                        return;
                    z.Typed = null;
                    if (z.Grid != null)
                        Refresh(z); // cleared = automatic again
                };
                z.Main.ToolTipOpening += (o, e) => e.Handled = z.Main.ExtentWidth <= z.Main.ViewportWidth; // only if cut off
                z.Empty = new TextBlock
                {
                    Text = title ? Lang.T("No title") : Lang.T("No name"),
                    Foreground = Hue("#C4651B"),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(8, 0, 8, 0),
                    IsHitTestVisible = false,
                };
                Grid.SetColumn(z.Empty, i + 1);
                Panel.SetZIndex(z.Empty, 1);
                z.Grid.Children.Add(z.Empty);
                cell = z.Main;
            }
            else
                cell = z.Cells[s.Key] = BuildCell(z, s);
            Grid.SetColumn(cell, i + 1);
            z.Grid.Children.Add(cell);
        }
        z.File = AddButton(z.Grid, "", null, async () => await FileSingle(new[] { d }, true));
        Flat(z.File).Padding = new Thickness(4, 0, 4, 0);
        z.File.Content = null;
        z.File.MinHeight = 0;
        z.File.Margin = new Thickness(0);
        z.File.Focusable = false;
        ToolTipService.SetShowOnDisabled(z.File, true);
        Grid.SetColumn(z.File, shownColumns.Length + 1);
        z.Edge.Child = z.Grid;
        MainBox(z);
        Refresh(z);
    }

    Border BuildCell(ListRow z, Column s)
    {
        var cell = new Border
        {
            BorderThickness = new Thickness(1),
            BorderBrush = Brushes.Transparent,
            Background = Brushes.Transparent,
            CornerRadius = new CornerRadius(5),
            Margin = new Thickness(0, 0, 8, 0),
            Child = new TextBlock
            {
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = s.Key == Columns.Pages ? TextAlignment.Right : TextAlignment.Left,
                Margin = new Thickness(6, 0, 6, 0),
            },
        };
        if (s.Key == Columns.Pages)
        {
            var text = (TextBlock)cell.Child;
            cell.Cursor = Cursors.Hand;
            cell.ToolTip = Lang.T("View the page large (Shift+F3)");
            cell.MouseEnter += (o, e) => text.TextDecorations = TextDecorations.Underline;
            cell.MouseLeave += (o, e) => text.TextDecorations = null;
            cell.MouseLeftButtonUp += (o, e) => PageLarge(z.Doc);
        }
        if (!s.Writable)
            return cell;
        bool pressed = false;
        cell.Cursor = Cursors.IBeam;
        cell.MouseEnter += (o, e) => cell.BorderBrush = cell.Child is TextBlock ? Hue("#A3ACB9") : Brushes.Transparent;
        cell.MouseLeave += (o, e) => CellBox(z, cell);
        cell.MouseLeftButtonDown += (o, e) =>
        {
            if (!(cell.Child is TextBlock))
                return;
            e.Handled = true;
            pressed = s.Key == Columns.Tags;
            FocusCell(z, pressed ? MainColumn : s.Key);
        };
        // Only when the button is released: the menu would take that for a click beside it and close at once
        cell.MouseLeftButtonUp += (o, e) =>
        {
            if (!pressed)
                return;
            pressed = false;
            e.Handled = true;
            FocusCell(z, s.Key);
        };
        cell.MouseLeave += (o, e) => pressed = false;
        return cell;
    }

    // Match the display to the document; what is the same stays untouched
    void Refresh(ListRow z)
    {
        if (z.Grid == null)
            return;
        var d = z.Doc;
        z.NumberText.Text = (z.Number + 1).ToString();
        z.Check.IsChecked = DocSelected(d);
        z.Check.IsEnabled = Shown(d).Length > 0;
        z.NumberText.Foreground = Colors[z.Number % Colors.Length];
        string main = MainText(d);
        // Leave spaces at the end and cleared text alone while typing
        bool writes = z.Typed != null && z.Typed == d.Title && z.Main.IsKeyboardFocused;
        if (z.Main.Text != main && !writes)
        {
            int mark = z.Main.CaretIndex;
            fillsItself = true;
            z.Main.Text = main;
            fillsItself = false;
            z.Main.CaretIndex = Math.Min(mark, main.Length);
        }
        z.Main.ToolTip = main;
        z.Empty.Visibility = main.Trim() == "" && z.Main.Text == "" ? Visibility.Visible : Visibility.Collapsed;
        string obstacle = Obstacle(d);
        foreach (var x in z.Cells)
        {
            var text = x.Value.Child as TextBlock;
            if (text == null)
                continue; // is being edited right now
            string color;
            text.Text = CellText(d, x.Key, obstacle, out color);
            text.Foreground = Hue(color);
            string whole = x.Key == Columns.Tags ? string.Join(", ", d.Tags) : text.Text;
            if (x.Key != Columns.Pages)
                text.ToolTip = whole != "" ? whole : null;
        }
        z.File.IsEnabled = obstacle == null && !d.IsSent;
        z.File.Tag =
            d.IsSent ? "\uE73E"
            : savesSingle ? "\uE74E"
            : "\uE724"; // check mark, floppy disk, arrow
        z.File.ToolTip = d.IsSent ? Lang.T("✓ handed over to Paperless") : FileTip(d);
    }

    string MainText(Doc d)
    {
        return forPaperless ? FileNames.TitleOf(d, "") : d.Name;
    }

    readonly Dictionary<string, double> textWidths = new Dictionary<string, double>();

    double TextWidth(string text)
    {
        double width;
        if (textWidths.TryGetValue(text, out width))
            return width;
        if (textWidths.Count > 5000)
            textWidths.Clear();
        var trial = new TextBlock
        {
            Text = text,
            FontFamily = FontFamily,
            FontSize = 13,
        };
        trial.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return textWidths[text] = trial.DesiredSize.Width;
    }

    protected string CellText(Doc d, string column, string obstacle, out string color)
    {
        color = "#1B2430";
        switch (column)
        {
            case Columns.Name:
                return d.Name;
            case Columns.Date:
                if (FileNames.DateIso(d.Date) == null)
                    color = "#B8323F";
                return FileNames.DateShown(d.Date);
            case Columns.Correspondent:
                return d.Correspondent;
            case Columns.Type:
                return d.Type;
            case Columns.Tags:
                return Columns.Shorten(d.Tags, columns.Of(Columns.Tags).Straight - CellMargins, TextWidth);
            case Columns.Pages:
                color = "#5B6472";
                return d.Visible.Length.ToString();
            case Columns.Source:
                color = "#5B6472";
                return string.Join(", ", d.Pages.Select(x => x.Source).Where(x => x != "").Distinct());
            default:
                return StatusText(d, obstacle, out color);
        }
    }

    // What should be noticed next; empty = nothing to do
    string StatusText(Doc d, string obstacle, out string color)
    {
        color = "#1E8E5A";
        if (d.IsSent)
            return Lang.T("✓ handed over to Paperless");
        color = "#5B6472";
        if (obstacle != null)
            return obstacle;
        if (IsBeingRead(d))
            return Lang.T("Being read …");
        color = "#C4651B";
        return forPaperless && FileNames.DateIso(d.Date) == null ? Lang.T("Check date")
            : wholeDuplicates.ContainsKey(d) ? SameAs(d)
            : d.Pages.Any(duplicate.ContainsKey) ? Lang.T("Maybe duplicate")
            : MainText(d).Trim() != "" ? ""
            : forPaperless ? Lang.T("No title")
            : Lang.T("No name");
    }

    // ---------- Keys and editing ----------

    protected void FocusMain(Doc d)
    {
        listDoc = d;
        listPage = 0;
        if (d == null)
            return;
        ShowPageImage();
        Dispatcher.BeginInvoke(
            DispatcherPriority.Input,
            new Action(() =>
            {
                ListRow z;
                if (asList && listDoc == d && lines.TryGetValue(d, out z))
                    FocusCell(z, MainColumn);
            })
        );
    }

    ListRow NeighborRow(ListRow z, int direction)
    {
        int i = list.Children.IndexOf(z.Edge) + direction;
        return i >= 0 && i < list.Children.Count ? (ListRow)((Border)list.Children[i]).Tag : null;
    }

    void IntoView(ListRow z)
    {
        double top = list.Margin.Top + list.Children.IndexOf(z.Edge) * RowHeight;
        double high = view.ViewportHeight;
        if (top < view.VerticalOffset)
            view.ScrollToVerticalOffset(top - list.Margin.Top);
        else if (high > 0 && top + RowHeight > view.VerticalOffset + high)
            view.ScrollToVerticalOffset(top + RowHeight + list.Margin.Top - high);
        if (z.Grid == null)
            BuildRow(z);
    }

    // Put the input into this field of the row
    protected void FocusCell(ListRow z, string column)
    {
        if (!lines.ContainsKey(z.Doc))
            return;
        IntoView(z);
        if (column == MainColumn || !z.Cells.ContainsKey(column))
        {
            CloseCell();
            z.Main.Focus();
            return;
        }
        if (openRow == z && openColumn == column)
            return;
        CloseCell();
        var d = z.Doc;
        var cell = z.Cells[column];
        if (column == Columns.Tags)
        {
            z.Main.Focus(); // this is where it goes back to after the menu
            var menu = TagMenu(cell, d, () => { });
            menu.Closed += (s, e) =>
            {
                Unsaved = true;
                Refresh(z);
            };
            return;
        }
        string before = cell.Child is TextBlock ? ((TextBlock)cell.Child).Text : "";
        Control field;
        if (column == Columns.Name || column == Columns.Date)
        {
            var text = new TextBox
            {
                Text = before,
                Padding = new Thickness(2, 0, 2, 0),
                MinHeight = 0,
                MaxLength = 120,
                Tag = Tuple.Create(d, column),
            };
            text.TextChanged += (s, e) =>
            {
                if (column == Columns.Name)
                    NameChanged(d, text.Text);
                else
                {
                    DateChanged(d, text.Text);
                    Unsaved = true;
                }
                Refresh(z);
            };
            field = text;
        }
        else
            field =
                column == Columns.Correspondent
                    ? ChoiceField(d, "correspondents", d.Correspondent, t => InputChanged(z, () => d.Correspondent = t))
                    : ChoiceField(d, "document_types", d.Type, t => InputChanged(z, () => d.Type = t));
        field.MinHeight = 0;
        openRow = z;
        openColumn = column;
        openFieldBox = field;
        fieldBefore = d.Fields;
        cell.BorderThickness = new Thickness(0);
        cell.Child = field;
        CellBox(z, cell);
        field.IsKeyboardFocusWithinChanged += (s, e) =>
        {
            if (!(bool)e.NewValue)
                Dispatcher.BeginInvoke(
                    DispatcherPriority.Input,
                    new Action(() =>
                    {
                        // not if only another program is in front
                        if (
                            openFieldBox == field
                            && !field.IsKeyboardFocusWithin
                            && (Keyboard.FocusedElement != null || IsActive)
                        )
                            CloseCell();
                    })
                );
        };
        cell.UpdateLayout();
        var inputBox = field as TextBox ?? field.Template.FindName("PART_EditableTextBox", field) as TextBox;
        if (inputBox == null)
            return;
        inputBox.Focus();
        inputBox.SelectAll();
    }

    DocFields fieldBefore; // for Esc

    void InputChanged(ListRow z, Action set)
    {
        set();
        Unsaved = true;
        Refresh(z);
    }

    // Just text again. Everything was already applied while typing
    void CloseCell()
    {
        if (openFieldBox == null)
            return;
        var z = openRow;
        string column = openColumn;
        openRow = null;
        openColumn = null;
        openFieldBox = null;
        if (z.Grid == null)
            return;
        var old = z.Cells[column];
        var fresh = BuildCell(z, columns.Of(column));
        Grid.SetColumn(fresh, Grid.GetColumn(old));
        int position = z.Grid.Children.IndexOf(old);
        z.Grid.Children.RemoveAt(position);
        z.Grid.Children.Insert(position, fresh);
        z.Cells[column] = fresh;
        MainBox(z);
        Refresh(z);
    }

    void RowKey(ListRow z, KeyEventArgs e)
    {
        bool back = e.Key == Key.Tab && Keyboard.Modifiers == ModifierKeys.Shift;
        if (Keyboard.Modifiers == ModifierKeys.None || back)
            e.Handled = RowKey(z, e.Key, back);
    }

    // In the main column to the next row; in the other fields Enter and arrows continue in the same column, Tab and F2 go to the next field
    protected bool RowKey(ListRow z, Key pressKey, bool back)
    {
        string here = openRow == z ? openColumn : MainColumn;
        bool inMain = here == MainColumn;
        var selection = inMain ? null : openFieldBox as ComboBox;
        // Nothing chosen in the open list: what was typed counts, without pressing Enter twice
        if (
            selection != null
            && selection.IsDropDownOpen
            && selection.SelectedIndex < 0
            && (pressKey == Key.Enter || pressKey == Key.Tab)
        )
            selection.IsDropDownOpen = false;
        if (selection != null && selection.IsDropDownOpen)
            return false;
        if (pressKey == Key.PageDown || pressKey == Key.PageUp)
        {
            TurnListPage(pressKey == Key.PageDown ? 1 : -1);
            return true;
        }
        if (selection != null && pressKey == Key.Down)
            return selection.IsDropDownOpen = true;
        if (pressKey == Key.Enter || pressKey == Key.Down || pressKey == Key.Up)
        {
            var target = NeighborRow(z, pressKey == Key.Up ? -1 : 1);
            if (target != null)
                FocusCell(target, here);
            else if (!inMain)
                FocusCell(z, MainColumn);
            return true;
        }
        if (pressKey == Key.Escape && !inMain)
        {
            z.Doc.Fields = fieldBefore;
            FocusCell(z, MainColumn);
            return true;
        }
        if (pressKey == Key.F2 || pressKey == Key.Tab && !inMain)
        {
            NextField(z, here, back ? -1 : 1, pressKey == Key.Tab);
            return true;
        }
        return false;
    }

    // From the main column to the first field and on; then to the next row with Tab, back with F2
    void NextField(ListRow z, string here, int direction, bool tab)
    {
        var fields = shownColumns.Where(s => s.Writable && !s.Main).Select(s => s.Key).ToList();
        if (fields.Count == 0)
        {
            Report(Lang.T("More fields can be shown under “Columns” at the bottom."));
            return;
        }
        int number = fields.IndexOf(here) + direction;
        if (number >= 0 && number < fields.Count)
            FocusCell(z, fields[number]);
        else
            FocusCell(tab && number >= fields.Count ? NeighborRow(z, 1) ?? z : z, MainColumn);
    }
}
