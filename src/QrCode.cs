// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Reads QR codes from scanned pages, also turned ones. Up to version 10 (57 modules wide, about 200 characters): a scan is flat,
// so the three corners are enough to know where every module is
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

public static class QrCode
{
    class Corner
    {
        public double X;
        public double Y;
        public double Module;
        public int Seen = 1;
    }

    public static string[] Read(Barcode.Picture p)
    {
        // Corners belong to at most one code
        var corners = Corners(p).OrderByDescending(x => x.Seen).Take(40).ToList();
        var found = new List<string>();
        for (int a = 0; a < corners.Count; a++)
        for (int b = 0; b < corners.Count; b++)
        for (int c = b + 1; c < corners.Count; c++)
        {
            if (a == b || a == c)
                continue;
            string text = Between(p, corners[a], corners[b], corners[c]);
            if (text == null)
                continue;
            found.Add(text);
            var used = new[] { corners[a], corners[b], corners[c] };
            corners.RemoveAll(used.Contains);
            a = -1;
            b = corners.Count;
            break;
        }
        return found.ToArray();
    }

    // ---------- Find ----------

    // The square in three corners: dark, light, dark, light, dark as 1:1:3:1:1, across and down
    static List<Corner> Corners(Barcode.Picture p)
    {
        var all = new List<Corner>();
        for (int y = 1; y < p.Height; y += 2)
        {
            var runs = p.Runs(y * p.Width, 1, p.Width);
            double at = 0;
            for (int i = 1; i + 4 < runs.Count; i += 2)
            {
                at += runs[i - 1];
                double module = Finder(runs[i], runs[i + 1], runs[i + 2], runs[i + 3], runs[i + 4]);
                if (module > 0)
                {
                    double x = at + runs[i] + runs[i + 1] + runs[i + 2] / 2;
                    Add(p, all, x, y, module);
                }
                at += runs[i];
            }
        }
        return all.Where(x => x.Seen > 1).ToList();
    }

    static double Finder(double a, double b, double c, double d, double e)
    {
        double module = (a + b + c + d + e) / 7;
        double off = Math.Max(0.6 * module, 0.8);
        return
            module >= 1.2
            && Math.Abs(a - module) < off
            && Math.Abs(b - module) < off
            && Math.Abs(c - 3 * module) < 1.6 * off
            && Math.Abs(d - module) < off
            && Math.Abs(e - module) < off
            ? module
            : 0;
    }

    static void Add(Barcode.Picture p, List<Corner> all, double x, double y, double module)
    {
        var down = Beside(p, x, y, 0, 1, module);
        if (down == null)
            return;
        y = Math.Floor(y) + down[0]; // counted from whole dots
        var across = Beside(p, x, y, 1, 0, module);
        if (across == null)
            return;
        x = Math.Floor(x) + across[0];
        module = (down[1] + across[1]) / 2;
        var same = all.FirstOrDefault(c => Math.Abs(c.X - x) < 2 * module && Math.Abs(c.Y - y) < 2 * module);
        if (same == null)
        {
            all.Add(
                new Corner
                {
                    X = x,
                    Y = y,
                    Module = module,
                }
            );
            return;
        }
        int n = same.Seen++;
        same.X = (same.X * n + x) / (n + 1);
        same.Y = (same.Y * n + y) / (n + 1);
        same.Module = (same.Module * n + module) / (n + 1);
    }

    // A speck of dust on the line spoils it, then the same a little beside it
    static double[] Beside(Barcode.Picture p, double x, double y, int dx, int dy, double module)
    {
        return Across(p, x, y, dx, dy, module)
            ?? Across(p, x + 0.8 * module * dy, y + 0.8 * module * dx, dx, dy, module)
            ?? Across(p, x - 0.8 * module * dy, y - 0.8 * module * dx, dx, dy, module);
    }

    // From the middle outwards in both directions: how far the middle is off, and the width of a module. null = no corner
    static double[] Across(Barcode.Picture p, double x, double y, int dx, int dy, double module)
    {
        var length = new double[2][];
        for (int side = 0; side < 2; side++)
        {
            int sign = side == 0 ? -1 : 1;
            length[side] = new double[3];
            int i = 0;
            for (int part = 0; part < 3; part++)
            {
                int from = i;
                while (i - from <= 4 * module && p.Dark(x + sign * i * dx, y + sign * i * dy) == (part != 1))
                    i++;
                length[side][part] = i - from;
            }
        }
        var l = length[0];
        var r = length[1];
        double m = Finder(l[2], l[1], l[0] + r[0] - 1, r[1], r[2]);
        return m == 0 || m > 1.6 * module || module > 1.6 * m ? null : new[] { (r[0] + r[1] + r[2] - l[0] - l[1] - l[2]) / 2, m };
    }

