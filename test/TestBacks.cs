// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Interleave backs: selection, several imports, reversing, fronts from a PDF
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

partial class T
{
    // Really click a button in the window; false = not there or disabled
    bool Click(string text)
    {
        UpdateLayout();
        var k = Buttons(this).FirstOrDefault(x => x.IsVisible && x.IsEnabled && x.Content as string == text);
        if (k != null)
            k.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        // otherwise in the menu ⋯ of the selection
        return k != null || selected.Count > 0 && Pick(SelectionMenu(null), text);
    }

    // The fronts already exist as a PDF, the backs are scanned as a stack of their own
    async Task PdfAndStackTest(string o)
    {
        Clear();
        selected.Clear();
        await Open(o + @"\v.pdf", ImportKind.Finished);
        Put(o, "r1", "r2", "r3");
        await ScanFeeder();
        var pdf = workspace.Pages.Where(x => x.Source == "1. PDF").ToArray();
        var scan = workspace.Pages.Where(x => x.Source == "1. Scan").ToArray();
        Ok("stack after the PDF: a document of its own", Docs.Count == 2 && pdf.Length == 3 && scan.Length == 3, Sequence());
        Func<Page[], bool> lies = expected => workspace.Pages.SequenceEqual(expected);
        SelectImport("1. PDF");
        Ok("only the PDF marked: no interleaving", ToInterleave() == null);
        SelectImport("1. Scan");
        Ok(
            "PDF and stack: interleaved",
            Click("Rückseiten einsortieren") && lies(new[] { pdf[0], scan[2], pdf[1], scan[1], pdf[2], scan[0] }),
            Sequence()
        );
        Photo(this, o + @"\h4.png");
        Ok("  so no backs are missing any more", Fronts.Count == 0, Fronts.Count);
        Ok(
            "PDF and stack: reversed",
            Click("Rückseiten umdrehen") && lies(new[] { pdf[0], scan[0], pdf[1], scan[1], pdf[2], scan[2] }),
            Sequence()
        );
        Undo();
        Undo();
        Ok("  undone", lies(pdf.Concat(scan).ToArray()) && Fronts.Count == 3, Sequence());
        selected.Clear();
        Clear();
    }
}
