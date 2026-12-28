// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Window of the outbox and the display at the bottom right
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

public partial class Editor
{
    // A row of the list. Properties, because WPF can only display those
    public class OutboxRow
    {
        public string Id { get; set; }
        public string State { get; set; }
        public string Connection { get; set; }
        public string Address { get; set; }
        public string Title { get; set; }
        public string Pages { get; set; }
        public string Message { get; set; }
        public Brush Color { get; set; }

        public bool Matches(OutboxRow z)
        {
            return Id == z.Id && State == z.State && Message == z.Message && Connection == z.Connection && Address == z.Address;
        }
    }

    public string OutboxFolder; // null = beside the settings
    Outbox outbox;
    protected Button outboxButton;
    protected Window outboxWindow;
    Action refreshOutbox;
    readonly DispatcherTimer outboxClock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
    int helpSoFar;
    bool shutDown; // Windows is shutting down: do not install an update now

    public void ShutDown()
    {
        shutDown = true;
    }

    protected string DataFolder
    {
        get { return Path.GetDirectoryName(ConfigFile); }
    }

    public Outbox Outbox
    {
        get
        {
            if (outbox != null)
                return outbox;
            string folder = OutboxFolder ?? Path.Combine(DataFolder, "ausgang");
            outbox = new Outbox(folder, new SendLog(Path.Combine(folder, "protokoll")));
            foreach (var x in outbox.Orphaned(Connections.All.Select(v => v.Id).ToArray()))
                Connections.AddMissing(x.Key, x.Value);
            foreach (var v in Connections.All)
                SwitchTo(v);
            // Notifications come from the background and often in bursts: display at most three times per second
            outbox.Changed += () => InWindow(outboxClock.Start);
            outbox.TokenInvalid += id =>
                InWindow(() =>
                {
                    var v = Connections.Find(id);
                    if (v != null)
                        v.Service.Forget();
                });
            outbox.Created += (id, list, name, number) =>
                InWindow(() =>
                {
                    var v = Connections.Find(id);
                    if (v != null && v.Service.Lists != null)
                        v.Service.Lists[list][name] = number;
                });
            outboxClock.Tick += (s, e) =>
            {
                outboxClock.Stop();
                DisplayOutbox();
            };
            return outbox;
        }
    }

    // On start: keep sending what is still pending
    void StartOutbox()
    {
        try
        {
            Outbox.Start();
        }
        catch (Exception e)
        {
            Report(Lang.T("The outbox cannot be opened: {0}", e.Message), true);
            return;
        }
        int pending = Outbox.All().Count(x => x.Offen);
        if (pending > 0)
            Report(
                Lang.N(
                    "{0} document in the outbox, sending continues.",
                    "{0} documents in the outbox, sending continues.",
                    pending
                )
            );
        DisplayOutbox();
        ShowStep(); // maybe a connection was added
    }

    // ---------- Closing while something is still being sent ----------

    protected bool closeWhenSent;
    int helpBeforeClosing;

    // false = stay open for now
    bool ClosingWhileSending()
    {
        closeWhenSent = false;
        int pending = outbox == null || shutDown ? 0 : outbox.OnTheWay;
        if (pending == 0)
            return true;
        var wait = AskWhileSending(pending);
        if (wait == false)
            return true;
        if (wait == true)
        {
            closeWhenSent = true;
            helpBeforeClosing = outbox.All().Count(x => x.BrauchtHilfe);
            Report(Lang.T("The editor closes as soon as everything is sent. A click or a key cancels that."));
            outboxClock.Start(); // maybe the last one was sent during the question
        }
        return false;
    }

    // true = wait, false = close now, null = do not close
    protected virtual bool? AskWhileSending(int pending)
    {
        bool? answer = null;
        WhileSendingWindow(pending, x => answer = x).ShowDialog();
        return answer;
    }

    protected Window WhileSendingWindow(int pending, Action<bool> answer)
    {
        StackPanel content;
        WrapPanel buttons;
        var window = Window("Scan-Editor", out content, out buttons);
        window.Width = 520;
        Heading(
            content,
            Lang.N("{0} document is still being sent", "{0} documents are still being sent", pending),
            Lang.T("If you close now, the rest is sent the next time you start the editor.")
        );
        Action<bool> done = x =>
        {
            answer(x);
            window.Close();
        };
        AsMainButton(AddButton(buttons, Lang.T("Wait, then close"), null, () => done(true)));
        AddButton(buttons, Lang.T("Close now"), null, () => done(false));
        AddButton(buttons, Lang.T("Cancel"), null, () => { }).IsCancel = true;
        return window;
    }

    void CloseIfSent()
    {
        if (!closeWhenSent || outbox.OnTheWay > 0)
            return;
        closeWhenSent = false;
        if (outbox.Stuck || outbox.All().Count(x => x.BrauchtHilfe) > helpBeforeClosing)
            Report(Lang.T("Not everything could be sent, so the editor stays open."), true);
        else
            Close();
    }