    // a = the corner between the other two
    static string Between(Barcode.Picture p, Corner a, Corner b, Corner c)
    {
        double most = Math.Max(a.Module, Math.Max(b.Module, c.Module));
        double least = Math.Min(a.Module, Math.Min(b.Module, c.Module));
        if (most > 1.5 * least)
            return null;
        double bx = b.X - a.X;
        double by = b.Y - a.Y;
        double cx = c.X - a.X;
        double cy = c.Y - a.Y;
        double lb = Math.Sqrt(bx * bx + by * by);
        double lc = Math.Sqrt(cx * cx + cy * cy);
        if (Math.Abs(lb - lc) > 0.1 * Math.Max(lb, lc) || Math.Abs(bx * cx + by * cy) > 0.1 * lb * lc)
            return null;
        if (bx * cy - by * cx < 0) // b has to be to the right of a, and c below
            return Between(p, a, c, b);
        // Turned codes look wider in every row by the same share, up to 1.41
        double turned = Math.Max(Math.Abs(bx), Math.Abs(by)) / lb;
        double wide = (lb + lc) / 2 / ((a.Module + b.Module + c.Module) / 3 * turned) + 7;
        int guess = (int)Math.Round((wide - 17) / 4);
        foreach (int version in new[] { guess, guess - 1, guess + 1 })
        {
            if (version < 1 || version > 10)
                continue;
            int n = 17 + 4 * version;
            var off = new double[2]; // of the fourth corner
            Func<double, double, bool> at = (x, y) =>
            {
                double u = (x - 3) / (n - 7);
                double v = (y - 3) / (n - 7);
                return p.Dark(a.X + u * bx + v * cx + u * v * off[0] + 0.5, a.Y + u * by + v * cy + u * v * off[1] + 0.5);
            };
            if (version > 1)
                FourthCorner(at, off, n, lb / (n - 7));
            var dark = new bool[n, n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                dark[x, y] = at(x, y);
            string text = Decode(dark, version);
            if (text != null)
                return text;
        }
        return null;
    }

    // There is a small square near it, too. Where it fits best, on average, tells how much the paper was distorted.
    // off is what at uses, so trying a value means writing it there
    static void FourthCorner(Func<double, double, bool> at, double[] off, int n, double module)
    {
        int best = 21; // of 25 modules, otherwise rather no correction
        double sumX = 0;
        double sumY = 0;
        int count = 0;
        for (int i = -6; i <= 6; i++)
        for (int k = -6; k <= 6; k++)
        {
            off[0] = i * module / 4;
            off[1] = k * module / 4;
            int fits = 0;
            for (int y = -2; y <= 2; y++)
            for (int x = -2; x <= 2; x++)
                if (at(n - 7 + x, n - 7 + y) == (Math.Max(Math.Abs(x), Math.Abs(y)) != 1))
                    fits++;
            if (fits < best)
                continue;
            if (fits > best)
                sumX = sumY = count = 0;
            best = fits;
            sumX += off[0];
            sumY += off[1];
            count++;
        }
        off[0] = count == 0 ? 0 : sumX / count;
        off[1] = count == 0 ? 0 : sumY / count;
    }

    // ---------- Decode ----------

    // Per version, for the levels L M Q H: bytes for correction in each block, number of blocks
    static readonly int[][] Correction =
    {
        new[] { 7, 10, 15, 20, 26, 18, 20, 24, 30, 18 },
        new[] { 10, 16, 26, 18, 24, 16, 18, 22, 22, 26 },
        new[] { 13, 22, 18, 26, 18, 24, 18, 22, 20, 24 },
        new[] { 17, 28, 22, 16, 22, 28, 26, 26, 24, 28 },
    };
    static readonly int[][] Blocks =
    {
        new[] { 1, 1, 1, 1, 1, 2, 2, 2, 2, 4 },
        new[] { 1, 1, 1, 2, 2, 4, 4, 4, 5, 5 },
        new[] { 1, 1, 2, 2, 4, 4, 6, 6, 8, 8 },
        new[] { 1, 1, 2, 4, 4, 4, 5, 6, 8, 8 },
    };
    static readonly int[] Bytes = { 26, 44, 70, 100, 134, 172, 196, 242, 292, 346 };

    static string Decode(bool[,] dark, int version)
    {
        int n = 17 + 4 * version;
        int format = Format(dark, n);
        if (format < 0)
            return null;
        int level = new[] { 1, 0, 3, 2 }[format >> 3]; // stored as M L H Q
        var read = Codewords(dark, version, format & 7);
        var content = Corrected(read, Blocks[level][version - 1], Correction[level][version - 1]);
        return content == null ? null : Text(content, version);
    }

    // Level and mask, there twice. At most 3 of 15 bits may be wrong
    static int Format(bool[,] dark, int n)
    {
        int first = 0;
        int second = 0;
        for (int i = 0; i < 15; i++)
        {
            bool one =
                i < 6 ? dark[8, i]
                : i < 8 ? dark[8, i + 1]
                : i == 8 ? dark[7, 8]
                : dark[14 - i, 8];
            bool two = i < 8 ? dark[n - 1 - i, 8] : dark[8, n - 15 + i];
            first |= (one ? 1 : 0) << i;
            second |= (two ? 1 : 0) << i;
        }
        int best = -1;
        int least = 4;
        for (int x = 0; x < 32; x++)
        {
            int rest = x;
            for (int i = 0; i < 10; i++)
                rest = rest << 1 ^ (rest >> 9) * 0x537;
            int bits = (x << 10 | rest) ^ 0x5412;
            foreach (int seen in new[] { first, second })
            {
                int off = 0;
                for (int d = bits ^ seen; d != 0; d &= d - 1)
                    off++;
                if (off < least)
                {
                    least = off;
                    best = x;
                }
            }
        }
        return best;
    }

    static bool Mask(int mask, int x, int y)
    {
        switch (mask)
        {
            case 0:
                return (x + y) % 2 == 0;
            case 1:
                return y % 2 == 0;
            case 2:
                return x % 3 == 0;
            case 3:
                return (x + y) % 3 == 0;
            case 4:
                return (x / 3 + y / 2) % 2 == 0;
            case 5:
                return x * y % 2 + x * y % 3 == 0;
            case 6:
                return (x * y % 2 + x * y % 3) % 2 == 0;
            default:
                return ((x + y) % 2 + x * y % 3) % 2 == 0;
        }
    }

    // Everything that is always the same: corners, lines between them, small squares, level and version
    static bool Fixed(int version, int x, int y)
    {
        int n = 17 + 4 * version;
        if (x < 9 && (y < 9 || y >= n - 8) || x >= n - 8 && y < 9 || x == 6 || y == 6)
            return true;
        if (version >= 7 && (x < 6 && y >= n - 11 || y < 6 && x >= n - 11))
            return true;
        if (version == 1)
            return false;
        int last = n - 7;
        var middles = version < 7 ? new[] { 6, last } : new[] { 6, (last + 6) / 2, last };
        foreach (int mx in middles)
        foreach (int my in middles)
            if (
                Math.Abs(x - mx) < 3
                && Math.Abs(y - my) < 3
                && !(mx == 6 && my == 6 || mx == 6 && my == last || mx == last && my == 6)
            )
                return true;
        return false;
    }

    // In columns of two, from the right, up and down in turn
    static byte[] Codewords(bool[,] dark, int version, int mask)
    {
        int n = 17 + 4 * version;
        var all = new byte[Bytes[version - 1]];
        int bit = 0;
        bool up = true;
        for (int right = n - 1; right > 0; right -= 2, up = !up)
        {
            if (right == 6)
                right--;
            for (int i = 0; i < n; i++)
            for (int x = right; x > right - 2; x--)
            {
                int y = up ? n - 1 - i : i;
                if (Fixed(version, x, y) || bit >= all.Length * 8)
                    continue;
                if (dark[x, y] != Mask(mask, x, y))
                    all[bit / 8] |= (byte)(0x80 >> bit % 8);
                bit++;
            }
        }
        return all;
    }

    // The blocks are mixed, byte by byte. The last ones may be one byte longer
    static byte[] Corrected(byte[] read, int count, int correction)
    {
        int shorter = count - read.Length % count;
        int length = read.Length / count;
        var blocks = Enumerable.Range(0, count).Select(i => new byte[length + (i < shorter ? 0 : 1)]).ToArray();
        int at = 0;
        for (int i = 0; i <= length - correction; i++)
        for (int b = 0; b < count; b++)
            if (i < blocks[b].Length - correction)
                blocks[b][i] = read[at++];
        for (int i = 0; i < correction; i++)
        for (int b = 0; b < count; b++)
            blocks[b][blocks[b].Length - correction + i] = read[at++];
        var content = new List<byte>();
        foreach (var b in blocks)
        {
            if (!Repair(b, correction))
                return null;
            content.AddRange(b.Take(b.Length - correction));
        }
        return content.ToArray();
    }

    // ---------- Reed-Solomon ----------

    static readonly int[] Power = new int[510];
    static readonly int[] Log = new int[256];

    static QrCode()
    {
        for (int i = 0, x = 1; i < 255; i++)
        {
            Power[i] = Power[i + 255] = x;
            Log[x] = i;
            x <<= 1;
            if (x > 255)
                x ^= 0x11D;
        }
    }

    static int Times(int a, int b)
    {
        return a == 0 || b == 0 ? 0 : Power[Log[a] + Log[b]];
    }

    static int Inverse(int a)
    {
        return Power[255 - Log[a]];
    }

    // lowest first
    static int Value(int[] polynomial, int x)
    {
        int sum = 0;
        for (int i = polynomial.Length - 1; i >= 0; i--)
            sum = Times(sum, x) ^ polynomial[i];
        return sum;
    }

    // false = too many errors
    static bool Repair(byte[] block, int correction)
    {
        Func<int[]> syndromes = () =>
            Enumerable.Range(0, correction).Select(i => block.Aggregate(0, (sum, b) => Times(sum, Power[i]) ^ b)).ToArray();
        var s = syndromes();
        if (s.All(x => x == 0))
            return true;
        // Berlekamp-Massey: the polynomial whose roots are the places of the errors
        var places = new int[correction + 1];
        var before = new int[correction + 1];
        places[0] = before[0] = 1;
        int errors = 0;
        int since = 1;
        int last = 1;
        for (int i = 0; i < correction; i++)
        {
            int off = s[i];
            for (int k = 1; k <= errors; k++)
                off ^= Times(places[k], s[i - k]);
            if (off == 0)
            {
                since++;
                continue;
            }
            var old = (int[])places.Clone();
            int factor = Times(off, Inverse(last));
            for (int k = 0; k + since <= correction; k++)
                places[k + since] ^= Times(factor, before[k]);
            if (2 * errors > i)
            {
                since++;
                continue;
            }
            errors = i + 1 - errors;
            before = old;
            last = off;
            since = 1;
        }
        if (errors > correction / 2)
            return false;
        // Forney: how much each one is off
        var amounts = new int[correction];
        for (int i = 0; i < correction; i++)
        for (int k = 0; k <= i; k++)
            amounts[i] ^= Times(s[i - k], places[k]);
        var slope = new int[correction];
        for (int k = 1; k <= correction; k += 2)
            slope[k - 1] = places[k];
        int found = 0;
        for (int i = 0; i < block.Length; i++)
        {
            int power = block.Length - 1 - i;
            int x = Power[(255 - power) % 255];
            if (Value(places, x) != 0)
                continue;
            int down = Value(slope, x);
            if (down == 0)
                return false;
            block[i] ^= (byte)Times(Power[power], Times(Value(amounts, x), Inverse(down)));
            found++;
        }
        return found == errors && syndromes().All(x => x == 0);
    }

    // ---------- Text ----------

    static string Text(byte[] content, int version)
    {
        int at = 0;
        Func<int, int> next = count =>
        {
            int v = 0;
            for (int i = 0; i < count; i++, at++)
                v = v << 1 | (at < content.Length * 8 ? content[at / 8] >> 7 - at % 8 & 1 : 0);
            return v;
        };
        var bytes = new List<byte>(); // everything as UTF-8, one character can be spread over two parts
        const string letters = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";
        while (at + 4 <= content.Length * 8)
        {
            int kind = next(4);
            if (kind == 0)
                break;
            if (kind == 7) // which character set, practically always UTF-8
            {
                int first = next(8);
                if (first >= 128)
                    next(first >= 192 ? 16 : 8);
                continue;
            }
            if (kind != 1 && kind != 2 && kind != 4)
                return null; // Japanese, or one text spread over several codes
            int count = next(
                kind == 1
                    ? version < 10
                        ? 10
                        : 12
                    : kind == 2
                        ? version < 10
                            ? 9
                            : 11
                        : version < 10
                            ? 8
                            : 16
            );
            if (count > content.Length * 4)
                return null;
            var t = new StringBuilder();
            if (kind == 4)
                for (int i = 0; i < count; i++)
                    bytes.Add((byte)next(8));
            else if (kind == 1)
                for (; count > 0; count -= 3)
                {
                    int digits = Math.Min(3, count);
                    t.Append(
                        next(
                                digits == 3 ? 10
                                : digits == 2 ? 7
                                : 4
                            )
                            .ToString(new string('0', digits))
                    );
                }
            else
                for (; count > 0; count -= 2)
                {
                    int v = next(count > 1 ? 11 : 6);
                    if (v >= (count > 1 ? 45 * 45 : 45))
                        return null;
                    if (count > 1)
                        t.Append(letters[v / 45]);
                    t.Append(letters[v % 45]);
                }
            bytes.AddRange(Encoding.ASCII.GetBytes(t.ToString()));
        }
        if (bytes.Count == 0)
            return null;
        try
        {
            return new UTF8Encoding(false, true).GetString(bytes.ToArray());
        }
        catch (DecoderFallbackException)
        {
            return Encoding.GetEncoding(28591).GetString(bytes.ToArray());
        }
    }
}
