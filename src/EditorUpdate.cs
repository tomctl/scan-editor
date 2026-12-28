// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Updates in the window: notice at the bottom, settings and the restart. The actual work is in Updater.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

public partial class Editor
{
    protected string UpdateUrl = "https://api.github.com/repos/tomctl/scan-editor/releases";
    protected string updateMode = UpdateMode.Standard;
    protected bool? updateBetas; // null = only if the user runs a beta
#if TEST
    protected string ownExe = ""; // the tests never replace themselves
#else
    protected string ownExe = Assembly.GetExecutingAssembly().Location;
#endif

    Updater updates;
    readonly DispatcherTimer updateClock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
    UpdateInfo updateFound;
    bool updateSearching;
    bool searchOnOpening; // the settings were opened with the version at the bottom
    bool updateDownloading;
    bool updateWanted; // clicked when it was not possible: install when closing
    bool updateInstalled;
    bool updateStarted;
    DateTime updateNextDownload;
    StackPanel updateNotice;
    protected TextBlock updateNoticeText;
    protected Button updateButton;
    protected Button newsButton;
    protected Button versionButton;

    public bool UpdateRestarts { get; private set; }

    protected bool UpdateBetas
    {
        get { return updateBetas ?? own.IsBeta; }
    }

    protected Updater Updates
    {
        get
        {
            updates = updates ?? new Updater(Path.Combine(DataFolder, "update"), own);
            updates.ReleasesUrl = UpdateUrl;
            updates.Own = own;
            return updates;
        }
    }

    // Called with /startprobe: only build the window and report the version, show nothing, save nothing, send nothing
    public static bool MakeTrialStart(string[] a)
    {
        if (a.Length != 2 || a[0] != Updater.TrialStart)
            return false;
        try
        {
            new Editor();
            File.WriteAllText(a[1], AppVersion.Own.ToString());
        }
        catch (Exception) { } // without an answer it counts as not able to run
        return true;
    }

    // ---------- Searching ----------

    void StartUpdates()
    {
        string message = Updates.TakeMessage();
        if (message != null)
            Report(message, true);
        if (updateMode != UpdateMode.Click)
            RememberUpdate(Updates.Recent());
        updateClock.Tick += async (s, e) => await UpdateTick();
        Loaded += (s, e) => updateClock.Start();
        Closed += (s, e) => updateClock.Stop();
    }

    // Shortly after the start, then every 30 seconds. No request here if only a click should search
    protected async Task UpdateTick()
    {
        updateClock.Interval = TimeSpan.FromSeconds(30);
        UpdateStarted();
        if (updateSearching || updateDownloading || updateInstalled || own.SelfBuilt)
            return;
        if (updateMode != UpdateMode.Click && Updates.Due(DateTime.UtcNow))
            try
            {
                await SearchUpdate();
            }
            catch (Exception) { } // silent without internet
        bool itself = updateMode == UpdateMode.Automatic || updateWanted;
        if (!itself || updateDownloading || updateFound == null || UpdateDisturbs || DateTime.UtcNow < updateNextDownload)
            return;
        updateNextDownload = DateTime.UtcNow.AddHours(6);
        try
        {
            await DownloadUpdate(updateFound);
        }
        catch (UpdateException)
        {
            RememberUpdate(updateFound); // silent: the notice stays, the reason is shown on click
        }
    }

    // Once, as soon as the window is up
    void UpdateStarted()
    {
        if (updateStarted || ownExe == "")
            return;
        updateStarted = true;
        Updates.Started(ownExe);
    }

    protected async Task<UpdateInfo> SearchUpdate()
    {
        bool betas = UpdateBetas;
        updateSearching = true;
        try
        {
            var found = await Task.Run(() => Updates.Search(betas));
            if (updateMode != UpdateMode.Click)
                RememberUpdate(found);
            return found;
        }
        finally
        {
            updateSearching = false;
        }
    }

    void RememberUpdate(UpdateInfo found)
    {
        updateFound = Updates.Fits(found, UpdateBetas) && !own.SelfBuilt ? found : null;
        ShowUpdate();
    }

