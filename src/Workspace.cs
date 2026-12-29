// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// What is being edited: documents, open stack and history. Knows no window, so it can also be used and tested without one
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// How fronts and backs of a stack lie
public enum PageOrder
{
    Own, // rearranged by hand
    AsLoaded,
    Flipped, // the second half are the backs, the last one first
    Same, // the second half are the backs, the first one first
}

public class Workspace
{
    // The image files a page had on the other side of a step. Empty as long as the work on it has not run
    public class PageFiles
    {
        public string Jpg;
        public string Before;

        public void Keep(Page s)
        {
            lock (this)
            {
                Before = s.Before;
                Jpg = s.Jpg;
            }
        }

        public void Take(PageFiles x)
        {
            lock (this)
            {
                Before = x.Before;
                Jpg = x.Jpg;
            }
        }

        // Its own counterpart: once for undo, again for redo. false = nothing had changed
        public bool Swap(Page s)
        {
            lock (this)
            {
                if (Jpg == null)
                    return false;
                string jpg = s.Jpg;
                string before = s.Before;
                s.Jpg = Jpg;
                s.Before = Before;
                Jpg = jpg;
                Before = before;
                return true;
            }
        }
    }

    // A state in the history. Question: ask before taking it back, otherwise null
    public class Step
    {
        public List<DocState> Docs;
        public Page[] Fronts;
        public int Backs;
        public string Question;
        public string What; // name of the step, null in states of older versions
        public bool Cleared; // "Alles leeren" with unsaved pages: stays even after closing
        public string NumberBlock; // numbers of {Zähler} this step used up, see Remembered; null = none or already used
        public Dictionary<Page, PageFiles> Files; // only if the step rotated or straightened pages, otherwise null
    }

    public class DocState
    {
        public Doc Doc;
        public Page[] Pages;
        public bool[] Omitted;
        public string[] Text;
        public bool[] NoDuplicate; // null in states of older versions
        public DocFields Fields; // only if the step changed names or fields, otherwise null

        // plus the settings they were suggested with
        public Suggestion Suggestion;
        public Presets Presets;
    }

    public List<Doc> Docs = new List<Doc>();

    // fronts that can still get backs, also from several stacks, the newest last
    public List<Page> Fronts = new List<Page>();
    public int Backs; // this many backs are already there, counted from the last sheet; 0 = none have to come
    public int Stack; // number of the last stack with backs
    public bool Unsaved;
    public readonly Stack<Step> Elapsed = new Stack<Step>();
    public readonly Stack<Step> TakenBack = new Stack<Step>();

    public IEnumerable<Page> Pages
    {
        get { return Docs.SelectMany(d => d.Pages); }
    }

    // Taken out of the outbox: counts as not sent again, also in the history
    public void NotSent(ICollection<string> items)
    {
        foreach (var d in Docs.Concat(Elapsed.Concat(TakenBack).SelectMany(x => x.Docs).Select(x => x.Doc)))
            if (d.Item != null && items.Contains(d.Item))
            {
                d.Sent = null;
                d.Item = null;
            }
        Unsaved = Docs.Any(d => !d.IsSent);
    }

    // After a crash while sending: what is already in the outbox is no longer open here. Returns how many
    public int ResolveOnTheWay(ICollection<string> inOutbox)
    {
        int total = 0;
        foreach (var d in Docs.Where(x => x.OnTheWay != null).ToArray())
        {
            if (inOutbox.Contains(d.OnTheWay))
            {
                d.Sent = d.Visible;
                d.Item = d.OnTheWay;
                Docs.Remove(d);
                total++;
            }
            d.OnTheWay = null;
        }
        if (total > 0)
            Unsaved = Docs.Any(d => !d.IsSent);
        return total;
    }

    // also those that are only in the history
    public List<Page> AllPages()
    {
        return Docs.SelectMany(d => d.Pages)
            .Concat(Elapsed.Concat(TakenBack).SelectMany(x => x.Docs).SelectMany(x => x.Doc.Pages.Concat(x.Pages)))
            .Distinct()
            .ToList();
    }

    // even if everything is only taken back: then "Wiederherstellen" brings it back after the next start
    public bool Pending
    {
        get { return Elapsed.Any(x => x.Cleared) || (Docs.Count > 0 ? Unsaved : TakenBack.Count > 0); }
    }

    public Doc DocOf(Page s)
    {
        return Docs.FirstOrDefault(d => d.Pages.Contains(s));
    }

    // ---------- History ----------

    public void Remember(string question, bool fields = false)
    {
        Remember(question, x => fields);
    }

    // fields: for these documents names and fields are part of the step, too
    void Remember(string question, Func<Doc, bool> fields)
    {
        TakenBack.Clear();
        Elapsed.Push(Record(question, fields));
        Unsaved = true;
    }

    public void Undo()
    {
        Replace(Elapsed, TakenBack);
    }

    public void Redo()
    {
        Replace(TakenBack, Elapsed);
    }

    void Replace(Stack<Step> origin, Stack<Step> target)
    {
        var step = origin.Pop();
        var withFields = new HashSet<Doc>(step.Docs.Where(x => x.Fields != null).Select(x => x.Doc));
        var current = Record(step.Question, withFields.Contains);
        current.Cleared = step.Cleared;
        current.NumberBlock = step.NumberBlock;
        current.What = step.What;
        current.Files = step.Files; // the window swaps them in the background
        target.Push(current);
        Establish(step);
    }

