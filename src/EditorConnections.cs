// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// The Paperless connections in the window: status, switching, loading lists, confirming certificates, overview in the settings
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;

public partial class Editor
{
    public readonly Connections Connections = new Connections();
    protected Button connectionButton; // top right below the settings: name and status
    Run connectionState; // the status in it
    Action overview; // shows the rows in the settings again as long as they are open
    readonly HashSet<Connection> isBeingChecked = new HashSet<Connection>();

    // The Paperless documents are being sent to
    public Paperless Service
    {
        get { return Connections.Active.Service; }
    }

    // The name, otherwise "Paperless", or with several the address of the active one
    string DestinationName()
    {
        return Connections.Several || Connections.Active.Name != "" ? Shortened(Connections.Active.DisplayName, 24) : "Paperless";
    }

    static string Shortened(string t, int length)
    {
        return t.Length > length ? t.Substring(0, length - 1).TrimEnd() + "…" : t;
    }

    // ---------- Main window ----------

    Button BuildConnectionButton()
    {
        connectionButton = FooterButton("", null, ConnectionClicked);
        connectionButton.Content = new TextBlock { FontSize = 12 };
        connectionButton.Padding = new Thickness(6, 0, 6, 1);
        connectionButton.Margin = new Thickness(0, 0, 4, 0);
        connectionButton.Height = 19; // the space remains even when hidden
        connectionButton.HorizontalAlignment = HorizontalAlignment.Right;
        return connectionButton;
    }

    // Short for display, color, and for the tooltip the reason or null
    Tuple<string, string, string> ConditionOf(Connection v)
    {
        const string red = "#B8323F";
        var status = v.Service.Status;
        if (status.Current == ConnectionStatus.State.Disturbed)
            return Tuple.Create(status.Shorten, red, status.Reason);
        if (!v.Service.Ready)
            return v.Service.Url == ""
                ? Tuple.Create(Lang.T("address missing"), red, Lang.T("Please enter it in the settings."))
                : Tuple.Create(Lang.T("token missing"), red, Lang.T("Please enter it in the settings."));
        return status.Current == ConnectionStatus.State.Connected || v.Service.Lists != null
            ? Tuple.Create(Lang.T("connected"), "#1E8E5A", (string)null)
            : Tuple.Create(Lang.T("connecting …"), "#8A93A1", (string)null);
    }

    void ShowConnection()
    {
        foreach (var x in Connections.All)
            if (x.Service.Status.Changed == null)
                x.Service.Status.Changed = () => InWindow(ShowConnection);
        var v = Connections.Active;
        connectionButton.Visibility = Connections.Several || v.Service.Url != "" ? Visibility.Visible : Visibility.Hidden;
        var condition = ConditionOf(v);
        var text = (TextBlock)connectionButton.Content;
        text.Inlines.Clear();
        text.Inlines.Add(new Run("●  ") { Foreground = Hue(condition.Item2) });
        text.Inlines.Add(new Run(Shortened(v.DisplayName, 28)) { Foreground = Hue("#1B2430") });
        connectionState = new Run("  " + condition.Item1)
        {
            Foreground = Hue(condition.Item3 != null ? condition.Item2 : "#5B6472"),
        };
        text.Inlines.Add(connectionState);
        if (Connections.Several)
            text.Inlines.Add(new Run("  ▾") { Foreground = Hue("#5B6472") });
        connectionButton.ToolTip =
            (condition.Item3 != null ? condition.Item3 + "\n\n" : "")
            + (v.DisplayName.Length > 28 ? v.DisplayName + "\n" : "")
            + (v.Service.Url != "" ? v.Service.Url + "\n" : "")
            + (
                Connections.Several ? Lang.T("Click to switch, or Ctrl+1 to Ctrl+9")
                : condition.Item3 != null ? Lang.T("Click to open the settings")
                : Lang.T("Click to open Paperless in the browser")
            );
        if (overview != null)
            overview();
    }

    // If something does not work, the click leads to where it can be fixed. With several, only on "Token fehlt" itself,
    // otherwise there would be no quick way to another one just then
    async void ConnectionClicked()
    {
        bool disturbed = ConditionOf(Connections.Active).Item3 != null;
        if (disturbed && (!Connections.Several || connectionState.IsMouseOver))
            await Settings(SectionPaperless);
        else if (Connections.Several)
            ConnectionMenu().IsOpen = true;
        else
            OpenPaperless();
    }

