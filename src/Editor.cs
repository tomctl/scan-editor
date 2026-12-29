// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// The main window: layout, step display at the top and messages at the bottom
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

public partial class Editor : Window
{
    // What is being edited; here only a shorter way to reach it
    protected readonly Workspace workspace = new Workspace();
    public List<Doc> Docs
    {
        get { return workspace.Docs; }
    }
    public List<Page> Fronts
    {
        get { return workspace.Fronts; }
        set { workspace.Fronts = value; }
    }
    public int Backs
    {
        get { return workspace.Backs; }
        set { workspace.Backs = value; }
    }
    public bool Unsaved
    {
        get { return workspace.Unsaved; }
        set
        {
            workspace.Unsaved = value;
            if (value)
                ForgetOpened();
        }
    }

    public Scanner Device;
    public bool IsScanning;
    protected volatile bool stopRequested;
    bool dragging;
    bool catchUp;
    protected readonly PageWorker images = new PageWorker(); // set upright, straighten, rotate
    protected readonly PageWorker texts = new PageWorker(); // text recognition
    protected ScrollViewer view;
    readonly StateStore stateStore = new StateStore();
    string Folder
    {
        get { return stateStore.Folder; }
    }
    int runNumber; // for file names
    bool busy;

    StackPanel list = new StackPanel { Margin = new Thickness(14, 6, 14, 20) };
    protected TextBlock status = new TextBlock
    {
        VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };
    Button feederButton;
    Button moreBacksButton; // in the middle of the backs: this is next now
    Button backsButton; // stack is done, backs may still follow
    bool backsShown; // stays until the next scan, otherwise the row shifts
    Button noneButton;
    Button flatbedButton;
    Button stopButton;
    Button openButton;
    Button undoButton;
    Button redoButton;
    Button clearButton;
    Button bulkButton;
    protected Button saveButton;
    protected Button folderButton; // the arrow beside it
    protected StackPanel saveGroup;
    protected Button sendButton;
    Button settingsButton;
    protected Slider size;
    TextBlock stepTitles;
    TextBlock stepText;
    Button mainButton; // the blue one, for F5; null = none right now
    readonly Dictionary<Button, string> stepTips = new Dictionary<Button, string>();
    string feederTip; // without scanner and address
    string flatbedTip;
    string sendTip;
    string done;
    ImportKind scanKind;
    DockPanel frame;
    protected Border selectionBar;
    protected Grid buttonRow;
    TextBlock selectionText;
    Button selectionOmit;
    Button selectionStop; // the bar covers the real one
    protected Button selectionApart; // this one, too
    Button selectionStraight;
    Button selectionSingle;
    Button selectionRotate;
    Button selectionDelete;
    Button selectionEdit; // these three only in the list
    Button selectionSend;
    Button selectionSave;
    Button[] onlyAfterScanning; // what moves or removes pages
    Button straightButton;
    ProgressBar bar;
    int stillToRead; // pages still being read in the background

    public Editor()
    {
        LoadStyles();
        ReadConfig();
        Title = "Scan-Editor";
        Width = 1240;
        Height = 860;
        MinWidth = 900;
        MinHeight = 500;
        Background = Hue("#F5F6F8");
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 14;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        AllowDrop = true;
        filter = Value("weggelassene", "1") == "1" ? Filter.All : Filter.WithoutOmitted;
        asList = Value("ansicht", "seiten") == "liste";
        filterBefore = filter;
        BuildContent(Figure("bildgroesse", 170));
        WireEvents();
        Draw();
        Report(Lang.T("Ready."));
    }

    // Everything in the window. Is built again when the language changes
    void BuildContent(double pageSize)
    {
        frame = new DockPanel();
        Content = frame;
        BuildStepBar();
        BuildFooter(pageSize);
        BuildSelectionBar();
        BuildFilterBar();
        view = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        frame.Children.Add(view);
        view.PreviewMouseWheel += (s, e) =>
        {
            if (asList || Docs.Count == 0 || Keyboard.Modifiers != ModifierKeys.Control)
                return;
            e.Handled = true;
            Zoom(e.Delta, pageUnderMouse, e.GetPosition(view).Y);
        };
        view.SizeChanged += (s, e) => CheckWidth();
        list.RequestBringIntoView += (s, e) => e.Handled |= zooming;
        view.ScrollChanged += (s, e) =>
        {
            if (e.OriginalSource != view || !asList || Docs.Count == 0)
                return;
            if (e.ViewportWidthChange != 0)
                AdjustWidths();
            FillRows(false);
            headerScroller.ScrollToHorizontalOffset(e.HorizontalOffset);
        };
    }

    // Open pages, selection and view stay
    protected void ChangeLanguage()
    {
        Lang.Choose(language);
        foreach (var x in OwnedWindows.Cast<Window>().ToArray())
            x.Close();
        double place = view.VerticalOffset;
        TearDownTable();
        tiles.Clear(); // they contain texts
        view.Content = null;
        ((Panel)status.Parent).Children.Remove(status);
        stepTips.Clear();
        done = null; // is in the old language
        foreach (var x in workspace.Elapsed.Concat(workspace.TakenBack))
            x.What = null; // so are they
        BuildContent(size.Value);
        Draw();
        if (outbox != null)
            DisplayOutbox();
        ShowUpdate();
        ShowReportButton();
        view.UpdateLayout();
        view.ScrollToVerticalOffset(place);
        Report(Lang.T("Settings saved."));
    }

