// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Reads barcodes (Code 128, Code 39) from scanned pages, in all four directions; QR codes: QrCode.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using GD = System.Drawing;
using GDI = System.Drawing.Imaging;

public static class Barcode
{
    // Brightness per dot, and from where on a dot counts as dark
    public class Picture
    {
        public int Width;
        public int Height;
        public byte[] Gray;
        public int Limit;

        public Picture(string file)
        {
            using (var image = new GD.Bitmap(file))
            {
                Width = image.Width;
                Height = image.Height;
                Gray = new byte[Width * Height];
                var d = image.LockBits(
                    new GD.Rectangle(0, 0, Width, Height),
                    GDI.ImageLockMode.ReadOnly,
                    GDI.PixelFormat.Format24bppRgb
                );
                var line = new byte[d.Stride];
                for (int y = 0; y < Height; y++)
                {
                    Marshal.Copy(d.Scan0 + y * d.Stride, line, 0, line.Length);
                    for (int x = 0, i = 0; x < Width; x++, i += 3)
                        Gray[y * Width + x] = (byte)((line[i] * 11 + line[i + 1] * 59 + line[i + 2] * 30) / 100);
                }
                image.UnlockBits(d);
            }
            // Half of the way from the paper, the most common brightness, to black
            var hist = new int[256];
            foreach (byte v in Gray)
                hist[v]++;
            int half = 0;
            int paper = 0;
            while (paper < 255 && (half += hist[paper]) < Gray.Length / 2)
                paper++;
            Limit = Math.Max(40, paper * 55 / 100);
        }

        public bool Dark(double x, double y)
        {
            int column = (int)x;
            int row = (int)y;
            return column >= 0 && row >= 0 && column < Width && row < Height && Gray[row * Width + column] < Limit;
        }

        // Lengths of light and dark in turn, starting with light. Edges between two dots are estimated from their brightness
        public List<double> Runs(int start, int step, int count)
        {
            var runs = new List<double>();
            bool dark = false;
            double from = 0;
            int previous = 255;
            for (int i = 0; i < count; i++)
            {
                int v = Gray[start + i * step];
                if (v < Limit != dark)
                {
                    double edge = i == 0 ? 0 : i - 0.5 + (double)(Limit - previous) / (v - previous) - 0.5;
                    runs.Add(edge - from);
                    from = edge;
                    dark = !dark;
                }
                previous = v;
            }
            runs.Add(count - from);
            if (dark)
                runs.Add(0);
            return runs;
        }
    }

    // What the codes on the page contain, each only once
    public static string[] Read(string file)
    {
        var p = new Picture(file);
        var found = new Dictionary<string, int>();
        // about every 1 mm at 300 dpi
        for (int y = 4; y < p.Height; y += 12)
            Line(p.Runs(y * p.Width, 1, p.Width), found);
        for (int x = 4; x < p.Width; x += 12)
            Line(p.Runs(x, p.Width, p.Height), found);
        // On a single line it can be chance
        return found.Where(x => x.Value > 1).Select(x => x.Key).Concat(QrCode.Read(p)).Distinct().ToArray();
    }

    static void Line(List<double> runs, Dictionary<string, int> found)
    {
        if (runs.Count < 25)
            return;
        var here = new HashSet<string>();
        for (int direction = 0; direction < 2; direction++)
        {
            for (int i = 1; i + 24 < runs.Count; i += 2)
            {
                string text = Code128(runs, i) ?? Code39(runs, i);
                if (text != null)
                    here.Add(text);
            }
            runs.Reverse();
        }
        foreach (var x in here)
        {
            int n;
            found.TryGetValue(x, out n);
            found[x] = n + 1;
        }
    }

    // ---------- Code 128 ----------

    // Widths of the 3 bars and 3 gaps of each character, 103 to 105 start it, 106 ends it (with one more bar of 2)
    static readonly int[][] Characters = (
        "212222 222122 222221 121223 121322 131222 122213 122312 132212 221213 221312 231212 112232 122132 122231 113222 123122 123221 "
        + "223211 221132 221231 213212 223112 312131 311222 321122 321221 312212 322112 322211 212123 212321 232121 111323 131123 131321 "
        + "112313 132113 132311 211313 231113 231311 112133 112331 132131 113123 113321 133121 313121 211331 231131 213113 213311 213131 "
        + "311123 311321 331121 312113 312311 332111 314111 221411 431111 111224 111422 121124 121421 141122 141221 112214 112412 122114 "
        + "122411 142112 142211 241211 221114 413111 241112 134111 111242 121142 121241 114212 124112 124211 411212 421112 421211 212141 "
        + "214121 412121 111143 111341 131141 114113 114311 411113 411311 113141 114131 311141 411131 211412 211214 211232 233111"
    )
        .Split(' ')
        .Select(x => x.Select(c => c - '0').ToArray())
        .ToArray();

