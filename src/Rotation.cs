// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Detect skewed pages and straighten them
using System;
using System.Linq;
using System.Runtime.InteropServices;
using GD = System.Drawing;
using GDI = System.Drawing.Imaging;

public static class Rotation
{
    public static void Jpeg(GD.Image b, string destinationPath)
    {
        using (var p = new GDI.EncoderParameters(1))
        {
            p.Param[0] = new GDI.EncoderParameter(GDI.Encoder.Quality, 90L);
            b.Save(destinationPath, GDI.ImageCodecInfo.GetImageEncoders().First(x => x.FormatID == GDI.ImageFormat.Jpeg.Guid), p);
        }
    }

    // degrees: 90, 180 or 270 clockwise
    public static void Rotate(string file, string destinationPath, int degrees)
    {
        using (var b = new GD.Bitmap(file))
        {
            b.RotateFlip(
                degrees == 90 ? GD.RotateFlipType.Rotate90FlipNone
                : degrees == 180 ? GD.RotateFlipType.Rotate180FlipNone
                : GD.RotateFlipType.Rotate270FlipNone
            );
            Jpeg(b, destinationPath);
        }
    }

    // By how many degrees must the page be rotated to be readable? 0 if in doubt. text = content of the page afterwards
    public static int Status(string file, out string text)
    {
        PageText words;
        return Status(file, out text, out words);
    }

    // words = where they are afterwards
    public static int Status(string file, out string text, out PageText words)
    {
        text = Suggestion.Read(file, out words);
        int current = Suggestion.Readable(text);
        int best = 0;
        int points = 0;
        if (current >= 4)
            return 0;
        foreach (int g in new[] { 180, 90, 270 })
        {
            string z = file + "." + g + ".jpg";
            string t;
            PageText turned;
            try
            {
                Rotate(file, z, g);
                t = Suggestion.Read(z, out turned);
            }
            finally
            {
                System.IO.File.Delete(z);
            }
            int p = Suggestion.Readable(t);
            if (p > points && p >= 3 && p >= 2 * current + 1)
            {
                best = g;
                points = p;
                text = t;
                words = turned;
            }
            if (points >= 6)
                break;
        }
        return best;
    }

    // true = rotated and written to the destination; false = was straight or not certain, keep using the original
    public static bool Straighten(string file, string destinationPath)
    {
        using (var b = new GD.Bitmap(file))
        {
            double w = Angle(b);
            if (Math.Abs(w) < 0.08)
                return false;
            using (var z = new GD.Bitmap(b.Width, b.Height, GDI.PixelFormat.Format24bppRgb))
            {
                z.SetResolution(b.HorizontalResolution, b.VerticalResolution);
                using (var g = GD.Graphics.FromImage(z))
                {
                    g.Clear(PaperColor(b)); // otherwise white wedges would remain at the edge
                    g.InterpolationMode = GD.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = GD.Drawing2D.PixelOffsetMode.HighQuality;
                    g.TranslateTransform(b.Width / 2f, b.Height / 2f);
                    g.RotateTransform((float)-w);
                    g.TranslateTransform(-b.Width / 2f, -b.Height / 2f);
                    g.DrawImage(b, new GD.Rectangle(0, 0, b.Width, b.Height), 0, 0, b.Width, b.Height, GD.GraphicsUnit.Pixel);
                }
                Jpeg(z, destinationPath);
                PageText.Straightened(file, destinationPath, w);
                return true;
            }
        }
    }