    // Top: what is next, with the matching buttons
    void BuildStepBar()
    {
        // The top always says what is next, below it the matching large button
        var step = new Border
        {
            Background = Brushes.White,
            BorderBrush = Hue("#D7DAE0"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(18, 9, 18, 4),
        };
        DockPanel.SetDock(step, Dock.Top);
        frame.Children.Add(step);
        bar = new ProgressBar
        {
            IsIndeterminate = true,
            Height = 3,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Foreground = Hue("#2F6FDE"),
            Visibility = Visibility.Hidden,
        };
        DockPanel.SetDock(bar, Dock.Top);
        frame.Children.Add(bar);
        var sp = new DockPanel();
        step.Child = sp;
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
        // Below, beside the explanation: the Paperless. There is always space there, it pushes nothing away
        var corner = new StackPanel();
        DockPanel.SetDock(corner, Dock.Right);
        sp.Children.Add(corner);
        corner.Children.Add(right);
        corner.Children.Add(BuildConnectionButton());
        undoButton = AddButton(right, Lang.T("Undo"), Lang.T("Undo: take back the last step (Ctrl+Z)"), Undo);
        redoButton = AddButton(right, Lang.T("Redo"), Lang.T("Redo: bring back what was undone (Ctrl+Y)"), Redo);
        bulkButton = AddButton(
            right,
            Lang.T("Edit many"),
            Lang.T("Change names, titles, correspondent, type and tags of many documents at once (Ctrl+E)"),
            EditSeveral
        );
        clearButton = AddButton(right, Lang.T("Clear all"), Lang.T("Discard all pages and start over"), ClearAll);
        settingsButton = AddButton(
            right,
            Lang.T("Settings"),
            Lang.T("Scanning, saving, Paperless, suggestions and updates"),
            async () => await Settings()
        );
        settingsButton.Margin = new Thickness(0, 0, 0, 6);
        foreach (Button b in right.Children)
        {
            Flat(b);
            b.Height = 32;
            b.Padding = new Thickness(10, 0, 10, 0);
            b.Margin = new Thickness(2, 0, 0, 0);
        }
        WithIcon(undoButton, "\uE7A7").Content = null;
        WithIcon(redoButton, "\uE7A6").Content = null;
        WithIcon(bulkButton, "\uE70F");
        WithIcon(clearButton, "\uE74D");
        WithIcon(settingsButton, "\uE713");
        var top = new WrapPanel();
        // If pages are selected, their bar lies exactly on top: this way nothing jumps, and F5 still works
        buttonRow = new Grid();
        buttonRow.Children.Add(top);
        DockPanel.SetDock(buttonRow, Dock.Bottom);
        sp.Children.Insert(0, buttonRow);
        var links = new StackPanel();
        sp.Children.Add(links);
        stepTitles = new TextBlock
        {
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        };
        links.Children.Add(stepTitles);
        stepText = new TextBlock
        {
            Foreground = Hue("#5B6472"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 1, 6, 8),
        };
        links.Children.Add(stepText);
        stopButton = AddButton(
            top,
            Lang.T("Stop"),
            Lang.T("Stop after the current page"),
            () =>
            {
                stopRequested = true;
                Report(loading != null ? Lang.T("Canceling …") : Lang.T("Stopping …"));
            }
        );
        apartButton = AddButton(
            top,
            Lang.T("Split up right away"),
            Lang.T(
                "Every sheet becomes its own document: what is already scanned and every further one. Front and back stay together. Off again with the next scan"
            ),
            () =>
            {
                sheetsApart = !sheetsApart;
                SetSheetsApart();
            }
        );
        apartButton.Focusable = false; // typing goes on where it was
        moreBacksButton = AddButton(
            top,
            Lang.T("Continue back pages"),
            Lang.T("Load the remaining sheets, continue in the same order"),
            async () => await ScanBacks()
        );
        noneButton = AddButton(
            top,
            Lang.T("Keep as it is"),
            Lang.T("This stack is finished, even without more back pages"),
            () =>
            {
                Remember(Lang.T("Finished without back pages"));
                workspace.BacksDone();
                Draw();
                Report(Lang.T("Kept without more back pages."));
            }
        );
        sendButton = AddButton(
            top,
            Lang.T("Send to Paperless"),
            Lang.T("File each document directly in Paperless, with date, correspondent, type and tags"),
            async () => await Send()
        );
        saveGroup = new StackPanel { Orientation = Orientation.Horizontal };
        top.Children.Add(saveGroup);
        saveButton = AddButton(
            saveGroup,
            Lang.T("Save"),
            Lang.T("Save each document as its own PDF (Ctrl+S)"),
            async () => await Save()
        );
        WithIcon(sendButton, "\uE724");
        WithIcon(saveButton, "\uE74E");
        saveButton.Margin = new Thickness(0, 0, 2, 6);
        folderButton = AddButton(saveGroup, null, Lang.T("Choose another folder"), FolderMenu);
        WithIcon(folderButton, "\uE70D").FontSize = 11;
        if (SavingIsMain)
        {
            top.Children.Remove(saveGroup);
            top.Children.Insert(top.Children.IndexOf(sendButton), saveGroup);
        }
        feederButton = AddButton(
            top,
            Lang.T("Scan feeder"),
            Lang.T("All sheets from the feeder, as a new document (F6)"),
            async () => await ScanFeeder()
        );
        scannerButton = AddButton(top, null, Lang.T("Choose another scanner"), ShowScannerMenu);
        WithIcon(scannerButton, "\uE70D").FontSize = 11;
        flatbedButton = AddButton(
            top,
            Lang.T("Scan from glass"),
            Lang.T("Scan one page from the flatbed, for ID cards, books, stapled pages (F7)"),
            FlatbedButton
        );
        openButton = AddButton(
            top,
            Lang.T("Open PDF"),
            Lang.T("Load PDFs you already have, each becomes a document (Ctrl+O)"),
            async () => await OpenPdfs(ChoosePdf())
        );
        backsButton = AddButton(
            top,
            Lang.T("Scan back pages"),
            Lang.T(
                "Turn the stack over as a whole (do not reorder it) and load it again. Each back page goes behind its front page, starting with the last sheet"
            ),
            async () => await ScanBacks()
        );
        ToolTipService.SetShowOnDisabled(backsButton, true);
        ToolTipService.SetShowOnDisabled(feederButton, true);
        ToolTipService.SetShowOnDisabled(flatbedButton, true);
        straightButton = AddButton(
            top,
            Lang.T("Straighten all"),
            Lang.T("Set pages straight that were fed in crooked"),
            () => Straighten(Docs.SelectMany(d => d.Pages).Where(x => !x.Omitted && !x.Checked).ToArray(), false, null)
        );
        WithIcon(feederButton, "\uE8FE");
        WithIcon(backsButton, "\uE8FE");
        WithIcon(moreBacksButton, "\uE8FE");
        WithIcon(flatbedButton, "\uE722");
        WithIcon(openButton, "\uE8A5");
        foreach (var x in new[] { moreBacksButton, noneButton, sendButton, saveButton, feederButton, flatbedButton, backsButton })
            stepTips[x] = (string)x.ToolTip;
        feederTip = stepTips[feederButton];
        flatbedTip = stepTips[flatbedButton];
        sendTip = stepTips[sendButton];
    }

    // Show the button for the next step; if it is the blue one, F5 works, too
    void StepButton(Button button, bool on, bool main, string text = null)
    {
        ShowButton(button, on, main, text);
        button.ToolTip = stepTips[button] + (main ? " (F5)" : "");
        if (on && main)
            mainButton = button;
    }

    // If the scanner only says later that it cannot do this, the button stays there disabled until the next scan
    static void OnlyIfPossible(Button button, bool works, string reason)
    {
        button.IsEnabled = works;
        if (!works)
            button.ToolTip = reason;
    }

    // button as a link, without a frame
    Button FooterButton(string text, string tip, Action action)
    {
        var button = new Button
        {
            Content = text,
            ToolTip = tip,
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            Foreground = Hue("#2F6FDE"),
            Cursor = Cursors.Hand,
            Padding = new Thickness(6, 1, 6, 1),
            Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        button.Click += (s, e) => action();
        return button;
    }

    // Bottom: messages, help and image size
    void BuildFooter(double pageSize)
    {
        var footer = new DockPanel();
        var zoom = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 0, 0, 0) };
        DockPanel.SetDock(zoom, Dock.Right);
        footer.Children.Add(zoom);
        footer.Children.Add(status);
        outboxButton = FooterButton("", Lang.T("Shows what is being sent to Paperless"), ShowOutbox);
        outboxButton.Visibility = Visibility.Collapsed;
        BuildUpdateNotice(zoom);
        reportButton = FooterButton(
            Lang.T("Error report"),
            Lang.T("There was an unexpected error. View it, then report or discard it yourself"),
            () => Show(ReportWindow())
        );
        reportButton.Visibility = Visibility.Collapsed;
        zoom.Children.Add(reportButton);
        zoom.Children.Add(outboxButton);
        versionButton = FooterButton(
            "v" + own,
            Lang.T("Your version. Click to check for updates"),
            async () => await SettingsWithSearch()
        );
        versionButton.Foreground = Hue("#5B6472"); // less important than the others
        zoom.Children.Add(versionButton);
        zoom.Children.Add(FooterButton(Lang.T("Help"), Lang.T("Keys, placeholders and tips (F1)"), () => Show(HelpWindow())));
        viewChoice = new StackPanel { Margin = new Thickness(4, 0, 0, -6) }; // the gap below the group is not needed here
        zoom.Children.Add(viewChoice);
        imageSize = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        imageSize.Children.Add(
            new TextBlock
            {
                Text = Lang.T("Image size"),
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = Hue("#5B6472"),
                Margin = new Thickness(0, 0, 6, 0),
            }
        );
        size = new Slider
        {
            Minimum = 110,
            Maximum = 420,
            Value = Math.Max(110, Math.Min(420, pageSize)),
            Width = 130,
            VerticalAlignment = VerticalAlignment.Center,
        };
        size.ValueChanged += (s, e) => Draw();
        imageSize.ToolTip = Lang.T("Also with Ctrl and the mouse wheel");
        imageSize.Children.Add(size);
        previewChoice = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, -6),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        columnsButton = FooterButton(
            Lang.T("Columns") + " ▴",
            Lang.T("Choose columns, also by right-clicking the list header"),
            () => ColumnsMenu(columnsButton)
        );
        columnsButton.Margin = new Thickness(-8, 0, 0, 6);
        // Share the same space: the list has no image size, but preview and columns instead. This way nothing shifts when switching
        var space = new Grid();
        space.Children.Add(imageSize);
        space.Children.Add(previewChoice);
        zoom.Children.Add(space);
        var bottom = new Border
        {
            Background = Brushes.White,
            BorderBrush = Hue("#D7DAE0"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(18, 7, 18, 7),
            Child = footer,
        };
        DockPanel.SetDock(bottom, Dock.Bottom);
        frame.Children.Add(bottom);
    }

