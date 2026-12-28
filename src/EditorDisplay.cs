// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Draws the documents with their pages and fields
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

public partial class Editor
{
    string[] List(string what)
    {
        return Service.Lists == null ? new string[0] : Service.Lists[what].Keys.ToArray();
    }

    readonly DispatcherTimer drawClock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
    protected bool DrawDue
    {
        get { return drawClock.IsEnabled; }
    }

    // For results from the background: if many come shortly after one another, it is only drawn once
    void DrawSoon()
    {
        drawClock.Start();
    }

    // Before saving or sending: take over suggestions from pages just read
    void DrawIfDue()
    {
        if (DrawDue)
            Draw();
    }

    protected void Draw()
    {
        drawClock.Stop();
        if (view == null)
            return;
        // do not rebuild under the mouse
        if (Locked)
        {
            catchUp = true;
            return;
        }
        var textBox = Keyboard.FocusedElement as TextBox;
        var choiceBox = OpenField();
        object focus =
            choiceBox != null ? choiceBox.Tag
            : textBox != null ? textBox.Tag
            : null;
        int caret = textBox != null ? textBox.CaretIndex : 0;
        newTile = null;
        wide = view.ActualWidth >= WideFrom;
        savesSingle = SavingIsMain || !Service.Ready;
        if (!asList || Docs.Count == 0)
            TearDownTable();
        var correspondents = List("correspondents");
        var types = List("document_types");
        var tags = List("tags");
        foreach (var d in Docs.Where(x => !x.IsSent))
        {
            AssignPresets(d);
            d.RenewSuggestion(correspondents, types, tags, Service.Url == "");
        }
        ChangeLaterOnes();
        FindDuplicates();
        ShowSelection(); // first: takes hidden pages out of the selection
        ShowFilterBar();
        ShowStep();
        ShowPageImage();
        if (Docs.Count == 0)
        {
            list.Children.Add(
                new TextBlock
                {
                    Margin = new Thickness(0, 90, 0, 0),
                    TextAlignment = TextAlignment.Center,
                    FontSize = 17,
                    LineHeight = 30,
                    Foreground = Hue("#5B6472"),
                    Text =
                        (
                            SavingIsMain
                                ? Lang.T("Scan  →  split and check  →  save")
                                : Lang.T("Scan  →  split and check  →  send to Paperless")
                        )
                        + "\n\n"
                        + Lang.T("Or drag a PDF here"),
                }
            );
            return;
        }
        if (asList)
            DrawTable();
        else
            for (int i = 0; i < Docs.Count; i++)
                if (DocShown(Docs[i]))
                    list.Children.Add(DocBox(Docs[i], i, focus, caret));
        ForgetOldTiles();
    }

    // page -> note which one it matches; null if the note is on the whole document
    readonly Dictionary<Page, string> duplicate = new Dictionary<Page, string>();
    Dictionary<Doc, Doc> wholeDuplicates = new Dictionary<Doc, Doc>(); // document -> earlier one that it matches completely
    protected int Duplicates
    {
        get { return duplicate.Count; }
    }

    // Below the page: the page in the document, without omitted ones. Where it comes from is on the label in the image
    public static string Caption(Doc d, Page s)
    {
        return s.Omitted ? "" : Lang.T("Page {0}", d.Pages.Where(x => !x.Omitted).TakeWhile(x => x != s).Count() + 1);
    }

    bool several; // pages from several stacks or PDFs in the window

    // In the image: which import it is from. If there is only one, it is at the top right. Which page of it: tooltip and large view
    public string Chip(Page s)
    {
        return s.Source == "" ? s.Label
            : several ? s.Source
            : "";
    }

    protected string Duplicate(Page s)
    {
        string t;
        return duplicate.TryGetValue(s, out t) ? t : null;
    }

    void FindDuplicates()
    {
        several = workspace.SeveralSources;
        duplicate.Clear();
        wholeDuplicates = workspace.WholeDuplicates();
        foreach (var s in wholeDuplicates.Keys.SelectMany(d => d.Visible))
            duplicate[s] = null;
        foreach (var x in workspace.Duplicates().Where(x => !duplicate.ContainsKey(x.Key)))
        {
            var d = workspace.DocOf(x.Value);
            string page = Caption(d, x.Value);
            duplicate[x.Key] = d.Pages.Contains(x.Key)
                ? Lang.T("Duplicate? Like {0}", page)
                : Lang.T("Duplicate? Like document {0}, {1}", Docs.IndexOf(d) + 1, page);
        }
    }
}
