// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Invisible text for PDFs: the words exactly over their picture, and a font without visible letters that is made here
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

public static class PdfText
{
    const double Advance = 0.5; // every letter is as wide as half the font size, then stretched to the width of the word
    const double Below = 0.2; // this part of the height is below the baseline

    // Commands that write the words. scale = points per dot
    public static string Commands(PageText p, double scale)
    {
        var t = new StringBuilder("BT 3 Tr\n"); // 3 = invisible
        double a = p.Angle * Math.PI / 180;
        string direction =
            Figure(Math.Cos(a)) + " " + Figure(-Math.Sin(a)) + " " + Figure(Math.Sin(a)) + " " + Figure(Math.Cos(a));
        foreach (var line in p.Lines)
        {
            var words = line.Where(w => w.Text != "" && w.Width > 0 && w.Height > 0).ToArray();
            if (words.Length == 0)
                continue;
            // one height for the whole line, so marking it does not look ragged. Not if it is crooked
            double top = words.Min(w => w.Y);
            double height = words.Max(w => w.Y + w.Height) - top;
            bool level = height < 1.6 * words.Max(w => w.Height);
            for (int i = 0; i < words.Length; i++)
            {
                var w = words[i];
                if (!level)
                {
                    top = w.Y;
                    height = w.Height;
                }
                if (i == 0 || !level)
                    t.Append("/T " + Figure(height * scale) + " Tf\n");
                double x;
                double y;
                p.ToImage(w.X, top + height * (1 - Below), out x, out y);
                t.Append(direction + " " + Figure(x * scale) + " " + Figure((p.Height - y) * scale) + " Tm\n");
                t.Append(Stretched(w.Text, w.Width, height));
                double gap = i + 1 < words.Length ? words[i + 1].X - w.X - w.Width : 0;
                if (i + 1 < words.Length)
                    t.Append(Stretched(" ", Math.Max(gap, height * 0.05), height));
            }
        }
        return t + "ET";
    }

    static string Stretched(string text, double width, double height)
    {
        return Figure(100 * width / (text.Length * Advance * height))
            + " Tz <"
            + string.Concat(text.Select(c => ((int)c).ToString("X4")))
            + "> Tj\n";
    }

    // The objects of the font, the first one is the font itself. number = its number in the PDF, the others follow
    public static List<byte[]> Font(int number)
    {
        var file = FontFile();
        var glyphs = new byte[65536 * 2]; // every letter looks like glyph 1: like nothing
        for (int i = 1; i < glyphs.Length; i += 2)
            glyphs[i] = 1;
        return new List<byte[]>
        {
            Ascii(
                "<</Type/Font/Subtype/Type0/BaseFont/ScanEditorInvisible/Encoding/Identity-H/DescendantFonts["
                    + (number + 1)
                    + " 0 R]/ToUnicode "
                    + (number + 2)
                    + " 0 R>>"
            ),
            Ascii(
                "<</Type/Font/Subtype/CIDFontType2/BaseFont/ScanEditorInvisible/CIDSystemInfo<</Registry(Adobe)/Ordering(Identity)/Supplement 0>>/FontDescriptor "
                    + (number + 3)
                    + " 0 R/DW 500/CIDToGIDMap "
                    + (number + 4)
                    + " 0 R>>"
            ),
            Stream(Ascii(ToUnicode()), ""),
            Ascii(
                "<</Type/FontDescriptor/FontName/ScanEditorInvisible/Flags 5/FontBBox[0 -200 500 800]/ItalicAngle 0/Ascent 800/Descent -200/CapHeight 800/StemV 80/FontFile2 "
                    + (number + 5)
                    + " 0 R>>"
            ),
            Stream(glyphs, ""),
            Stream(file, "/Length1 " + file.Length),
        };
    }