    // Above the buttons at the top as soon as pages are selected
    void BuildSelectionBar()
    {
        var wl = new WrapPanel();
        selectionBar = new Border
        {
            Background = Brushes.White, // covers the buttons below, including their edge
            Margin = new Thickness(-2, -2, -2, 0),
            Padding = new Thickness(2, 2, 2, 0),
            Child = wl,
            Visibility = Visibility.Collapsed,
        };
        buttonRow.Children.Add(selectionBar);
        selectionStop = AddButton(
            wl,
            "",
            null,
            () => stopButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent))
        );
        selectionApart = AddButton(
            wl,
            "",
            apartButton.ToolTip as string,
            () => apartButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent))
        );
        selectionApart.Focusable = false;
        var gone = AddButton(wl, "✕", Lang.T("Clear selection") + " (Esc)", SelectNothing);
        AutomationProperties.SetName(gone, Lang.T("Clear selection"));
        Flat(gone).Padding = new Thickness(8, 7, 8, 7);
        gone.Margin = new Thickness(-8, 0, 2, 6);
        selectionText = new TextBlock
        {
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 14, 6),
            MinWidth = 150, // the buttons stay in place when the number grows
        };
        wl.Children.Add(selectionText);
        selectionEdit = AddButton(
            wl,
            Lang.T("Edit many"),
            Lang.T("Name, title, date, correspondent, type and tags of the selected documents (Ctrl+E)"),
            EditSeveral
        );
        WithIcon(selectionEdit, "\uE70F");
        selectionSend = AddButton(
            wl,
            Lang.T("Send"),
            Lang.T("Send the selected documents to Paperless"),
            async () => await FileSingle(BulkDocs(), false, false)
        );
        WithIcon(selectionSend, "\uE724");
        selectionSave = AddButton(
            wl,
            Lang.T("Save"),
            Lang.T("Save the selected documents as PDF"),
            async () => await FileSingle(BulkDocs(), false, true)
        );
        WithIcon(selectionSave, "\uE74E");
        selectionRotate = AddButton(wl, Lang.T("Rotate"), Lang.T("Rotate right"), () => RotateSelection(90));
        WithIcon(selectionRotate, "\uE7AD");
        selectionStraight = AddButton(wl, Lang.T("Straighten"), null, () => StraightenSelection(Selection, null));
        WithIcon(selectionStraight, "\uE7A8");
        selectionStraight.Loaded += (s, e) =>
        {
            var now = selectionStraight.Visibility;
            selectionStraight.Visibility = Visibility.Visible; // otherwise it measures nothing
            FixWidth(selectionStraight, Lang.T("Straighten"), Lang.T("Undo straightening"));
            selectionStraight.Visibility = now;
        };
        var together = AddButton(
            wl,
            Lang.T("Into one document"),
            Lang.T("Put the selected pages, also from several documents, together into a document of their own"),
            () => IntoNew(Selection)
        );
        WithIcon(together, "\uE8A5");
        selectionSingle = AddButton(
            wl,
            Lang.T("Into single documents"),
            Lang.T("Every selected page becomes its own document"),
            () => SplitUp(Selection)
        );
        WithIcon(selectionSingle, "\uE8C6");
        selectionOmit = AddButton(
            wl,
            Lang.T("Leave out"),
            Lang.T("Not in the PDF, but still visible here (Delete)"),
            () => Omit(Selection)
        );
        WithIcon(selectionOmit, "\uED1A");
        selectionOmit.Loaded += (s, e) => FixWidth(selectionOmit, Lang.T("Leave out"), Lang.T("Keep"));
        selectionDelete = AddButton(
            wl,
            Lang.T("Delete"),
            Lang.T("Delete completely (Shift+Delete)"),
            () => Delete(SelectionToDelete)
        );
        WithIcon(selectionDelete, "\uE74D");
        var more = AddButton(wl, null, Lang.T("More for the selection"), null);
        more.Click += (s, e) => SelectionMenu(more).IsOpen = true;
        WithIcon(more, "\uE712");
        AutomationProperties.SetName(more, Lang.T("More for the selection"));
        onlyAfterScanning = new[] { together, more };
    }

    // Everything would not fit on one line, then the pages below would jump
    bool SelectionNarrow
    {
        get { return ActualWidth < 1080; }
    }

    // In the list whole documents, also with the pages that are hidden there
    Page[] SelectionToDelete
    {
        get { return asList ? Docs.Where(DocSelected).SelectMany(d => d.Pages).ToArray() : Selection; }
    }

    void ShowSelectionSingle()
    {
        selectionSingle.Visibility = IsScanning || asList || SelectionNarrow ? Visibility.Collapsed : Visibility.Visible;
    }

    void RotateSelection(int angle)
    {
        Rotate(Selection, angle, null);
    }

    // What is only needed sometimes
    protected ContextMenu SelectionMenu(UIElement below)
    {
        var menu = Menu(below);
        var a = Selection;
        if (SelectionNarrow)
            DocMenuItem(menu, "\uE8C6", Lang.T("Into single documents"), true, () => SplitUp(Selection)).ToolTip = Lang.T(
                "Every selected page becomes its own document"
            );
        DocMenuItem(menu, "\uE8C6", Lang.T("Split before each"), true, SplitHere).ToolTip =
            Lang.T("Each of these pages becomes the first page of a new document") + " (" + Lang.T("Ctrl+T") + ")";
        SeparatorMenuItem(menu, a, !IsScanning && !busy);
        DocMenuItem(menu, "\uE721", Lang.T("Select pages") + " …", true, SelectByRule).ToolTip = RuleTip();
        DocMenuItem(menu, "\uE8CB", Lang.T("Reverse order"), Reversible(a), InvertSelection).ToolTip = Lang.T(
            "The selected pages in reverse order, each document on its own"
        );
        InterleaveMenuItem(menu, ToInterleave(), InterleaveSelection);
        DocMenuItem(
            menu,
            "\uE7A8",
            a.All(x => x.Before != null) ? Lang.T("Undo straightening") : Lang.T("Straighten"),
            true,
            () => StraightenSelection(Selection, null)
        );
        DocMenuItem(menu, "\uE7AD", Lang.T("Rotate left"), true, () => RotateSelection(270));
        DocMenuItem(menu, "\uE7AD", Lang.T("Turn upside down"), true, () => RotateSelection(180));
        menu.Items.Add(new Separator());
        string whole = Lang.T("The whole documents that contain selected pages");
        DocMenuItem(menu, "\uE72C", Lang.T("Read documents again"), true, async () => await ReadOutAgain(BulkDocs())).ToolTip =
            whole;
        DocMenuItem(
            menu,
            savesSingle ? "\uE74E" : "\uE724",
            savesSingle ? Lang.T("Save documents") : Lang.T("Send documents"),
            true,
            async () => await FileSingle(BulkDocs(), false)
        ).ToolTip = whole;
        return menu;
    }

    void WireEvents()
    {
        SizeChanged += (s, e) => ShowUpdate();
        SizeChanged += (s, e) => ShowSelectionSingle();
        Loaded += async (s, e) =>
        {
            var scanner = AskCapabilities();
            await LoadConnections();
            await scanner;
        };
        PreviewMouseDown += (s, e) =>
        {
            var c = OpenField();
            if (c != null && !c.IsMouseOver)
                Keyboard.ClearFocus();
        };
        var clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        clock.Tick += (s, e) =>
        {
            if (catchUp && !Locked)
            {
                catchUp = false;
                Draw();
            }
        };
        clock.Start();
        Closed += (s, e) => clock.Stop();

        PreviewMouseDown += (s, e) => KeepOpen();
        PreviewKeyDown += (s, e) => KeepOpen();
        PreviewKeyDown += async (s, e) => await PressKey(e);
        drawClock.Tick += (s, e) => Draw();
        list.IsKeyboardFocusWithinChanged += (s, e) => LeaveList();
        Closed += (s, e) => drawClock.Stop();
        DragPdfsIn();
        // Without asking: the next start continues here
        Closing += (s, e) =>
        {
            if (IsScanning)
            {
                Notice(
                    loading != null
                        ? Lang.T("A PDF is still loading\n\nPlease wait a moment or cancel.")
                        : Lang.T("Still scanning\n\nPlease stop first.")
                );
                e.Cancel = true;
                return;
            }
            if (busy)
            {
                e.Cancel = true;
                return;
            }
            if (!ClosingWhileSending())
            {
                e.Cancel = true;
                return;
            }
            bool ok = Backup();
            keep = ok && workspace.Pending;
            if (!ok && !Discard())
                e.Cancel = true;
        };
        Closed += (s, e) =>
        {
            backupTimer.Stop();
            stateStore.Finish(keep);
            if (outbox != null)
                outbox.Finish();
            UpdateOnClosing();
        };
        backupTimer.Tick += (s, e) =>
        {
            if (!Backup() && !backupError)
            {
                backupError = true;
                Report(Lang.T("The current state cannot be saved temporarily right now. Is the disk full?"), true);
            }
        };
        Closed += (s, e) =>
        {
            try
            {
                WriteConfig(Current());
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        };
    }

    async Task PressKey(KeyEventArgs e)
    {
        if (e.Key == Key.F1)
        {
            e.Handled = true;
            Show(HelpWindow());
            return;
        }
        if (busy)
        {
            e.Handled |= quiet;
            return;
        }
        if (e.Key == Key.F5 && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            if (!e.IsRepeat)
                MainStep();
            return;
        }
        if ((e.Key == Key.F6 || e.Key == Key.F7) && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            if (!e.IsRepeat)
                PressButton(e.Key == Key.F6 ? feederButton : flatbedButton);
            return;
        }
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            ApplyTag();
            if (!e.IsRepeat) // holding the key down must not send the whole stack
                await FileCurrent();
            return;
        }
        bool inField = Keyboard.FocusedElement is TextBox;
        if (
            e.Key == Key.C
            && Keyboard.Modifiers == ModifierKeys.Control
            && asList
            && previewOn
            && listText != null
            && listText.Text != ""
            && !(inField && ((TextBox)Keyboard.FocusedElement).SelectionLength > 0)
        )
        {
            e.Handled = true; // the caret stays in the row, but the text beside it is marked
            CopyText(listText.Text);
            return;
        }
        int target = e.Key >= Key.NumPad1 && e.Key <= Key.NumPad9 ? e.Key - Key.NumPad1 : e.Key - Key.D1;
        if (
            Keyboard.Modifiers == ModifierKeys.Control
            && target >= 0
            && target < 9
            && Connections.All.Length > Math.Max(1, target)
        )
        {
            e.Handled = true;
            await SetConnection(Connections.All[target]);
            return;
        }
        if (e.Key == Key.L && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            SetView(!asList);
        }
        if (e.Key == Key.F3 && asList && Docs.Count > 0)
        {
            e.Handled = true;
            if (!e.IsRepeat)
                PreviewKey(Keyboard.Modifiers);
        }
        if (e.Key == Key.E && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            EditSeveral();
        }
        if (e.Key == Key.Delete && Keyboard.Modifiers == ModifierKeys.Shift && !inField && !IsScanning && selected.Count > 0)
        {
            e.Handled = true;
            Delete(SelectionToDelete);
        }
        if (Keyboard.Modifiers == ModifierKeys.None && !inField && selected.Count > 0)
        {
            if (e.Key == Key.Delete && !asList)
            {
                e.Handled = true;
                Omit(Selection);
            }
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                SelectNothing();
            }
        }
        bool withShift = Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift);
        if (e.Key == Key.J && (withShift || Keyboard.Modifiers == ModifierKeys.Control))
        {
            e.Handled = true;
            if (!e.IsRepeat)
                JoinHere(withShift);
        }
        if (Keyboard.Modifiers != ModifierKeys.Control)
            return;
        if (e.Key == Key.A && asList)
        {
            // In a field first its text, the second time all documents
            var field = Keyboard.FocusedElement as TextBox;
            if (field == null || field.SelectionLength == field.Text.Length)
            {
                e.Handled = true;
                SelectEverything();
            }
        }
        else if (e.Key == Key.A && !inField)
        {
            e.Handled = true;
            SelectAll(underMouse);
        }
        if (e.Key == Key.Z && !(Keyboard.FocusedElement is TextBox))
        {
            e.Handled = true;
            Undo();
        }
        if (e.Key == Key.Y && !(Keyboard.FocusedElement is TextBox))
        {
            e.Handled = true;
            Redo();
        }
        if (e.Key == Key.F && !e.IsRepeat)
        {
            e.Handled = true;
            SelectByRule();
        }
        if (e.Key == Key.T && !e.IsRepeat)
        {
            e.Handled = true;
            SplitHere();
        }
        if ((e.Key == Key.Left || e.Key == Key.Right) && !inField && !asList)
        {
            e.Handled = true;
            if (!e.IsRepeat)
                RotateHere(e.Key == Key.Right ? 90 : 270);
        }
        if (e.Key == Key.D && !e.IsRepeat)
        {
            e.Handled = true;
            CompareDuplicates(null);
        }
        if ((e.Key == Key.H || e.Key == Key.R) && !e.IsRepeat)
        {
            e.Handled = true;
            PdfDialog(e.Key == Key.H ? InsertMode.AtEnd : InsertMode.BackPages);
        }
        if (e.Key == Key.O && !e.IsRepeat)
        {
            e.Handled = true;
            if (openButton.IsVisible)
                await OpenPdfs(ChoosePdf());
        }
        if (e.Key == Key.S)
        {
            e.Handled = true;
            ApplyTag();
            await Save();
        }
    }

    // F5: what the blue button does
    public void MainStep()
    {
        PressButton(mainButton);
    }

    void PressButton(Button button)
    {
        ApplyTag();
        if (button != null && button.IsVisible && button.IsEnabled && !IsScanning && !busy)
            button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    }

    protected string TitleText
    {
        get { return stepTitles.Text; }
    }

    string ApartText
    {
        get { return sheetsApart ? Lang.T("Stop splitting up") : Lang.T("Split up right away"); }
    }

    void ShowStep()
    {
        int documents = Docs.Count(d => d.Visible.Length > 0);
        int empty = Docs.Sum(d => d.Pages.Count(x => x.Omitted));
        bool free = !IsScanning;
        bool present = Docs.Count > 0;
        bool pending = free && Backs > 0; // in the middle of the backs
        int target = workspace.BacksTarget;
        bool missing = pending && Backs < target;
        bool ready = free && present && !pending;
        bool continuation = ready && Resume != null;
        if (IsScanning)
            canShown = can; // now the buttons are gone, afterwards they may be different ones
        bool withFeeder = canShown == null || canShown.Feeder;
        bool withFlatbed = canShown == null || canShown.Flatbed;
        string headerLine;
        string explanation;
        if (loading != null)
        {
            headerLine = loading;
            explanation = Lang.T("You can already split and check names.");
        }
        else if (IsScanning)
        {
            headerLine =
                scanKind == ImportKind.Fronts ? Lang.T("Scanning from the feeder …")
                : scanKind == ImportKind.Backs ? Lang.T("Scanning back pages: {0} of {1}", Backs, target)
                : Lang.T("Scanning a page …");
            explanation = scanKind == ImportKind.Finished ? "" : Lang.T("You can already split and check names.");
        }
        else if (missing)
        {
            headerLine = Lang.T("Only {0} of {1} back pages", Backs, target);
            explanation = Lang.T("Load the remaining sheets and continue scanning.");
        }
        else if (pending)
        {
            headerLine = Lang.T(
                "{0} for {1}. Please check",
                Lang.N("{0} back page", "{0} back pages", Backs),
                Lang.N("{0} front page", "{0} front pages", target)
            );
            explanation = Lang.T("If it does not match: “Undo” and scan the back pages again.");
        }
        else if (ready)
        {
            headerLine =
                Lang.N("{0} document", "{0} documents", documents)
                + ", "
                + Lang.N("{0} page", "{0} pages", Docs.Sum(d => d.Visible.Length))
                + (empty > 0 ? " (" + Lang.T("{0} left out", empty) + ")" : "");
            explanation = continuation
                ? Lang.T("The feeder did not finish. Load the remaining sheets and continue scanning.")
                : Lang.T("Split with ✂ between the pages and check the suggestions.")
                    + (
                        duplicate.Count > 0
                            ? " "
                                + Lang.N(
                                    "{0} page may be there twice (orange).",
                                    "{0} pages may be there twice (orange).",
                                    duplicate.Count
                                )
                            : ""
                    );
        }
        else
        {
            headerLine =
                done ?? (withFeeder ? Lang.T("Put a stack into the feeder") : Lang.T("Put a page on the glass or open a PDF"));
            explanation =
                done != null ? Lang.T("You can load the next stack right away. “Undo” brings the documents back.")
                : withFeeder && NoFeeder ? Lang.T("This scanner has no feeder. Use “Scan from glass”.")
                : !withFeeder ? ""
                : can != null && can.Duplex && BothSides
                    ? Lang.T("Front and back pages are scanned together, blank ones do not go into the PDF.")
                : Lang.T("If the sheets are printed on both sides, the back pages come afterwards.");
        }
        stepTitles.Text = headerLine;
        stepTitles.Foreground = done != null && !present && free ? Hue("#1E8E5A") : Hue("#1B2430");
        stepText.Text = explanation;
        mainButton = null;
        ShowButton(stopButton, IsScanning, true, loading != null ? Lang.T("Cancel") : Lang.T("Stop"), "#B8323F");
        bool fromFeeder = IsScanning && loading == null && scanKind == ImportKind.Fronts;
        string[] apartTexts = { Lang.T("Split up right away"), Lang.T("Stop splitting up") };
        ShowButton(apartButton, fromFeeder, false, ApartText);
        if (fromFeeder && double.IsNaN(apartButton.Width))
            FixWidth(apartButton, apartTexts);
        StepButton(moreBacksButton, missing, true);
        StepButton(noneButton, pending, !missing);
        string count = documents > 1 ? " (" + documents + ")" : "";
        stepTips[sendButton] = Service.Url == "" ? sendTip : Lang.T("Sends to {0}", Service.Url) + "\n" + sendTip;
        StepButton(sendButton, ready, !SavingIsMain && !continuation, Lang.T("Send to {0}", DestinationName()) + count);
        ShowConnection();
        stepTips[saveButton] = Lang.T("Saves to {0}", TargetFolder) + "\n" + Lang.T("Save each document as its own PDF (Ctrl+S)");
        StepButton(saveButton, ready, SavingIsMain && !continuation, Lang.T("Save") + count);
        ShowButton(folderButton, ready, SavingIsMain && !continuation);
        folderButton.Padding = new Thickness(7, 0, 7, 0);
        stepTips[feederButton] = WithScanner(feederTip);
        stepTips[flatbedButton] = WithScanner(flatbedTip);
        StepButton(
            feederButton,
            free && !pending && withFeeder,
            !present || continuation,
            continuation ? Lang.T("Continue feeder scan") : Lang.T("Scan feeder")
        );
        OnlyIfPossible(feederButton, !NoFeeder, Lang.T("This scanner has no feeder. Use “Scan from glass”."));
        StepButton(flatbedButton, free && withFlatbed, !present && !withFeeder, Lang.T("Scan from glass"));
        OnlyIfPossible(flatbedButton, !NoFlatbed, Lang.T("This scanner has no glass. Use “Scan feeder”."));
        ShowScannerArrow(free && !pending && withFeeder, free && withFlatbed);
        ShowButton(openButton, free, false, present ? Lang.T("Another PDF") : Lang.T("Open PDF"));
        backsShown = present && !IsScanning && (backsShown || Fronts.Count > 0);
        StepButton(backsButton, ready && backsShown, false);
        OnlyIfPossible(
            backsButton,
            Fronts.Count > 0,
            Lang.T("The back pages are already there, or part of the front pages is gone")
        );
        ShowButton(straightButton, ready && stillToRead == 0 && Docs.Any(d => d.Pages.Any(x => !x.Omitted && !x.Checked)));
        if (stillToRead > 0 && present && free)
            stepText.Text =
                Lang.T("Pages are being read and straightened, {0} to go.", stillToRead)
                + " "
                + (ready && !continuation ? Lang.T("You can already split.") : explanation);
        bar.Visibility = busy || IsScanning || stillToRead > 0 && present ? Visibility.Visible : Visibility.Hidden;
        settingsButton.IsEnabled = versionButton.IsEnabled = free;
        clearButton.IsEnabled = free && present;
        bulkButton.IsEnabled = !busy && Docs.Any(d => !d.IsSent);
        ruleButton.IsEnabled = bulkButton.IsEnabled && !IsScanning;
        allButton.IsEnabled = !busy && present;
        allButton.ToolTip = EverythingSelected ? Lang.T("Clear selection") : Lang.T("All pages of all documents (Ctrl+A twice)");
        undoButton.IsEnabled = free && workspace.Elapsed.Count > 0;
        redoButton.IsEnabled = free && workspace.TakenBack.Count > 0;
        string undo = StepName(workspace.Elapsed);
        string redo = StepName(workspace.TakenBack);
        undoButton.ToolTip = undo == null ? Lang.T("Undo: take back the last step (Ctrl+Z)") : Lang.T("Undo: {0} (Ctrl+Z)", undo);
        redoButton.ToolTip =
            redo == null ? Lang.T("Redo: bring back what was undone (Ctrl+Y)") : Lang.T("Redo: {0} (Ctrl+Y)", redo);
    }

    void Report(string t, bool error = false)
    {
        status.Text = t;
        status.ToolTip = t;
        status.Foreground = error ? Hue("#B8323F") : Hue("#333A45");
    }

    bool Discard()
    {
        return !Unsaved
            || Docs.Count == 0
            || Ask(Lang.T("Discard pages?\n\nThey are not saved yet and will be lost."), Lang.T("Discard"));
    }

    protected void Clear()
    {
        workspace.Clear();
        workspace.Elapsed.Clear();
        workspace.TakenBack.Clear();
        done = null;
        Draw();
        Report(Lang.T("Ready."));
    }

    // Without asking, because "Rückgängig" brings everything back, even after the next start
    public void ClearAll()
    {
        if (IsScanning || busy || Docs.Count == 0)
            return;
        done = null;
        workspace.ClearWithHistory();
        workspace.Elapsed.Peek().What = Lang.T("Everything cleared");
        Draw();
        Report(Lang.T("Cleared. “Undo” brings the pages back."));
    }

    // Clear away finished documents, so the next stack can come right away; "Rückgängig" brings them back
    void TidyAway(ICollection<Doc> gone, string text, bool single)
    {
        if (gone.Count == 0)
            return;
        if (single)
        {
            TakeOut(gone, text);
            return;
        }
        workspace.Elapsed.Clear();
        Remember(Lang.N("{0} document filed", "{0} documents filed", gone.Count));
        Docs.RemoveAll(d => gone.Contains(d) || d.Visible.Length == 0);
        Fronts.Clear();
        Backs = 0;
        Unsaved = Docs.Any(d => !d.IsSent);
        done = "✓ " + text;
        Draw();
    }

    bool StackDone()
    {
        // Missing backs are no reason: without the first one scanned the stack counts as single-sided
        if (Backs > 0)
            return Ask(
                Lang.T(
                    "This stack is not finished yet\n\nOnly {0} of {1} back pages. Keep it like this anyway?",
                    Backs,
                    workspace.BacksTarget
                ),
                Lang.T("Keep as it is")
            );
        return Resume == null
            || Ask(
                Lang.T("This stack is not finished yet\n\nThe feeder did not get to the end. Keep it like this anyway?"),
                Lang.T("Keep as it is")
            );
    }

    bool quiet; // short work: locked, but without a visible change of the window

    async Task<bool> Work(string text, Action run, bool withoutDisplay = false)
    {
        busy = true;
        quiet = withoutDisplay;
        if (quiet)
            frame.IsHitTestVisible = false;
        else
        {
            frame.IsEnabled = false;
            Cursor = Cursors.Wait;
            Report(text);
            stepTitles.Text = text;
            stepTitles.Foreground = Hue("#1B2430");
            stepText.Text = Lang.T("Just a moment.");
            bar.Visibility = Visibility.Visible;
        }
        try
        {
            Directory.CreateDirectory(Folder);
            await Task.Run(run);
            return true;
        }
        catch (Exception e)
        {
            var g = e.GetBaseException().Message;
            Report(g.Replace("\r", " ").Replace("\n", " "), true);
            Notice(g);
            return false;
        }
        finally
        {
            busy = quiet = false;
            frame.IsEnabled = frame.IsHitTestVisible = true;
            Cursor = null;
            ShowStep();
        }
    }

    public void Start(string[] a)
    {
        a = a.Where(File.Exists).Select(Path.GetFullPath).ToArray();
        if (a.Length > 0)
            Loaded += (s, e) =>
                Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(async () => await OpenPdfs(a)));
    }
}
