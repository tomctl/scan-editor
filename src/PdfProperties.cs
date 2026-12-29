// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// What is written into the properties of saved PDFs: a pattern with placeholders per field. Usable without a window
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

// Never changed while in use, the settings work on a copy
public class PdfProperties
{
    public const string DateText = "dokument"; // date of the document
    public const string DateScan = "scan"; // day it was scanned or opened
    public const string DateEmpty = "leer";

    // {Zähler} only through name or title, otherwise saving would use up numbers nobody sees
    public static readonly string[] Placeholders = new[] { "Titel", "Name", "Korrespondent", "Typ", "Tags" }
        .Concat(Presets.ForName.Except(new[] { "Korrespondent", "Typ" }).Where(x => !BulkEdit.HasCounter("{" + x + "}")))
        .ToArray();

    public const string OwnProgram = "Scan-Editor"; // is in every PDF unless something else is wanted

    // Everything empty at the start: whoever gets the file could read it, so only what the user puts there
    public bool On;
    public string Title = "";
    public string Author = "";
    public string Subject = "";
    public string Keywords = "";
    public string Date = DateEmpty;
    public string Program = OwnProgram;

    public PdfProperties Copy()
    {
        return (PdfProperties)MemberwiseClone();
    }

    static readonly string[] Keys = { "pdftitel", "pdfautor", "pdfthema", "pdfstichwoerter", "pdfdatum", "pdfprogramm" };

    // Up to 1.3.1 these were filled in at the start and are missing in the file if they were left like that
    static readonly string[] Before = { "{Titel}", "{Korrespondent}", "{Typ}", "", DateText, OwnProgram };

    // Missing = as at the start, empty = the user wants this field empty. Once it is on, all of them are in the file
    public static PdfProperties Read(IDictionary<string, string> config)
    {
        var p = new PdfProperties();
        string value;
        p.On = config.TryGetValue("pdfeigenschaften", out value) && value == "1";
        var all = p.On ? (string[])Before.Clone() : p.Values();
        for (int i = 0; i < Keys.Length; i++)
            if (config.TryGetValue(Keys[i], out value))
                all[i] = value;
        p.Title = all[0];
        p.Author = all[1];
        p.Subject = all[2];
        p.Keywords = all[3];
        p.Date = new[] { DateText, DateScan, DateEmpty }.Contains(all[4]) ? all[4] : DateEmpty;
        p.Program = all[5];
        return p;
    }

    public void Write(IDictionary<string, string> config)
    {
        var atStart = new PdfProperties().Values();
        var now = Values();
        config.Remove("pdfeigenschaften");
        if (On)
            config["pdfeigenschaften"] = "1";
        for (int i = 0; i < Keys.Length; i++)
        {
            config.Remove(Keys[i]);
            if (On || now[i].Trim() != atStart[i])
                config[Keys[i]] = now[i].Trim();
        }
    }

    string[] Values()
    {
        return new[] { Title, Author, Subject, Keywords, Date, Program };
    }

    // What is wrong, otherwise null
    public string Error()
    {
        if (!On)
            return null;
        foreach (string pattern in new[] { Title, Author, Subject, Keywords, Program })
        {
            foreach (Match m in Regex.Matches(pattern, @"\{([^{}]*)\}"))
                if (!Placeholders.Contains(m.Groups[1].Value, StringComparer.OrdinalIgnoreCase))
                    return Lang.T(
                        "The placeholder {0} does not exist. Possible are: {1}",
                        BulkEdit.Shown(m.Value),
                        BulkEdit.Shown(string.Join(" ", Placeholders.Select(y => "{" + y + "}")))
                    );
            if (Regex.Replace(pattern, @"\{[^{}]*\}", "").IndexOfAny(new[] { '{', '}' }) >= 0)
                return Lang.T("There is a stray curly bracket. Placeholders look like this: {0}", BulkEdit.Shown("{Datum}"));
        }
        return null;
    }

    // Name in the PDF -> value, without empty ones, only "Producer" is always there. null = write nothing. otherwise = name of the file if the document has none
    public Dictionary<string, string> For(Doc d, string otherwise, bool withoutPaperless)
    {
        if (!On)
            return null;
        var p = new Dictionary<string, string>();
        Action<string, string> set = (field, pattern) =>
        {
            string value = BulkEdit.Insert(pattern, x => Value(x, d, otherwise, withoutPaperless), 1000);
            if (value != "")
                p[field] = value;
        };
        set("Title", Title);
        set("Author", Author);
        set("Subject", Subject);
        set("Keywords", Keywords);
        string date =
            Date == DateText ? d.Date
            : Date == DateScan ? d.Visible.Select(x => x.Scanned).FirstOrDefault(x => !string.IsNullOrEmpty(x)) ?? ""
            : "";
        string iso = FileNames.DateIso(date) ?? "";
        if (iso != "")
            p["CreationDate"] = iso;
        p["Producer"] = BulkEdit.Insert(Program, x => Value(x, d, otherwise, withoutPaperless), 1000); // empty = leave it out
        return p;
    }

    // Without Paperless there are no fields for correspondent, type and tags. What the rules found still belongs into the PDF
    static string Value(string placeholder, Doc d, string otherwise, bool withoutPaperless)
    {
        var rules = withoutPaperless ? d.LastSuggestion.Regeln.ToArray() : new Rule[0];
        switch (placeholder.ToLower())
        {
            case "titel":
                return FileNames.TitleOf(d, otherwise);
            case "name":
                return d.Name.Trim() == "" ? otherwise : FileNames.WithoutPdf(d.Name);
            case "korrespondent":
                return d.Correspondent != ""
                    ? d.Correspondent
                    : rules.Select(x => x.Korrespondent).FirstOrDefault(x => x != "") ?? "";
            case "typ":
                return d.Type != "" ? d.Type : rules.Select(x => x.Typ).FirstOrDefault(x => x != "") ?? "";
            case "tags":
                return string.Join(
                    ", ",
                    d.Tags.Concat(rules.SelectMany(x => x.Tags)).Distinct(StringComparer.CurrentCultureIgnoreCase)
                );
        }
        return new BulkEdit().Value(placeholder, d, 1, 1);
    }
}