    protected ContextMenu ConnectionMenu()
    {
        var menu = Menu(connectionButton);
        foreach (var x in Connections.All)
        {
            var v = x;
            // "_" would otherwise mark an access key
            var menuItem = MenuEntry(menu, Shortened(v.DisplayName, 60).Replace("_", "__"), async () => await SetConnection(v));
            menuItem.IsCheckable = true;
            menuItem.IsChecked = v == Connections.Active;
            menuItem.ToolTip = v.Service.Url;
        }
        menu.Items.Add(new Separator());
        MenuEntry(menu, Lang.T("Open in browser"), OpenPaperless).IsEnabled = Service.Url != "";
        MenuEntry(menu, Lang.T("Edit connections …"), async () => await Settings(SectionPaperless));
        return menu;
    }

    void OpenPaperless()
    {
        // only addresses: otherwise a changed settings file could start a program
        string url = Address(Service.Url);
        if (!string.IsNullOrEmpty(url))
            InBrowser(url);
    }

    // What is in the documents stays. What is already in the outbox still goes to its own destination
    public async Task SetConnection(Connection v)
    {
        if (v == Connections.Active || busy)
            return;
        Connections.Active = v;
        try
        {
            WriteConfig(Current());
        }
        catch (Exception) { } // again when closing
        Draw();
        if (!v.Service.Ready)
        {
            Report(Lang.T("The address or token for “{0}” is still missing.", v.DisplayName), true);
            return;
        }
        Report(Lang.T("Connecting to “{0}” …", v.DisplayName));
        string error = await FetchLists(v);
        if (v != Connections.Active)
            return;
        Draw();
        if (error == null)
            Report(Lang.T("Now sending to “{0}”.", v.DisplayName));
        else
            Report(Lang.T("“{0}”: {1}", v.DisplayName, error), true);
    }

    // null = loaded, otherwise why not. The previous lists then stay
    protected async Task<string> FetchLists(Connection v)
    {
        try
        {
            await Task.Run(() => v.Service.Merge(null));
            return null;
        }
        catch (Exception e)
        {
            return e.GetBaseException().Message;
        }
    }

    // On start: the active one first, then the others, so nothing jumps when switching.
    // If it does not work now, the connection is made when switching or sending
    protected async Task LoadConnections()
    {
        var active = Connections.Active;
        if (active.Service.Lists == null && active.Service.Ready && await FetchLists(active) == null)
            Draw();
        foreach (var v in Connections.All.Where(x => x != active && x.Service.Lists == null && x.Service.Ready))
            await FetchLists(v);
    }

    // Window and outbox know the same connections
    void SyncOutbox()
    {
        if (outbox == null)
            return;
        foreach (var id in outbox.Connections.Where(x => Connections.Find(x) == null))
            workspace.NotSent(outbox.RemoveIt(id));
        foreach (var v in Connections.All.Where(x => !outbox.Connections.Contains(x.Id)))
            SwitchTo(v);
    }

    void SwitchTo(Connection v)
    {
        outbox.Add(v.Id, () => v.Service, () => v.DisplayName);
    }

    // ---------- Certificate ----------

    public bool AskCertificate(UnknownCertificateException z, string url, bool changed)
    {
        string text = changed
            ? Lang.T(
                "The certificate has changed\n\n{0} shows a different certificate from the one you trusted. If you did not renew it yourself, cancel here.\n\nIssued to: {1}\nValid until: {2}\nFingerprint (SHA-256):\n{3}",
                url,
                z.For,
                z.Until.ToString(Lang.DateFormat),
                Readable(z.Fingerprint)
            )
            : Lang.T(
                "Trust this server?\n\nWindows does not know the certificate of {0}. That is normal for a self-signed one. If it is your server, compare the fingerprint. Only this exact certificate will be trusted.\n\nIssued to: {1}\nValid until: {2}\nFingerprint (SHA-256):\n{3}",
                url,
                z.For,
                z.Until.ToString(Lang.DateFormat),
                Readable(z.Fingerprint)
            );
        return Ask(text, Lang.T("Trust this certificate"));
    }

    static string Readable(string fingerprint)
    {
        var pairs = Enumerable.Range(0, fingerprint.Length / 2).Select(i => fingerprint.Substring(2 * i, 2).ToUpper()).ToArray();
        return string.Join(":", pairs.Take(16)) + "\n" + string.Join(":", pairs.Skip(16));
    }

    void RememberCertificate(Connection v, string fingerprint)
    {
        var a = Current();
        a.Connections.Single(x => x.Id == v.Id).Certificate = fingerprint;
        Connections.Apply(a.Connections, ConnectionsPath, () => { });
    }

    // ---------- Settings ----------

    // A row of the overview
    class ConnectionRow
    {
        public Connection Connection;
        public RadioButton Choice;
        public Run MenuEntry;
        public TextBlock Name;
        public TextBlock Address;
        public TextBlock Condition;
        public TextBlock Used;
    }

