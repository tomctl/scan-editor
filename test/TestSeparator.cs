// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Separator sheets: print, recognize also when scanned badly, and split a stack with them, from one and from both sides and from a PDF
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using GD = System.Drawing;

partial class T
{
    // As it comes out of a scanner: turned, gray paper, dust, and saved again
    static void AsScanned(string file, string destinationPath, float angle, double scale)
    {
        using (var b = new GD.Bitmap(file))
        using (var z = new GD.Bitmap((int)(b.Width * scale), (int)(b.Height * scale), GD.Imaging.PixelFormat.Format24bppRgb))
        {
            using (var g = GD.Graphics.FromImage(z))
            {
                g.Clear(GD.Color.FromArgb(236, 235, 230));
                g.InterpolationMode = GD.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.TranslateTransform(z.Width / 2f, z.Height / 2f);
                g.RotateTransform(angle);
                g.ScaleTransform(0.96f, 0.96f);
                g.TranslateTransform(-z.Width / 2f, -z.Height / 2f);
                g.DrawImage(b, 0, 0, z.Width, z.Height);
                g.ResetTransform();
                var random = new Random(5);
                for (int i = 0; i < 1500; i++)
                    g.FillRectangle(GD.Brushes.Gray, random.Next(z.Width), random.Next(z.Height), 2, 2);
            }
            Rotation.Jpeg(z, destinationPath);
        }
    }

    string sep;

    void SheetImage(string o, string name)
    {
        string pdf = o + "\\" + name + ".pdf";
        SeparatorSheet.Write(pdf, new string[0]);
        using (var r = new PdfReader(pdf))
        {
            Ok("sheet " + name + ": one page", r.Count == 1, r.Count);
            r.Page(0, o + "\\" + name + ".jpg");
        }
    }

    async Task AllRead()
    {
        await WaitFor(() => !images.Pending(workspace.Pages) && !texts.Pending(workspace.Pages));
        await Task.Delay(200);
        await WaitFor(() => !DrawDue);
    }