    Step Record(string question, Func<Doc, bool> fields)
    {
        return new Step
        {
            Docs = Docs.Select(d => new DocState
                {
                    Doc = d,
                    Pages = d.Pages.ToArray(),
                    Omitted = d.Pages.Select(x => x.Omitted).ToArray(),
                    Text = d.Pages.Select(x => x.Text).ToArray(),
                    NoDuplicate = d.Pages.Select(x => x.NoDuplicate).ToArray(),
                    Fields = fields(d) ? d.Fields : null,
                    Suggestion = fields(d) ? d.LastSuggestion : null,
                    Presets = fields(d) ? d.Presets : null,
                })
                .ToList(),
            Fronts = Fronts.ToArray(),
            Backs = Backs,
            Question = question,
        };
    }

    void Establish(Step step)
    {
        Fronts = step.Fronts.ToList();
        Backs = step.Backs;
        if (Backs == 0)
            NewNumbers();
        foreach (var old in step.Docs)
        {
            for (int i = 0; i < old.Pages.Length; i++)
            {
                old.Pages[i].Omitted = old.Omitted[i];
                old.Pages[i].Text = old.Text[i];
                if (old.NoDuplicate != null)
                    old.Pages[i].NoDuplicate = old.NoDuplicate[i];
            }
            old.Doc.Pages = old.Pages.ToList();
            if (old.Fields != null)
                old.Doc.Fields = old.Fields;
            if (old.Suggestion != null)
                old.Doc.SetSuggestion(old.Suggestion, old.Presets);
        }
        Docs = step.Docs.Select(x => x.Doc).ToList();
        Unsaved = Docs.Any(d => !d.IsSent);
    }

    // Like Clear, but "Rückgängig" brings everything back, even after the next start
    public void ClearWithHistory()
    {
        bool pending = Unsaved;
        Remember(null);
        Elapsed.Peek().Cleared = pending;
        Clear();
    }

    // Remove everything, including the open stack. The history stays
    public void Clear()
    {
        Docs.Clear();
        Fronts.Clear();
        Backs = 0;
        Unsaved = false;
    }

    // ---------- Rearranging pages ----------

    // A new document starts at page s
    public void Split(Page s)
    {
        var d = DocOf(s);
        int ab = d.Pages.IndexOf(s);
        var fresh = new Doc { Pages = d.Pages.Skip(ab).ToList() };
        Docs.Insert(Docs.IndexOf(d) + 1, fresh);
        fresh.ByHand(d);
        d.Pages.RemoveRange(ab, d.Pages.Count - ab);
    }

    public void JoinWithPrevious(Doc d)
    {
        int i = Docs.IndexOf(d);
        Docs[i - 1].Pages.AddRange(d.Pages);
        if (Docs[i - 1].Name == "")
            Docs[i - 1].Name = d.Name;
        Docs.RemoveAt(i);
    }

    // Pages into a document of their own, after that of the first one
    public void IntoNew(Page[] pages)
    {
        var d = DocOf(pages[0]);
        var fresh = new Doc { Pages = pages.ToList() };
        fresh.ByHand(d);
        Docs.Insert(Docs.IndexOf(d) + 1, fresh);
        foreach (var x in Docs)
            if (x != fresh)
                x.Pages.RemoveAll(pages.Contains);
        RemoveEmptyDocs();
    }

    // Each of these pages becomes a document of its own, after the current one. Omitted ones stay with the page before them,
    // otherwise documents without content would result. false = there is nothing to split up
    public bool SplitUp(Page[] pages, Action before)
    {
        var plan = Docs.Select(d => new { Doc = d, Parts = Parts(d, pages) }).Where(x => x.Parts.Count > 1).ToArray();
        if (plan.Length == 0)
            return false;
        before();
        foreach (var x in plan)
        {
            int position = Docs.IndexOf(x.Doc);
            x.Doc.Pages = x.Parts[0];
            foreach (var part in x.Parts.Skip(1))
            {
                var fresh = new Doc { Pages = part };
                fresh.ByHand(x.Doc);
                Docs.Insert(++position, fresh);
            }
        }
        return true;
    }

    // The first part keeps the document: what is not selected, otherwise the first selected page
    static List<List<Page>> Parts(Doc d, Page[] pages)
    {
        var rest = new List<Page>();
        var single = new List<List<Page>>();
        var current = rest;
        foreach (var s in d.Pages)
        {
            if (!s.Omitted && pages.Contains(s))
                single.Add(current = new List<Page>());
            else if (!s.Omitted)
                current = rest;
            current.Add(s);
        }
        if (rest.Any(x => !x.Omitted) || single.Count == 0)
            single.Insert(0, rest);
        else
            single[0].InsertRange(0, rest);
        return single;
    }

    // before = null: to the end
    public void Move(Page[] pages, Doc target, Page before)
    {
        if (before != null)
            before = target.Pages.Skip(target.Pages.IndexOf(before)).FirstOrDefault(x => !pages.Contains(x));
        foreach (var d in Docs)
            d.Pages.RemoveAll(pages.Contains);
        target.Pages.InsertRange(before == null ? target.Pages.Count : target.Pages.IndexOf(before), pages);
        RemoveEmptyDocs();
    }