    // Most common color of the page: per channel the median of a small version, with text and tables that is the paper.
    // If something dark dominates, for example a photo, then white
    public static GD.Color PaperColor(GD.Bitmap image)
    {
        using (var small = new GD.Bitmap(60, 85, GDI.PixelFormat.Format24bppRgb))
        {
            using (var g = GD.Graphics.FromImage(small))
                g.DrawImage(image, 0, 0, small.Width, small.Height);
            var points = Enumerable
                .Range(0, small.Width * small.Height)
                .Select(i => small.GetPixel(i % small.Width, i / small.Width))
                .ToArray();
            Func<Func<GD.Color, byte>, int> center = channel =>
                points.Select(channel).OrderBy(x => x).ElementAt(points.Length / 2);
            var color = GD.Color.FromArgb(center(p => p.R), center(p => p.G), center(p => p.B));
            return color.GetBrightness() > 0.8 ? color : GD.Color.White;
        }
    }

    // Degrees clockwise, 0 = straight or unclear. At the right angle, lines of text give the sharpest edges between line and gap
    public static double Angle(GD.Bitmap image)
    {
        int w = 1500;
        int h = Math.Max(1, (int)(1500.0 * image.Height / image.Width));
        byte[] gray = new byte[w * h];
        using (var b = new GD.Bitmap(w, h, GDI.PixelFormat.Format24bppRgb))
        {
            using (var g = GD.Graphics.FromImage(b))
            {
                g.InterpolationMode = GD.Drawing2D.InterpolationMode.HighQualityBilinear;
                g.DrawImage(image, 0, 0, w, h);
            }
            var d = b.LockBits(new GD.Rectangle(0, 0, w, h), GDI.ImageLockMode.ReadOnly, GDI.PixelFormat.Format24bppRgb);
            var z = new byte[d.Stride * h];
            Marshal.Copy(d.Scan0, z, 0, z.Length);
            b.UnlockBits(d);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * d.Stride + x * 3;
                gray[y * w + x] = (byte)((z[i] * 11 + z[i + 1] * 59 + z[i + 2] * 30) / 100);
            }
        }
        var hist = new int[256];
        foreach (var v in gray)
            hist[v]++;
        int paper = 0;
        int s = 0;
        while (paper < 255 && (s += hist[paper]) < gray.Length / 2)
            paper++;
        // only lower edges of dark spots, without the margin (shadows, punch holes)
        int rx = w * 7 / 100;
        int ry = h * 3 / 100;
        int n = 0;
        var px = new float[w * h / 4];
        var py = new float[w * h / 4];
        for (int y = ry; y < h - ry - 1; y++)
        for (int x = rx; x < w - rx && n < px.Length; x++)
            if (gray[y * w + x] < paper - 60 && gray[(y + 1) * w + x] >= paper - 60)
            {
                px[n] = x - w / 2;
                py[n++] = y;
            }
        if (n < 150)
            return 0;
        var slot = new double[h + w];
        Func<double, double> quality = degrees =>
        {
            Array.Clear(slot, 0, slot.Length);
            double t = Math.Tan(degrees * Math.PI / 180);
            double c = Math.Cos(degrees * Math.PI / 180);
            int o = w / 2;
            for (int i = 0; i < n; i++)
            {
                double v = (py[i] - px[i] * t) * c + o;
                int k = (int)v;
                double r = v - k;
                if (k < 0 || k + 1 >= slot.Length)
                    continue;
                slot[k] += 1 - r;
                slot[k + 1] += r;
            }
            double q = 0;
            foreach (var v in slot)
                q += v * v;
            return q;
        };
        var coarse = Enumerable.Range(-80, 161).Select(i => i / 8.0).Select(g => Tuple.Create(g, quality(g))).ToArray();
        var best = coarse.OrderByDescending(x => x.Item2).First();
        double center = coarse.Select(x => x.Item2).OrderBy(x => x).ElementAt(coarse.Length / 2);
        if (best.Item2 < 1.5 * center || Math.Abs(best.Item1) > 9.5)
            return 0;
        for (double far = 0.0625; far > 0.01; far /= 2)
            foreach (var g in new[] { best.Item1 - far, best.Item1 + far })
            {
                double q = quality(g);
                if (q > best.Item2)
                    best = Tuple.Create(g, q);
            }
        return best.Item1;
    }
}
