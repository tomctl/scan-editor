// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Finds pages by a rule: every so many pages, or with certain words in the text. Usable without a window
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

public class PageRule
{
    public bool ByWords;
    public int Every = 2; // 0 = not a number
    public int First = 1; // page of the document that is counted from, 0 = not a number
    public string Words = "";
    public Search How;

    public enum Search
    {
        Beginning,
        Whole,
        Anywhere,
        Regex,
    }

    // Prepared for what was typed last
    string preparedFrom;
    Rule words;
    Regex regex;
    string error;

    void Prepare()
    {
        string from = How + " " + Words;
        if (preparedFrom == from)
            return;
        preparedFrom = from;
        words = null;
        regex = null;
        error = "";
        if (Words.Trim(' ', ',', ';') == "")
            return;
        if (How == Search.Regex)
        {
            try
            {
                // with a limit: some expressions would otherwise never come to an end
                regex = new Regex(Words, RegexOptions.IgnoreCase | RegexOptions.Multiline, TimeSpan.FromMilliseconds(200));
                error = null;
            }
            catch (ArgumentException)
            {
                error = Lang.T("This regex has a mistake or is not complete yet.");
            }
            return;
        }
        // same way of writing as in the rules for suggestions
        error = new Rule { Wort = Words }.Error();
        string before = How == Search.Anywhere ? "*" : "";
        string behind = How == Search.Whole ? "" : "*";
        var parts = Words.Split(',', ';').Select(x => x.Trim()).Where(x => x != "");
        words = new Rule { Wort = string.Join(",", parts.Select(x => before + x + behind)) };
    }

    bool Fits(Page p)
    {
        string text = p.Content ?? "";
        if (regex == null)
            return words.Fits(text);
        if (text == "" || error != null)
            return false;
        try
        {
            return regex.IsMatch(text.Replace("\r", ""));
        }
        catch (RegexMatchTimeoutException)
        {
            error = Lang.T("This regex takes too long, please write it more simply.");
            return false;
        }
    }

    // What is wrong, "" = something is still missing, null = works
    public string Error()
    {
        if (!ByWords)
            return Every > 0 && First > 0 ? null : "";
        Prepare();
        return error;
    }

    // pages: those of one document. Left out ones count, too: otherwise a blank back page would shift everything after it
    public Page[] Find(IList<Page> pages)
    {
        if (Error() != null)
            return new Page[0];
        if (!ByWords)
            return pages.Where((x, i) => i >= First - 1 && (i - First + 1) % Every == 0).ToArray();
        var found = pages.Where(Fits).ToArray();
        return error == null ? found : new Page[0];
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
