// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Letters in English: recognizes them, has their built-in rules and rewrites their dates, so the rest can treat them like German ones
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

public static class EnglishLetters
{
    const RegexOptions I = RegexOptions.IgnoreCase;

    // Only words that do not exist in German letters
    static readonly HashSet<string> Words = new HashSet<string>(
        "the and of to for with from this that your you our are is have has been will please dear sincerely regards we not by at or if any date page invoice amount total number statement payment due january february march may june july october december".Split(
            ' '
        )
    );
    static readonly HashSet<string> German = new HashSet<string>(
        "der das den dem des und oder im von vom zu zum zur mit für auf ist sind nicht ein eine einer eines einem einen als auch bei beim bis nach aus um über sich sie ihr ihre ihren ihrer wir uns unser unsere bitte sehr geehrte geehrter damen herren herr frau datum seite rechnung betrag summe nummer straße vertrag betreff januar februar märz mai juni juli oktober dezember".Split(
            ' '
        )
    );

    public static bool Is(string text)
    {
        var all = Regex.Matches(text.ToLowerInvariant(), @"\p{L}{2,}").Cast<Match>().Select(m => m.Value).Distinct().ToArray();
        int english = all.Count(Words.Contains);
        return english > 1 && english > all.Count(German.Contains);
    }

    // ---------- Rules ----------

    // As in Rule.BuiltIn: word | kind | type | tags, the more specific first
    public static readonly Rule[] Rules = Rule.FromLines(
        @"service charge statement|Service charge statement|Statement|Housing
utility bill, electricity bill, gas bill, water bill, energy bill|Utility bill|Invoice|Housing,Invoice
payslip, pay slip, pay stub, paystub, earnings statement|Payslip|Payslip|Work
credit card statement|Credit card statement|Statement|Bank
bank statement, account statement, statement of account|Bank statement|Statement|Bank
pension statement|Pension statement|Statement|Pension
annual statement|Annual statement|Statement|
tenancy agreement, lease agreement, rental agreement, residential lease|Lease agreement|Contract|Housing
employment contract, employment agreement, contract of employment|Employment contract|Contract|Work
purchase agreement, contract of sale, sales contract|Purchase agreement|Contract|
loan agreement|Loan agreement|Contract|Bank
insurance policy, certificate of insurance, policy schedule|Insurance policy|Contract|Insurance
tax assessment, notice of assessment|Tax assessment|Notice|Taxes
council tax, property tax|Property tax|Notice|Taxes
tax return|Tax return||Taxes
birth certificate, marriage certificate, death certificate|Certificate|Certificate|
letter of recommendation, reference letter|Reference letter|Certificate|Work
school report, report card|School report|Certificate|School
notice of termination, termination letter, confirmation of cancellation, cancellation confirmation|Termination|Termination|
payment reminder, overdue notice, final notice|Payment reminder||
credit note|Credit note||
warranty card, warranty certificate, certificate of warranty, guarantee certificate|Warranty||
invoice|Invoice|Invoice|Invoice
receipt|Receipt|Receipt|
quotation, quote|Quote||
contract|Contract|Contract|"
    );

    // For everyone who gets letters in both languages, but files them under German names
    static readonly Dictionary<string, string> InGerman = new Dictionary<string, string>
    {
        { "Statement", "Abrechnung" },
        { "Contract", "Vertrag" },
        { "Invoice", "Rechnung" },
        { "Notice", "Bescheid" },
        { "Certificate", "Zeugnis" },
        { "Termination", "Kündigung" },
        { "Receipt", "Quittung" },
        { "Payslip", "Abrechnung" },
        { "Housing", "Wohnung" },
        { "Work", "Arbeit" },
        { "Pension", "Rente" },
        { "Insurance", "Versicherung" },
        { "Taxes", "Steuern" },
        { "School", "Schule" },
    };

    public static string GermanName(string name)
    {
        string other;
        return InGerman.TryGetValue(name, out other) ? other : "";
    }

    // ---------- Dates ----------

    const string Month =
        @"(Jan(?:uary)?|Feb(?:ruary)?|Mar(?:ch)?|Apr(?:il)?|May|June?|July?|Aug(?:ust)?|Sept?(?:ember)?|Oct(?:ober)?|Nov(?:ember)?|Dec(?:ember)?)\b\.?";
    const string Day = @"(?<!\d)(\d{1,2})(?:\s?(?:st|nd|rd|th))?";
    const string Year = @"((?:19|20)\d\d)(?!\d)";
    const string Range = @"(?=\s*(?:-|–|—|to\b|through\b|until\b|and\b))";
    static readonly string[] Months =
    {
        "Januar",
        "Februar",
        "März",
        "April",
        "Mai",
        "Juni",
        "Juli",
        "August",
        "September",
        "Oktober",
        "November",
        "Dezember",
    };