    // ---------- Notice in the footer ----------

    void BuildUpdateNotice(Panel footer)
    {
        updateNotice = new StackPanel { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed };
        updateNoticeText = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = Hue("#5B6472") };
        updateNotice.Children.Add(updateNoticeText);
        updateButton = FooterButton(Lang.T("Update now"), UpdateTip, async () => await UpdateNow(updateFound));
        updateNotice.Children.Add(updateButton);
        newsButton = FooterButton(Lang.T("What’s new?"), NewsTip, () => ShowNews(updateFound.Nummer));
        updateNotice.Children.Add(newsButton);
        footer.Children.Add(updateNotice);
    }

    static string NewsTip
    {
        get { return Lang.T("Opens the list of changes in the browser"); }
    }

    // The whole file instead of the release: whoever skipped versions sees those as well
    void ShowNews(string numberText)
    {
        InBrowser(ProjectUrl + "/blob/v" + numberText + "/CHANGELOG.md");
    }

    static string UpdateTip
    {
        get { return Lang.T("Downloads and checks the new version and restarts the editor. Settings and open pages are kept"); }
    }

    void ShowUpdate()
    {
        updateNotice.Visibility = updateFound == null ? Visibility.Collapsed : Visibility.Visible;
        if (updateFound == null)
            return;
        bool onClosing = (updateMode == UpdateMode.Automatic || updateWanted) && Updates.Ready(updateFound.Nummer);
        updateNoticeText.Text = updateDownloading
            ? Lang.T("Downloading version {0} …", updateFound.Nummer)
            : Lang.T("Version {0} is available", updateFound.Nummer);
        updateNoticeText.ToolTip = onClosing ? Lang.T("It is installed automatically when you close the program") : null;
        updateButton.IsEnabled = !updateDownloading;
        // When narrow, the space for the messages on the left matters more
        bool narrow = ActualWidth < 1150;
        updateNoticeText.Visibility = newsButton.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        updateButton.Content = narrow ? Lang.T("Update") : Lang.T("Update now");
        updateButton.ToolTip = updateNoticeText.Text + "\n" + UpdateTip;
    }

    // ---------- Updating ----------

    // Scanning, loading, saving, sending, or something is open right now
    bool UpdateDisturbs
    {
        get
        {
            return IsScanning
                || busy
                || Locked
                || Docs.Any(d => d.OnTheWay != null) // sent singly, not in the outbox yet
                || OwnedWindows.Cast<Window>().Any(x => x.IsVisible && x != outboxWindow)
                || outbox != null && outbox.Sending;
        }
    }

    async Task DownloadUpdate(UpdateInfo found)
    {
        updateDownloading = true;
        ShowUpdate();
        try
        {
            await Task.Run(() => Updates.Load(found));
        }
        finally
        {
            updateDownloading = false;
            ShowUpdate();
        }
    }

    protected async Task UpdateNow(UpdateInfo found)
    {
        if (found == null)
            return;
        if (!updateDownloading)
            updateFound = found;
        updateNextDownload = DateTime.MinValue;
        try
        {
            if (!UpdateDisturbs && !updateDownloading && !updateInstalled)
                await DownloadUpdate(found);
        }
        catch (UpdateException e)
        {
            Report(e.Message, true);
            return;
        }
        if (UpdateDisturbs || updateDownloading) // even if work went on in the meantime
        {
            updateWanted = true;
            ShowUpdate();
            Report(
                Lang.T(
                    "Something is still running. Version {0} is downloaded afterwards and installed when you close the program.",
                    found.Nummer
                )
            );
            return;
        }
        if (!Backup())
        {
            Report(Lang.T("Your pages cannot be saved temporarily right now, so there is no update."), true);
            return;
        }
        // It is swapped while the window is still there: if it fails, work simply goes on
        string reason = updateInstalled ? null : Insert(Folder);
        if (reason != null)
        {
            Report(reason, true);
            return;
        }
        updateInstalled = true;
        UpdateRestarts = true;
        Close();
        if (IsVisible) // Closing was canceled; the new one then starts next time
            UpdateRestarts = false;
    }

    string Insert(string ownState)
    {
        return Updates.Replace(ownExe, Path.Combine(DataFolder, "stand"), ownState);
    }

    // Not when shutting down: Windows could break off in the middle
    void UpdateOnClosing()
    {
        if (ownExe == "" || ToReset != Resettable.Nothing)
            return;
        UpdateStarted(); // whoever closes it right away has still started it properly
        bool itself = updateMode == UpdateMode.Automatic || updateWanted;
        if (!itself || shutDown || updateInstalled || updateFound == null || !Updates.Ready(updateFound.Nummer))
            return;
        string reason = Insert(null);
        updateInstalled = reason == null;
        if (reason != null)
            Updates.KeepMessage(Lang.T("Version {0} is not installed yet. {1}", updateFound.Nummer, reason));
    }

    // ---------- Settings ----------

    // Click on the version at the bottom: the section with the updates, and search right away
    async Task SettingsWithSearch()
    {
        searchOnOpening = true;
        try
        {
            await Settings(SectionUpdates);
        }
        finally
        {
            searchOnOpening = false;
        }
    }

    void ReadUpdateConfig()
    {
        updateMode = UpdateMode.All.Contains(Value("updates", "")) ? Value("updates", "") : UpdateMode.Standard;
        string b = Value("updatebetas", "");
        updateBetas = b == "" ? (bool?)null : b == "1";
    }

    void WriteUpdateConfig(Dictionary<string, string> fresh, SettingsInput a)
    {
        fresh["updates"] = a.Updates;
        // Only remember what someone changed themselves: whoever uses a beta later should be offered the next one
        if (a.Betas != UpdateBetas || updateBetas != null)
            fresh["updatebetas"] = a.Betas ? "1" : "0";
    }

    void ApplyUpdateConfig(SettingsInput fresh)
    {
        bool different = fresh.Updates != updateMode || fresh.Betas != UpdateBetas;
        if (fresh.Betas != UpdateBetas)
            updateBetas = fresh.Betas;
        updateMode = fresh.Updates;
        if (!different)
            return;
        updateFound = null;
        ShowUpdate();
        if (updateMode != UpdateMode.Click && !own.SelfBuilt)
            InWindow(async () => await UpdateAfterChange());
    }

    // Just switched on: search once right away and say so if it does not work
    async Task UpdateAfterChange()
    {
        if (updateSearching)
            return;
        try
        {
            var found = await SearchUpdate();
            if (found.Privat)
                Report(UpdatePrivate, true);
        }
        catch (Exception e)
        {
            Report(e.Message, true);
        }
    }

    static string UpdatePrivate
    {
        get { return Lang.T("The project is not public on GitHub yet. Until then the program cannot find new versions there."); }
    }

    void UpdateSection(SettingsSection b, SettingsInput fresh, Window window)
    {
        var box = Box(b.Page, b.Name);
        BoxChoice(
            box,
            Lang.T("New versions"),
            new[]
            {
                Lang.T("Only check when I click"),
                Lang.T("Check at every start and tell me"),
                Lang.T("Update automatically"),
            },
            Array.IndexOf(UpdateMode.All, fresh.Updates),
            number => fresh.Updates = UpdateMode.All[number]
        );
        var lastValue = Updates.Recent();
        if (lastValue != null && lastValue.Privat)
            BoxNotice(box, UpdatePrivate);
        BoxCheck(box, Lang.T("Include betas, they may still have bugs"), fresh.Betas, on => fresh.Betas = on);
        UpdateSearchRow(box, window);
    }

    // The buttons stay at the bottom, on low screens the part above scrolls
    static void ButtonsBelow(Window window, StackPanel content, FrameworkElement buttons)
    {
        var frame = (Border)window.Content;
        frame.Child = null;
        var everything = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Bottom);
        everything.Children.Add(buttons);
        everything.Children.Add(new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        frame.Child = everything;
        window.MaxHeight = SystemParameters.WorkArea.Height;
    }
}
