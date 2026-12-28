// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Create PDFs from scans without another program. PdfReader opens existing ones
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

public static class Pdf
{
    // Put a copy into a folder, never overwrite anything: if the name exists, (2) is added. Returns the file name
    public static string PutDown(string pdf, string folder, string name)
    {
        for (int k = 1; ; k++)
        {
            string destinationPath = Path.Combine(folder, name + (k == 1 ? "" : " (" + k + ")") + ".pdf");
            if (File.Exists(destinationPath))
                continue;
            File.Copy(pdf, destinationPath);
            return Path.GetFileName(destinationPath);
        }
    }

    // The JPEG files go in unchanged, so without loss of quality. pages: file and dpi.
    // No creation date: equal pages give the same file, this is how Paperless recognizes duplicates
    public static void Write(IList<Tuple<string, int>> pages, string destinationPath)
    {
        if (pages.Count == 0)
            throw new Exception(Lang.T("The document has no pages."));
        using (var f = File.Create(destinationPath))
        {
            var place = new List<long>();
            Action<string> from = t =>
            {
                var b = Encoding.ASCII.GetBytes(t);
                f.Write(b, 0, b.Length);
            };
            Action<string> start = t =>
            {
                place.Add(f.Position);
                from(place.Count + " 0 obj\n" + t);
            };
            from("%PDF-1.4\n%");
            f.Write(new byte[] { 0xE2, 0xE3, 0xCF, 0xD3, 10 }, 0, 5);
            start("<</Type/Catalog/Pages 2 0 R>>\nendobj\n");
            start(
                "<</Type/Pages/Count "
                    + pages.Count
                    + "/Kids["
                    + string.Join(" ", pages.Select((s, i) => (4 + i * 3) + " 0 R"))
                    + "]>>\nendobj\n"
            );
            start("<</Producer(Scan-Editor)>>\nendobj\n");
            for (int i = 0; i < pages.Count; i++)
            {
                var d = File.ReadAllBytes(pages[i].Item1);
                int w;
                int h;
                int colors;
                Dimensions(d, out w, out h, out colors);
                double p = 72.0 / pages[i].Item2;
                int n = 4 + i * 3;
                string gr = Figure(w * p) + " " + Figure(h * p);
                string content = "q " + Figure(w * p) + " 0 0 " + Figure(h * p) + " 0 0 cm /B Do Q";
                start(
                    "<</Type/Page/Parent 2 0 R/MediaBox[0 0 "
                        + gr
                        + "]/Resources<</XObject<</B "
                        + (n + 2)
                        + " 0 R>>>>/Contents "
                        + (n + 1)
                        + " 0 R>>\nendobj\n"
                );
                start("<</Length " + content.Length + ">>stream\n" + content + "\nendstream\nendobj\n");
                start(
                    "<</Type/XObject/Subtype/Image/Width "
                        + w
                        + "/Height "
                        + h
                        + "/BitsPerComponent 8/ColorSpace/"
                        + (colors == 1 ? "DeviceGray" : "DeviceRGB")
                        + "/Filter/DCTDecode/Length "
                        + d.Length
                        + ">>stream\n"
                );
                f.Write(d, 0, d.Length);
                from("\nendstream\nendobj\n");
            }
            long x = f.Position;
            from(
                "xref\n0 "
                    + (place.Count + 1)
                    + "\n0000000000 65535 f \n"
                    + string.Concat(place.Select(o => o.ToString("0000000000") + " 00000 n \n"))
                    + "trailer\n<</Size "
                    + (place.Count + 1)
                    + "/Root 1 0 R/Info 3 0 R>>\nstartxref\n"
                    + x
                    + "\n%%EOF\n"
            );
        }
    }

    static string Figure(double d)
    {
        return d.ToString("0.###", CultureInfo.InvariantCulture);
    }

    // Width, height and color channels from the header of the JPEG file
    static void Dimensions(byte[] d, out int w, out int h, out int colors)
    {
        for (int i = 2; i + 9 < d.Length; )
        {
            if (d[i] != 0xFF)
                break;
            int m = d[i + 1];
            if (m == 0xFF)
            {
                i++;
                continue;
            }
            if (m >= 0xC0 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC)
            {
                h = d[i + 5] << 8 | d[i + 6];
                w = d[i + 7] << 8 | d[i + 8];
                colors = d[i + 9];
                if (w > 0 && h > 0 && (colors == 1 || colors == 3))
                    return;
                break;
            }
            i += 2 + (d[i + 2] << 8 | d[i + 3]);
        }
        throw new Exception(Lang.T("A page is damaged or not a common image."));
    }
}