    // take them out completely, do not just omit them
    public void Delete(Page[] pages)
    {
        ForgetStack(pages);
        foreach (var d in Docs)
            d.Pages.RemoveAll(pages.Contains);
        RemoveEmptyDocs();
    }

    // Per document these pages swap places: the last goes where the first was and so on. The rest stay where they are
    public void Reverse(Page[] pages)
    {
        foreach (var d in Docs)
        {
            var positions = Enumerable.Range(0, d.Pages.Count).Where(i => pages.Contains(d.Pages[i])).ToArray();
            var reversed = positions.Reverse().Select(i => d.Pages[i]).ToArray();
            for (int i = 0; i < positions.Length; i++)
                d.Pages[positions[i]] = reversed[i];
        }
    }

    void RemoveEmptyDocs()
    {
        Docs.RemoveAll(d => d.Pages.Count == 0);
    }

    // ---------- Fronts and backs ----------

    // This many backs belong to the stack that is next. Flipped, the last one comes first;
    // if there are already more than it has fronts, the stacks before it count, too
    public int BacksTarget
    {
        get { return TargetFor(Backs); }
    }

    public int TargetFor(int backPages)
    {
        int total = 0;
        while (total < Fronts.Count && total < Math.Max(1, backPages))
            total += LastStack(Fronts.Count - total);
        return total;
    }

    // This many of the first to fronts come from the same feed as the last of them
    int LastStack(int until)
    {
        int ab = until - 1;
        while (ab > 0 && Fronts[ab - 1].Source == Fronts[until - 1].Source)
            ab--;
        return until - ab;
    }

    // fronts of the last stack
    public Page[] LastFronts()
    {
        return Fronts.Skip(Fronts.Count == 0 ? 0 : Fronts.Count - LastStack(Fronts.Count)).ToArray();
    }

    // All backs are there, earlier single-sided stacks stay open
    public void BacksDone()
    {
        int total = BacksTarget;
        Fronts.RemoveRange(Fronts.Count - total, total);
        Backs = 0;
    }

    // If a front is missing, the backs of its stack no longer match
    public void ForgetStack(ICollection<Page> pages)
    {
        var sources = Fronts.Where(pages.Contains).Select(x => x.Source).Distinct().ToArray();
        if (sources.Length == 0)
            return;
        if (Backs > 0)
            Fronts.Clear();
        Backs = 0;
        Fronts.RemoveAll(x => sources.Contains(x.Source));
    }

    // The page last fed in that is still there
    public Page LastFromFeeder(string source)
    {
        return Pages
            .Where(x => x.Source == source)
            .Select(x => new { Page = x, Sheet = Regex.Match(x.Text, @"^Blatt (\d+) (vorne|hinten)$") })
            .Where(x => x.Sheet.Success)
            .OrderBy(x => int.Parse(x.Sheet.Groups[1].Value))
            .ThenBy(x => x.Sheet.Groups[2].Value == "hinten")
            .Select(x => x.Page)
            .LastOrDefault();
    }

    // Next page from the feeder, after previous = last page of the same stack, even if it was split in the meantime; null = new stack
    public void FromFeeder(Page previous, Page s, bool duplex, bool atEnd)
    {
        s.Source = previous != null ? previous.Source : NewSource("Scan");
        var stack = Pages.Where(x => x.Source == s.Source).ToArray();
        int sheet = stack
            .Select(x => Regex.Match(x.Text, @"^Blatt (\d+) "))
            .Select(x => x.Success ? int.Parse(x.Groups[1].Value) : 0)
            .DefaultIfEmpty(0)
            .Max();
        s.Text = "Blatt " + (atEnd ? sheet + " hinten" : sheet + 1 + " vorne");
        if (duplex)
            s.Sequence = stack.Select(x => x.Sequence).DefaultIfEmpty(0).Max() + 1; // is already in the right place
        AfterPage(previous, s);
        if (!duplex)
            Fronts.Add(s);
    }

    // Belongs to this front, so it comes right after it
    public void BackOf(Page front, Page s)
    {
        s.Text = front.Text.Replace("vorne", "hinten");
        AfterPage(front, s);
    }

    // previous = null or no longer there: into a new document
    public void AfterPage(Page previous, Page s)
    {
        var d = previous == null ? null : DocOf(previous);
        if (d == null)
            Docs.Add(new Doc { Pages = { s } });
        else
            d.Pages.Insert(d.Pages.IndexOf(previous) + 1, s);
    }

    // ---------- Separator sheets ----------

    // Front or back of the same sheet, null = not there or unknown
    Page OtherSide(Page s)
    {
        var m = Regex.Match(s.Text ?? "", @"^Blatt (\d+) (vorne|hinten)$");
        if (!m.Success || s.Source == "")
            return null;
        string text = "Blatt " + m.Groups[1].Value + (m.Groups[2].Value == "vorne" ? " hinten" : " vorne");
        return Pages.FirstOrDefault(x => x.Source == s.Source && x.Text == text);
    }

