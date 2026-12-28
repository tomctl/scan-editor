// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Pictures for the README and stacks to try out, everything made up
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

partial class T
{
    // Like Photo, but as it looks on Windows: with title bar, round corners and shadow, and twice as sharp
    static void Picture(Window w, string o, string name)
    {
        const double Edge = 24;
        w.UpdateLayout();
        w.Dispatcher.Invoke(new Action(() => { }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        var inside = (FrameworkElement)w.Content;
        var area = new Rect(0, 0, inside.ActualWidth, inside.ActualHeight);
        var bar = new DockPanel { Height = 32, LastChildFill = false };
        bar.Children.Add(
            new Image
            {
                Source = BitmapDecoder
                    .Create(new Uri(o + @"\src\icon.ico"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad)
                    .Frames.OrderBy(x => x.PixelWidth)
                    .Last(),
                Width = 16,
                Height = 16,
                Margin = new Thickness(12, 0, 8, 0),
            }
        );
        RenderOptions.SetBitmapScalingMode(bar.Children[0], BitmapScalingMode.HighQuality);
        bar.Children.Add(
            new TextBlock
            {
                Text = w.Title,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
            }
        );
        foreach (var x in w is Editor ? new[] { "\uE8BB", "\uE922", "\uE921" } : new[] { "\uE8BB" })
        {
            var button = new TextBlock
            {
                Text = x,
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 10,
                Width = 46,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            DockPanel.SetDock(button, Dock.Right);
            bar.Children.Add(button);
        }
        var parts = new StackPanel();
        parts.Children.Add(bar);
        parts.Children.Add(
            new Border
            {
                Width = area.Width,
                Height = area.Height,
                CornerRadius = new CornerRadius(0, 0, 8, 8),
                Background = new VisualBrush(inside) { Viewbox = area, ViewboxUnits = BrushMappingMode.Absolute },
            }
        );
        var window = new Grid { Margin = new Thickness(Edge) };
        window.Children.Add(
            new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = new LinearGradientBrush(
                    new GradientStopCollection
                    {
                        new GradientStop(Color.FromRgb(243, 243, 243), 0),
                        new GradientStop(Color.FromRgb(243, 243, 243), 32 / (32 + area.Height)),
                        new GradientStop(((SolidColorBrush)w.Background).Color, 32 / (32 + area.Height)),
                    },
                    90
                ),
                BorderBrush = new SolidColorBrush(Color.FromRgb(190, 194, 200)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(-1),
                Effect = new DropShadowEffect
                {
                    BlurRadius = 22,
                    ShadowDepth = 5,
                    Direction = 270,
                    Opacity = 0.28,
                },
            }
        );
        window.Children.Add(parts);
        var size = new Size(area.Width + 2 * Edge, area.Height + 32 + 2 * Edge);
        var everything = new Grid();
        everything.Children.Add(window);
        everything.Measure(size);
        everything.Arrange(new Rect(size));
        everything.UpdateLayout();
        var r = new RenderTargetBitmap((int)(size.Width * 2), (int)(size.Height * 2), 192, 192, PixelFormats.Pbgra32);
        r.Render(everything);
        var e = new PngBitmapEncoder();
        e.Frames.Add(BitmapFrame.Create(r));
        using (var f = File.Create(o + "\\" + name + ".png"))
            e.Save(f);
    }

    // As high as the content, so nothing is cut off and nothing is empty
    static void Fit(Window w, ScrollViewer s)
    {
        w.MinHeight = 0;
        for (int i = 0; i < 3; i++)
        {
            w.UpdateLayout();
            w.Height = w.ActualHeight + s.ExtentHeight - s.ViewportHeight;
            w.UpdateLayout();
        }
    }

    async Task Images(string o)
    {
        try
        {
            var fresh = Current();
            fresh.Language = File.ReadAllText(o + @"\language.txt");
            Apply(fresh);
            ChangeLanguage();
            versionButton.Content = "v1.0.0"; // self-built is 0.0.0
            status.Text = Lang.T("Ready.");
            Func<string[], SortedDictionary<string, int>> l = n => new SortedDictionary<string, int>(
                n.ToDictionary(x => x, x => 1),
                StringComparer.CurrentCultureIgnoreCase
            );
            Service.Lists = new Dictionary<string, SortedDictionary<string, int>>
            {
                { "tags", l(new[] { "Wohnung", "Rechnung", "Steuern" }) },
                { "document_types", l(new[] { "Abrechnung", "Vertrag" }) },
                { "correspondents", l(new[] { "Erika Muster", "Stadtwerke Musterstadt" }) },
            };
            at = new FakeScanner(18993) { Pause = 50 };
            Device = new Scanner { BaseUrl = at.BaseUrl };
            new Paperless { FilePath = Service.FilePath }.Remember("only for the pictures"); // otherwise the documents say "Speichern"
            Connections.Active.Name = "Paperless";
            size.Value = 150;
            SavingIsMain = false;
            Draw();
            MinHeight = 0;
            Height = 440;
            Picture(this, o, "start");
            Put(o, "d1", "d3", "d6");
            await ScanFeeder();
            await WaitFor(() => Docs[0].Pages.All(s => s.Content != null));
            Fit(this, view);
            Picture(this, o, "flip");
            at.Pause = 1200;
            Put(o, "d5", "d4", "d2");
            var t = ScanBacks();
            while (Backs < 2)
                await Task.Delay(20);
            Picture(this, o, "backs");
            await t;
            var rule = PageRuleWindow();
            Show(rule);
            rule.UpdateLayout();
            Picture(rule, o, "select");
            rule.Close();
            Split(Docs[0].Pages[2]);
            Split(Docs[1].Pages[2]);
            await WaitFor(() => Docs.All(d => d.Pages.All(s => s.Omitted || s.Content != null)));
            // Two whole documents instead of two and a half
            Delete(Docs[2].Pages.ToArray());
            status.Text = Lang.T("Ready.");
            Fit(this, view);
            Picture(this, o, "editor");
            Undo();
            BulkEdit what;
            var several = BulkWindow(BulkDocs(), out what);
            Show(several);
            Children<System.Windows.Controls.TextBox>(several).First().Text = BulkEdit.Shown("{Datum} {Korrespondent} {Titel}");
            Children<System.Windows.Controls.ComboBox>(several).First().Text = "Stadtwerke Musterstadt";
            several.Width = 1240;
            several.Height = 680;
            several.UpdateLayout();
            await Task.Delay(300);
            Picture(several, o, "bulk-edit");
            several.Close();
            foreach (
                var x in new Dictionary<string, double>
                {
                    { "korrespondent", 160 },
                    { "typ", 100 },
                    { "tags", 90 },
                }
            )
                columns.Of(x.Key).Width = x.Value;
            previewShare = 0.33;
            SetView(true);
            Width = 1340;
            Height = 640;
            status.Text = Lang.T("Ready.");
            await Task.Delay(500);
            Picture(this, o, "list");
            SetView(false);
            var large = OpenPreview(Docs[0].Pages[1]);
            large.Height = 760;
            large.UpdateLayout();
            Picture(large, o, "preview");
            large.Close();
            OpenSettings(SectionSuggestions);
            Preview.UpdateLayout();
            Fit(Preview, Children<ScrollViewer>(Preview).OrderBy(x => x.ExtentHeight - x.ViewportHeight).Last());
            Preview.Title = Lang.T("Settings"); // without the version of the test
            Picture(Preview, o, "settings");
            Preview.Close();
            File.Delete(Service.FilePath);
            Console.WriteLine("ALL OK");
        }
        catch (Exception e)
        {
            Console.WriteLine("ABORTED " + e);
        }
        Unsaved = false;
        Close();
    }

    // Large stacks to try out. In sample 5 the fourth sheet was scanned twice
    async Task LargeExamples(string o)
    {
        var row = File.ReadAllLines(o + @"\order.txt");
        var all = Enumerable.Range(0, 120).ToList();
        var duplicate = all.Take(8).Concat(all.Skip(6)).Take(120).ToList();
        Action<string, List<int>> write = (name, inPdf) =>
            Pdf.Write(
                inPdf.Select(i => Tuple.Create(o + @"\g" + (i + 1).ToString("000") + ".jpg", 300)).ToList(),
                o + "\\" + name + ".pdf"
            );
        var sixty = all.Take(60).ToList();
        var stack = sixty.Where(i => i % 2 == 0).Concat(sixty.Where(i => i % 2 == 1).Reverse()).ToList();
        var cases = new[]
        {
            Tuple.Create("Sample 3 (40 pages, in order)", ImportKind.Finished, all.Take(40).ToList(), all.Take(40).ToList()),
            Tuple.Create("Sample 4 (60 pages, first all fronts, then all backs)", ImportKind.Both, stack, sixty),
            Tuple.Create("Sample 5 (120 pages, one sheet twice)", ImportKind.Finished, duplicate, duplicate),
        };
        for (int k = 0; k < cases.Length; k++)
        {
            var testCase = cases[k];
            write(testCase.Item1, testCase.Item3);
            Clear();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            await Open(o + "\\" + testCase.Item1 + ".pdf", testCase.Item2);
            long loaded = clock.ElapsedMilliseconds;
            var pages = Docs[0].Pages;
            for (int i = 0; i < 600 && (DrawDue || pages.Any(s => !s.Omitted && s.Content == null)); i++)
                await Task.Delay(100);
            await Task.Delay(300);
            int unreadable = 0;
            var wrong = new List<string>();
            for (int i = 0; i < pages.Count; i++)
            {
                string expected = row[testCase.Item4[i]];
                var m = System.Text.RegularExpressions.Regex.Match(pages[i].Content ?? "", @"Brief (\d+), Seite (\d+) von");
                if (
                    pages[i].Omitted || expected == "blank"
                        ? pages[i].Omitted != (expected == "blank")
                        : m.Success && m.Groups[1].Value + "/" + m.Groups[2].Value != expected
                )
                    wrong.Add((i + 1) + ": " + expected);
                else if (!pages[i].Omitted && !m.Success)
                    unreadable++;
            }
            string report =
                pages.Count
                + " pages, loaded "
                + loaded
                + " ms, read "
                + clock.ElapsedMilliseconds
                + " ms, unreadable "
                + unreadable
                + ", duplicate "
                + Duplicates
                + ", wrong "
                + string.Join(" ", wrong);
            Console.WriteLine("  " + report);
            Ok(testCase.Item1, pages.Count == testCase.Item4.Count && wrong.Count == 0 && unreadable <= pages.Count / 20, report);
            Ok("  upright", pages.All(s => s.Image.PixelHeight > s.Image.PixelWidth));
            Photo(this, o + @"\x" + (k + 3) + ".png");
            if (k == 2)
            {
                string imports = string.Join("|", Texts(filterBar));
                Ok("  import is at the top right", imports.Contains("1. PDF (" + pages.Count(s => !s.Omitted) + ")"), imports);
                var second = pages.Single(s => !string.IsNullOrEmpty(Duplicate(s)));
                Ok("  note without the document", Duplicate(second).StartsWith("Doppelt? Wie Seite "), Duplicate(second));
                var f = CompareDuplicates(second);
                f.UpdateLayout();
                Photo(f, o + @"\x6.png");
                PressKey(f, System.Windows.Input.Key.Delete);
                Ok("  done with two clicks", second.Omitted && Duplicates == 0 && !f.IsVisible, Duplicates);
            }
        }
    }

    async Task Examples(string o)
    {
        try
        {
            if (File.Exists(o + @"\big.txt"))
            {
                await LargeExamples(o);
                Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
                Unsaved = false;
                Close();
                return;
            }
            Func<string[], List<Tuple<string, int>>> l = n => n.Select(x => Tuple.Create(o + "\\" + x + ".jpg", 300)).ToList();
            string e1 = o + @"\Sample 1 (in order).pdf";
            string e2 = o + @"\Sample 2 (first all fronts, then all backs).pdf";
            Pdf.Write(l(new[] { "a1", "a2", "b1", "blank" }), e1);
            Pdf.Write(l(new[] { "c1", "d1", "d2", "c2" }), e2);
            foreach (var b in new[] { e1, e2 })
            {
                Docs.Clear();
                Clear();
                await OpenPdfs(new[] { b });
                if (b == e2)
                {
                    SelectImport("1. PDF");
                    Ok("interleaved with two clicks", Click("Rückseiten einsortieren"));
                }
                await WaitFor(() => Docs[0].Pages.All(s => s.Omitted || s.Content != null));
                Split(Docs[0].Pages[2]);
                await Task.Delay(300);
                Photo(this, o + (b == e1 ? @"\x1.png" : @"\x2.png"));
                foreach (var d in Docs)
                    Ok(
                        d.Name,
                        d.Pages.Count == 2
                            && d.Pages.All(s =>
                                s.Omitted || Suggestion.Readable(s.Content) >= 4 && s.Image.PixelHeight > s.Image.PixelWidth
                            ),
                        string.Join(" / ", d.Pages.Select(s => s.Content))
                    );
            }
            Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        }
        catch (Exception e)
        {
            Console.WriteLine("ABORTED " + e);
        }
        Unsaved = false;
        Close();
    }
}
