// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Feeder with and without duplex scanning, several stacks in a row, plus comparing duplicates, typing tags and keys
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

partial class T
{
    // Buttons at the top, the blue one with *, disabled ones in brackets
    string TopButtonTexts()
    {
        UpdateLayout();
        return string.Join(
            " | ",
            TopButtons()
                .Select(x => (string)x.Content + (((string)x.ToolTip ?? "").EndsWith("(F5)") ? "*" : ""))
                .Zip(TopButtons(), (text, x) => x.IsEnabled ? text : "(" + text + ")")
        );
    }

    Button[] TopButtons()
    {
        var one = Buttons(this)
            .First(x => x.Content as string == "Einzug scannen" || x.Content as string == "Einzug weiterscannen");
        return Buttons(one.Parent).Where(x => x.IsVisible && x.Content != null).ToArray(); // without the arrow at save
    }

    string Blue()
    {
        return TopButtonTexts()
            .Split(new[] { " | " }, StringSplitOptions.None)
            .Where(x => x.EndsWith("*"))
            .Select(x => x.TrimEnd('*'))
            .FirstOrDefault();
    }

    static void PressKey(Window w, Key k)
    {
        w.RaiseEvent(
            new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w), 0, k)
            {
                RoutedEvent = Keyboard.PreviewKeyDownEvent,
            }
        );
    }

    // New scanner that can do it; asks on the first scan
    void Newer(string can)
    {
        at.Can = can;
        at.Paper.Clear();
        at.Adf = null;
        at.CongestedAfter = -1;
        Choice = "";
        Umlauts(TargetFolder, Service.Url, "", "localhost:18988", true, false); // forgets what the previous one could do
        Device = new Scanner { BaseUrl = at.BaseUrl };
        Clear();
        selected.Clear();
        Draw();
        Last = "";
    }

    async Task FeederTest(string o)
    {
        try
        {
            TargetFolder = o + @"\target1";
            OpenFolderAfter = false;
            SavingIsMain = true;
            at = new FakeScanner(18988) { Pause = 30 };
            CapabilitiesLogic();
            await SimplexTest(o);
            await DuplexTest(o);
            await ApartTest(o);
            await OtherDevicesTest(o);
            await DuplicateTest(o);
            await TagsTest(o);
            await KeysTest(o);
        }
        catch (Exception e)
        {
            failures++;
            Console.WriteLine("ABORTED " + e);
        }
        Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        IsScanning = false;
        Unsaved = false;
        Close();
    }

    static void CapabilitiesLogic()
    {
        Func<string, string> can = x =>
        {
            var k = Scanner.Capabilities.Read(x);
            return k == null ? "nichts" : k.ToString();
        };
        Ok(
            "capabilities: feeder, duplex, flatbed",
            can("<scan:Platen><x/></scan:Platen><scan:Adf><scan:AdfDuplexInputCaps><a/></scan:AdfDuplexInputCaps></scan:Adf>")
                == "ebg"
        );
        Ok(
            "capabilities: only named as an option",
            can("<Adf><AdfOptions><AdfOption>Duplex</AdfOption></AdfOptions></Adf>") == "eb"
        );
        Ok("capabilities: feeder, one side", can("<scan:Adf ><scan:AdfSimplexInputCaps/></scan:Adf>") == "e");
        Ok("capabilities: empty feeder entry does not count", can("<scan:Platen>1</scan:Platen><scan:Adf/>") == "g");
        Ok("capabilities: unreadable", can("<html>Anmelden</html>") == "nichts");
        Ok(
            "capabilities: remembered",
            Scanner.Capabilities.FromText("eb").Duplex && !Scanner.Capabilities.FromText("eb").Flatbed
        );

        var a = new Workspace();
        foreach (int figure in new[] { 3, 2 })
        {
            Page previous = null;
            for (int i = 0; i < figure; i++)
            {
                var s = new Page();
                a.FromFeeder(previous, s, false, false);
                previous = s;
            }
        }
        Ok(
            "stack boundaries",
            a.TargetFor(0) == 2 && a.TargetFor(2) == 2 && a.TargetFor(3) == 5 && a.TargetFor(9) == 5 && a.Docs.Count == 2
        );
    }

    async Task SimplexTest(string o)
    {
        Newer("s");
        Put(o, "v1", "v2", "v3");
        await ScanFeeder();
        Ok("simplex: job without duplex", !at.Task.Contains("Duplex"), at.Task);
        Ok(
            "simplex: done at once, backs possible",
            TopButtonTexts()
                == "Speichern* | An Paperless senden | Einzug scannen | Vom Glas scannen | Weiteres PDF | Rückseiten scannen",
            TopButtonTexts()
        );
        Photo(this, o + @"\n1.png");
        Put(o, "r3", "v1");
        await ScanFeeder();
        Ok(
            "second stack: a document of its own",
            Sequence() == "1v,2v,3v | 1v,2v" && Docs[1].Pages[0].Source == "2. Scan",
            Sequence()
        );
        Put(o, "r2", "r3");
        await ScanBacks();
        Ok("backs to the last stack", Sequence() == "1v,2v,3v | 1v,1h,2v,2h" && Last == "" && Backs == 0, Sequence() + Last);
        const string flip = "Rückseiten umdrehen";
        Ok(
            "„Umdrehen“ is in the menu of the document",
            status.Text.Contains(flip) && Pick(DocMenu(null, Docs[1]), flip) && !Pick(DocMenu(null, Docs[0]), flip),
            status.Text
        );
        Undo();
        Split(Docs[1].Pages[2]);
        Ok("  split: says which documents", Pick(DocMenu(null, Docs[2]), flip + ", Dokument 2 bis 3"), Image());
        Undo();
        Undo();
        Ok("  still there", Pick(DocMenu(null, Docs[1]), flip), Image());
        Undo();
        Put(o, "r1", "r2", "r3");
        await ScanBacks();
        Ok("and then to the first", Sequence() == "1v,1h,2v,2h,3v,-3h | 1v,1h,2v,2h" && Fronts.Count == 0, Sequence());
        Ok(
            "  scanning backs is disabled or gone now",
            !Buttons(this).Any(x => x.IsVisible && x.IsEnabled && x.Content as string == "Rückseiten scannen")
        );

        Newer("s");
        Put(o, "v1", "v2", "v3");
        await ScanFeeder();
        Put(o, "r3", "v1");
        await ScanFeeder();
        Put(o, "r2", "r3", "r2", "r2", "r3");
        await ScanBacks();
        Ok(
            "backs of both stacks together: right, but not silently",
            Sequence() == "1v,1h,2v,2h,3v,3h | 1v,1h,2v,2h" && Last.StartsWith("5 Rückseiten, der letzte Stapel hat 2"),
            Sequence() + Last
        );
        Newer("s");
        Put(o, "v1", "v2", "v3");
        await ScanFeeder();
        Put(o, "r3", "v1");
        await ScanFeeder();
        Put(o, "r2", "r3", "r2");
        await ScanBacks();
        Ok(
            "one back too many for the last stack: reported, not done",
            Last.StartsWith("3 Rückseiten, aber nur 2")
                && Backs == 3
                && TopButtonTexts().StartsWith("Rückseiten weiterscannen* | So übernehmen"),
            Last + TopButtonTexts()
        );
        Photo(this, o + @"\n2.png");
        Last = "";
        await ScanFeeder();
        Ok("no new stack in the middle of the backs", Last.Contains("fehlen noch"), Last);
        Ok("„So übernehmen“ goes on", Click("So übernehmen") && Backs == 0 && Blue() == "Speichern (2)", TopButtonTexts());

        // The scanner delivers a blank page in between
        foreach (bool leaveOut in new[] { true, false })
        {
            Newer("s");
            Put(o, "v1", "v2");
            await ScanFeeder();
            Put(o, "r2", "r1", "r3"); // r1 is blank
            Last = "";
            Answer.Enqueue(leaveOut);
            await ScanBacks();
            if (leaveOut)
            {
                Ok(
                    "blank back page too many: the others are sorted in",
                    Sequence() == "1v,1h,2v,2h" && Backs == 0 && Fronts.Count == 0 && Docs.Count == 1,
                    Sequence() + Last
                );
                Ok(
                    "  the last sheet got the first back",
                    backsAsScanned[0] == Docs[0].Pages[3] && backsAsScanned[2] == Docs[0].Pages[1]
                );
                Undo();
                Ok("  can be undone", Backs == 3 && Docs.Count == 2, Sequence());
            }
            else
                Ok("  cancel: as before", Backs == 3 && Docs.Count == 2 && Last.StartsWith("3 Rückseiten"), Sequence() + Last);
        }

        // The same with the fronts
        Newer("s");
        Put(o, "v1", "r1", "v2"); // r1 is blank
        await ScanFeeder();
        Put(o, "r2", "r3");
        Last = "";
        Answer.Enqueue(true);
        await ScanBacks();
        Ok(
            "blank front page too many: left out, the backs are sorted in",
            Sequence() == "1v,1h,2v,2h"
                && Backs == 0
                && Fronts.Count == 0
                && backsAsScanned[0] == Docs[0].Pages[3]
                && backsAsScanned[1] == Docs[0].Pages[1],
            Sequence() + Last
        );
        Undo();
        Ok("  can be undone", Backs == 2 && Fronts.Count == 3, Sequence());

        // paused and resumed
        Newer("s");
        Put(o, "v1", "v2", "v3");
        at.CongestedAfter = 1;
        await ScanFeeder();
        Ok("jam: resuming the scan is the blue button", Blue() == "Einzug weiterscannen", TopButtonTexts());
        Split(Docs[0].Pages[0]);
        Answer.Enqueue(false);
        await Save();
        Ok("after the jam saving asks", Docs.Count == 1 && Last.Contains("nicht bis zum Ende"), Last);
        at.Adf = null;
        await ScanFeeder();
        Ok(
            "continue in the same stack",
            Sequence() == "1v,2v,3v" && Fronts.Count == 3 && Blue() == "Speichern",
            Sequence() + TopButtonTexts()
        );
        Last = "";
        Delete(new[] { Docs[0].Pages[1] });
        Ok("deleting without asking, backs are no longer possible then", Last == "" && Sequence().Split(',').Length == 2, Last);
        Undo();
        Ok("  brought back including the stack", Sequence() == "1v,2v,3v" && Fronts.Count == 3, Sequence());
    }

    // "Jedes Blatt ein eigenes Dokument" beside "Anhalten"
    async Task ApartTest(string o)
    {
        Action<bool> apart = on =>
        {
            if (sheetsApart == on)
                return;
            apartButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        };
        Func<int, Task> until = async count =>
        {
            var clock = Stopwatch.StartNew();
            while (workspace.Pages.Count() < count)
            {
                if (clock.ElapsedMilliseconds > 8000)
                    throw new Exception("page " + count + " did not arrive: " + Last + " / " + status.Text);
                await Task.Delay(10);
            }
        };
        Newer("s");
        at.Pause = 200;
        Put(o, "v1", "v2", "v3", "v1");
        var t = ScanFeeder();
        await until(2);
        Ok("own documents: the switch is there while scanning, off", apartButton.IsVisible && !sheetsApart);
        apart(true);
        Ok("  splits what is already there", Docs.Count == workspace.Pages.Count(), Sequence());
        // Entering a name meanwhile
        double height = Height;
        Height = 480;
        view.ScrollToTop();
        UpdateLayout();
        var name = Children<TextBox>(view)
            .First(x => x.Tag is Tuple<Doc, string> && ((Tuple<Doc, string>)x.Tag).Item1 == Docs[0]);
        name.Focus();
        name.Text = "Vertrag";
        double offset = view.VerticalOffset;
        Photo(this, o + @"\w0.png");
        await t;
        UpdateLayout();
        var focus = Keyboard.FocusedElement as TextBox;
        Ok(
            "  typing meanwhile: the view and the caret stay",
            Docs[0].Name == "Vertrag" && Math.Abs(view.VerticalOffset - offset) < 1 && focus != null && focus.Text == "Vertrag",
            offset + " " + view.VerticalOffset + " " + (focus == null ? "-" : focus.Text)
        );
        Height = height;
        Ok("  and every further sheet", Sequence() == "1v | 2v | 3v | 4v" && !apartButton.IsVisible, Sequence());
        Put(o, "r1", "r1", "r2", "r3");
        await ScanBacks();
        Ok("  back pages go to their front pages", Docs.Count == 4 && Docs.All(d => d.Pages.Count == 2), Sequence());
        Newer("s");
        Put(o, "v1", "v2", "v3");
        t = ScanFeeder();
        await until(1);
        Ok("  the next scan starts without", !sheetsApart);
        apart(true);
        await until(2);
        apart(false);
        await t;
        Ok("  switched off: the rest stays together", Sequence() == "1v | 2v,3v", Sequence());
        Newer("d");
        Put(o, "v1", "r3", "v2", "r2", "v3", "r1");
        t = ScanFeeder();
        await until(1);
        apart(true);
        await t;
        Ok("  both sides in one pass stay together", Sequence() == "1v,1h | 2v,2h | 3v,-3h", Sequence());
        Newer("d");
        Put(o, "v1", "r3", "r1", "r1", "v3", "r2");
        t = ScanFeeder();
        await until(1);
        apart(true);
        await t;
        Ok("  a blank sheet does not become a document", Docs.Count == 2 && Docs.All(d => d.Visible.Length > 0), Sequence());
        Newer("s");
        Put(o, "v1", "v2", "v3", "v1");
        t = ScanFeeder();
        await until(1);
        selected.UnionWith(workspace.Pages);
        Draw();
        await until(2);
        Ok("everything selected: the next page is, too", workspace.Pages.All(selected.Contains), selected.Count);
        Ok("  splitting up is in the bar as well", selectionApart.IsVisible);
        selectionApart.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        UpdateLayout();
        Photo(this, o + @"\w1.png");
        await until(3);
        Ok("  also as documents of their own", Docs.Count >= 3 && workspace.Pages.All(selected.Contains), selected.Count);
        var out1 = Docs[0].Pages[0];
        selected.Remove(out1);
        Draw();
        int chosen = selected.Count;
        await t;
        Ok("  one taken out: no more are added", selected.Count == chosen && workspace.Pages.Count() == 4, selected.Count);
        // Edit many meanwhile: what comes later is changed as well
        Newer("s");
        at.Pause = 1200;
        Put(o, "b1", "b3", "b1", "b3");
        t = ScanFeeder();
        await until(1);
        apart(true);
        Ok("Edit many is possible while scanning", Buttons(this).Any(x => x.IsEnabled && "Mehrere bearbeiten".Equals(x.Content)));
        await WaitFor(() => Docs[0].Pages[0].Content != null);
        var firstOne = new[] { Docs[0] };
        ChangeSeveral(firstOne, new BulkEdit { Name = "{Korrespondent} {Seiten}", Correspondent = "Firma" });
        Ok("  changed at once", Docs[0].Name == "Firma 1", Docs[0].Name);
        await until(3);
        Docs.Last().Name = "Von Hand";
        await t;
        await WaitFor(() => workspace.Pages.All(s => s.Content != null) && !DrawDue);
        Func<string> names = () => string.Join(",", Docs.Select(d => d.Name + "/" + d.Correspondent));
        Ok(
            "  the later ones too, typed names stay",
            names() == "Firma 1/Firma,Firma 1/Firma,Von Hand/Firma,Firma 1/Firma",
            names()
        );
        Answer.Enqueue(true);
        Undo();
        Ok("  undo takes back the whole scan", Docs.Count == 0, names());
        at.Pause = 30;
        Newer("s");
        Put(o, "v1", "v2", "v3");
        at.CongestedAfter = 1;
        t = ScanFeeder();
        await until(1);
        apart(true);
        await t;
        at.Adf = null;
        await ScanFeeder();
        Ok("  after a jam it goes on like that", Sequence() == "1v | 2v | 3v", Sequence());
    }

    async Task DuplexTest(string o)
    {
        Newer("d");
        Put(o, "v1", "r3", "v2", "r2", "v3", "r1");
        await ScanFeeder();
        Ok("duplex: in the job", at.Task.Contains("<scan:Duplex>true</scan:Duplex>"), at.Task);
        Ok("duplex: one pass, blank back gone", Sequence() == "1v,1h,2v,2h,3v,-3h" && Fronts.Count == 0, Sequence());
        Ok(
            "duplex: done",
            TopButtonTexts() == "Speichern* | An Paperless senden | Einzug scannen | Vom Glas scannen | Weiteres PDF"
                && Last == "",
            TopButtonTexts()
        );
        Ok("duplex: origin", Docs[0].Pages[3].Origin == "1. Scan, Blatt 2 hinten", Docs[0].Pages[3].Origin);
        Photo(this, o + @"\n3.png");
        selected.UnionWith(workspace.Pages);
        Draw();
        Ok("duplex: only ask once", at.AskCan > 0);
        selected.Clear();
        Put(o, "v2", "r1");
        await Rescan(Docs[0], Docs[0].Pages[1], null, false);
        Ok("rescan: both sides, blank ones gone", Sequence() == "1v,1h,nachgescannt,-nachgescannt,2v,2h,3v,-3h", Sequence());
        Put(o, "v1");
        var old = Docs[0].Pages[4];
        await Rescan(Docs[0], null, old, false);
        Ok(
            "replace: only one page",
            Docs[0].Pages[4] != old && Docs[0].Pages.Count == 8 && at.Task.Contains("<scan:Duplex>false</scan:Duplex>"),
            Sequence()
        );

        // Paper jam between front and back
        Newer("d");
        Put(o, "v1", "r3", "v2", "r2");
        at.CongestedAfter = 3;
        await ScanFeeder();
        Ok(
            "jam in the middle of a sheet: what is missing is reported",
            Sequence() == "1v,1h,2v" && Last.Contains("Papierstau") && Last.Contains("fehlt die Rückseite"),
            Sequence() + Last
        );
        at.Paper.Clear();
        Put(o, "v2", "r2", "v3", "r1");
        await ScanFeeder();
        Ok("afterwards every sheet continues correctly", Sequence() == "1v,1h,2v,3v,3h,4v,-4h" && Docs.Count == 1, Sequence());

        // Canceled in the middle of the scan
        Newer("d");
        at.Pause = 150;
        Put(o, "v1", "r3", "v2", "r2", "v3", "r1");
        var t = ScanFeeder();
        while (Docs.Count == 0)
            await Task.Delay(10);
        Cancel();
        await t;
        at.Pause = 30;
        int n = Docs[0].Pages.Count;
        Ok("paused: only whole sheets", n % 2 == 0 && n < 6 && Blue() == "Einzug weiterscannen", n + " " + TopButtonTexts());

        // The scanner delivers one back too few
        Newer("d");
        Put(o, "v1", "r3", "v2");
        await ScanFeeder();
        Ok(
            "odd number of pages reported",
            Last.StartsWith("Eine Rückseite fehlt") && Sequence() == "1v,1h,2v",
            Sequence() + Last
        );

        // Backs that are upside down
        Newer("d");
        Rotation.Rotate(o + @"\b1.jpg", o + @"\q1.jpg", 180);
        Rotation.Rotate(o + @"\b3.jpg", o + @"\q3.jpg", 180);
        Put(o, "b2", "q1", "b4", "q3");
        await ScanFeeder();
        await WaitFor(() => Docs[0].Pages.All(s => s.Content != null));
        Ok(
            "backs upside down: set upright",
            Docs[0].Pages[1].Content.Contains("Nebenkostenabrechnung")
                && Docs[0].Pages[3].Content.Contains("Stadtwerke")
                && Sequence() == "1v,1h,2v,2h",
            Docs[0].Pages[1].Content + " / " + Docs[0].Pages[3].Content
        );

        // switched off: like a simplex one
        Newer("d");
        BothSides = false;
        Put(o, "v1", "v2");
        await ScanFeeder();
        Ok(
            "switched off: only fronts",
            Sequence() == "1v,2v" && Fronts.Count == 2 && at.Task.Contains("<scan:Duplex>false</scan:Duplex>"),
            Sequence()
        );
        BothSides = true;
        Func<bool> adjustable = () =>
        {
            OpenSettings(SectionScanning);
            Preview.UpdateLayout();
            bool present = Children<CheckBox>(Preview).Any(x => x.IsVisible && x.Content as string == "Beide Seiten scannen");
            if (present)
                Photo(Preview, o + @"\n4.png");
            Preview.Close();
            return present;
        };
        Ok("the setting is there if the scanner can do it", adjustable());
        WriteConfig(Current());
        Ok("remembered what the scanner can do", File.ReadAllText(ConfigFile).Contains("scannerkann=ebg|localhost:18988"));
        Newer("s");
        Put(o, "v1");
        await ScanFeeder();
        Ok("the setting is missing if it cannot", !adjustable());
    }

    async Task OtherDevicesTest(string o)
    {
        // only flatbed: the feeder button stays disabled until the next scan changes the buttons anyway
        Newer("g");
        Func<string> scheduler = () =>
        {
            UpdateLayout();
            return string.Join(" ", TopButtons().Select(x => x.TranslatePoint(new Point(), this) + "/" + x.ActualWidth));
        };
        string before = scheduler();
        string initially = TopButtonTexts();
        Automatic = true;
        at.CanPause = 300;
        var question = AskCapabilities();
        Ok("asking runs in the background", !question.IsCompleted && TopButtonTexts() == initially);
        await question;
        at.CanPause = 0;
        Ok(
            "late answer: disabled, nothing jumps",
            scheduler() == before && TopButtonTexts().StartsWith("(Einzug scannen"),
            TopButtonTexts()
        );
        await ScanFeeder();
        Ok("feeder scan without a feeder: clear message", Last.Contains("keinen Einzug") && Docs.Count == 0, Last);
        Put(o, "v1");
        await ScanFlatbed(true);
        Ok("only flatbed: scanned", Docs.Count == 1 && at.Task.Contains(">Platen<"), Sequence());
        Photo(this, o + @"\n5.png");
        Clear();
        Draw();
        var present = Buttons(this).Where(x => x.IsVisible).Select(x => x.Content as string).ToArray();
        Ok(
            "only flatbed: only the flatbed button left",
            present.Contains("Vom Glas scannen") && !present.Contains("Einzug scannen"),
            string.Join("|", present)
        );
        Ok("printer checked: only flatbed", ScannerCheck("localhost:18988") == "✓ Glas", ScannerCheck("localhost:18988"));

        // not reachable or without a usable answer: like a simplex feeder
        Newer(null);
        await AskCapabilities();
        Ok("no answer: as before", TopButtonTexts() == "Einzug scannen* | Vom Glas scannen | PDF öffnen", TopButtonTexts());
        Put(o, "v1", "v2");
        await ScanFeeder();
        Ok("no answer: scanned simplex", Sequence() == "1v,2v" && Fronts.Count == 2 && !at.Task.Contains("Duplex"), Sequence());
        Newer("s");
        Choice = "localhost:1";
        Device = null;
        await AskCapabilities();
        Ok(
            "not reachable: silent",
            Last == "" && TopButtonTexts() == "Einzug scannen* | Vom Glas scannen | PDF öffnen",
            TopButtonTexts()
        );
        Choice = "";
        Automatic = false;
    }

    async Task DuplicateTest(string o)
    {
        Newer("s");
        Put(o, "b1", "b3", "b1", "b3");
        await ScanFeeder();
        await WaitFor(() => Docs[0].Pages.All(s => s.Content != null) && Duplicates == 2);
        var s4 = Docs[0].Pages.ToArray();
        Ok("note without the document if it is the same", Duplicate(s4[2]) == "Doppelt? Wie Seite 1", Duplicate(s4[2]));
        Width = 900;
        Photo(this, o + @"\n6.png");
        Width = 1200;
        var f = CompareDuplicates(null);
        f.UpdateLayout();
        Func<string> position = () => Texts(f).First(x => x.StartsWith("Doppelt?"));
        Ok("comparison: both side by side", Children<Image>(f).Count() == 2 && position() == "Doppelt? 1 von 2", position());
        Photo(f, o + @"\n7.png");
        f.Width = 900;
        Photo(f, o + @"\n8.png");
        PressKey(f, Key.B);
        Ok(
            "keep both: note gone, on to the next",
            Duplicates == 1 && s4.All(x => !x.Omitted) && position() == "Doppelt? 1 von 1",
            position()
        );
        PressKey(f, Key.Delete);
        Ok("right one omitted, window closed", s4[3].Omitted && !s4[1].Omitted && Duplicates == 0 && !f.IsVisible, Sequence());
        Undo();
        Ok("back: note there again", Duplicates == 1 && !s4[3].Omitted, Duplicates);
        Undo();
        Ok("back: „Beide behalten“, too", Duplicates == 2, Duplicates);
        f = CompareDuplicates(s4[3]);
        Buttons(f)
            .First(x => x.Content as string == "Diese weglassen")
            .RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Ok("left one omitted, then the other", s4[1].Omitted && !s4[3].Omitted && f.IsVisible && Duplicates == 1, Sequence());
        PressKey(f, Key.Escape);
        Ok("Esc closes", !f.IsVisible && Duplicates == 1);
        Split(s4[2]);
        Ok("another document is named", Duplicate(s4[2]) == "Doppelt? Wie Dokument 1, Seite 1", Duplicate(s4[2]));
        KeepBoth(s4[2]);
        Last = "";
        Ok("no duplicates: no window", CompareDuplicates(null) == null);
    }

    async Task TagsTest(string o)
    {
        Newer("s");
        Service.Lists = new[] { "tags", "document_types", "correspondents" }.ToDictionary(
            x => x,
            x => new SortedDictionary<string, int>(StringComparer.CurrentCultureIgnoreCase)
        );
        int number = 0;
        foreach (var x in new[] { "Auto", "Rechnung", "Steuern", "Wohnung", "Autobahn" })
            Service.Lists["tags"][x] = ++number;
        await Open(o + @"\v.pdf", ImportKind.Finished);
        var d = Docs[0];
        Func<string, string> offer = text =>
            string.Join(",", TagSuggestions(d, text).Select(x => (x.Item2 ? "+" : "") + x.Item1));
        Ok("suggestions: matching starts first, the new one last", offer("ung") == "Rechnung,Wohnung,+ung", offer("ung"));
        Ok("suggestions: exact match first, not again as new", offer("auto") == "Auto,Autobahn", offer("auto"));
        Func<TextBox> field = () => Children<TextBox>(this).First(x => x.IsVisible && Equals(x.Tag, Tuple.Create(d, "tags")));
        Action<string, Key> typing = (text, k) =>
        {
            field().Text = text;
            field()
                .RaiseEvent(
                    new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(this), 0, k)
                    {
                        RoutedEvent = Keyboard.PreviewKeyDownEvent,
                    }
                );
        };
        UpdateLayout();
        typing("woh", Key.Enter);
        Ok("typed and Enter", string.Join(",", d.Tags) == "Wohnung", string.Join(",", d.Tags));
        typing("Garten", Key.Enter);
        Ok("new tag without a dialog", string.Join(",", d.Tags) == "Wohnung,Garten", string.Join(",", d.Tags));
        typing("GARTEN", Key.Enter);
        Ok("not twice", d.Tags.Count == 2, string.Join(",", d.Tags));
        Width = 900;
        Photo(this, o + @"\n9.png");
        Width = 1200;
        UpdateLayout();
        typing("", Key.Back);
        Ok("backspace removes the last one", string.Join(",", d.Tags) == "Wohnung", string.Join(",", d.Tags));
        typing("xyz", Key.Escape);
        Ok("Esc discards what was typed", d.Tags.Count == 1 && field().Text == "", field().Text);
        Ok("nothing stays open", !menuOpen);
        Service.Lists = null;
    }

    async Task KeysTest(string o)
    {
        Newer("s");
        Put(o, "v1", "v2", "v3");
        MainStep();
        await WaitFor(() => !IsScanning && Docs.Count == 1);
        Ok("F5 at the start: scan feeder", Sequence() == "1v,2v,3v", Sequence());
        selected.Add(Docs[0].Pages[1]);
        SplitHere();
        Ok("Ctrl+T: before the marked page", Sequence() == "1v | 2v,3v", Sequence());
        pageUnderMouse = Docs[1].Pages[1];
        SplitHere();
        Ok("Ctrl+T: before the page under the mouse", Sequence() == "1v | 2v | 3v", Sequence());
        pageUnderMouse = null;
        SplitHere();
        Ok("Ctrl+T without a page: nothing", Sequence() == "1v | 2v | 3v", Sequence());
        Undo();
        var f = OpenPreview(Docs[1].Pages[1]);
        PressKey(f, Key.T);
        Ok("T in the large view", Sequence() == "1v | 2v | 3v", Sequence());
        f.Close();
        int before = Directory.GetFiles(TargetFolder, "*.pdf").Length;
        MainStep();
        await WaitFor(() => Docs.Count == 0);
        Ok(
            "F5 afterwards: save",
            Docs.Count == 0 && Directory.GetFiles(TargetFolder, "*.pdf").Length == before + 3,
            TopButtonTexts()
        );
        await Open(o + @"\v.pdf", ImportKind.Finished);
        Last = "";
        ClearAll();
        Ok("clear all without asking", Docs.Count == 0 && Last == "", Last);
        Undo();
        Ok("and there again", Docs.Count == 1 && Docs[0].Pages.Count == 3, Image());
    }
}