    // The sheet and its back do not go into the PDF. They stay in place, otherwise the backs would no longer match.
    // false = does not count
    public bool LeaveOutSheet(Page sheet)
    {
        if (DocOf(sheet).IsSent || DocOf(sheet).OnTheWay != null)
            return false;
        var other = OtherSide(sheet);
        // Second pass: on the back of a printed front it only appears if the stack was not turned over
        if (sheet.Stack > 0 && other != null && !other.Omitted)
            return false;
        sheet.Omitted = true;
        if (other != null)
            other.Omitted = true;
        var d = DocOf(sheet);
        int i = Docs.IndexOf(d);
        if (d.Visible.Length > 0)
            return true;
        // was already split off: do not leave a document without content
        if (i > 0 && Docs[i - 1].Pages.Last().Source == sheet.Source)
            Docs[i - 1].Pages.AddRange(d.Pages);
        else if (i + 1 < Docs.Count && Docs[i + 1].Pages[0].Source == sheet.Source)
            Docs[i + 1].Pages.InsertRange(0, d.Pages);
        else
            return true;
        Docs.RemoveAt(i);
        return true;
    }

    // Back of a sheet that is already recognized: leave it out, whatever is on it
    public void LeaveOutBack(Page s)
    {
        var other = OtherSide(s);
        if (other != null && other.IsSeparator && other.Omitted)
            s.Omitted = true;
    }

    // A new document starts after the sheet. false = nothing comes after it yet. before runs if something is split, fresh = the new one
    public bool SplitAfterSheet(Page sheet, Action before, out Doc fresh)
    {
        fresh = null;
        if (DocOf(sheet) == null)
            return true; // deleted or taken back
        var other = OtherSide(sheet);
        var next = Pages
            .SkipWhile(x => x != sheet)
            .Skip(1)
            .Where(x => x.Source == sheet.Source && x != other)
            .TakeWhile(x => !x.IsSeparator || !x.Omitted) // kept by the user: a normal page
            .ToArray();
        var first = next.FirstOrDefault(x => !x.Omitted);
        if (first == null)
            return false;
        // The front may be blank and its back printed. In PDFs a blank page after the sheet is rather its back
        if (Regex.IsMatch(sheet.Text ?? "", @"^Blatt \d+ "))
            first = next[0];
        var d = DocOf(first);
        if (d != DocOf(sheet) || d.IsSent || d.OnTheWay != null || d.Pages.TakeWhile(x => x != first).All(x => x.Omitted))
            return true;
        before();
        Split(first);
        fresh = Docs[Docs.IndexOf(d) + 1];
        return true;
    }

    // For sheets that are only recognized after the step: taking it back must not bring them back
    public static void LeaveOutIn(Step step, Page sheet)
    {
        foreach (var x in step.Docs)
        {
            int i = Array.IndexOf(x.Pages, sheet);
            if (i >= 0)
                x.Omitted[i] = true;
        }
    }

    // Makes a step look as if these documents had not been split off yet
    public static void JoinIn(Step step, ICollection<Doc> fresh)
    {
        for (int i = step.Docs.Count - 1; i > 0; i--)
        {
            var x = step.Docs[i];
            var p = step.Docs[i - 1];
            if (!fresh.Contains(x.Doc) || x.Pages[0].Source != p.Pages.Last().Source)
                continue;
            p.Pages = p.Pages.Concat(x.Pages).ToArray();
            p.Omitted = p.Omitted.Concat(x.Omitted).ToArray();
            p.Text = p.Text.Concat(x.Text).ToArray();
            p.NoDuplicate = p.NoDuplicate.Concat(x.NoDuplicate).ToArray();
            step.Docs.RemoveAt(i);
        }
    }

    public void NewNumbers()
    {
        int number = 0;
        for (int i = 0; i < Fronts.Count; i++)
        {
            number = i > 0 && Fronts[i - 1].Source == Fronts[i].Source ? number + 1 : 1;
            Fronts[i].Text = "Blatt " + number + " vorne";
        }
    }

    // Take out the backs of the last stack again, front = its fronts
    public void RemoveStack(List<Page> front)
    {
        foreach (var d in Docs)
            d.Pages.RemoveAll(x => x.Stack == Stack);
        RemoveEmptyDocs();
        Fronts = front.Where(x => DocOf(x) != null).ToList();
        Backs = 0;
    }

    // These pages in the order in which they were scanned or loaded
    public Page[] AsLoaded(Page[] pages)
    {
        var sources = pages.Select(x => x.Push).Distinct().ToArray();
        foreach (var q in sources)
        {
            var all = Pages.Where(x => x.Push == q).ToArray();
            if (all.All(x => x.Sequence > 0))
                continue;
            // backs came after the fronts, the last one first
            var order = all.Select(x => new { Page = x, Sheet = Regex.Match(x.Text, @"^Blatt (\d+) (vorne|hinten)$") })
                .Select(x => new
                {
                    x.Page,
                    AtEnd = x.Sheet.Groups[2].Value == "hinten",
                    Number = x.Sheet.Success ? int.Parse(x.Sheet.Groups[1].Value) : x.Page.Number + 1,
                })
                .OrderBy(x => x.AtEnd)
                .ThenBy(x => x.AtEnd ? -x.Number : x.Number)
                .Select(x => x.Page)
                .ToArray();
            for (int i = 0; i < order.Length; i++)
                order[i].Sequence = i + 1;
        }
        return pages.OrderBy(x => Array.IndexOf(sources, x.Push)).ThenBy(x => x.Sequence).ToArray();
    }

