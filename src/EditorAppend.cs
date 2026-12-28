// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Another PDF: join with the document before it, at the end or as backs, and drag PDFs onto a document
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

public partial class Editor
{
    // PDFs that were opened together and are documents of their own
    class OpenedPdfs
    {
        public readonly List<List<Page>> Pdfs = new List<List<Page>>();
        public int Planned; // this many PDFs
        public int Count; // pages of the last one, even before all are there
        public bool Running; // still loading: the choice is remembered and only carried out afterwards
        public InsertMode Choice;
        public Page After; // last page of the document before; null = there is none, then all go to the first PDF
        public Page[] Fronts; // the fronts for "Als Rückseiten"
        public DateTime Selected;
        public Workspace.Step Step; // as long as this is on top of the history, nothing has changed

        public void Add(Page s)
        {
            if (s.Number == 0)
                Pdfs.Add(new List<Page>());
            Pdfs[Pdfs.Count - 1].Add(s);
        }
    }

    OpenedPdfs opened; // for Ctrl+H and Ctrl+R; null = nothing opened just now

    async Task OwnDocuments(string[] files, bool asked)
    {
        var g = asked ? null : new OpenedPdfs { Planned = files.Length, Running = true };
        opened = g;
        foreach (var x in files)
        {
            int present = g == null ? 0 : g.Pdfs.Count;
            bool good = await Open(x, ImportKind.Finished);
            if (g != null && !good)
                g.Pdfs.RemoveRange(present, g.Pdfs.Count - present); // taken back
            if (stopRequested)
                break;
        }
        if (g == null)
            return;
        g.Running = false;
        g.Step = workspace.Elapsed.Count > 0 ? workspace.Elapsed.Peek() : null;
        if (stopRequested || g.Pdfs.Count == 0)
            g.Choice = InsertMode.Nowhere;
        if (g.Choice != InsertMode.Nowhere)
        {
            RunOnSelection(g);
            return;
        }
        Draw();
    }

    // ---------- "Mit Dokument 1 verbinden" ----------

    // Fronts, if this document is a whole import and can be the backs of the document before it, otherwise empty
    Page[] FrontFor(Doc d)
    {
        int i = Docs.IndexOf(d);
        string source = d.Pages[0].Source;
        if (
            i < 1
            || d.IsSent
            || Docs[i - 1].IsSent
            || source == ""
            || workspace.Pages.Count(x => x.Source == source) != d.Pages.Count
        )
            return new Page[0];
        if (d.Pages.Any(x => x.Source != source))
            return new Page[0];
        var front = workspace.FrontsFor(Docs[i - 1], StillLoading(d) ? opened.Count : d.Pages.Count);
        if (front.Length == 0 || StillLoading(d))
            return front;
        return TogetherInterleavable(front, d.Pages) == null ? new Page[0] : front;
    }

    Page[] TogetherInterleavable(Page[] front, IEnumerable<Page> atEnd)
    {
        var loaded = workspace.Interleavable(front.Concat(atEnd).ToArray());
        return loaded == null || loaded[0].Source != front[0].Source ? null : loaded;
    }

    // The one PDF being loaded right now: it is only joined afterwards
    bool StillLoading(Doc d)
    {
        var g = opened;
        return g != null && g.Running && Single(g) && g.Pdfs.Count > 0 && d.Pages.Contains(g.Pdfs[0][0]);
    }

    void AppendAtEnd(Doc d)
    {
        if (StillLoading(d))
            PdfDialog(InsertMode.AtEnd);
        else
            Merge(d);
    }

    void AsBacks(Doc d)
    {
        if (StillLoading(d))
        {
            PdfDialog(InsertMode.BackPages);
            return;
        }
        var front = FrontFor(d);
        if (front.Length > 0)
            AddBacks(front, d.Pages.ToArray());
    }

    // In the header of every document but the first. A click joins; if they could be backs, a menu asks
    const double ConnectWidth = 214;

    void ConnectButton(DockPanel header, Doc d, int number)
    {
        bool waits = StillLoading(d) && opened.Choice != InsertMode.Nowhere;
        bool backs = number > 0 && FrontFor(d).Length > 0;
        var button = HeaderButton(header, null, null, null);
        button.Width = ConnectWidth;
        button.MinHeight = 30;
        button.Margin = new Thickness(8, 0, 0, 0);
        button.VerticalAlignment = VerticalAlignment.Top;
        button.Background = Brushes.White;
        button.BorderBrush = Hue("#D5DAE1");
        button.Focusable = false;
        if (number == 0)
        {
            button.Visibility = Visibility.Hidden;
            return;
        }
        button.Content = waits
            ? "✓ " + (opened.Choice == InsertMode.BackPages ? Lang.T("Becomes back pages") : Lang.T("Will be appended"))
            : Lang.T("Join with document {0}", number) + (backs ? "  ▾" : "");
        button.ToolTip = waits
            ? Lang.T("Happens as soon as everything is loaded. Click again = never mind")
            : Lang.T("The pages go to the end of document {0}", number);
        button.Click += (s, e) =>
        {
            if (waits)
                PdfDialog(opened == null ? InsertMode.Nowhere : opened.Choice);
            else if (backs)
                ConnectMenu(button, d).IsOpen = true;
            else
                AppendAtEnd(d);
        };
    }

