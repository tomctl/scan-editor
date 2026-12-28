// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Settings → Info, plus the search for updates on click
using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

public partial class Editor
{
    const string ProjectUrl = "https://github.com/tomctl/scan-editor";
    protected AppVersion own = AppVersion.Own;

    protected virtual void InBrowser(string url)
    {
        Process.Start(url);
    }

    public void NotBackedUp(string reason)
    {
        Report(Lang.T("The settings could not be backed up before the beta: {0}", reason), true);
    }

    protected Button searchButton;
    protected Button downloadButton;
    protected TextBlock updateText;

    string BetaNote()
    {
        string folder = BetaBackup.Folder(DataFolder, own);
        return Directory.Exists(folder) && Directory.GetFiles(folder).Length > 0
            ? Lang.T(
                "This is a beta for trying things out, it may still have bugs. Your previous settings are backed up in:\n{0}",
                folder
            )
            : Lang.T("This is a beta for trying things out, it may still have bugs.");
    }

    // Self-built versions have no number, the date shows which one it is
    static string BuiltOn()
    {
        return File.GetLastWriteTime(System.Reflection.Assembly.GetExecutingAssembly().Location)
            .ToString(Lang.DateFormat + ", HH:mm");
    }

    // Fills in the form .github/ISSUE_TEMPLATE/bug.yml. Never more than the two versions and a report the user has seen, see privacy
    string ReportUrl()
    {
        return ProjectUrl
            + "/issues/new?template=bug.yml&version="
            + Uri.EscapeDataString(OwnVersion)
            + "&setup="
            + Uri.EscapeDataString("Windows " + CrashReport.Windows);
    }

    static TextBlock InfoText(Panel destination, string text)
    {
        var t = new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            Foreground = Hue("#3A4452"),
            Margin = new Thickness(0, 0, 0, 10),
        };
        destination.Children.Add(t);
        return t;
    }

    void InfoSection(SettingsSection b, Window window)
    {
        var box = Box(b.Page, "Scan-Editor" + (own.SelfBuilt ? "" : " " + own));
        InfoText(box, Lang.T("Scan, split and file. Works best with Paperless-ngx."));
        if (own.SelfBuilt)
            InfoText(box, Lang.T("Test build from {0}", BuiltOn()));
        else if (own.IsBeta)
            InfoText(box, BetaNote());
        InfoText(
            box,
            Lang.T("Your documents stay on this PC and only go to the Paperless you enter.")
                + " "
                + (
                    updateMode == UpdateMode.Click
                        ? Lang.T("The program only looks for updates when you click it under “Updates”.")
                        : Lang.T("The program looks for updates at every start, see “Updates”.")
                )
        );
        InfoText(box, Lang.T("Free software under the GNU GPL, version 3 or later, without warranty."));
        var links = new WrapPanel { Margin = new Thickness(-10, -4, 0, 0) };
        box.Children.Add(links);
        string github = Lang.T("Opens GitHub in the browser, writing there needs an account");
        AddButton(links, Lang.T("Privacy"), null, () => Show(PrivacyWindow(window)));
        AddButton(links, Lang.T("Report a problem"), github, () => InBrowser(ReportUrl()));
        AddButton(links, Lang.T("Suggest an idea"), github, () => InBrowser(ProjectUrl + "/issues/new?template=idea.yml"));
        AddButton(links, Lang.T("Project page"), ProjectUrl, () => InBrowser(ProjectUrl));
        foreach (Button k in links.Children)
        {
            Flat(k).Padding = new Thickness(10, 4, 10, 4);
            k.Margin = new Thickness(0);
            k.Foreground = Hue("#2F6FDE");
        }
    }

    // Below the settings for updates: check now
    void UpdateSearchRow(Panel box, Window window)
    {
        var buttons = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        box.Children.Add(buttons);
        var message = updateText = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 4, 0, 6),
            Visibility = Visibility.Collapsed,
        };
        box.Children.Add(message);
        Action<string, string> say = (x, color) =>
        {
            message.Text = x;
            message.Foreground = Hue(color);
            message.Visibility = Visibility.Visible;
        };
        string page = "/releases/latest";
        string inBrowser = Lang.T("Opens the page in the browser. Then replace the old Scan-Editor.exe, settings stay");
        UpdateInfo here = null; // can be updated right in the program
        downloadButton = AddButton(
            buttons,
            Lang.T("Download"),
            inBrowser,
            async () =>
            {
                if (here == null)
                {
                    InBrowser(ProjectUrl + page);
                    return;
                }
                window.Close();
                await UpdateNow(here);
            }
        );
        downloadButton.Visibility = Visibility.Collapsed;
        var download = downloadButton;
        string newest = null;
        var news = AddButton(buttons, Lang.T("What’s new?"), NewsTip, () => ShowNews(newest));
        news.Visibility = Visibility.Collapsed;
        searchButton = AddButton(buttons, Lang.T("Check for updates"), null, () => { });
        var find = searchButton;
        buttons.Children.Remove(find); // first search, beside it download
        buttons.Children.Insert(0, find);
        find.Click += async (s, e) =>
        {
            find.IsEnabled = false;
            download.Visibility = news.Visibility = Visibility.Collapsed;
            say(Lang.T("Searching …"), "#5B6472");
            try
            {
                var found = await SearchUpdate();
                var n = AppVersion.Read(found.Nummer);
                here = found.Ladbar && !own.SelfBuilt ? found : null;
                download.ToolTip = here == null ? inBrowser : UpdateTip;
                if (n != null && n.CompareTo(own) > 0)
                {
                    newest = n.ToString();
                    news.Visibility = Visibility.Visible;
                }
                // a beta is not under "latest"
                page =
                    n != null ? "/releases/tag/v" + n
                    : UpdateBetas ? "/releases"
                    : "/releases/latest";
                if (n == null)
                {
                    say(
                        Lang.T(
                            "The latest version cannot be looked up here because the project is not public. It works in the browser if you are signed in to GitHub."
                        ),
                        "#C4651B"
                    );
                    download.Content = Lang.T("View in browser");
                    download.Visibility = Visibility.Visible;
                }
                else if (n.CompareTo(own) > 0 && here != null)
                {
                    say(Lang.T("Version {0} is available.", n), "#1E8E5A");
                    download.Content = Lang.T("Update now");
                    download.Visibility = Visibility.Visible;
                }
                else if (n.CompareTo(own) > 0)
                {
                    say(
                        Lang.T(
                            "Version {0} is available. After downloading, close the program and replace the old file, settings stay.",
                            n
                        ),
                        "#1E8E5A"
                    );
                    download.Content = Lang.T("Download");
                    download.Visibility = Visibility.Visible;
                }
                else
                    say(Lang.T("You have the latest version."), "#1E8E5A");
            }
            catch (Exception x)
            {
                say(x.Message, "#B8323F");
            }
            find.IsEnabled = true;
        };
        if (searchOnOpening)
            window.Loaded += (s, e) => find.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    }
}