    static Page[] InOrder(Page[] loaded, PageOrder how)
    {
        if (how == PageOrder.AsLoaded)
            return loaded;
        int n = loaded.Length / 2;
        return Enumerable
            .Range(0, n)
            .SelectMany(i => new[] { loaded[i], loaded[how == PageOrder.Same ? n + i : 2 * n - 1 - i] })
            .ToArray();
    }

    // loaded: from AsLoaded
    public PageOrder Lies(Page[] loaded)
    {
        var amount = new HashSet<Page>(loaded);
        var current = Pages.Where(amount.Contains).ToArray();
        // with two pages everything is the same
        if (current.SequenceEqual(loaded))
            return PageOrder.AsLoaded;
        if (loaded.Length % 2 == 0)
            foreach (var how in new[] { PageOrder.Flipped, PageOrder.Same })
                if (current.SequenceEqual(InOrder(loaded, how)))
                    return how;
        return PageOrder.Own;
    }

    // Fronts stay in their documents, every back goes after its front
    public void Arrange(Page[] loaded, PageOrder how)
    {
        var order = InOrder(loaded, how);
        if (how == PageOrder.AsLoaded && Lies(loaded) == PageOrder.Own)
        {
            // moved by hand: only arrange within the documents, split ones stay split
            foreach (var d in Docs)
            {
                var here = new Queue<Page>(loaded.Where(d.Pages.Contains));
                for (int i = 0; i < d.Pages.Count; i++)
                    if (loaded.Contains(d.Pages[i]))
                        d.Pages[i] = here.Dequeue();
            }
            for (int i = 0; i < loaded.Length; i++)
                loaded[i].Text = "Seite " + (i + 1);
        }
        else if (how == PageOrder.AsLoaded)
        {
            // documents already split keep their first pages, the rest follow the one before each
            var atEnd = loaded.Skip((loaded.Length + 1) / 2).ToArray();
            for (int i = 0; i < loaded.Length; i++)
                loaded[i].Text = "Seite " + (i + 1);
            Reattach(atEnd, loaded);
        }
        else
        {
            Stack++;
            for (int i = 0; i < order.Length; i++)
            {
                order[i].Text = "Blatt " + (i / 2 + 1) + (i % 2 == 0 ? " vorne" : " hinten");
                order[i].Stack = i % 2 == 0 ? 0 : Stack;
            }
            Reattach(order.Where((x, i) => i % 2 == 1).ToArray(), order);
        }
        RemoveEmptyDocs();
    }

    // Can backs be interleaved in these marked pages? Yes for a whole PDF or two imports of the same size.
    // Returns them as loaded, first all fronts, then all backs, otherwise null
    public Page[] Interleavable(ICollection<Page> marked)
    {
        var sources = marked.Select(x => x.Source).Distinct().ToArray();
        if (sources.Length == 0 || sources.Length > 2 || sources.Contains(""))
            return null;
        var all = Pages.Where(x => sources.Contains(x.Source)).ToArray();
        if (all.Length != marked.Count || all.Length % 2 != 0)
            return null;
        if (Docs.Any(d => d.IsSent && d.Pages.Any(all.Contains)))
            return null;
        var loaded = AsLoaded(all);
        var lies = Lies(loaded);
        if (sources.Length == 2)
        {
            int half = all.Length / 2;
            bool sameCount = loaded.Take(half).All(x => x.Source == loaded[0].Source) && loaded[half].Source != loaded[0].Source;
            return sameCount && (half > 1 || DocOf(all[0]) != DocOf(all[1])) ? loaded : null;
        }
        if (all.Length < 4)
            return null;
        // already belongs to another import: only both together
        string pair = all[0].Pair;
        var mixed = pair == null ? all : Pages.Where(x => x.Pair == pair).ToArray();
        if (mixed.Length != all.Length && Interleaved(Lies(AsLoaded(mixed))))
            return null;
        // When scanning, the program knows which pages are backs; reversing works there anyway
        return sources[0].EndsWith("PDF") || Interleaved(lies) ? loaded : null;
    }

    static bool Interleaved(PageOrder how)
    {
        return how == PageOrder.Flipped || how == PageOrder.Same;
    }

    // As with a flipped stack; if it is already like that, the other way round. loaded: from Interleavable
    public PageOrder Interleave(Page[] loaded)
    {
        var how = Lies(loaded) == PageOrder.Flipped ? PageOrder.Same : PageOrder.Flipped;
        ForgetStack(loaded);
        AsOneStack(loaded);
        Arrange(loaded, how);
        return how;
    }

    // ---------- PDFs just opened ----------

    // Are the PDFs still as they were loaded, right after the document with this page? They may be split
    public bool Joinable(Page after, List<Page[]> pdfs)
    {
        var target = DocOf(after);
        var first = pdfs[0][0];
        var d = DocOf(first);
        if (target == null || d == null || target.IsSent)
            return false;
        int i = Docs.IndexOf(d);
        if (d != target && (i == 0 || Docs[i - 1] != target || d.Pages[0] != first))
            return false;
        var newOnes = pdfs.SelectMany(x => x).ToArray();
        return Docs.Skip(i).SelectMany(x => x.Pages).SkipWhile(x => x != first).Take(newOnes.Length).SequenceEqual(newOnes);
    }