    // What stands around a date decides whether it is the date of the letter. In this order
    static readonly string[,] Around =
    {
        { @"\b(?:date\s+of\s+birth|birth\s?date|born(?:\s+on)?|DOB)\b", "geb." },
        {
            @"\b(?:(?:payment|amount|balance)\s+)?due\s+(?:date|by|on|before)\b|\b(?:pay(?:able)?|valid|expir\w+|renewal|delivery)\s+(?:date|by|before|until|on)\b",
            "fällig zum",
        },
        {
            @"\b(?:invoice|bill(?:ing)?|statement|issue|letter)\s+date\b|\bdate\s+(?:of\s+)?(?:issued?|invoice)\b|\b(?:issued|dated)(?:\s+on)?\b",
            "Rechnungsdatum",
        },
        { @"\bdate\b", "Datum" },
        { @"\b(?:(?:billing|statement|invoice|service|pay)\s+)?period(?:\s+(?:covered|from|of))?\b", "Abrechnungszeitraum" },
        { @"\b(?:from|starting|commencing|effective)\b(?:\s+on\b)?", "vom" },
        { @"\bsince\b", "seit" },
        { @"\b(?:to|through|until|till)\b", "bis" },
        { @"\bby\b", "zum" }, // a deadline, not the end of a period
        {
            @"\bfor(?:\s+the)?(?:\s+(?:month|year)(?:\s+of)?)?(?=\s+(?:Januar|Februar|März|April|Mai|Juni|Juli|August|September|Oktober|November|Dezember|\d))",
            "für",
        },
        { @"\bnext\b", "nächste" },
        { @"\b(?:previous|last)\b", "letzte" },
        { @"\b(?:number|no\.)(?=\W)", "Nummer" },
    };

    // March 5, 2025 -> 5.3.2025. Words are only replaced around dates, rules look at the original text
    public static string DatesAsGerman(string text, bool monthFirst)
    {
        text = Regex.Replace(text, @"\bbetween\s+(.{5,20}?)\s+and\s+(?=\S*\d|" + Month + ")", "$1 to ", I);
        text = Regex.Replace(
            text,
            @"(?<!\d)((?:19|20)\d\d)-(\d\d)-(\d\d)(?!\d)",
            m => Written(m.Groups[3], m.Groups[2], m.Groups[1])
        );
        text = Regex.Replace(
            text,
            @"(?<![\d/.-])(\d{1,2})\s?([/.-])\s?(\d{1,2})\s?\2\s?" + Year,
            m =>
            {
                int a = int.Parse(m.Groups[1].Value);
                int b = int.Parse(m.Groups[3].Value);
                bool swapped = a > 12 ? false : b > 12 || monthFirst;
                return swapped ? Written(m.Groups[3], m.Groups[1], m.Groups[4]) : Written(m.Groups[1], m.Groups[3], m.Groups[4]);
            }
        );
        text = Regex.Replace(
            text,
            @"\b" + Month + @"\s*" + Day + @"\s*[,.]?\s*" + Year,
            m => Named(m.Groups[2], m.Groups[1], m.Groups[3]),
            I
        );
        text = Regex.Replace(
            text,
            Day + @"\s*(?:of\s+)?" + Month + @"\s*,?\s*" + Year,
            m => Named(m.Groups[1], m.Groups[2], m.Groups[3]),
            I
        );
        // the first half of a range often has no year
        text = Regex.Replace(
            text,
            @"\b" + Month + @"\s*" + Day + Range,
            m => m.Groups[2].Value + "." + Number(m.Groups[1].Value) + ".",
            I
        );
        text = Regex.Replace(
            text,
            Day + @"\s*" + Month + Range,
            m => m.Groups[1].Value + "." + Number(m.Groups[2].Value) + ".",
            I
        );
        text = Regex.Replace(
            text,
            @"\b" + Month + @",?\s+" + Year,
            m => Months[Number(m.Groups[1].Value) - 1] + " " + m.Groups[2].Value,
            I
        );
        text = Regex.Replace(
            text,
            @"\b" + Month + Range + @"(?=\s*\S+\s+(?:" + string.Join("|", Months) + "))",
            m => Months[Number(m.Groups[1].Value) - 1],
            I
        );
        for (int i = 0; i < Around.GetLength(0); i++)
            text = Regex.Replace(text, Around[i, 0], Around[i, 1], I);
        return text;
    }

    // 03/05/2025 is March in the USA and May elsewhere. Another date in the same letter may tell, otherwise the region set in Windows
    public static bool MonthFirst(string text, CultureInfo region)
    {
        var all = Regex
            .Matches(text, @"(?<![\d/])(\d{1,2})/(\d{1,2})/(?:(?:19|20)\d\d|\d\d)(?!\d)")
            .Cast<Match>()
            .Select(m => Tuple.Create(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)))
            .ToArray();
        bool american = all.Any(x => x.Item1 <= 12 && x.Item2 > 12);
        bool others = all.Any(x => x.Item1 > 12 && x.Item2 <= 12);
        return american != others ? american : region.DateTimeFormat.ShortDatePattern.TrimStart().StartsWith("M");
    }

    static string Written(Group day, Group month, Group year)
    {
        return int.Parse(day.Value) + "." + int.Parse(month.Value) + "." + year.Value;
    }

    static string Named(Group day, Group month, Group year)
    {
        return int.Parse(day.Value) + "." + Number(month.Value) + "." + year.Value;
    }

    static int Number(string month)
    {
        return "janfebmaraprmayjunjulaugsepoctnovdec".IndexOf(month.Substring(0, 3).ToLowerInvariant()) / 3 + 1;
    }
}
