// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Texts in the chosen language. The English text is the key, every other language is a file in src/languages
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

public static class Lang
{
    const string English = "en";
    const string German = "de";
    const string Prefix = "language.";

    public static string Code = German;
    public static string Setting = German; // what was chosen, empty = automatic
    public static string Windows = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName; // the tests set it
    static Dictionary<string, string> words = Load(German); // until one is chosen

    // Codes of all languages, English first
    public static string[] All
    {
        get
        {
            return new[] { English }
                .Concat(
                    Assembly
                        .GetExecutingAssembly()
                        .GetManifestResourceNames()
                        .Where(x => x.StartsWith(Prefix))
                        .Select(x => x.Substring(Prefix.Length))
                        .OrderBy(x => x)
                )
                .ToArray();
        }
    }

    // empty = as in Windows; if the language does not exist, English
    public static void Choose(string code)
    {
        Setting = code = code ?? "";
        if (code == "")
            code = Windows;
        Code = All.Contains(code) ? code : English;
        words = Load(Code);
    }

    // English has no file, and the small programs in the tests have none at all
    static Dictionary<string, string> Load(string code)
    {
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Prefix + code))
        {
            if (stream == null)
                return new Dictionary<string, string>();
            using (var r = new StreamReader(stream))
                return Read(r.ReadToEnd());
        }
    }

    // One line per text: english => translated. \n is a line break, # at the start marks a comment
    public static Dictionary<string, string> Read(string content)
    {
        var d = new Dictionary<string, string>();
        foreach (var line in content.Replace("\r", "").Split('\n'))
        {
            int i = line.IndexOf(" => ");
            if (i > 0 && line[0] != '#')
                d[line.Substring(0, i).Replace("\\n", "\n")] = line.Substring(i + 4).Replace("\\n", "\n");
        }
        return d;
    }

    // Singular or plural. {0} is the number, {1} and so on are the values
    public static string N(string one, string many, int number, params object[] values)
    {
        return T(
            number == 1 ? one : many,
            new object[] { number }
                .Concat(values)
                .ToArray()
        );
    }

    // How dates are shown. In the language file it is the translation of yyyy-MM-dd
    public static string DateFormat
    {
        get { return T("yyyy-MM-dd"); }
    }

    // What the language calls itself: the translation of "English"
    public static string NameOf(string code)
    {
        string name;
        return code == English ? "English"
            : Load(code).TryGetValue("English", out name) ? name
            : code;
    }

    // values fill {0}, {1} …; without values curly braces stay, for example {Datum}
    public static string T(string english, params object[] values)
    {
        string t;
        if (!words.TryGetValue(english, out t))
            t = english; // missing in this language
        return values.Length == 0 ? t : string.Format(t, values);
    }
}