    // Nothing set up yet: then there is only this one, completely empty
    bool NoneYet
    {
        get
        {
            var v = Connections.Active;
            return !Connections.Several
                && (v.Name + v.Service.Url).Trim() == ""
                && !v.Service.HasToken
                && (outbox == null || outbox.WaitingCount(v.Id) == 0);
        }
    }

    // for the tests: do not ask made-up addresses
    protected virtual bool AskPaperlessByItself
    {
        get { return true; }
    }

    // Look once, in the background. The result is then shown at the top right and in the overview
    async void LookUpConnection(Connection v)
    {
        if (!AskPaperlessByItself || !v.Service.Ready || !isBeingChecked.Add(v))
            return;
        ShowConnection();
        bool withoutLists = v.Service.Lists == null;
        await FetchLists(v);
        isBeingChecked.Remove(v);
        if (withoutLists && v.Service.Lists != null && v == Connections.Active)
            Draw();
        else
            ShowConnection();
    }

    // One row per connection. Everything here applies at once. changed: other connections, or another one is used
    void PaperlessSection(SettingsSection b, Window window, Action changed)
    {
        var box = Box(b.Page, b.Name);
        var notice = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Foreground = Hue("#5B6472"),
            Margin = new Thickness(0, 0, 0, 10),
        };
        box.Children.Add(notice);
        var space = new StackPanel();
        box.Children.Add(space);
        var lines = new List<ConnectionRow>();
        string workspace = null;
        Button merging = null;
        Action<Connection> edit = v =>
        {
            var f = ConnectWindow(v);
            f.Closed += (s, e) =>
            {
                if (true.Equals(f.Tag))
                    Draw();
                foreach (var x in Connections.All.Where(x => x.Service.Lists == null))
                    LookUpConnection(x);
            };
            Show(f);
        };
        Action build = () =>
        {
            lines.Clear();
            space.Children.Clear();
            if (NoneYet)
                return;
            foreach (var v in Connections.All)
                lines.Add(
                    BuildRow(
                        space,
                        v,
                        () => edit(v),
                        () =>
                        {
                            if (DeleteConnection(v))
                                merging.Focus();
                        }
                    )
                );
        };
        Action show = () =>
        {
            if (NoneYet ? lines.Count > 0 || workspace == null : !lines.Select(x => x.Connection).SequenceEqual(Connections.All))
                build();
            notice.Text = NoneYet
                ? Lang.T("Connect your Paperless and finished documents go straight there. Without it you can save them as PDF.")
                : Lang.T("Click a row to choose where documents are sent. Changes here apply at once.");
            string disturbed = null;
            foreach (var z in lines)
            {
                string reason = ShowRow(z);
                disturbed = disturbed ?? (reason == null ? null : z.Connection.DisplayName + ": " + reason);
            }
            b.Problem(disturbed);
            string fresh = string.Join(
                "|",
                new[] { Connections.Active.Id }.Concat(
                    Connections.All.Select(x => x.Id + x.Name + x.Service.Url + (x.Service.Lists != null))
                )
            );
            bool different = workspace != null && fresh != workspace;
            workspace = fresh;
            if (different)
                changed();
        };
        merging = AddButton(box, Lang.T("Connect Paperless"), null, () => edit(null));
        WithIcon(merging, "\uE710").HorizontalAlignment = HorizontalAlignment.Left;
        merging.Margin = new Thickness(0, 4, 0, 6);
        LogBox(b);
        show();
        overview = show;
        window.Closed += (s, e) =>
        {
            if (overview == show)
                overview = null;
        };
        foreach (var v in Connections.All)
            LookUpConnection(v);
    }

    ConnectionRow BuildRow(Panel destination, Connection v, Action edit, Action toDelete)
    {
        var z = new ConnectionRow { Connection = v, MenuEntry = new Run("●") };
        Func<TextBlock> text = () =>
            new TextBlock
            {
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
            };
        z.Name = text();
        z.Address = text();
        z.Address.FontSize = 12;
        z.Address.Foreground = Hue("#5B6472");
        z.Condition = text();
        z.Used = text();
        z.Used.Text = Lang.T("in use");
        z.Used.Foreground = Hue("#2F6FDE");
        z.Used.FontWeight = FontWeights.SemiBold;
        var both = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        both.Children.Add(z.Name);
        both.Children.Add(z.Address);
        var grid = new Grid();
        var parts = new FrameworkElement[]
        {
            new TextBlock(z.MenuEntry) { VerticalAlignment = VerticalAlignment.Center },
            both,
            z.Condition,
            z.Used,
        };
        var widths = new[]
        {
            new GridLength(20),
            new GridLength(1, GridUnitType.Star),
            new GridLength(160), // enough for the longest status, otherwise the rest shifts
            new GridLength(100),
        };
        for (int i = 0; i < parts.Length; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = widths[i] });
            Grid.SetColumn(parts[i], i);
            grid.Children.Add(parts[i]);
        }
        z.Choice = new RadioButton { Content = grid, Style = (Style)Application.Current.FindResource("zeile") };
        z.Choice.Click += async (s, e) =>
        {
            await SetConnection(v);
            ShowConnection();
        };
        var line = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var gone = AddButton(line, "✕", Lang.T("Delete connection"), toDelete);
        var change = AddButton(line, Lang.T("Edit"), null, edit);
        foreach (var k in new[] { gone, change })
        {
            Flat(k).Padding = new Thickness(10, 6, 10, 6);
            k.Margin = new Thickness(4, 0, 0, 0);
            DockPanel.SetDock(k, Dock.Right);
        }
        line.Children.Add(z.Choice);
        destination.Children.Add(line);
        return z;
    }

    // Returns the status if something does not work, otherwise null
    string ShowRow(ConnectionRow z)
    {
        var v = z.Connection;
        var condition = ConditionOf(v);
        if (isBeingChecked.Contains(v) && v.Service.Status.Current != ConnectionStatus.State.Connected)
            condition = Tuple.Create(Lang.T("checking …"), "#8A93A1", (string)null);
        bool disturbed = condition.Item3 != null;
        bool used = v == Connections.Active;
        z.MenuEntry.Foreground = Hue(condition.Item2);
        z.Name.Text = v.DisplayName;
        z.Name.FontWeight = used ? FontWeights.SemiBold : FontWeights.Normal;
        z.Address.Text = v.Service.Url;
        z.Condition.Text = condition.Item1;
        z.Condition.Foreground = Hue(disturbed ? condition.Item2 : "#5B6472");
        z.Used.Visibility = used ? Visibility.Visible : Visibility.Hidden;
        z.Choice.IsChecked = used;
        z.Choice.ToolTip =
            v.DisplayName
            + "\n"
            + v.Service.Url
            + (disturbed ? "\n\n" + condition.Item3 : "")
            + (used ? "" : "\n\n" + Lang.T("Click: send here from now on"));
        AutomationProperties.SetName(z.Choice, v.DisplayName + ", " + condition.Item1);
        return disturbed ? condition.Item1 : null;
    }

    // null = saved, otherwise what is wrong. Applies at once, even if the settings are canceled afterwards
    public string SaveConnection(ConnectionInput a)
    {
        var everything = Current();
        // Whoever connects their first Paperless also wants to send there
        if (NoneYet && a.Token != "")
            everything.SavingIsMain = false;
        int i = everything.Connections.FindIndex(x => x.Id == a.Id);
        if (i < 0)
            everything.Connections.Add(a);
        else
            everything.Connections[i] = a;
        return Apply(everything);
    }

    // Before saving: something is still waiting for the old address. false = back to the window
    public bool NewAddressAllowed(ConnectionInput a)
    {
        var v = Connections.Find(a.Id);
        string url = Address(a.Url);
        int waits = v == null ? 0 : Outbox.WaitingCount(v.Id);
        return waits == 0
            || Connection.Same(url, v.Service.Url)
            || Ask(
                Lang.T(
                    "Is this the same Paperless?\n\nThere are still documents in the outbox for this connection ({0}). They will go to {1}. For a different Paperless, cancel here and use “Connect Paperless”.",
                    waits,
                    url
                ),
                Lang.T("Yes, only the address is new")
            );
    }

    // The token cannot be brought back, so always ask
    public bool AskDeleteConnection(Connection v)
    {
        int waits = Outbox.WaitingCount(v.Id);
        if (waits > 0 && !Outbox.ResponsibleFor(v.Id))
        {
            Notice(
                Lang.T(
                    "Something is still waiting in the outbox\n\nAnother editor window is sending it right now. Close the other window or wait until everything is sent."
                )
            );
            return false;
        }
        string name = Shortened(v.DisplayName, 60);
        return Ask(
            waits == 0
                ? Lang.T("Delete “{0}”?\n\nThe address and token are deleted from this PC. Nothing changes in Paperless.", name)
                : Lang.T(
                    "Delete “{0}”?\n\nDocuments still waiting for it in the outbox: {1}. They are deleted and not sent. To keep the pages, save them as PDF in the outbox first.",
                    name,
                    waits
                ),
            Lang.T("Delete connection")
        );
    }

    public bool DeleteConnection(Connection v)
    {
        if (!AskDeleteConnection(v))
            return false;
        var everything = Current();
        everything.Connections.RemoveAll(x => x.Id == v.Id);
        string error = Apply(everything);
        if (error != null)
            Notice(error);
        Draw();
        return error == null;
    }
}
