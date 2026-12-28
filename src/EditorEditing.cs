// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Split, join, move, omit and select
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;

public partial class Editor
{
    Page[] Shown(Doc d)
    {
        return d.Pages.Where(x => !Hidden(x)).ToArray();
    }

    // There must be another visible page before this one, otherwise a seemingly empty document would result
    bool Splittable(Doc d, Page s)
    {
        return d.Pages.TakeWhile(x => x != s).Any(x => !x.Omitted || !Hidden(x));
    }

    // Reverse the order of the marked pages, separately per document
    public void InvertSelection()
    {
        var pages = Selection;
        if (!Reversible(pages))
            return;
        Remember(Lang.T("Order reversed"));
        workspace.Reverse(pages);
        Draw();
        Report(Lang.T("Reversed the order of {0} pages. Click again to restore it.", pages.Length));
    }

    bool Reversible(Page[] pages)
    {
        return Docs.Any(d => d.Pages.Count(pages.Contains) > 1);
    }

    // Page that s swaps places with when shifting: -1 = forward, 1 = back. null = no further
    Page Neighbor(Page s, int direction)
    {
        var d = workspace.DocOf(s);
        for (int i = d.Pages.IndexOf(s) + direction; i >= 0 && i < d.Pages.Count; i += direction)
            if (!d.Pages[i].Omitted || !Hidden(d.Pages[i]))
                return d.Pages[i];
        return null;
    }

    public void Shift(Page s, int direction)
    {
        var neighbor = Neighbor(s, direction);
        if (neighbor == null || IsScanning)
            return;
        Remember(Lang.N("{0} page moved", "{0} pages moved", 1));
        workspace.Reverse(new[] { s, neighbor });
        Draw();
    }

    public void ReverseBacks()
    {
        if (workspace.LastBacks().Count == 0)
            return;
        Remember(Lang.T("Back pages reversed"));
        workspace.ReverseBacks();
        Draw();
        Report(Lang.T("Back pages assigned in reverse order. Click again to restore it."));
    }

    public void Split(Page s)
    {
        if (workspace.DocOf(s).Pages[0] == s)
            return;
        Remember(Lang.T("Split"));
        workspace.Split(s);
        Draw();
    }

    // Ctrl+T: before every marked page, otherwise before the one under the mouse. In the list before the page beside it
    public void SplitHere()
    {
        if (asList)
        {
            SplitShownPage();
            return;
        }
        var pages = selected.Count > 0 ? Selection : new[] { pageUnderMouse };
        if (!SplitBefore(pages))
            Report(Lang.T("To split, point at the first page of the new document or select it."));
    }

    protected bool SplitBefore(Page[] pages)
    {
        // Omitted ones stay with the page before them, otherwise documents without content would result
        pages = pages
            .Where(x => x != null && !x.Omitted && workspace.DocOf(x) != null && Splittable(workspace.DocOf(x), x))
            .ToArray();
        if (pages.Length == 0)
            return false;
        Remember(Lang.T("Split"));
        foreach (var x in pages)
            workspace.Split(x);
        selected.Clear();
        Draw();
        if (pages.Length > 1)
            Report(Lang.T("Split up, {0} more documents.", pages.Length));
        return true;
    }

    // Ctrl+J: the document under the mouse or with selected pages goes to the end of the one before it.
    // With Shift its pages become the back pages of that one
    protected void JoinHere(bool asBacks)
    {
        if (asList || IsScanning)
            return;
        var d = selected.Count > 0 ? workspace.DocOf(Selection[0]) : underMouse;
        if (d == null || Docs.IndexOf(d) < 1)
        {
            Report(Lang.T("To join, point at the second document or select a page of it."));
            return;
        }
        if (!asBacks)
            AppendAtEnd(d);
        else if (FrontFor(d).Length > 0)
            AsBacks(d);
        else
            Report(
                Lang.T("These cannot be the back pages: the number of pages does not match, or the document has been changed.")
            );
    }

    // Ctrl+arrow: the selected pages, otherwise the one under the mouse
    protected void RotateHere(int angle)
    {
        if (asList)
            return;
        var pages = selected.Count > 0 ? Selection : new[] { pageUnderMouse };
        Rotate(pages.Where(x => x != null && workspace.DocOf(x) != null).ToArray(), angle, null);
    }

