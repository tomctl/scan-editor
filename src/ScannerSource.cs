// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// What a scanner allows for its feeder or its glass (sizes, resolutions, colors), read from its eSCL answer ScannerCapabilities
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;

public class ScannerSource
{
    // A device can have several, for example color only up to 300 dpi
    class Profile
    {
        public string[] Colors;
        public string[] Formats;
        public bool NewFormats; // names them in the newer field, so it understands that in the job, too
        public int[] Resolutions;
        public int Min;
        public int Max; // 0 = no range given
        public int Step;
    }

    const string Jpeg = "image/jpeg";

    Profile[] profiles = new Profile[0];
    int maxWidth; // in 1/300 inch, 0 = not given
    int maxHeight;

    // The part of the answer with this name, null = missing or not understood
    public static ScannerSource Read(XmlElement root, string name)
    {
        var part = root == null ? null : All(root, name).FirstOrDefault();
        if (part == null)
            return null;
        return new ScannerSource
        {
            profiles = All(part, "SettingProfile").Select(x => ReadProfile(Resolved(root, x))).ToArray(),
            maxWidth = Number(part, "MaxWidth"),
            maxHeight = Number(part, "MaxHeight"),
        };
    }

    // Forgiving: some devices forget to declare their prefixes or write the document type in a way that is not allowed
    public static XmlElement Parse(string xml)
    {
        try
        {
            string clean = Regex.Replace(
                xml.TrimStart('\uFEFF', ' ', '\r', '\n', '\t'),
                "<!doctype[^>]*>",
                "",
                RegexOptions.IgnoreCase
            );
            using (var text = new XmlTextReader(new StringReader(clean)))
            {
                text.Namespaces = false;
                text.XmlResolver = null;
                text.DtdProcessing = DtdProcessing.Prohibit;
                var d = new XmlDocument { XmlResolver = null };
                d.Load(text);
                return d.DocumentElement;
            }
        }
        catch (XmlException)
        {
            return null;
        }
    }

    static string NameOf(XmlNode x)
    {
        return x.Name.Substring(x.Name.IndexOf(':') + 1);
    }

    static IEnumerable<XmlElement> All(XmlNode x, string name)
    {
        foreach (var child in x.ChildNodes.OfType<XmlElement>())
        {
            if (NameOf(child) == name)
                yield return child;
            foreach (var deeper in All(child, name))
                yield return deeper;
        }
    }

    public static string[] Texts(XmlElement x, string name)
    {
        return x == null ? new string[0] : All(x, name).Select(y => y.InnerText.Trim()).Where(y => y != "").ToArray();
    }

    static int Number(XmlElement x, string name)
    {
        int z;
        return int.TryParse(Texts(x, name).FirstOrDefault(), out z) && z > 0 ? z : 0;
    }

    // Some only refer to a profile that is described elsewhere
    static XmlElement Resolved(XmlElement root, XmlElement profile)
    {
        string other = profile.GetAttribute("ref");
        return other == ""
            ? profile
            : All(root, "SettingProfile").FirstOrDefault(x => x.GetAttribute("name") == other) ?? profile;
    }

    static Profile ReadProfile(XmlElement x)
    {
        var range = All(x, "XResolutionRange").FirstOrDefault();
        return new Profile
        {
            Colors = Texts(x, "ColorMode"),
            Formats = Texts(x, "DocumentFormat").Concat(Texts(x, "DocumentFormatExt")).ToArray(),
            NewFormats = Texts(x, "DocumentFormatExt").Contains(Jpeg),
            Resolutions = All(x, "DiscreteResolution")
                .Where(y => Number(y, "XResolution") == Number(y, "YResolution"))
                .Select(y => Number(y, "XResolution"))
                .Where(y => y > 0)
                .ToArray(),
            Min = range == null ? 0 : Number(range, "Min"),
            Max = range == null ? 0 : Number(range, "Max"),
            Step = range == null ? 1 : Math.Max(1, Number(range, "Step")),
        };
    }

    // Changes the wishes into what the device can do
    public void Adapt(ref int width, ref int height, ref int dpi, ref string mode, ref bool newFormat)
    {
        if (maxWidth > 0)
            width = Math.Min(width, maxWidth);
        if (maxHeight > 0)
            height = Math.Min(height, maxHeight);
        string wish = mode;
        var p = profiles
            .OrderBy(x => x.Formats.Length == 0 || x.Formats.Contains(Jpeg) ? 0 : 1)
            .ThenBy(x => x.Colors.Contains(wish) ? 0 : 1)
            .FirstOrDefault();
        if (p == null)
            return;
        if (!p.Colors.Contains(mode))
            mode = new[] { "RGB24", "Grayscale8" }.FirstOrDefault(p.Colors.Contains) ?? mode;
        newFormat = p.NewFormats;
        dpi = Resolution(p, dpi);
    }

    // Rather a little finer than asked for: coarser ones are bad for the text recognition
    static int Resolution(Profile p, int wish)
    {
        if (p.Resolutions.Length > 0)
            return p.Resolutions.Any(x => x >= wish) ? p.Resolutions.Where(x => x >= wish).Min() : p.Resolutions.Max();
        if (p.Max == 0)
            return wish;
        if (wish <= p.Min)
            return p.Min;
        int up = p.Min + (wish - p.Min + p.Step - 1) / p.Step * p.Step;
        return Math.Min(up, p.Max);
    }
}