    // Whoever goes on working does not want it to close
    void KeepOpen()
    {
        if (!closeWhenSent)
            return;
        closeWhenSent = false;
        Report(Lang.T("The editor stays open."));
    }

    void DisplayOutbox()
    {
        var all = outbox.All();
        int pending = all.Count(x => x.Offen);
        int help = all.Count(x => x.BrauchtHilfe);
        bool stands = outbox.Stuck;
        outboxButton.Visibility = all.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        outboxButton.Content =
            (
                pending + help == 0 ? Lang.T("Outbox: all sent")
                : help == 0 ? Lang.T("Outbox: {0} open", pending)
                : pending == 0 ? Lang.T("Outbox: {0} to check", help)
                : Lang.T("Outbox: {0} open, {1} to check", pending, help)
            ) + (stands ? ", " + Lang.T("interrupted") : "");
        outboxButton.Foreground = Hue(help > 0 || stands ? "#C4651B" : "#2F6FDE");
        if (help > helpSoFar)
            Report(
                Lang.N(
                    "One document in the outbox needs your decision.",
                    "{0} documents in the outbox need your decision.",
                    help
                ),
                true
            );
        helpSoFar = help;
        if (refreshOutbox != null)
            refreshOutbox();
        CloseIfSent();
    }

    OutboxRow Line(OutboxItem s)
    {
        string workspace =
            s.Stand == OutboxItem.Waiting ? Lang.T("waiting")
            : s.Stand == OutboxItem.Loading ? Lang.T("uploading")
            : s.Haengt ? Lang.T("no answer")
            : s.Stand == OutboxItem.Reading ? Lang.T("Paperless is reading it")
            : s.Stand == OutboxItem.Finished ? Lang.T("✓ arrived")
            : s.Stand == OutboxItem.NeedsDecision ? Lang.T("already there?")
            : Lang.T("not sent");
        return new OutboxRow
        {
            Id = s.Id,
            State = workspace,
            Connection = ConnectionName(s),
            Address = ConnectionAddress(s),
            Title = s.Titel,
            Pages = s.Seiten.ToString(),
            Message =
                (s.Stand == OutboxItem.Finished && !string.IsNullOrEmpty(s.Nummer) ? Lang.T("No. {0}.", s.Nummer) + " " : "")
                + (s.Haengt ? Lang.T("Paperless has not reported back for several minutes") : s.Meldung),
            Color = Hue(
                s.BrauchtHilfe || s.Haengt ? "#C4651B"
                : s.Stand == OutboxItem.Finished ? "#1E8E5A"
                : "#1B2430"
            ),
        };
    }

    string ConnectionName(OutboxItem s)
    {
        var v = Connections.Find(s.Kennung);
        return v != null ? v.DisplayName : s.Verbindungsname;
    }

    // On hover: the full name and the address
    string ConnectionAddress(OutboxItem s)
    {
        var v = Connections.Find(s.Kennung);
        return ConnectionName(s) + (v != null && v.Service.Url != "" ? "\n" + v.Service.Url : "");
    }