    public void Merge(Doc d)
    {
        if (Docs.IndexOf(d) < 1)
            return;
        Remember(Lang.T("Joined"));
        workspace.JoinWithPrevious(d);
        Draw();
    }

    public void Omit(params Page[] pages)
    {
        if (pages.Length == 0)
            return;
        bool gone = pages.Any(x => !x.Omitted);
        Remember(
            gone
                ? Lang.N("{0} page left out", "{0} pages left out", pages.Length)
                : Lang.N("{0} page kept", "{0} pages kept", pages.Length)
        );
        foreach (var s in pages)
        {
            s.Omitted = gone;
            if (s.Content == null)
                ReadText(s);
        }
        Draw();
    }

    // Remove completely. Without asking, because "Rückgängig" brings them back
    public void Delete(Page[] pages)
    {
        if (pages.Length == 0 || IsScanning)
            return;
        if (
            Backs > 0
            && Fronts.Any(pages.Contains)
            && !Ask(
                Lang.T(
                    "No back pages possible afterwards\n\nThe back pages of this stack are still missing. If you delete a front page, they no longer match. “Leave out” works even now."
                ),
                Lang.T("Delete anyway")
            )
        )
            return;
        Remember(Lang.N("{0} page deleted", "{0} pages deleted", pages.Length));
        workspace.Delete(pages);
        Unsaved = Docs.Any(d => !d.IsSent);
        Draw();
        Report(Lang.N("{0} page deleted. “Undo” brings it back.", "{0} pages deleted. “Undo” brings them back.", pages.Length));
    }

    public Page[] OmittedPages
    {
        get { return workspace.Pages.Where(x => x.Omitted).ToArray(); }
    }

    // Selected pages into a document of their own
    public void IntoNew(Page[] pages)
    {
        if (pages.Length == 0)
            return;
        var d = workspace.DocOf(pages[0]);
        if (pages.All(d.Pages.Contains) && WithoutRest(d, pages))
        {
            Report(Lang.T("These pages already are a document of their own."));
            return;
        }
        Remember(Lang.T("Put into a document of their own"));
        workspace.IntoNew(WithHidden(pages));
        selected.Clear();
        Draw();
    }

    // Every selected page becomes a document of its own
    public void SplitUp(Page[] pages)
    {
        int before = Docs.Count;
        if (!workspace.SplitUp(pages, () => Remember(Lang.T("Split"))))
        {
            Report(Lang.T("There is nothing to split up here."));
            return;
        }
        selected.Clear();
        Draw();
        Report(Lang.T("Split up, {0} more documents.", Docs.Count - before));
    }

    // Would at most hidden omitted pages remain without these pages?
    bool WithoutRest(Doc d, Page[] pages)
    {
        return d.Pages.All(x => pages.Contains(x) || x.Omitted && Hidden(x));
    }

    // If everything visible of a document comes along, so does what is hidden. Otherwise a seemingly empty one would remain
    Page[] WithHidden(Page[] pages)
    {
        return Docs.SelectMany(d =>
            {
                bool everything = d.Pages.Any(pages.Contains) && WithoutRest(d, pages);
                return d.Pages.Where(x => everything || pages.Contains(x));
            })
            .ToArray();
    }

    protected readonly HashSet<Page> selected = new HashSet<Page>();
    Page last;
    Doc underMouse;
    protected Page pageUnderMouse;
    public Page[] Selection
    {
        get { return Docs.SelectMany(d => d.Pages).Where(selected.Contains).ToArray(); }
    }

    // range = Shift: everything from the last selected one up to here
    public void Choose(Page s, bool section)
    {
        var a = Docs.SelectMany(d => d.Pages).ToList();
        int i = a.IndexOf(s);
        int k = section && last != null ? a.IndexOf(last) : -1;
        if (k >= 0)
            foreach (var x in a.Skip(Math.Min(i, k)).Take(Math.Abs(i - k) + 1))
                selected.Add(x);
        else
        {
            if (!selected.Remove(s))
                selected.Add(s);
            last = s;
        }
        Keyboard.Focus(this);
        Draw();
    }