    // Three parts side by side: feeder = scanning a stack from one side, own = sheets of the user's own, otherwise everything else
    async Task SeparatorTest(string o, bool feeder, bool own)
    {
        try
        {
            TargetFolder = Directory
                .CreateDirectory(
                    o
                        + (
                            own ? @"\targeto"
                            : feeder ? @"\targetf"
                            : @"\targets"
                        )
                )
                .FullName;
            OpenFolderAfter = false;
            SavingIsMain = true;
            sep =
                own ? "sepo"
                : feeder ? "sepf"
                : "sep"; // files of its own, the other part runs at the same time
            SheetImage(o, sep);
            Lang.Choose("en");
            SheetImage(o, sep + "-en");
            Lang.Choose("");
            at = new FakeScanner(
                own ? 18985
                : feeder ? 18989
                : 18987
            )
            {
                Pause = 30,
            };
            if (own)
            {
                OwnLogic();
                await OwnSheets(o);
            }
            else if (feeder)
                await SheetsOneSide(o);
            else
            {
                await Task.Run(() => SheetLogic(o));
                await SheetsBothSides(o);
                await SheetsInPdf(o);
                await SheetsAndUser(o);
            }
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

    static void SheetLogic(string o)
    {
        foreach (string name in new[] { "sep", "sep-en" })
        foreach (float angle in new[] { 0f, 180f, 1.5f, -2f, 178f })
        foreach (double scale in new[] { 1, 0.5 })
        {
            string z = o + @"\bad.jpg";
            AsScanned(o + "\\" + name + ".jpg", z, angle, scale);
            string text = Suggestion.Read(z);
            Ok("recognized: " + name + ", " + angle + "°, " + 300 * scale + " dpi", SeparatorSheet.Is(text), text);
        }
        Ok(
            "letters are none",
            !SeparatorSheet.Is(Suggestion.Read(o + @"\b1.jpg")) && !SeparatorSheet.Is(null) && !SeparatorSheet.Is("")
        );
        Ok("mentioning it is not enough", !SeparatorSheet.Is("Trennblatt A4, 100 Stück"));
        Ok(
            "nor a longer text about it",
            !SeparatorSheet.Is("Scan-Editor: Trennblatt. " + string.Concat(Enumerable.Repeat("Es wird dazwischen gelegt. ", 40)))
        );
    }

    async Task SheetsOneSide(string o)
    {
        Newer("s");
        at.Pause = 400; // some are read while scanning, the last ones afterwards
        Put(o, sep, "b1", "b2", sep, "b3", sep + "-en", "b4", sep);
        await ScanFeeder();
        await AllRead();
        Ok("one side: split at every sheet", Sequence() == "-1v,2v,3v,-4v | 5v,-6v | 7v,-8v", Sequence());
        UpdateLayout();
        Ok("  the tile says what it is", Children<TextBlock>(view).Any(x => x.Text == "Trennblatt\nwird weggelassen"));
        Photo(this, o + @"\w5.png");
        Ok("  nothing is reported as a duplicate", Duplicates == 0, Duplicates);
        Ok("  all sheets still wait for their backs", Fronts.Count == 8, Fronts.Count);
        at.Pause = 30;
        Put(o, "r1", "r3", "r1", "r3", "r1", "r1", "r3", "r1");
        await ScanBacks();
        await AllRead();
        Ok(
            "  every back goes to its front, also behind a sheet",
            Sequence() == "-1v,-1h,2v,2h,3v,-3h,-4v,-4h | 5v,5h,-6v,-6h | 7v,7h,-8v,-8h" && Backs == 0 && Last == "",
            Sequence() + " " + Last
        );
        Answer.Enqueue(true);
        Undo();
        Ok("undo: first the back pages", Sequence() == "-1v,2v,3v,-4v | 5v,-6v | 7v,-8v", Sequence());
        Undo();
        Ok("  then all splits at once, the sheets stay left out", Sequence() == "-1v,2v,3v,-4v,5v,-6v,7v,-8v", Sequence());
        Redo();
        Ok("  redo splits again", Docs.Count == 3, Sequence());
        Undo();
        Answer.Enqueue(true);
        Undo();
        Ok("  then the scan", Docs.Count == 0, Sequence());

        // Everything is only read after scanning
        Newer("s");
        at.Pause = 0;
        Put(o, "b1", sep, "b3", sep, "b4");
        await ScanFeeder();
        await AllRead();
        Ok("fast scanner: the same", Sequence() == "1v,-2v | 3v,-4v | 5v", Sequence());
        Undo();
        Ok("  one undo for all splits", Sequence() == "1v,-2v,3v,-4v,5v", Sequence());

        // Blank front, printed back
        Newer("s");
        Put(o, "b1", sep, "r1", "b3");
        await ScanFeeder();
        await AllRead();
        Put(o, "r1", "b4", "r1", "r1");
        await ScanBacks();
        await AllRead();
        Ok("blank front after a sheet belongs to the new document", Sequence() == "1v,-1h,-2v,-2h | -3v,3h,4v,-4h", Sequence());

        // The sheet was put in the wrong way round
        Newer("s");
        Put(o, "b1", "r1", "b3");
        await ScanFeeder();
        Put(o, "r1", sep, "r1");
        await ScanBacks();
        await AllRead();
        Ok("sheet turned over: found on the back", Sequence() == "1v,-1h,-2v,-2h | 3v,-3h", Sequence());

        // Forgot to turn the stack over: the sheet must not take a printed front with it
        Newer("s");
        Put(o, "b1", "b2", sep, "b4");
        await ScanFeeder();
        await AllRead();
        Answer.Enqueue(true);
        Put(o, "b1", "b2", sep, "b4");
        await ScanBacks();
        await AllRead();
        Ok(
            "not turned over: printed fronts stay",
            Docs.SelectMany(d => d.Visible).Count(x => x.Text.EndsWith("vorne")) == 3,
            Sequence()
        );
        Answer.Clear();

        // Two in a row, and every sheet its own document
        Newer("s");
        at.Pause = 30;
        Put(o, "b1", sep, sep + "-en", "b3");
        await ScanFeeder();
        await AllRead();
        Ok(
            "two sheets in a row: no empty document",
            Sequence() == "1v,-2v,-3v | 4v" || Sequence() == "1v,-2v | -3v,4v",
            Sequence()
        );
        Newer("s");
        at.Pause = 200;
        Put(o, sep, "b1", sep, "b3", "b4");
        var t = ScanFeeder();
        while (Docs.Count == 0)
            await Task.Delay(10);
        apartButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        await t;
        await AllRead();
        Ok(
            "with “Split up right away”: no document of only a sheet",
            Docs.Count == 3 && Docs.All(d => d.Visible.Length == 1) && workspace.Pages.Count() == 5,
            Sequence()
        );

        // A jam right behind the sheet
        Newer("s");
        at.Pause = 30;
        Put(o, "b1", sep, "b3");
        at.CongestedAfter = 2;
        await ScanFeeder();
        await AllRead();
        Ok("jam after a sheet: nothing to split yet", Sequence() == "1v,-2v", Sequence());
        at.Adf = null;
        await ScanFeeder();
        await AllRead();
        Ok("  goes on in a new document", Sequence() == "1v,-2v | 3v", Sequence());
    }

    async Task SheetsBothSides(string o)
    {
        Newer("d");
        at.Pause = 200;
        // the second sheet is printed on used paper, the third one was put in the wrong way round
        Put(o, "b1", "b2", sep, "r1", "b3", "r1", sep, "r3", "b4", "r1", "r1", sep, "b1", "r1");
        await ScanFeeder();
        await AllRead();
        Ok("both sides in one pass", Sequence() == "1v,1h,-2v,-2h | 3v,-3h,-4v,-4h | 5v,-5h,-6v,-6h | 7v,-7h", Sequence());
        at.Pause = 30;
    }

    async Task SheetsInPdf(string o)
    {
        string pdf = o + @"\stack.pdf";
        Pdf.Write(
            new[] { "b1", sep, "r1", "b3", "b2", sep, "b4" }.Select(x => Tuple.Create(o + "\\" + x + ".jpg", 300)).ToList(),
            pdf
        );
        Newer("s");
        await Open(pdf, ImportKind.Finished);
        await AllRead();
        Func<string> pages = () =>
            string.Join(" | ", Docs.Select(d => string.Join(",", d.Pages.Select(x => (x.Omitted ? "-" : "") + (x.Number + 1)))));
        Ok("opened PDF: split, too", pages() == "1,-2,-3 | 4,5,-6 | 7", pages());
        Undo();
        Ok("  one undo joins everything again", pages() == "1,-2,-3,4,5,-6,7", pages());
        Undo();
        Ok("  the next one takes back the PDF", Docs.Count == 0, pages());
    }

    async Task SheetsAndUser(string o)
    {
        Newer("s");
        Put(o, "b1", sep, "b3");
        await ScanFeeder();
        await AllRead();
        var sheet = Docs[0].Pages[1];
        workspace.JoinWithPrevious(Docs[1]);
        Omit(sheet);
        Ok("joined and kept by hand", Sequence() == "1v,2v,3v", Sequence());
        Rotate(sheet, 180, null);
        await AllRead();
        Ok("  stays like that when it is read again", Sequence() == "1v,2v,3v", Sequence());

        // Saving everything before all sheets are found would file documents that belong apart
        Newer("s");
        at.Pause = 0;
        Put(o, sep, "b1", "b2", "b3", "b4", sep, "b1");
        await ScanFeeder();
        await WaitFor2(() => workspace.Pages.Any(x => x.IsSeparator));
        if (texts.Pending(workspace.Pages) || images.Pending(workspace.Pages))
        {
            int before = Docs.Count;
            await Save();
            Ok(
                "saving waits until every page is read",
                Docs.Count >= before && status.Text.StartsWith("Trennblätter"),
                status.Text
            );
        }
        await AllRead();
        foreach (var f in Directory.GetFiles(TargetFolder, "*.pdf"))
            File.Delete(f);
        await Save();
        var files = Directory.GetFiles(TargetFolder, "*.pdf");
        Ok(
            "saved: one PDF per document, without sheets",
            files.Length == 2 && files.Sum(x => PageCount(x)) == 5,
            files.Length + " " + Last
        );

        opened = null;
        var w = OpenSettings(SectionScanning);
        Photo(w, o + @"\n6.png");
        Click(w, "Zum Drucken öffnen");
        Ok("settings: opens the sheet as a PDF", opened != null && File.Exists(opened) && PageCount(opened) == 1, opened);
        w.Close();
    }

    static void OwnLogic()
    {
        Func<string, string, string, bool> fits = SeparatorSheet.Fits;
        Ok("own text: also with spaces and misread letters", fits("Neues Dokument 10", "X\nNEUES  DOKUMENT lO\nY", null));
        Ok("  split into single letters", fits("PATCHT", "P A T C H T", null));
        Ok("  umlauts", fits("Nächster Brief", "nächster Brief", null) && !fits("Nächster Brief", "Nachster Brief", null));
        Ok("  only whole words", !fits("Ende", "Bitte senden an den Kalender", null) && fits("Ende", "Ende.", null));
        Ok("  not in a long letter", !fits("Neues Dokument", "Neues Dokument " + new string('x', 800), null));
        Ok("  too short or empty", !fits("abc", "abc", null) && !fits(" ", "", "") && !fits("***", "***", null));
        Ok("  signs with a meaning in patterns", fits("A+B (neu)", "A+B (neu)", null) && !fits("A.*Z", "Abc Z", null));
        Ok("own code: exactly", fits("AB", null, "x\nAB") && !fits("AB", null, "ABC") && !fits("PATCHT", "", "patcht2"));
        Ok(
            "suggestion: first the code, then what sounds like it, then the first line",
            SeparatorSheet.Suggest("Text hier", "C1\nC2") == "C1"
                && SeparatorSheet.Suggest("Muster GmbH\nTrennseite Archiv", null) == "Trennseite Archiv"
                && SeparatorSheet.Suggest("12\nMuster GmbH", "") == "Muster GmbH"
                && SeparatorSheet.Suggest("", null) == null
                && SeparatorSheet.Suggest(new string('x', 800), null) == null
        );
        Ok("as in the settings", SeparatorSheet.Lines(" a \r\n\r\nb\na").SequenceEqual(new[] { "a", "b" }));
    }

    // With sheets the user already had: only a tiny code, a code with a lot of text, only text
    StackPanel askContent;
    WrapPanel askButtons;

    async Task OwnSheets(string o)
    {
        var codes = MadeCodes(o);
        var tiny = codes.First(x => x.Kind == "QR1" && x.Content == "PATCHT");
        var bars = codes.First(x => x.Kind == "Code128" && x.Content == "ASN00123");
        CodePage(o + @"\o1.jpg", g => DrawCode(g, tiny, 1100, 25, 3));
        CodePage(
            o + @"\o2.jpg",
            g =>
            {
                DrawCode(g, bars, 700, 300, 4);
                using (var font = new GD.Font("Arial", 11))
                    for (int i = 0; i < 30; i++)
                        g.DrawString(
                            "Dieses Blatt trennt zwei Dokumente im Stapel voneinander.",
                            font,
                            GD.Brushes.Black,
                            400,
                            700 + i * 70
                        );
            }
        );
        CodePage(
            o + @"\o3.jpg",
            g =>
            {
                using (var font = new GD.Font("Arial", 40))
                    g.DrawString("Archiv\nNächster Vorgang", font, GD.Brushes.Black, 400, 700);
            }
        );
        Ok(
            "a tiny code at the edge looks blank",
            PageImage.Dark(o + @"\o1.jpg") < PageImage.EmptyLimit,
            PageImage.Dark(o + @"\o1.jpg")
        );

        // Nothing set up yet: nothing happens, and nobody pays for reading codes
        Newer("s");
        Put(o, "b1", "o2", "b3", "o2", "b4");
        await ScanFeeder();
        await AllRead();
        Ok(
            "not known yet: normal pages",
            Sequence() == "1v,2v,3v,4v,5v" && workspace.Pages.All(x => x.Codes == null),
            Sequence()
        );
        Text.Enqueue(null);
        await UseAsSeparator(new[] { Docs[0].Pages[1] });
        Ok("suggests the code", Suggested == "ASN00123", Suggested);
        Ok("  cancelled: nothing changed", Sequence() == "1v,2v,3v,4v,5v" && SeparatorSheet.Own.Length == 0, Sequence());
        Last = "";
        Text.Enqueue("not on it");
        Text.Enqueue("ASN00123");
        await UseAsSeparator(new[] { Docs[0].Pages[1] });
        Ok("  something that is not on the page is refused", Last.StartsWith("Das wurde auf der Seite nicht gefunden"), Last);
        Ok("one click: splits at every one of them", Sequence() == "1v,-2v | 3v,-4v | 5v", Sequence());
        Ok("  says so", status.Text == "2 Trennblätter weggelassen, 2-mal getrennt", status.Text);
        Undo();
        Ok("  one undo for everything", Sequence() == "1v,2v,3v,4v,5v", Sequence());
        await UseAsSeparator(new[] { Docs[0].Pages[1] });
        Ok("  again, now without asking", Sequence() == "1v,-2v | 3v,-4v | 5v", Sequence());
        Text.Enqueue(null);
        await UseAsSeparator(new[] { Docs[0].Pages[0] });
        Ok("clicked on a letter by mistake: cancel", SeparatorSheet.Own.Length == 1 && Docs.Count == 3, Sequence());
        Last = "";
        CodePage(o + @"\o4.jpg", g => g.FillEllipse(GD.Brushes.Black, 500, 500, 900, 900));
        Newer("s");
        Put(o, "o4");
        await ScanFeeder();
        await AllRead();
        await UseAsSeparator(new[] { Docs[0].Pages[0] });
        Ok("only a picture: this one page, without asking", Docs[0].Pages[0].Omitted && Docs[0].Pages[0].IsSeparator, Last);

        // Only this time, for equal sheets in this document
        SeparatorSheet.Own = new string[0];
        Always = false;
        Newer("s");
        Put(o, "b1", "o2", "b3", "o2", "b4");
        await ScanFeeder();
        await AllRead();
        Text.Enqueue("ASN00123");
        Ok(
            "right click on the page",
            Pick(DocMenu(null, Docs[0], Docs[0].Pages[1]), "Als Trennblatt verwenden")
                && !Pick(DocMenu(null, Docs[0]), "Als Trennblatt verwenden")
        );
        await WaitFor(() => Docs.Count > 1);
        Ok("only this time: every equal one here", Sequence() == "1v,-2v | 3v,-4v | 5v", Sequence());
        Ok("  nothing is remembered", SeparatorSheet.Own.Length == 0, SeparatorSheet.Own.Length);
        await Task.Delay(100);
        Newer("s");
        Put(o, "b1", "o2", "b3", "o2", "b4", "b2");
        await ScanFeeder();
        await AllRead();
        Ok("  the next scan stays whole", Docs.Count == 1, Sequence());
        await UseAsSeparator(new[] { Docs[0].Pages[1], Docs[0].Pages[4] });
        Ok("several selected: just these", Sequence() == "1v,-2v | 3v,4v,-5v | 6v", Sequence());
        Undo();
        Ok("  undo", Sequence() == "1v,2v,3v,4v,5v,6v", Sequence());
        SeparatorSheet.Own = new[] { "128" };
        await SeparateOpen(SeparatorSheet.Own);
        Ok(
            "typed something that is not there: says so",
            status.Text.StartsWith("Keins der neuen Kennzeichen") && Docs.Count == 1,
            status.Text
        );
        SeparatorSheet.Own = new[] { "ASN00123" };
        await SeparateOpen(SeparatorSheet.Own);
        Ok("new in the settings: also on open pages", Sequence() == "1v,-2v | 3v,-4v | 5v,6v", Sequence());
        Always = true;
        var ask = SeparatorWindow("PATCHT", out askContent, out askButtons);
        Show(ask);
        ask.UpdateLayout();
        Photo(ask, o + @"\n8.png");
        ask.Close();

        // Settings: several, one per line
        var w = OpenSettings(SectionScanning);
        var field = Children<TextBox>(w).First(x => System.Windows.Automation.AutomationProperties.GetName(x) == "Kennzeichen");
        Ok("settings: what was learned is there", field.Text == "ASN00123", field.Text);
        field.Text = "ASN00123\r\n128";
        Ok("  too short for text: says so", Shows(w, "„128“ ist als Text zu kurz"));
        Photo(w, o + @"\n9.png");
        field.Text = "ASN00123\r\n Nächster Vorgang \r\n\r\nPATCHT";
        Photo(w, o + @"\n7.png");
        opened = null;
        Click(w, "Zum Drucken öffnen");
        Ok("  to print: a page for each", opened != null && PageCount(opened) == 4, opened);
        using (var r = new PdfReader(opened))
            r.Page(2, o + @"\own.jpg");
        Click(w, "Übernehmen");
        Ok(
            "  applied",
            SeparatorSheet.Own.SequenceEqual(new[] { "ASN00123", "Nächster Vorgang", "PATCHT" }),
            string.Join("|", SeparatorSheet.Own)
        );
        SeparatorSheet.Own = new string[0];
        ReadConfig();
        Ok("  and there after a restart", SeparatorSheet.Own.Length == 3, string.Join("|", SeparatorSheet.Own));
        string printed = Suggestion.Read(o + @"\own.jpg");
        Ok("  the printed one is recognized by its text, too", SeparatorSheet.Fits("Nächster Vorgang", printed, null), printed);

        // Straight from the scanner
        foreach (bool upright in new[] { true, false })
        {
            Newer("s");
            SetUpright = upright;
            Put(o, "b1", "o1", "b2", "o3", "b3", "r1", "o2", "b4");
            await ScanFeeder();
            await AllRead();
            Ok(
                "tiny code, text and code with text" + (upright ? "" : ", without setting upright"),
                Sequence() == "1v,-2v | 3v,-4v | 5v,-6v,-7v | 8v",
                Sequence()
            );
        }
        SetUpright = true;
        Rotation.Rotate(o + @"\o3.jpg", o + @"\o5.jpg", 180);
        Rotation.Rotate(o + @"\o1.jpg", o + @"\o7.jpg", 90);
        AsScanned(o + @"\o7.jpg", o + @"\o6.jpg", 1.5f, 1);
        Newer("s");
        Put(o, "b1", "o5", "b2", "o6", "b3");
        await ScanFeeder();
        await AllRead();
        Ok("upside down and sideways", Sequence() == "1v,-2v | 3v,-4v | 5v", Sequence());
        Put(o, "r1", "r1", "r1", "r1", "r1");
        await ScanBacks();
        await AllRead();
        Ok("  back pages still match", Sequence() == "1v,-1h,-2v,-2h | 3v,-3h,-4v,-4h | 5v,-5h", Sequence());

        // After a restart it is still known what the pale pages are
        var js = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        var state = js.Deserialize<SavedState>(js.Serialize(workspace.Accept(0)));
        var again = new Workspace();
        again.BringBack(state, Path.GetDirectoryName(workspace.Pages.First().Jpg), PageImage.Small);
        Ok("saved with the pages", again.Pages.Count(x => x.IsSeparator) == 2 && again.Pages.Any(x => x.Codes == "PATCHT"));
        SeparatorSheet.Own = new string[0];
    }

    static int PageCount(string pdf)
    {
        using (var r = new PdfReader(pdf))
            return r.Count;
    }

    static async Task WaitFor2(Func<bool> f)
    {
        for (int i = 0; i < 2000 && !f(); i++)
            await Task.Delay(5);
    }
}
