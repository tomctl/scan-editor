// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Finds pages by a rule: every so many pages, or with certain words in the text. Usable without a window
using System.Collections.Generic;
using System.Linq;

public class PageRule
{
    public bool ByWords;
    public int Every = 2; // 0 = not a number
    public int First = 1; // page of the document that is counted from, 0 = not a number
    readonly Rule words = new Rule(); // same way of writing as in the rules for suggestions

    public string Words
    {
        get { return words.Wort; }
        set { words.Wort = value; }
    }

    // What is wrong, "" = something is still missing, null = works
    public string Error()
    {
        if (!ByWords)
            return Every > 0 && First > 0 ? null : "";
        return Words.Trim(' ', ',', ';') == "" ? "" : words.Error();
    }

    // pages: those of one document. Left out ones count, too: otherwise a blank back page would shift everything after it
    public Page[] Find(IList<Page> pages)
    {
        if (Error() != null)
            return new Page[0];
        return ByWords
            ? pages.Where(x => words.Fits(x.Content ?? "")).ToArray()
            : pages.Where((x, i) => i >= First - 1 && (i - First + 1) % Every == 0).ToArray();
    }

    // The same as beginnings of documents. If the page is left out, the next one in its section takes its place
    public Page[] Starts(IList<Page> pages)
    {
        var found = Find(pages);
        if (ByWords)
            return found.Where(x => !x.Omitted).ToArray();
        return found
            .Select(x => pages.Skip(pages.IndexOf(x)).Take(Every).FirstOrDefault(y => !y.Omitted))
            .Where(x => x != null)
            .ToArray();
    }
}
