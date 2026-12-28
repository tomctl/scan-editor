// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// View the error report, report it yourself or discard it. CrashReport.cs decides what it contains
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public partial class Editor
{
    protected Button reportButton; // at the bottom, only if there is one
    protected bool reports = true;

    string OwnVersion
    {
        get { return own.SelfBuilt ? "0.0.0 (" + BuiltOn() + ")" : own.ToString(); }
    }

    // Also comes from the background, so only read simple fields
    string Operation()
    {
        return IsScanning
            ? loading != null
                ? "loading a PDF"
                : "scanning"
            : busy
                ? "saving or sending"
                : outbox != null && outbox.Sending
                    ? "sending in the background"
                    : "nothing special";
    }

    // Program.cs: an error nobody expected. true = a report is ready
    public bool RememberError(Exception e)
    {
        string operation;
        try
        {
            operation = Operation();
        }
        catch (Exception)
        {
            operation = "unknown";
        }
        return CrashReport.Remember(ConfigFile, e, operation, OwnVersion);
    }

    // The program keeps running
    public void ShowError(Exception e)
    {
        bool report = RememberError(e);
        string text = Lang.T("That did not work") + "\n\n" + e.Message;
        if (!report)
        {
            Notice(text);
            return;
        }
        ShowReportButton();
        if (Ask(text, Lang.T("View report"), Lang.T("Close")))
            Show(ReportWindow());
    }

    void ShowReportButton()
    {
        reportButton.Visibility = CrashReport.Read(ConfigFile) != null ? Visibility.Visible : Visibility.Collapsed;
    }

    void RemoveReport()
    {
        CrashReport.Delete(ConfigFile);
        ShowReportButton();
    }

    void ReportBox(SettingsSection b, SettingsInput fresh)
    {
        var box = Box(b.Page, Lang.T("Error reports"));
        BoxCheck(box, Lang.T("Prepare a report after an unexpected error"), fresh.Reports, on => fresh.Reports = on);
        BoxNotice(
            box,
            Lang.T("It stays on this PC until you view it and report or discard it yourself. Nothing is sent on its own.")
        );
    }

    public Window ReportWindow()
    {
        StackPanel content;
        WrapPanel buttons;
        var window = Window(Lang.T("Error report"), out content, out buttons);
        window.Width = 680;
        string report = CrashReport.Read(ConfigFile) ?? "";
        content.Children.Insert(
            0,
            new TextBox
            {
                Text = report,
                IsReadOnly = true,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Padding = new Thickness(8),
                Margin = new Thickness(0, 12, 0, 0),
                MaxHeight = Math.Max(160, SystemParameters.WorkArea.Height - 330),
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            }
        );
        Heading(
            content,
            Lang.T("An error occurred in the program"),
            Lang.T(
                "This is the whole report: versions, kind of error and places in the program. It never contains names, documents, folders or addresses.\n\n“Report on GitHub” opens a filled-in form in the browser. Nothing is sent until you submit it there, which needs an account. Everyone can read it there."
            )
        );
        AsMainButton(
            AddButton(
                buttons,
                Lang.T("Report on GitHub"),
                null,
                () =>
                {
                    InBrowser(ReportUrl() + "&report=" + Uri.EscapeDataString(report));
                    RemoveReport();
                    window.Close();
                }
            )
        );
        AddButton(
            buttons,
            Lang.T("Discard report"),
            null,
            () =>
            {
                RemoveReport();
                window.Close();
            }
        );
        AddButton(buttons, Lang.T("Later"), null, window.Close).IsCancel = true;
        return window;
    }
}
