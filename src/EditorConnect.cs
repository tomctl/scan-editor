// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Window "Paperless verbinden": enter address, token and name, check and save in one step
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

// What came out of checking a connection
public class ConnectionCheck
{
    public string AtAddress; // what is wrong and at which field, otherwise null
    public string AtToken;
    public string Title = ""; // what the Paperless calls itself
    public Dictionary<string, SortedDictionary<string, int>> Lists;

    public bool Works
    {
        get { return AtAddress == null && AtToken == null; }
    }
}

public partial class Editor
{
    // Changes nothing and runs in the background. If the user confirms a certificate, it is in a afterwards
    public ConnectionCheck CheckConnection(ConnectionInput a, Func<bool> canceled = null)
    {
        string url = Address(a.Url);
        if (string.IsNullOrEmpty(url))
            return new ConnectionCheck { AtAddress = AddressInvalid };
        var v = Connections.Find(a.Id);
        bool present = v != null && v.Service.HasToken;
        string token = a.Token.Trim();
        bool missing = token == "" && !(present && v.TokenValid(url)); // the remembered one never goes to another address
        var p = new Paperless { Url = url, Certificate = a.Certificate };
        if (present)
            p.FilePath = v.Service.FilePath;
        while (true)
            try
            {
                if (missing)
                {
                    p.Reachable();
                    return new ConnectionCheck
                    {
                        AtToken = present
                            ? Lang.T("New address: Please enter the token as well.")
                            : Lang.T("Please enter the token as well."),
                    };
                }
                p.Merge(token == "" ? null : token);
                return new ConnectionCheck { Title = p.OwnTitle(), Lists = p.Lists };
            }
            catch (UnknownCertificateException z)
            {
                if (!Dispatcher.Invoke(() => (canceled == null || !canceled()) && AskCertificate(z, url, p.Certificate != "")))
                    return new ConnectionCheck
                    {
                        AtAddress = Lang.T("The certificate is not trusted, so there is no connection."),
                    };
                p.Certificate = z.Fingerprint;
                if (Address(a.Url) == url)
                    a.Certificate = z.Fingerprint;
            }
            catch (Exception e)
            {
                return e is InvalidTokenException || e is AccessDeniedException
                    ? new ConnectionCheck { AtToken = e.Message }
                    : new ConnectionCheck { AtAddress = e.GetBaseException().Message };
            }
    }

    // Does another connection already have this name?
    bool NameTaken(ConnectionInput a, string name)
    {
        string display = Connection.DisplayText(name, Address(a.Url) ?? "");
        return Connections.All.Any(x =>
            x.Id != a.Id && string.Equals(x.DisplayName, display, StringComparison.CurrentCultureIgnoreCase)
        );
    }