    // Every PDF to the end of the document before it, all in one step. Ask Joinable first
    public void Join(Page after, List<Page[]> pdfs)
    {
        // Without a name it gets that of the appended one, "Rückgängig" should take that back, too
        int ab = Docs.IndexOf(DocOf(after));
        int until = Docs.IndexOf(DocOf(pdfs[pdfs.Count - 1][0]));
        var withoutNames = new HashSet<Doc>(Docs.Skip(ab).Take(until - ab).Where(x => x.Name == ""));
        Remember(null, withoutNames.Contains);
        foreach (var pdf in pdfs)
        {
            var d = DocOf(pdf[0]);
            if (d.Pages[0] == pdf[0] && d != Docs[0])
                JoinWithPrevious(d);
        }
    }

    // The import this document ends with, if exactly this many backs match it and there are none yet; otherwise empty
    public Page[] FrontsFor(Doc previous, int backPages)
    {
        var last = previous.Pages[previous.Pages.Count - 1];
        var front = Pages.Where(x => x.Source == last.Source).ToArray();
        bool fits =
            last.Source != ""
            && front.Length == backPages
            && !Pages.Any(x => x.Text.EndsWith(" hinten") && (x.Source == last.Source || x.Pair != null && x.Pair == last.Pair))
            && !Docs.Any(d => d.IsSent && d.Pages.Any(front.Contains));
        return fits ? front : new Page[0];
    }

    // Put these pages after their predecessor in order
    void Reattach(Page[] which, Page[] order)
    {
        foreach (var d in Docs)
            d.Pages.RemoveAll(which.Contains);
        for (int i = 1; i < order.Length; i++)
            if (which.Contains(order[i]))
                AfterPage(order[i - 1], order[i]);
    }

    // Fronts and backs from two PDFs belong together from now on
    public void AsOneStack(Page[] pages)
    {
        string pair = string.Join(" + ", pages.Select(x => x.Source).Distinct());
        for (int i = 0; i < pages.Length; i++)
        {
            pages[i].Pair = pair;
            pages[i].Sequence = i + 1;
        }
    }

    // Backs of the last stack by sheet number; empty if they are not complete
    public List<Page> LastBacks()
    {
        if (Stack == 0)
            return new List<Page>();
        var atEnd = Pages
            .Where(x => x.Stack == Stack)
            .Select(x => new { Page = x, Matches = Regex.Match(x.Text, @"^Blatt (\d+) hinten$") })
            .Where(x => x.Matches.Success)
            .Select(x => new { x.Page, Sheet = int.Parse(x.Matches.Groups[1].Value) })
            .OrderBy(x => x.Sheet)
            .ToList();
        bool complete = atEnd.Count > 1 && atEnd.Select((x, i) => x.Sheet == i + 1).All(x => x);
        return complete ? atEnd.Select(x => x.Page).ToList() : new List<Page>();
    }

    // last back to the first sheet and vice versa
    public void ReverseBacks()
    {
        var atEnd = LastBacks();
        var scheduler = atEnd
            .Select(x =>
            {
                var d = DocOf(x);
                return new
                {
                    Doc = d,
                    Position = d.Pages.IndexOf(x),
                    x.Text,
                };
            })
            .ToList();
        for (int i = 0; i < atEnd.Count; i++)
        {
            var x = atEnd[atEnd.Count - 1 - i];
            scheduler[i].Doc.Pages[scheduler[i].Position] = x;
            x.Text = scheduler[i].Text;
        }
    }

    // ---------- Origin and duplicates ----------

    // e.g. "2. Scan": kind with the next free number
    public string NewSource(string kind)
    {
        int highest = Pages
            .Where(x => x.Source.EndsWith(". " + kind))
            .Select(x => int.Parse(x.Source.Split('.')[0]))
            .DefaultIfEmpty(0)
            .Max();
        return highest + 1 + ". " + kind;
    }

    public bool SeveralSources
    {
        get { return Pages.Select(x => x.Source).Where(x => x != "").Distinct().Count() > 1; }
    }

    // Pages possibly scanned twice and which earlier ones they match
    object[] duplicatesOff;
    Dictionary<Page, Page> duplicates;

    // page -> earlier page it matches. Only compared again if pages or text have changed
    public Dictionary<Page, Page> Duplicates()
    {
        var read = Pages.Where(x => !x.Omitted && x.Content != null).ToArray();
        var from = read.SelectMany(x => new object[] { x, x.Content, x.NoDuplicate }).ToArray();
        if (duplicatesOff != null && duplicatesOff.SequenceEqual(from))
            return duplicates;
        duplicatesOff = from;
        duplicates = new Dictionary<Page, Page>();
        var before = new List<Page>();
        foreach (var s in read)
        {
            var sameOnes = s.NoDuplicate ? null : before.FirstOrDefault(x => x.Matches(s));
            if (sameOnes != null)
                duplicates[s] = sameOnes;
            else
                before.Add(s);
        }
        return duplicates;
    }

    // document -> earlier one it matches completely: all pages that are not omitted, in the same order
    public Dictionary<Doc, Doc> WholeDuplicates()
    {
        var whole = new Dictionary<Doc, Doc>();
        var same = Duplicates();
        if (same.Count == 0)
            return whole;
        var numbers = Renumber(Pages.ToList());
        var first = new Dictionary<string, Doc>();
        foreach (var d in Docs)
        {
            Page x;
            string order = string.Join(" ", d.Visible.Select(s => numbers[same.TryGetValue(s, out x) ? x : s]));
            Doc earlier;
            if (order == "")
                continue;
            if (first.TryGetValue(order, out earlier))
                whole[d] = earlier;
            else
                first[order] = d;
        }
        return whole;
    }