    protected ContextMenu ConnectMenu(UIElement below, Doc d)
    {
        var menu = Menu(below);
        int number = Docs.IndexOf(d);
        DocMenuItem(menu, "\uE710", Lang.T("Append at the end"), true, () => AppendAtEnd(d)).ToolTip = Lang.T(
            "The pages go to the end of document {0}",
            number
        );
        BacksMenuItem(menu, d);
        return menu;
    }

    void BacksMenuItem(ContextMenu menu, Doc d)
    {
        if (FrontFor(d).Length > 0)
            DocMenuItem(menu, "\uE8AB", Lang.T("Sort in as back pages"), true, () => AsBacks(d)).ToolTip = Lang.T(
                "Each page goes behind its front page, the last one first as with a turned stack. You can reverse it afterwards"
            );
    }

    // The document the PDFs would go to; null = none, or something has changed in the meantime
    Doc AppendTo(OpenedPdfs g)
    {
        if (g.Pdfs.Count == 0)
            return null;
        if (!g.Running && (workspace.Elapsed.Count == 0 || workspace.Elapsed.Peek() != g.Step))
            return null;
        int i = Docs.IndexOf(workspace.DocOf(g.Pdfs[0][0]));
        if (i < 0 || i + g.Pdfs.Count > Docs.Count)
            return null;
        for (int k = 0; k < g.Pdfs.Count; k++)
            if (Docs[i + k].IsSent || !Docs[i + k].Pages.SequenceEqual(g.Pdfs[k]))
                return null; // already split or joined
        if (i == 0 && (g.Running ? g.Planned : g.Pdfs.Count) < 2)
            return null;
        var previous = Docs[Math.Max(0, i - 1)];
        return previous.IsSent ? null : previous;
    }

    static bool Single(OpenedPdfs g)
    {
        return (g.Running ? g.Planned : g.Pdfs.Count) == 1;
    }

    // Fronts, if the PDF can be their backs, otherwise empty
    Page[] FrontBefore(OpenedPdfs g, Doc previous)
    {
        return Single(g) && !previous.Pages.Contains(g.Pdfs[0][0])
            ? workspace.FrontsFor(previous, g.Running ? g.Count : g.Pdfs[0].Count)
            : new Page[0];
    }

    // Something was changed by hand: then the keys no longer apply
    void ForgetOpened()
    {
        if (opened == null || opened.Running)
            return;
        opened = null;
    }

    // ---------- Choosing ----------

    // Click or key. Once more while loading = never mind
    public void PdfDialog(InsertMode destination)
    {
        var g = opened;
        if (g == null || busy)
            return;
        var previous = AppendTo(g);
        if (g.Running && g.Choice == destination)
        {
            if (DateTime.Now - g.Selected < TimeSpan.FromMilliseconds(600))
                return; // double click
            g.Choice = InsertMode.Nowhere;
            Draw();
            return;
        }
        if (previous == null)
            return;
        var front = destination == InsertMode.BackPages ? FrontBefore(g, previous) : null;
        if (front != null && front.Length == 0)
            return;
        g.Choice = destination;
        g.Fronts = front;
        g.After = previous.Pages.Contains(g.Pdfs[0][0]) ? null : previous.Pages[previous.Pages.Count - 1];
        g.Selected = DateTime.Now;
        if (g.Running)
            Draw();
        else
            RunOnSelection(g);
    }

    // These documents still change after loading, so they must not go before
    bool WaitsForPdf(Doc d)
    {
        var g = opened;
        if (g == null || !g.Running || g.Choice == InsertMode.Nowhere)
            return false;
        return d.Pages.Any(x => x == g.After || g.Fronts != null && g.Fronts.Contains(x) || g.Pdfs.Any(p => p.Contains(x)));
    }

    void RunOnSelection(OpenedPdfs g)
    {
        var choice = g.Choice;
        g.Choice = InsertMode.Nowhere;
        var pdfs = g.Pdfs.Select(x => x.ToArray()).ToList();
        bool works = choice == InsertMode.BackPages ? AddBacks(g.Fronts, pdfs[0]) : AddPdfs(g.After, pdfs);
        Draw();
        if (!works)
            Report(Lang.T("Not sorted in, something in front of it has changed. All pages are still there."), true);
    }

    bool AddPdfs(Page after, List<Page[]> pdfs)
    {
        if (after == null)
        {
            after = pdfs[0].Last();
            pdfs.RemoveAt(0);
        }
        if (pdfs.Count == 0)
            return true; // the others could not be loaded
        if (!workspace.Joinable(after, pdfs))
            return false;
        done = null;
        workspace.Join(after, pdfs);
        workspace.Elapsed.Peek().What = Lang.T("Appended");
        Draw();
        Report(Lang.T("Appended to document {0}. “Undo” separates it again.", Docs.IndexOf(workspace.DocOf(after)) + 1));
        return true;
    }

