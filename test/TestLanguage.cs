// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Translations: every text from Lang.T("…") must be in every language file, with the same placeholders
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

partial class T
{
    static string Figures(string t)
    {
        return string.Join(",", Regex.Matches(t, @"\{\d+\}").Cast<Match>().Select(m => m.Value).Distinct().OrderBy(x => x));
    }

    void LanguageTest(string o)
    {
        var im = Directory
            .GetFiles(o + @"\src", "*.cs")
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), "Lang\\.T\\(\\s*\"((?:[^\"\\\\]|\\\\.)*)\"").Cast<Match>())
            .Select(m => m.Groups[1].Value)
            .Concat(
                Directory
                    .GetFiles(o + @"\src", "*.cs")
                    .SelectMany(f =>
                        Regex
                            .Matches(
                                File.ReadAllText(f),
                                "Lang\\.N\\(\\s*\"((?:[^\"\\\\]|\\\\.)*)\",\\s*\"((?:[^\"\\\\]|\\\\.)*)\""
                            )
                            .Cast<Match>()
                    )
                    .SelectMany(m => new[] { m.Groups[1].Value, m.Groups[2].Value })
            )
            .Select(Regex.Unescape)
            .Distinct()
            .ToArray();
        foreach (var file in Directory.GetFiles(o + @"\src\languages", "*.txt"))
        {
            string n = Path.GetFileName(file);
            var d = Lang.Read(File.ReadAllText(file));
            var missing = im.Where(x => !d.ContainsKey(x)).ToArray();
            Ok(n + ": nothing missing", missing.Length == 0, string.Join(" | ", missing.Take(10)));
            var different = d.Where(x => Figures(x.Key) != Figures(x.Value)).Select(x => x.Key).ToArray();
            Ok(n + ": same placeholders", different.Length == 0, string.Join(" | ", different.Take(10)));
        }
        // Texts for recognizing letters and saved names stay German, everything else goes through Lang
        var german = Directory
            .GetFiles(o + @"\src", "*.cs")
            .Where(f => !Regex.IsMatch(f, @"(Suggestion|Presets|Period|BulkEdit|EnglishLetters)\.cs$"))
            .SelectMany(f =>
                File.ReadAllLines(f)
                    .Select(z => Regex.Replace(z, "(^|\\s)//.*", ""))
                    .SelectMany(z => Regex.Matches(z, "\"((?:[^\"\\\\]|\\\\.)*)\"").Cast<Match>())
                    .Select(m => Path.GetFileName(f) + ": " + m.Groups[1].Value)
            )
            .Where(x =>
                Regex.IsMatch(
                    x,
                    "[äöüßÄÖÜ„]|\\b(der|die|das|und|nicht|wird|ist|mit|ein|eine|noch|Seite|Seiten|Dokument|Datei|Bitte)\\b"
                )
            )
            // names of pages as they are saved, see Page.Label; placeholders as they are saved; patterns that recognize them
            .Where(x => !Regex.IsMatch(x, @"^\w+\.cs: ((Seite|Rückseite) ?|\{(Zähler|Seiten)\}|(\^|\\b\(\?:).*)$"))
            .ToArray();
        Ok("no German text in the code", german.Length == 0, string.Join(" | ", german));
        Lang.Choose("en");
        Ok("English", Lang.T("Settings") == "Settings" && Lang.T("{0} pages", 3) == "3 pages");
        Lang.Choose("de");
        Ok("not translated = English", Lang.T("Does not exist {Datum}") == "Does not exist {Datum}");
        Lang.Choose("xx");
        Ok("unknown language = English", Lang.Code == "en");
        Lang.Choose("de");
        Ok("German", Lang.T("Settings") == "Einstellungen" && Lang.T("{0} pages", 3) == "3 Seiten");
        Console.WriteLine(failures == 0 ? "ALL OK" : failures + " FAILED");
        Unsaved = false;
        Close();
    }
}