    // ---------- Backup ----------

    public SavedState Accept(int runNumber, bool withHistory = true)
    {
        // Every step contains all documents. With very many, fewer steps, otherwise the window stalls while backing up
        int atMost = withHistory ? Math.Max(10, Math.Min(50, 6000 / Math.Max(1, Docs.Count))) : 0;
        var elapsed = Elapsed.Take(atMost).ToArray(); // newest first
        var takenBack = TakenBack.Take(atMost).ToArray();
        var fromHistory = elapsed.Concat(takenBack).SelectMany(x => x.Docs).ToList();
        var docs = Docs.Concat(fromHistory.Select(x => x.Doc)).Distinct().ToList();
        var pages = docs.SelectMany(d => d.Pages).Concat(fromHistory.SelectMany(x => x.Pages)).Distinct().ToList();
        var docNumber = Renumber(docs);
        var pageNumber = Renumber(pages);
        var presetList = docs.Select(d => d.Presets)
            .Concat(fromHistory.Select(x => x.Presets))
            .Where(x => x != null)
            .Distinct()
            .ToList();
        var presetNumber = Renumber(presetList);
        Func<Presets, int?> presets = x => x == null ? (int?)null : presetNumber[x];
        Func<IEnumerable<Page>, int[]> numbers = l => l.Select(x => pageNumber.ContainsKey(x) ? pageNumber[x] : -1).ToArray();
        Func<Step, SavedState.StepData> step = x => new SavedState.StepData
        {
            R = x.Backs,
            Frage = x.Question,
            Was = x.What,
            Geleert = x.Cleared,
            Vergabe = x.NumberBlock,
            Bilder =
                x.Files == null
                    ? null
                    : x
                        .Files.Where(y => pageNumber.ContainsKey(y.Key))
                        .Select(y => Accept(pageNumber[y.Key], y.Value))
                        .Where(y => y != null)
                        .ToArray(),
            V = numbers(x.Fronts),
            D = x
                .Docs.Select(t => new SavedState.DocStepData
                {
                    Dok = docNumber[t.Doc],
                    Seiten = numbers(t.Pages),
                    Weg = t.Omitted,
                    Text = t.Text,
                    KeinDoppel = t.NoDuplicate,
                    Felder = t.Fields,
                    Vorschlag = t.Suggestion,
                    Vorbelegung = presets(t.Presets),
                })
                .ToArray(),
        };
        return new SavedState
        {
            Rueck = Backs,
            Lauf = runNumber,
            Vorder = numbers(Fronts),
            Offen = Docs.Select(d => docNumber[d]).ToArray(),
            Zurueck = elapsed.Select(step).ToArray(),
            Vor = takenBack.Select(step).ToArray(),
            Seiten = pages.Select(Accept).ToArray(),
            Doks = docs.Select(d => Accept(d, numbers(d.Pages), presets(d.Presets))).ToArray(),
            Vorbelegungen = presetList.ToArray(),
        };
    }

    static Dictionary<T, int> Renumber<T>(List<T> list)
    {
        var numbers = new Dictionary<T, int>();
        foreach (var x in list)
            numbers[x] = numbers.Count;
        return numbers;
    }

    static SavedState.PictureData Accept(int page, PageFiles x)
    {
        lock (x)
            return x.Jpg == null
                ? null
                : new SavedState.PictureData
                {
                    Seite = page,
                    Jpg = Path.GetFileName(x.Jpg),
                    Vorher = x.Before == null ? null : Path.GetFileName(x.Before),
                };
    }

    static SavedState.PageData Accept(Page x)
    {
        return new SavedState.PageData
        {
            Vorher = x.Before == null ? null : Path.GetFileName(x.Before),
            Geprueft = x.Checked,
            Quelle = x.Source,
            Jpg = Path.GetFileName(x.Jpg),
            Gescannt = x.Scanned,
            Pdf = x.Pdf,
            Text = x.Text,
            Inhalt = x.Content,
            Codes = x.Codes,
            Trennblatt = x.SeparatorOnce ? true : (bool?)null,
            Nr = x.Number,
            Folge = x.Sequence,
            Paar = x.Pair,
            Dpi = x.Dpi,
            Stapel = x.Stack,
            Dunkel = x.Dark,
            Weg = x.Omitted,
            KeinDoppel = x.NoDuplicate,
        };
    }

    static SavedState.DocData Accept(Doc d, int[] pages, int? presets)
    {
        var v = d.LastSuggestion;
        return new SavedState.DocData
        {
            Name = d.Name,
            Titel = d.Title,
            Datum = d.Date,
            Korr = d.Correspondent,
            Typ = d.Type,
            Tags = d.Tags.ToArray(),
            DatumVonHand = d.DateByHand,
            NameMuster = d.NamePattern,
            TitelMuster = d.TitlePattern,
            VName = v.Name,
            VDatum = v.Datum,
            VKorr = v.Korrespondent,
            VTyp = v.Typ,
            VTags = v.Tags.ToArray(),
            Seiten = pages,
            Geschickt = d.IsSent,
            Sendung = d.Item,
            Unterwegs = d.OnTheWay,
            Vorbelegung = presets,
        };
    }

