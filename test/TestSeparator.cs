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
        SeparatorSheet.Write(pdf);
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

    // Two parts side by side: feeder = scanning a stack from one side, otherwise everything else
    async Task SeparatorTest(string o, bool feeder)
    {
        try
        {
            TargetFolder = Directory.CreateDirectory(o + (feeder ? @"\targetf" : @"\targets")).FullName;
            OpenFolderAfter = false;
            SavingIsMain = true;
            sep = feeder ? "sepf" : "sep"; // files of its own, the other part runs at the same time
            SheetImage(o, sep);
            Lang.Choose("en");
            SheetImage(o, sep + "-en");
            Lang.Choose("");
            at = new FakeScanner(feeder ? 18989 : 18987) { Pause = 30 };
            if (feeder)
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