    // Ctrl+A: first the box under the mouse, the second time everything
    public void SelectAll(Doc d)
    {
        if (Docs.Count == 0)
            return;
        if (d == null || !Docs.Contains(d))
            d = Docs.FirstOrDefault(x => x.Pages.Contains(last)) ?? Docs[0];
        if (WhollySelected(d))
        {
            SelectEverything();
            return;
        }
        selected.Clear();
        selected.UnionWith(d.Pages);
        last = Shown(d).FirstOrDefault();
        Draw();
    }

    bool EverythingSelected
    {
        get { return selected.Count > 0 && Docs.All(d => Shown(d).All(selected.Contains)); }
    }

    // The button: a second click clears the selection again
    void ToggleEverything()
    {
        if (EverythingSelected)
            SelectNothing();
        else
            SelectEverything();
    }

    void SelectEverything()
    {
        foreach (var x in Docs)
            selected.UnionWith(x.Pages);
        if (!asList)
            Keyboard.Focus(this);
        Draw();
    }

    bool WhollySelected(Doc d)
    {
        var pages = Shown(d);
        return pages.Length > 0 && pages.All(selected.Contains);
    }

    public void SelectBox(Doc d)
    {
        if (WhollySelected(d))
            selected.ExceptWith(d.Pages);
        else
        {
            selected.UnionWith(d.Pages);
            last = Shown(d).FirstOrDefault();
        }
        Keyboard.Focus(this);
        Draw();
    }

    public void SelectNothing()
    {
        if (selected.Count == 0)
            return;
        selected.Clear();
        Draw();
    }

    Page[] allChosen; // everything that was there when everything was selected, otherwise null

    // Everything is selected and more pages arrive while scanning or loading: they are selected, too
    void SelectArriving()
    {
        if (IsScanning && allChosen != null && allChosen.All(selected.Contains))
            selected.UnionWith(Docs.SelectMany(Shown));
        allChosen = EverythingSelected ? Docs.SelectMany(Shown).ToArray() : null;
    }

    void ShowSelection()
    {
        SelectArriving();
        selected.IntersectWith(Docs.SelectMany(Shown)); // what is not visible is not selected either
        var a = Selection;
        bool visible = a.Length > 0 && !(asList && IsScanning); // nothing in the list works while scanning
        selectionBar.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        ShowHeaderCheck();
        if (!visible)
            return;
        selectionText.Text = asList
            ? Lang.N("{0} document selected", "{0} documents selected", Docs.Count(DocSelected))
            : Lang.N("{0} page selected", "{0} pages selected", a.Length);
        selectionOmit.Content = a.All(x => x.Omitted) ? Lang.T("Keep") : Lang.T("Leave out");
        // While scanning only what leaves the pages where they are. Straightening is in the menu otherwise
        ShowButton(selectionStop, IsScanning, true, loading != null ? Lang.T("Cancel") : Lang.T("Stop"), "#B8323F");
        ShowButton(selectionApart, IsScanning && apartButton.Visibility == Visibility.Visible, false, ApartText);
        selectionStraight.Visibility = IsScanning ? Visibility.Visible : Visibility.Collapsed;
        selectionStraight.Content = a.All(x => x.Before != null) ? Lang.T("Undo straightening") : Lang.T("Straighten");
        foreach (var x in onlyAfterScanning)
            x.Visibility = IsScanning || asList ? Visibility.Collapsed : Visibility.Visible;
        selectionDelete.Visibility = IsScanning ? Visibility.Collapsed : Visibility.Visible;
        selectionRotate.Visibility = selectionOmit.Visibility = asList ? Visibility.Collapsed : Visibility.Visible;
        selectionEdit.Visibility = selectionSave.Visibility = asList ? Visibility.Visible : Visibility.Collapsed;
        selectionSend.Visibility = asList && Service.Ready ? Visibility.Visible : Visibility.Collapsed;
        ShowSelectionSingle();
    }

    // before = null: to the end. If s belongs to the selection, the whole selection comes along
    public void Move(Page s, Doc target, Page before)
    {
        var pages = selected.Contains(s) ? Selection : new[] { s };
        if (pages.Length == 1 && s == before)
            return;
        Remember(Lang.N("{0} page moved", "{0} pages moved", pages.Length));
        workspace.Move(WithHidden(pages), target, before);
        Draw();
    }
}