    // Bring back a saved state from folder. load: file -> small image; pages whose image is missing are dropped. Returns how many
    public int BringBack(SavedState g, string folder, Func<string, System.Windows.Media.Imaging.BitmapSource> load)
    {
        var all = g.Seiten.Select(x => BringBack(x, folder, load)).ToArray();
        Func<int[], List<Page>> pages = l => l.Where(i => i >= 0 && all[i] != null).Select(i => all[i]).ToList();
        var presetList = g.Vorbelegungen ?? new Presets[0];
        Func<int?, Presets> presets = i => i >= 0 && i < presetList.Length ? presetList[i.Value] : null;
        var docs = g.Doks.Select(x => BringBack(x, pages(x.Seiten), presets(x.Vorbelegung))).ToArray();
        Func<SavedState.DocStepData, DocState> docState = t =>
        {
            var present = Enumerable.Range(0, t.Seiten.Length).Where(i => t.Seiten[i] >= 0 && all[t.Seiten[i]] != null).ToArray();
            return new DocState
            {
                Doc = docs[t.Dok],
                Pages = present.Select(i => all[t.Seiten[i]]).ToArray(),
                Omitted = present.Select(i => t.Weg[i]).ToArray(),
                Text = present.Select(i => t.Text[i]).ToArray(),
                NoDuplicate = t.KeinDoppel == null ? null : present.Select(i => t.KeinDoppel[i]).ToArray(),
                Fields = t.Felder,
                Suggestion = t.Vorschlag,
                Presets = presets(t.Vorbelegung),
            };
        };
        Func<string, string> fileThere = x =>
            x != null && File.Exists(Path.Combine(folder, Path.GetFileName(x)))
                ? Path.Combine(folder, Path.GetFileName(x))
                : null;
        Func<SavedState.PictureData[], Dictionary<Page, PageFiles>> files = l =>
            l == null
                ? null
                : l.Where(x => x.Seite >= 0 && x.Seite < all.Length && all[x.Seite] != null && fileThere(x.Jpg) != null)
                    .ToDictionary(x => all[x.Seite], x => new PageFiles { Jpg = fileThere(x.Jpg), Before = fileThere(x.Vorher) });
        Action<SavedState.StepData[], Stack<Step>> steps = (origin, target) =>
        {
            foreach (var x in origin.Reverse())
                target.Push(
                    new Step
                    {
                        Backs = x.R,
                        Question = x.Frage,
                        What = x.Was,
                        Cleared = x.Geleert,
                        NumberBlock = x.Vergabe,
                        Files = files(x.Bilder),
                        Fronts = pages(x.V).ToArray(),
                        Docs = x.D.Select(docState).Where(t => t.Pages.Length > 0).ToList(),
                    }
                );
        };
        steps(g.Zurueck, Elapsed);
        steps(g.Vor, TakenBack);
        Docs = g.Offen.Select(i => docs[i]).Where(d => d.Pages.Count > 0).ToList();
        Fronts = pages(g.Vorder);
        Backs = Math.Min(g.Rueck, Fronts.Count);
        Stack = all.Where(x => x != null).Select(x => x.Stack).DefaultIfEmpty(0).Max();
        Unsaved = Docs.Count > 0;
        return all.Count(x => x == null);
    }

    static Page BringBack(SavedState.PageData x, string folder, Func<string, System.Windows.Media.Imaging.BitmapSource> load)
    {
        try
        {
            string file = Path.Combine(folder, Path.GetFileName(x.Jpg));
            string before = x.Vorher == null ? null : Path.Combine(folder, x.Vorher);
            return new Page
            {
                Before = before != null && File.Exists(before) ? before : null,
                Checked = x.Geprueft,
                Source = x.Quelle ?? "",
                Jpg = file,
                Scanned = x.Gescannt ?? File.GetLastWriteTime(file).ToString("dd.MM.yyyy"),
                Pdf = x.Pdf,
                Text = x.Text ?? "",
                Content = x.Inhalt,
                Codes = x.Codes,
                SeparatorOnce = x.Trennblatt == true,
                Number = x.Nr,
                Sequence = x.Folge,
                Pair = x.Paar,
                Dpi = x.Dpi,
                Stack = x.Stapel,
                Dark = x.Dunkel,
                Omitted = x.Weg,
                NoDuplicate = x.KeinDoppel,
                Image = load(file),
            };
        }
        catch (Exception)
        {
            return null;
        }
    }

    static Doc BringBack(SavedState.DocData x, List<Page> pages, Presets presets)
    {
        var d = new Doc
        {
            Name = x.Name,
            Title = x.Titel ?? "",
            Date = x.Datum,
            Correspondent = x.Korr,
            Type = x.Typ,
            Tags = x.Tags.ToList(),
            DateByHand = x.DatumVonHand,
            NamePattern = x.NameMuster,
            TitlePattern = x.TitelMuster,
            LastSuggestion = new Suggestion
            {
                Name = x.VName,
                Datum = x.VDatum,
                Korrespondent = x.VKorr,
                Typ = x.VTyp,
                Tags = x.VTags.ToList(),
            },
            Presets = presets,
            Pages = pages,
            Item = x.Sendung,
            OnTheWay = x.Unterwegs,
        };
        if (x.Geschickt)
            d.Sent = d.Visible;
        return d;
    }
}