    // The numbers of the letters are Unicode already, PDF programs need it in writing. At most 100 per block, and never across a high byte
    static string ToUnicode()
    {
        var t = new StringBuilder(
            "/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n/CIDSystemInfo <</Registry (Adobe) /Ordering (UCS) /Supplement 0>> def\n"
                + "/CMapName /Adobe-Identity-UCS def\n/CMapType 2 def\n1 begincodespacerange\n<0000> <FFFF>\nendcodespacerange\n"
        );
        var high = Enumerable.Range(0, 256).Where(x => x < 0xD8 || x > 0xDF).ToArray();
        for (int i = 0; i < high.Length; i += 100)
        {
            var block = high.Skip(i).Take(100).ToArray();
            t.Append(block.Length + " beginbfrange\n");
            foreach (int x in block)
                t.Append(string.Format("<{0:X2}00> <{0:X2}FF> <{0:X2}00>\n", x));
            t.Append("endbfrange\n");
        }
        return t + "endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend";
    }

    // The smallest TrueType font: two glyphs without any lines, 1000 units, all 500 wide
    static byte[] FontFile()
    {
        var tables = new SortedDictionary<string, byte[]>(StringComparer.Ordinal)
        {
            { "glyf", new byte[4] },
            {
                "head",
                Words(1, 0, 1, 0, 0, 0, 0x5F0F, 0x3CF5, 0, 1000, 0, 0, 0, 0, 0, 0, 0, 0, 0, -200, 500, 800, 0, 8, 2, 0, 0)
            },
            { "hhea", Words(1, 0, 800, -200, 0, 500, 0, 0, 500, 1, 0, 0, 0, 0, 0, 0, 0, 2) },
            { "hmtx", Words(500, 0, 500, 0) },
            { "loca", Words(0, 0, 0) },
            { "maxp", Words(1, 0, 2, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0) },
        };
        var f = new List<byte>(Words(1, 0, tables.Count, 64, 2, 32));
        int place = 12 + 16 * tables.Count;
        foreach (var x in tables)
        {
            f.AddRange(Ascii(x.Key));
            f.AddRange(Four(Sum(x.Value)));
            f.AddRange(Four((uint)place));
            f.AddRange(Four((uint)x.Value.Length));
            place += (x.Value.Length + 3) / 4 * 4;
        }
        int head = 0;
        foreach (var x in tables)
        {
            if (x.Key == "head")
                head = f.Count;
            f.AddRange(x.Value);
            while (f.Count % 4 != 0)
                f.Add(0);
        }
        var all = f.ToArray();
        Four(0xB1B0AFBA - Sum(all)).CopyTo(all, head + 8);
        return all;
    }

    static byte[] Words(params int[] values)
    {
        return values.SelectMany(x => new[] { (byte)(x >> 8), (byte)x }).ToArray();
    }

    static byte[] Four(uint x)
    {
        return new[] { (byte)(x >> 24), (byte)(x >> 16), (byte)(x >> 8), (byte)x };
    }

    static uint Sum(byte[] b)
    {
        uint sum = 0;
        for (int i = 0; i < b.Length; i++)
            sum += (uint)b[i] << 24 - i % 4 * 8;
        return sum;
    }

    // A compressed stream. more = further entries
    public static byte[] Stream(byte[] content, string more)
    {
        using (var m = new MemoryStream())
        {
            m.WriteByte(0x78);
            m.WriteByte(0x9C);
            using (var d = new DeflateStream(m, CompressionLevel.Optimal, true))
                d.Write(content, 0, content.Length);
            uint a = 1;
            uint b = 0;
            foreach (byte x in content)
            {
                a = (a + x) % 65521;
                b = (b + a) % 65521;
            }
            m.Write(Four(b << 16 | a), 0, 4);
            var body = m.ToArray();
            return Ascii("<<" + more + "/Filter/FlateDecode/Length " + body.Length + ">>stream\n")
                .Concat(body)
                .Concat(Ascii("\nendstream"))
                .ToArray();
        }
    }

    public static byte[] Ascii(string t)
    {
        return Encoding.ASCII.GetBytes(t);
    }

    static string Figure(double d)
    {
        return d.ToString("0.####", CultureInfo.InvariantCulture);
    }
}
