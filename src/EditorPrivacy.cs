// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Privacy in the program, readable even without internet. The same content is in docs/privacy.de.md and docs/privacy.md.
// New connection to the outside or newly stored data: change all three
using System;
using System.Windows;
using System.Windows.Controls;

public partial class Editor
{
    // heading, text
    string[,] PrivacyText()
    {
        return new[,]
        {
            {
                Lang.T("In short"),
                Lang.T(
                    "Your documents stay on this PC and only go to the Paperless you enter. There are no ads, no statistics and no server run by the publisher."
                ),
            },
            {
                Lang.T("What the program connects to"),
                Lang.T(
                    "• Scanner: in your own network, to find it and to scan. When it starts and in the settings, it asks the scanners Windows knows whether they are there and what they can do. In the settings, and if none of them answers, it also asks around in this network for others.\n• Paperless: only the addresses you enter. The PDF and its details are sent. When it starts, when you switch and in the settings, it checks whether they can be reached and loads tags, types and correspondents. Before sending it asks whether the document already exists there. An address with http:// is not encrypted.\n• GitHub: only when looking for and downloading updates. It looks at every start, and once a day while it stays open. You can switch that off in the settings under “Updates”. As with any website, GitHub sees your IP address and the name of the program, nothing else.\n• Links such as “Report a problem” open your browser. Only the versions of Scan-Editor and Windows are filled in. If you report an error report, it is filled in, too, just as you saw it before. None is ever sent on its own."
                ),
            },
            {
                Lang.T("Text recognition and suggestions"),
                Lang.T("Both run on this PC, using the text recognition built into Windows. Nothing is uploaded."),
            },
            {
                Lang.T("What is stored"),
                Lang.T(
                    "In {0}:\n• Settings, addresses and tokens. Tokens are encrypted and can only be read with your Windows account.\n• Recently used patterns and save folders, the scanner used last, the counter for names.\n• Which correspondent you sent which kind of letter with, until you delete it.\n• Open pages with their recognized text, so nothing is missing after a crash.\n• Outbox: every PDF until Paperless confirms that it has arrived.\n• Log: what was sent when and where, with title, date, correspondent, type and tags. Stays until you reset it.\n• After an unexpected error a report with versions, kind of error and places in the program, until you report or discard it. Can be switched off.\n• With betas a backup of settings, tokens (encrypted) and the outbox list, with updates the new version.\nSaved PDFs are in the folder you choose. Title, correspondent and type are only written into their properties if you switch that on, tags only if you add them there. Whoever gets the file can read them.",
                    DataFolder
                ),
            },
            {
                Lang.T("Delete everything"),
                Lang.T(
                    "“Settings” → “General” → “Reset …” → “Delete everything”. The program then restarts empty. To remove it completely, close it afterwards and delete this folder and Scan-Editor.exe. Delete what is in Paperless there."
                ),
            },
        };
    }

    public Window PrivacyWindow(Window above)
    {
        StackPanel content;
        WrapPanel buttons;
        var window = Window(Lang.T("Privacy"), out content, out buttons);
        window.Owner = above;
        window.Width = 680;
        var page = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
        var text = PrivacyText();
        for (int i = 0; i < text.GetLength(0); i++)
        {
            page.Children.Add(
                new TextBlock
                {
                    Text = text[i, 0],
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(0, 12, 0, 3),
                }
            );
            page.Children.Add(
                new TextBlock
                {
                    Text = text[i, 1],
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 20,
                    Foreground = Hue("#3A4452"),
                }
            );
        }
        content.Children.Insert(
            0,
            new ScrollViewer
            {
                MaxHeight = Math.Max(260, SystemParameters.WorkArea.Height - 220),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = page,
            }
        );
        Heading(content, Lang.T("Privacy"), "");
        AddButton(buttons, Lang.T("Close"), null, () => window.Close()).IsCancel = true;
        return window;
    }
}