    bool AddBacks(Page[] front, Page[] atEnd)
    {
        var loaded = TogetherInterleavable(front, atEnd);
        if (loaded == null)
            return false;
        Remember(Lang.T("Back pages sorted in"));
        workspace.Interleave(loaded);
        interleaved = workspace.Stack; // so that "Rückseiten umdrehen" is in the menu
        Draw();
        Report(Lang.T("Each back page is now behind its front page. If they are wrong: “⋯” → “Reverse back pages”."));
        return true;
    }

    // ---------- Dragging in ----------

    // Before the fields: a text box would reject files otherwise
    void DragPdfsIn()
    {
        DragEventHandler above = (s, e) =>
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop))
                return;
            e.Handled = true;
            bool works = !busy && !IsScanning;
            e.Effects = works ? DragDropEffects.Copy : DragDropEffects.None;
            ShowTarget(works ? BoxBelow(e.OriginalSource) : null, e.Data);
        };
        PreviewDragEnter += above;
        PreviewDragOver += above;
        PreviewDragLeave += (s, e) => ShowTarget(null, null);
        PreviewDrop += (s, e) =>
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null)
                return;
            e.Handled = true;
            var box = BoxBelow(e.OriginalSource);
            ShowTarget(null, null);
            if (busy || IsScanning)
                return;
            var target = box == null ? null : DocIn(box);
            var pdfs = OnlyPdfs(files);
            InWindow(async () =>
            {
                if (pdfs.Length == 0)
                    Notice(Lang.T("Please drag in PDF files."));
                else if (target != null && Docs.Contains(target))
                    await Append(target, target.Pages.LastOrDefault(), pdfs);
                else
                    await OpenPdfs(pdfs);
            });
        };
    }

    static string[] OnlyPdfs(string[] files)
    {
        return (files ?? new string[0])
            .Where(x => x.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    static Doc DocIn(Border box)
    {
        var line = box.Tag as ListRow;
        return line != null ? line.Doc : box.Tag as Doc;
    }

    // box or row under the mouse; null = beside it, or the document has already been sent
    Border BoxBelow(object element)
    {
        for (var x = element as DependencyObject; x != null; )
        {
            var b = x as Border;
            var d = b == null ? null : DocIn(b);
            if (d != null)
                return d.IsSent || !Docs.Contains(d) ? null : b;
            x = x is Visual ? VisualTreeHelper.GetParent(x) : LogicalTreeHelper.GetParent(x);
        }
        return null;
    }

    protected DropAdorner dropFrame;

    void ShowTarget(Border box, IDataObject data)
    {
        if (dropFrame != null && dropFrame.AdornedElement == box)
            return;
        if (dropFrame != null)
        {
            var old = VisualTreeHelper.GetParent(dropFrame) as AdornerLayer;
            if (old != null)
                old.Remove(dropFrame);
            dropFrame = null;
        }
        if (box == null || OnlyPdfs(data.GetData(DataFormats.FileDrop) as string[]).Length == 0)
            return;
        var layer = AdornerLayer.GetAdornerLayer(box);
        if (layer == null)
            return;
        string text = Lang.T("Append to document {0}", Docs.IndexOf(DocIn(box)) + 1);
        dropFrame = new DropAdorner(box, view, text);
        layer.Add(dropFrame);
    }

    // Lies on top of the document, so it moves nothing
    protected class DropAdorner : Adorner
    {
        readonly FrameworkElement window;
        public readonly string Text;

        public DropAdorner(UIElement box, FrameworkElement window, string text)
            : base(box)
        {
            this.window = window;
            Text = text;
            IsHitTestVisible = false;
        }

        protected override void OnRender(DrawingContext c)
        {
            var whole = new Rect(AdornedElement.RenderSize);
            bool line = whole.Height < 60;
            var edge = whole;
            edge.Inflate(-1.5, -1.5);
            c.DrawRoundedRectangle(Hue("#332F6FDE"), new Pen(Hue("#2F6FDE"), 3), edge, 6, 6);
            var font = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
            var text = new FormattedText(
                Text,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                font,
                line ? 13 : 17,
                Brushes.White,
                VisualTreeHelper.GetDpi(this).PixelsPerDip
            );
            // in the middle of what is visible of a long document
            var visible = window.TransformToVisual(AdornedElement).TransformBounds(new Rect(window.RenderSize));
            visible.Intersect(whole);
            if (visible.IsEmpty)
                return;
            double wide = text.Width + (line ? 20 : 36);
            double high = text.Height + (line ? 2 : 18);
            var chip = new Rect(visible.Left + (visible.Width - wide) / 2, visible.Top + (visible.Height - high) / 2, wide, high);
            c.DrawRoundedRectangle(Hue("#2F6FDE"), null, chip, 6, 6);
            c.DrawText(text, new Point(chip.Left + (wide - text.Width) / 2, chip.Top + (high - text.Height) / 2));
        }
    }
}
