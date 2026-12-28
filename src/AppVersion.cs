// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Version number: 1.1.0, or as a beta 1.1.0-beta.2. Order: 1.1.0-beta.1, 1.1.0-beta.2, 1.1.0
using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

public class AppVersion : IComparable<AppVersion>
{
    readonly Version numberText;
    readonly int beta; // 0 = normal version

    AppVersion(Version numberText, int beta)
    {
        this.numberText = numberText;
        this.beta = beta;
    }

    // With or without a leading v; null = not a version number
    public static AppVersion Read(string text)
    {
        var m = Regex.Match(text ?? "", @"^v?(\d{1,5})\.(\d{1,5})\.(\d{1,5})(-beta\.([1-9]\d{0,4}))?$");
        if (!m.Success)
            return null;
        Func<int, int> part = i => int.Parse(m.Groups[i].Value);
        return new AppVersion(new Version(part(1), part(2), part(3)), m.Groups[5].Success ? part(5) : 0);
    }

    // The text counts, not the fourth number of the Windows file version: by that a beta would be newer than the final version
    public static readonly AppVersion Own = Read(
        Assembly
            .GetExecutingAssembly()
            .GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute), false)
            .Cast<AssemblyInformationalVersionAttribute>()
            .Single()
            .InformationalVersion
    );

    public bool IsBeta
    {
        get { return beta > 0; }
    }

    public bool SelfBuilt
    {
        get { return numberText.Equals(new Version(0, 0, 0)); }
    }

    public int CompareTo(AppVersion others)
    {
        int c = numberText.CompareTo(others.numberText);
        return c != 0 ? c : (IsBeta ? beta : int.MaxValue).CompareTo(others.IsBeta ? others.beta : int.MaxValue);
    }

    public override string ToString()
    {
        return numberText + (IsBeta ? "-beta." + beta : "");
    }
}