    // -1 = none. Bars grow when printing and gaps shrink, but a bar with its gap stays the same: that is what is compared
    static int Character(List<double> runs, int at, int first, int last)
    {
        double sum = 0;
        for (int i = 0; i < 6; i++)
            sum += runs[at + i];
        double module = sum / 11;
        if (module < 0.8)
            return -1;
        int best = -1;
        double least = 1.6;
        for (int c = first; c <= last; c++)
        {
            var w = Characters[c];
            double off = 0;
            for (int i = 0; i < 5 && off < least; i++)
                off += Math.Abs((runs[at + i] + runs[at + i + 1]) / module - w[i] - w[i + 1]);
            for (int i = 0; i < 6 && off < least; i++)
                off += 0.2 * Math.Abs(runs[at + i] / module - w[i]);
            if (off < least)
            {
                least = off;
                best = c;
            }
        }
        return best;
    }

    static string Code128(List<double> runs, int at)
    {
        int start = Character(runs, at, 103, 105);
        if (start < 0)
            return null;
        double module = (runs[at] + runs[at + 1] + runs[at + 2] + runs[at + 3] + runs[at + 4] + runs[at + 5]) / 11;
        if (runs[at - 1] < 5 * module)
            return null;
        var values = new List<int>();
        for (int i = at + 6; ; i += 6)
        {
            if (i + 6 >= runs.Count)
                return null;
            int c = Character(runs, i, 0, 106);
            if (c < 0 || c >= 103 && c < 106)
                return null;
            if (c < 106)
            {
                values.Add(c);
                continue;
            }
            if (i + 7 < runs.Count && runs[i + 7] < 5 * module)
                return null;
            break;
        }
        if (values.Count < 2)
            return null;
        int check = values.Last();
        values.RemoveAt(values.Count - 1);
        if ((start + values.Select((v, i) => v * (i + 1)).Sum()) % 103 != check)
            return null;
        return Text128(start - 103, values);
    }

    // set: 0 = A (capitals and control characters), 1 = B (capitals and small letters), 2 = C (two digits each)
    static string Text128(int set, List<int> values)
    {
        var t = new StringBuilder();
        bool other = false; // only the next one from the other set
        foreach (int v in values)
        {
            int now = other ? 1 - set : set;
            other = false;
            if (now == 2)
            {
                if (v < 100)
                    t.Append(v.ToString("00"));
                else if (v < 102)
                    set = 101 - v;
            }
            else if (v < 64 || v < 96 && now == 1)
                t.Append((char)(v + 32));
            else if (v < 96)
                t.Append((char)(v - 64));
            else if (v == 98)
                other = true;
            else if (v == 99)
                set = 2;
            else if (v == 100)
                set = 1;
            else if (v == 101)
                set = 0;
        }
        return t.Length == 0 ? null : t.ToString();
    }

    // ---------- Code 39 ----------

    const string Letters39 = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ-. $/+%*";

    // One bit for each of the 9 bars and gaps, 1 = wide
    static readonly int[] Widths39 = (
        "034 121 061 160 031 130 070 025 124 064 109 049 148 019 118 058 00D 10C 04C 01C 103 043 142 013 112 052 007 106 046 016 "
        + "181 0C1 1C0 091 190 0D0 085 184 0C4 0A8 0A2 08A 02A 094"
    )
        .Split(' ')
        .Select(x => Convert.ToInt32(x, 16))
        .ToArray();

    static char Letter39(List<double> runs, int at)
    {
        var sorted = runs.GetRange(at, 9);
        sorted.Sort();
        if (sorted[0] < 0.8 || sorted[6] < 1.5 * sorted[5] || sorted[5] > 2.2 * sorted[0] || sorted[8] > 1.6 * sorted[6])
            return '\0';
        double limit = (sorted[5] + sorted[6]) / 2;
        int bits = 0;
        for (int i = 0; i < 9; i++)
            bits = bits << 1 | (runs[at + i] > limit ? 1 : 0);
        int n = Array.IndexOf(Widths39, bits);
        return n < 0 ? '\0' : Letters39[n];
    }

    // It has no check digit, so everything else must fit: * at both ends, all letters equally wide, paper on both sides
    static string Code39(List<double> runs, int at)
    {
        if (Letter39(runs, at) != '*')
            return null;
        double width = runs.GetRange(at, 9).Sum();
        if (runs[at - 1] < width / 3)
            return null;
        var t = new StringBuilder();
        for (int i = at + 10; i + 9 < runs.Count; i += 10)
        {
            char c = Letter39(runs, i);
            double w = runs.GetRange(i, 9).Sum();
            if (c == '\0' || w > 1.15 * width || w < 0.85 * width || runs[i - 1] > width / 3)
                return null;
            if (c == '*')
                return t.Length > 2 && runs[i + 9] >= width / 3 ? t.ToString() : null;
            t.Append(c);
        }
        return null;
    }
}
