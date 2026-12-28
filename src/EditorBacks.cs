// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Interleave backs, and the imports at the top right
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

public partial class Editor
{
    // What "Rückseiten einsortieren" would touch right now; null = selection does not fit
    protected Page[] ToInterleave()
    {
        if (selected.Count == 0 || IsScanning)
            return null;
        // hidden blank pages count, too, otherwise the pairs do not match
        var whole = new HashSet<string>(selected.Select(x => x.Source).Distinct().Where(ImportMarked));
        return workspace.Interleavable(
            workspace
                .Pages.Where(x =>
                    selected.Contains(x) || filter == Filter.WithoutOmitted && x.Omitted && whole.Contains(x.Source)
                )
                .ToArray()
        );
    }

    public void InterleaveSelection()
    {
        Interleave(ToInterleave());
    }

    // Once more reverses the backs
    void Interleave(Page[] pairs)
    {
        if (pairs == null)
            return;
        Remember(Lang.T("Back pages sorted in"));
        workspace.Interleave(pairs);
        interleaved = workspace.Stack; // so that "Rückseiten umdrehen" is in the menu
        Draw();
        Report(Lang.T("Each back page is now behind its front page. If they are wrong: “⋯” → “Reverse back pages”."));
    }

    void InterleaveMenuItem(ContextMenu menu, Page[] pairs, Action action)
    {
        if (pairs == null)
            return;
        var lies = workspace.Lies(pairs);
        bool already = lies == PageOrder.Flipped || lies == PageOrder.Same;
        DocMenuItem(
            menu,
            "\uE8AB",
            already ? Lang.T("Reverse back pages") : Lang.T("Sort in back pages"),
            !IsScanning,
            action
        ).ToolTip = already
            ? Lang.T("If they are with the wrong sheets: assign them in reverse order. “Undo” restores the old order")
            : Lang.T(
                "All front pages come first, then all back pages: put each back page behind its front page. “Undo” restores the old order"
            );
    }

    // For the stack whose backs were just sorted in. If it is already split, this changes several documents, and the text says so
    bool FlipMenuItem(ContextMenu menu, Doc d)
    {
        if (IsScanning || busy || !BacksReversible())
            return false;
        var touched = workspace.LastBacks().Select(workspace.DocOf).Distinct().ToArray();
        if (!touched.Contains(d))
            return false;
        var numbers = touched.Select(x => Docs.IndexOf(x) + 1).ToArray();
        DocMenuItem(
            menu,
            "\uE8AB",
            numbers.Length == 1
                ? Lang.T("Reverse back pages")
                : Lang.T("Reverse back pages, documents {0} to {1}", numbers.Min(), numbers.Max()),
            true,
            ReverseBacks
        ).ToolTip = Lang.T("If they are with the wrong sheets: assign them in reverse order. “Undo” restores the old order");
        return true;
    }

    // Backs were just interleaved automatically, reversing still works
    bool BacksReversible()
    {
        return interleaved > 0 && interleaved == workspace.Stack && workspace.LastBacks().Count > 1;
    }

    // Imports alternate between light and dark, to tell them apart without bright colors
    static void ColorImport(Border chip, TextBlock text, string source)
    {
        bool dark = (ImportNumber(source) + (source.EndsWith("Scan") ? 1 : 0)) % 2 == 0;
        chip.Background = dark ? Hue("#414B5A") : Brushes.White;
        chip.BorderBrush = Hue("#414B5A");
        chip.BorderThickness = new Thickness(1);
        text.Foreground = dark ? Brushes.White : Hue("#1B2430");
    }

    static int ImportNumber(string source)
    {
        int number;
        return int.TryParse(source.Split('.')[0], out number) ? number : 0; // old backups do not know the source
    }

    // Only what is visible can be marked
    bool ImportMarked(string source)
    {
        var pages = Docs.SelectMany(Shown).Where(x => x.Source == source).ToArray();
        return pages.Length > 0 && pages.All(selected.Contains);
    }

    // A click marks all pages of this import, another one removes the mark. Several imports work together
    public void SelectImport(string source)
    {
        var pages = Docs.SelectMany(Shown).Where(x => x.Source == source).ToArray();
        if (ImportMarked(source))
            selected.ExceptWith(pages);
        else
            selected.UnionWith(pages);
        Keyboard.Focus(this);
        Draw();
    }

    void ShowImports()
    {
        imports.Children.Clear();
        // Imports of which nothing is left disappear
        var present = workspace
            .Pages.Where(x => x.Source != "")
            .GroupBy(x => x.Source)
            .Where(g => g.Any(x => !x.Omitted))
            .OrderBy(g => ImportNumber(g.Key))
            .ThenBy(g => g.Key)
            .ToArray();
        if (present.Length == 0)
            return;
        imports.Children.Add(FieldLabel(Lang.T("Imports")));
        foreach (var x in present)
        {
            string source = x.Key;
            bool on = ImportMarked(source);
            int gone = x.Count(y => y.Omitted);
            var button = AddButton(
                imports,
                "",
                Lang.T("Select all pages from {0}, several imports are possible", source)
                    + (gone > 0 ? "\n" + Lang.T("{0} pages, {1} of them left out", x.Count(), gone) : ""),
                () => SelectImport(source)
            );
            var text = new TextBlock { Text = source + " (" + (x.Count() - gone) + ")", FontSize = 12.5 };
            var content = new Border
            {
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(7, 1, 7, 1),
                Child = text,
            };
            ColorImport(content, text, source);
            button.Content = new Border
            {
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(2),
                BorderBrush = on ? Hue("#2F6FDE") : Brushes.Transparent,
                Padding = new Thickness(1),
                Child = content,
            };
            Flat(button).Padding = new Thickness(0);
            button.Margin = new Thickness(0, 0, 2, 0);
            button.Focusable = false;
            button.IsEnabled = !IsScanning && !asList;
        }
    }
}
