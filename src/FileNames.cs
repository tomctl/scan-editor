// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// File names, titles and dates
using System;
using System.Globalization;
using System.Text.RegularExpressions;

public static class FileNames
{
    // Date at the start of the name as DD.MM.YYYY, otherwise empty
    public static string DateFrom(string n)
    {
        DateTime t;
        var m = Regex.Match(n, @"^\s*(\d{4}-\d\d-\d\d)(?!\d)");
        return m.Success && DateTime.TryParseExact(m.Groups[1].Value, "yyyy-MM-dd", null, DateTimeStyles.None, out t)
            ? t.ToString("dd.MM.yyyy")
            : "";
    }

    // for Paperless: '' = empty, null = wrong
    public static string DateIso(string n)
    {
        DateTime t;
        if (n.Trim() == "")
            return "";
        return DateTime.TryParseExact(
            n.Trim(),
            new[] { "d.M.yyyy", "d.M.yy", "yyyy-MM-dd", Lang.DateFormat },
            CultureInfo.GetCultureInfo("de-DE"),
            DateTimeStyles.None,
            out t
        )
            ? t.ToString("yyyy-MM-dd")
            : null;
    }

    // As the language writes dates. Fields keep what was typed, saved are both forms
    public static string DateShown(string date)
    {
        DateTime t;
        return DateTime.TryParseExact(date, "dd.MM.yyyy", null, DateTimeStyles.None, out t)
            ? t.ToString(Lang.DateFormat, CultureInfo.InvariantCulture)
            : date;
    }

    // Title for Paperless: leave out date and correspondent if they are already in their fields there
    public static string ShortTitle(string name, string date, string correspondent)
    {
        string title = name.Trim();
        string dateInName = DateFrom(title);
        string sender = (correspondent ?? "").Trim();
        if (dateInName != "" && DateIso(dateInName) == DateIso(date) && title.Length > 10)
            title = title.Substring(10).TrimStart(' ', '-', '_', ',');
        if (sender != "" && Regex.IsMatch(title, "^" + Regex.Escape(sender) + @"(?![\p{L}\d])", RegexOptions.IgnoreCase))
        {
            string r = title.Substring(sender.Length).TrimStart(' ', '-', '_', ',');
            if (r != "")
                title = r;
        }
        return title == "" ? name.Trim() : title;
    }

    // otherwise = title if the document has no name
    public static string TitleOf(Doc d, string otherwise)
    {
        return d.Title != "" ? d.Title : AutomaticTitle(d, d.Fields, otherwise);
    }

    // As long as none is entered by hand. f = what is or would be in the document
    public static string AutomaticTitle(Doc d, DocFields f, string otherwise)
    {
        string title = d.Presets == null ? "" : d.Presets.TitleFor(f, d.LastSuggestion, d.Visible.Length, d.FromTo);
        string n = WithoutPdf(f.Name);
        return title != "" ? title : ShortTitle(n != "" ? n : otherwise, f.Datum, f.Korrespondent);
    }

    // The title as suggested from the text, even if name or title are different by now
    public static string TitleReadOut(Doc d)
    {
        var v = d.LastSuggestion;
        var f = new DocFields
        {
            Name = v.Name,
            Datum = v.Datum,
            Korrespondent = v.Korrespondent,
            Typ = v.Typ,
        };
        return AutomaticTitle(d, f, "");
    }

    public static string WithoutPdf(string n)
    {
        return Regex.Replace(n.Trim(), @"\.pdf$", "", RegexOptions.IgnoreCase);
    }

    public static string FileName(string n, string otherwise)
    {
        n = Regex.Replace(WithoutPdf(n), "[\\\\/:*?\"<>|\\x00-\\x1f]", "-").TrimEnd('.', ' ');
        return n == "" ? otherwise : n;
    }
}