    // Gray text in the field as long as it is empty
    static TextBlock Hint(string text)
    {
        return new TextBlock
        {
            Text = text,
            Foreground = Hue("#8A93A1"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(9, 0, 9, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
            IsHitTestVisible = false,
        };
    }

    static Grid Stacked(params UIElement[] parts)
    {
        var g = new Grid();
        foreach (var x in parts)
            g.Children.Add(x);
        return g;
    }

    // v = null: a new one. The Tag of the window is true afterwards if it was saved
    public Window ConnectWindow(Connection v)
    {
        if (v == null && NoneYet)
            v = Connections.Active;
        bool first = v == null || v.Service.Url == "" && !v.Service.HasToken;
        var a = v != null ? new ConnectionInput(v) : new ConnectionInput { Id = Connection.NewId() };
        StackPanel content;
        WrapPanel buttons;
        var window = Window(first ? Lang.T("Connect Paperless") : Lang.T("Edit connection"), out content, out buttons);
        window.Owner = FrontWindow(this);
        content.Children.Remove(buttons);
        var box = Box(content, window.Title);
        bool closed = false;
        window.Closed += (s, e) => closed = true;

        var url = new TextBox { Text = a.Url, Padding = new Thickness(5) };
        BoxRow(box, Lang.T("Address"), url);
        var urlText = BoxNotice(box, "", 2);

        var token = new PasswordBox
        {
            Padding = new Thickness(5),
            MinHeight = 30,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        var tokenEmpty = Hint("");
        Action fetchToken = () =>
        {
            string where = Address(url.Text);
            if (!string.IsNullOrEmpty(where))
                InBrowser(where);
        };
        var fetch = WithButton(box, Lang.T("Token"), Stacked(token, tokenEmpty), Lang.T("Get token"), fetchToken);
        fetch.ToolTip = Lang.T("Opens your Paperless in the browser. Click your user at the top right, then “My Profile”");
        var tokenText = BoxNotice(box, "", 2);

        var name = new TextBox
        {
            Text = a.Name,
            Padding = new Thickness(5),
            MaxLength = 60,
        };
        var nameEmpty = Hint("");
        BoxRow(box, Lang.T("Name"), Stacked(name, nameEmpty));
        var nameText = BoxNotice(box, "", 2);
        AutomationProperties.SetName(url, Lang.T("Address"));
        AutomationProperties.SetName(token, Lang.T("Token"));
        AutomationProperties.SetName(name, Lang.T("Name"));

        // explanation or, if something is wrong, the reason in red
        Action<TextBlock, string, string> set = (t, normal, error) =>
        {
            t.Text = error ?? normal;
            t.ToolTip = error;
            t.Foreground = Hue(error != null ? "#B8323F" : "#5B6472");
        };
        Action showUrl = () =>
        {
            string where = Address(url.Text);
            set(
                urlText,
                Lang.T("For example https://paperless.example.com:8081"),
                Connection.Unprotected(where)
                    ? Lang.T("Not encrypted: others could read the token and your documents. Better use https://")
                    : null
            );
            fetch.IsEnabled = !string.IsNullOrEmpty(where);
            nameEmpty.Text = fetch.IsEnabled ? Connection.DisplayText("", where) : "";
        };
        Action showToken = () =>
        {
            bool remembered = v != null && v.Service.HasToken;
            bool valid = remembered && !string.IsNullOrEmpty(Address(url.Text)) && v.TokenValid(Address(url.Text));
            tokenEmpty.Text = valid ? Lang.T("saved") : "";
            tokenEmpty.Visibility = token.Password == "" ? Visibility.Visible : Visibility.Hidden;
            set(
                tokenText,
                valid ? Lang.T("It is stored encrypted. Only fill this in if it has changed.")
                    : remembered ? Lang.T("New address: Please enter the token as well.")
                    : Lang.T("In Paperless at the top right under your user → “My Profile”. It is stored encrypted on this PC."),
                null
            );
        };
        Action showName = () =>
        {
            nameEmpty.Visibility = name.Text == "" ? Visibility.Visible : Visibility.Hidden;
            set(nameText, Lang.T("Empty = the title from Paperless, otherwise the address"), null);
        };
        url.TextChanged += (s, e) =>
        {
            // A certificate is only trusted at the address it was confirmed for
            if (!Connection.Same(Address(url.Text), Address(a.Url)))
                a.Certificate = v != null && Connection.Same(Address(url.Text), v.Service.Url) ? v.Service.Certificate : "";
            a.Url = url.Text;
            showUrl();
            showToken();
            showName();
        };
        token.PasswordChanged += (s, e) => showToken();
        name.TextChanged += (s, e) => showName();

        Button ok = null;
        Button nevertheless = null;
        // What can be said without a network. true = fine
        Func<bool> prerelease = () =>
        {
            a.Token = token.Password.Trim();
            a.Name = name.Text.Trim();
            if (string.IsNullOrEmpty(Address(a.Url)))
            {
                set(urlText, null, AddressInvalid);
                url.Focus();
                return false;
            }
            if (a.Name == "" || !NameTaken(a, a.Name))
                return true;
            set(nameText, null, Lang.T("Another connection already has this name."));
            name.Focus();
            return false;
        };
        Action<ConnectionCheck> saveThem = trial =>
        {
            if (a.Name == "")
            {
                // On the second try the address may be enough
                a.Name = new[] { Shortened(trial.Title, 60), "" }.FirstOrDefault(x => !NameTaken(a, x));
                if (a.Name == null)
                {
                    a.Name = "";
                    set(nameText, null, Lang.T("Another connection already has this name. Please give this one a name."));
                    name.Focus();
                    return;
                }
            }
            if (!NewAddressAllowed(a))
                return;
            string error = SaveConnection(a);
            if (error != null)
            {
                Notice(error);
                return;
            }
            if (trial.Lists != null)
            {
                // Just fetched, not again right away
                var d = Connections.Find(a.Id).Service;
                d.Lists = trial.Lists;
                d.Status.Set(d.Status.Round, ConnectionStatus.State.Connected, null, null);
            }
            window.Tag = true;
            window.Close();
        };
        nevertheless = AddButton(
            buttons,
            Lang.T("Save anyway"),
            Lang.T("Without checking, for example if Paperless is off right now"),
            () =>
            {
                if (prerelease())
                    saveThem(new ConnectionCheck());
            }
        );
        nevertheless.Visibility = Visibility.Hidden; // the space stays free
        ok = AddButton(
            buttons,
            Lang.T("Connect"),
            null,
            async () =>
            {
                if (!prerelease())
                    return;
                var fields = new UIElement[] { url, token, name, fetch, ok, nevertheless };
                foreach (var x in fields)
                    x.IsEnabled = false;
                ok.Content = Lang.T("Checking …");
                ConnectionCheck trial;
                try
                {
                    trial = await Task.Run(() => CheckConnection(a, () => closed));
                }
                finally
                {
                    foreach (var x in fields)
                        x.IsEnabled = true;
                    ok.Content = Lang.T("Connect");
                }
                if (closed)
                    return; // canceled in the meantime
                showUrl();
                showToken();
                if (trial.Works)
                {
                    saveThem(trial);
                    return;
                }
                if (trial.AtAddress != null)
                    set(urlText, null, trial.AtAddress);
                else
                    set(tokenText, null, trial.AtToken);
                (trial.AtAddress != null ? (Control)url : token).Focus();
                nevertheless.Visibility = Visibility.Visible;
            }
        );
        AsMainButton(ok);
        ok.Loaded += (s, e) => FixWidth(ok, Lang.T("Connect"), Lang.T("Checking …"));
        AddButton(buttons, Lang.T("Cancel"), null, window.Close).IsCancel = true;
        buttons.Margin = new Thickness(0);
        ButtonsBelow(window, content, buttons); // on low screens it scrolls
        showUrl();
        showToken();
        showName();
        window.Loaded += (s, e) =>
            (
                string.IsNullOrEmpty(a.Url) ? url
                : tokenEmpty.Text == "" ? (Control)token
                : name
            ).Focus();
        return window;
    }

    // true = something is entered afterwards
    public virtual bool ShowConnect(Connection v)
    {
        var window = ConnectWindow(v);
        window.ShowDialog();
        return true.Equals(window.Tag);
    }
}