    // A window of its own beside the editor, which stays usable
    public void ShowOutbox()
    {
        if (outboxWindow != null)
        {
            outboxWindow.Activate();
            return;
        }
        var window = outboxWindow = Adjust(
            new Window
            {
                Title = Lang.T("Outbox"),
                Owner = this,
                Width = 900,
                Height = 560,
                MinWidth = 560,
                MinHeight = 300,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = Brushes.White,
                FontFamily = FontFamily,
                FontSize = 14,
            }
        );
        var content = new DockPanel { Margin = new Thickness(18, 14, 18, 8) };
        window.Content = content;
        var title = new TextBlock { FontSize = 20, FontWeight = FontWeights.SemiBold };
        var text = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 10) };
        foreach (var x in new[] { title, text })
        {
            DockPanel.SetDock(x, Dock.Top);
            content.Children.Add(x);
        }
        var buttons = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        content.Children.Add(buttons);
        var lines = new ObservableCollection<OutboxRow>();
        var columns = new GridView();
        Action<string, string, double, string> column = (name, field, width, tip) =>
        {
            var cell = new FrameworkElementFactory(typeof(TextBlock));
            cell.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(field));
            cell.SetBinding(FrameworkElement.ToolTipProperty, new System.Windows.Data.Binding(tip ?? field));
            cell.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Color"));
            cell.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            columns.Columns.Add(
                new GridViewColumn
                {
                    Header = name,
                    Width = width,
                    CellTemplate = new DataTemplate { VisualTree = cell },
                }
            );
        };
        column(Lang.T("State"), "State", 150, null);
        column(Lang.T("Connection"), "Connection", 130, "Address");
        var onlySeveral = columns.Columns[1];
        column(Lang.T("Title"), "Title", 330 - onlySeveral.Width, null);
        var titleColumn = columns.Columns[2];
        column(Lang.T("Pages"), "Pages", 60, null);
        column(Lang.T("Message"), "Message", 300, null);
        var table = new ListView { ItemsSource = lines, View = columns };
        content.Children.Add(table);

        // Selected ones with this state; without a selection all
        Func<Func<OutboxItem, bool>, OutboxItem[]> meant = which =>
        {
            var ids = new HashSet<string>(table.SelectedItems.Cast<OutboxRow>().Select(x => x.Id));
            return outbox.All().Where(x => which(x) && (ids.Count == 0 || ids.Contains(x.Id))).ToArray();
        };
        Func<OutboxItem, bool> question = x => x.Stand == OutboxItem.NeedsDecision;
        Func<OutboxItem, bool> error = x => x.Stand == OutboxItem.Error || x.Haengt;
        Func<OutboxItem, bool> removable = x => x.BrauchtHilfe || x.Stand == OutboxItem.Waiting;
        var nevertheless = AddButton(
            buttons,
            "",
            Lang.T("Will then be in Paperless twice"),
            () => Outbox.Retry(meant(question).Select(x => x.Id).ToArray())
        );
        var again = AddButton(buttons, "", null, () => Outbox.Retry(meant(error).Select(x => x.Id).ToArray()));
        var saveThem = AddButton(
            buttons,
            Lang.T("Save as PDF"),
            Lang.T("Put the selected ones into the save folder, they stay in the outbox"),
            () => SaveFromOutbox(meant(removable))
        );
        var toRemove = AddButton(
            buttons,
            Lang.T("Remove"),
            Lang.T("Do not send the selected ones"),
            () => RemoveFromOutbox(meant(removable))
        );
        var stop = AddButton(buttons, "", null, async () => await PauseOrResume());
        var hide = AddButton(buttons, Lang.T("Hide sent ones"), null, outbox.HideFinished);
        AddButton(buttons, Lang.T("Open log"), Lang.T("Every step with its time, as a table for Excel"), OpenLog);

        Action showButtons = () =>
        {
            bool here = outbox.Responsible;
            bool selection = table.SelectedItems.Count > 0;
            int ask = meant(question).Length;
            int failed = meant(error).Length;
            bool pending = outbox.All().Any(x => x.Offen);
            bool stands = outbox.Paused || outbox.Stuck;
            nevertheless.Content = Lang.T("Send anyway ({0})", ask);
            nevertheless.Visibility = ask > 0 ? Visibility.Visible : Visibility.Collapsed;
            again.Content = Lang.T("Try again ({0})", failed);
            again.Visibility = failed > 0 ? Visibility.Visible : Visibility.Collapsed;
            saveThem.IsEnabled = toRemove.IsEnabled = selection && meant(removable).Length > 0;
            stop.Content = stands ? Lang.T("Continue sending now") : Lang.T("Stop");
            stop.IsEnabled = pending || outbox.Paused;
            hide.IsEnabled = outbox.All().Any(x => x.Stand == OutboxItem.Finished);
            stop.IsEnabled &= here;
            nevertheless.IsEnabled = again.IsEnabled = here;
            toRemove.IsEnabled &= here;
        };
        refreshOutbox = () =>
        {
            var all = outbox.All();
            if (Connections.Several && !columns.Columns.Contains(onlySeveral))
            {
                columns.Columns.Insert(1, onlySeveral);
                titleColumn.Width -= onlySeveral.Width; // the space stays the same
            }
            else if (!Connections.Several && columns.Columns.Remove(onlySeveral))
                titleColumn.Width += onlySeveral.Width;
            int done = all.Count(x => x.Stand == OutboxItem.Finished);
            title.Text = Lang.T("{0} of {1} sent", done, all.Length);
            string reason = !outbox.Responsible
                ? Lang.T("Another window of the program is sending right now. Control the sending there.")
                : outbox.Problem;
            text.Text =
                reason != null ? reason + (outbox.Paused || !outbox.Responsible ? "" : " " + Lang.T("It keeps trying by itself."))
                : outbox.Paused ? Lang.T("Stopped.")
                : all.Any(x => x.Haengt)
                    ? Lang.T(
                        "Paperless has not finished anything for several minutes. If it was restarted, click “Try again”. If it is still working on a long document, just wait."
                    )
                : all.Any(x => x.Offen)
                    ? Lang.T("You can go on scanning meanwhile. If you close the program, it continues at the next start.")
                : all.Any(x => x.BrauchtHilfe) ? Lang.T("Please decide about the orange documents.")
                : Lang.T("Everything has arrived in Paperless.");
            text.Foreground = Hue(reason != null || outbox.Paused || all.Any(x => x.Haengt) ? "#C4651B" : "#5B6472");
            // what needs a decision goes to the top, otherwise in the order of sending
            AlignRows(lines, table, all.OrderBy(x => x.BrauchtHilfe || x.Haengt ? 0 : 1).Select(Line).ToArray());
            showButtons();
        };
        table.SelectionChanged += (s, e) => showButtons();
        window.Closed += (s, e) =>
        {
            outboxWindow = null;
            refreshOutbox = null;
        };
        refreshOutbox();
        window.Show();
    }

    // Only change what differs: selection and scroll position stay, even with very many documents
    static void AlignRows(ObservableCollection<OutboxRow> lines, ListView table, OutboxRow[] expected)
    {
        var selected = new HashSet<string>(table.SelectedItems.Cast<OutboxRow>().Select(x => x.Id));
        for (int i = 0; i < expected.Length; i++)
            if (i >= lines.Count)
                lines.Add(expected[i]);
            else if (!lines[i].Matches(expected[i]))
                lines[i] = expected[i];
        while (lines.Count > expected.Length)
            lines.RemoveAt(lines.Count - 1);
        if (selected.Count == 0)
            return;
        foreach (var x in lines)
            if (selected.Contains(x.Id) != table.SelectedItems.Contains(x))
                if (selected.Contains(x.Id))
                    table.SelectedItems.Add(x);
                else
                    table.SelectedItems.Remove(x);
    }

    void SaveFromOutbox(OutboxItem[] which)
    {
        try
        {
            while (!Directory.Exists(TargetFolder))
                if (!ReplaceFolder())
                    return;
            foreach (var s in which)
                Pdf.PutDown(Outbox.PdfOf(s.Id), TargetFolder, Path.GetFileNameWithoutExtension(s.Datei));
            Report(Lang.N("{0} document saved in {1}", "{0} documents saved in {1}", which.Length, TargetFolder));
        }
        catch (Exception e)
        {
            Notice(Lang.T("Saving did not work\n\n{0}", e.Message));
        }
    }

    public void RemoveFromOutbox(OutboxItem[] which)
    {
        if (
            which.Length == 0
            || !Ask(
                Lang.N(
                    "Remove from the outbox?\n\n{0} document will not be sent and will be deleted here. If you want to keep the pages, save them as PDF first.",
                    "Remove from the outbox?\n\n{0} documents will not be sent and will be deleted here. If you want to keep the pages, save them as PDF first.",
                    which.Length
                ),
                Lang.T("Remove")
            )
        )
            return;
        workspace.NotSent(Outbox.Remove(which.Select(x => x.Id).ToArray()));
        Draw();
    }

    async Task PauseOrResume()
    {
        if (!Outbox.Paused && Outbox.Problem == null)
        {
            Outbox.Pause();
            return;
        }
        // If address, token or connection is missing somewhere, ask for it now. The others continue anyway
        var pending = new HashSet<string>(Outbox.All().Where(x => x.Offen).Select(x => x.Kennung));
        var without = Connections
            .All.Where(x => x.Service.Lists == null && (pending.Contains(x.Id) || !Connections.Several))
            .ToArray();
        int missing = 0;
        foreach (var v in without)
            if (!busy && !await SignIn(v))
                missing++;
        if (missing == 0 || pending.Count > missing)
            Outbox.Resume();
    }

    // One file per month: the latest there is. null = nothing sent yet
    protected string LatestLog()
    {
        string folder = Path.GetDirectoryName(Outbox.LogFile);
        return Directory.Exists(folder)
            ? Directory.GetFiles(folder, "protokoll-*.csv").OrderBy(x => x, StringComparer.Ordinal).LastOrDefault()
            : null;
    }

    protected virtual void OpenFile(string file)
    {
        Process.Start(file);
    }

    void OpenLog()
    {
        string file = LatestLog();
        if (file != null)
            OpenFile(file);
        else
            Notice(Lang.T("There is no log yet\n\nIt starts with the first document you send to Paperless."));
    }

    // Settings → Paperless: the outbox is only visible if there is something in it
    void LogBox(SettingsSection b)
    {
        var box = Box(b.Page, Lang.T("Log"));
        BoxNotice(box, Lang.T("What was sent when, one table for Excel per month. It stays on this PC.")).Margin = new Thickness(
            0,
            0,
            0,
            8
        );
        var line = new WrapPanel();
        box.Children.Add(line);
        AddButton(line, Lang.T("Open log"), Lang.T("The latest one, every step with its time"), OpenLog);
        var all = AddButton(
            line,
            Lang.T("All months"),
            Lang.T("Opens the folder with the logs"),
            () => OpenFile(Path.GetDirectoryName(LatestLog()))
        );
        all.IsEnabled = LatestLog() != null;
    }
}
