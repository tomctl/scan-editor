// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Create PDFs from scans without another program. PdfReader opens existing ones
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

public static class Pdf
{
    // Put a copy into a folder, never overwrite anything: if the name exists, (2) is added. Returns the file name.
    // properties: written into the copy, null = none
    public static string PutDown(string pdf, string folder, string name, IDictionary<string, string> properties = null)
    {
        for (int k = 1; ; k++)
        {
            string destinationPath = Path.Combine(folder, name + (k == 1 ? "" : " (" + k + ")") + ".pdf");
            if (File.Exists(destinationPath))
                continue;
            if (properties == null)
                File.Copy(pdf, destinationPath);
            else
                CopyWith(properties, pdf, destinationPath);
            return Path.GetFileName(destinationPath);
        }
    }

    // The properties are appended, as the format intends for changes: the pages stay as they are, and so does the original,
    // because Paperless recognizes duplicates by equal files
    static void CopyWith(IDictionary<string, string> properties, string pdf, string destinationPath)
    {
        using (var source = File.OpenRead(pdf))
        {
            var end = new byte[(int)Math.Min(200, source.Length)];
            source.Seek(-end.Length, SeekOrigin.End);
            source.Read(end, 0, end.Length);
            source.Position = 0;
            var m = Regex.Match(
                Encoding.ASCII.GetString(end),
                @"/Size (\d+)/Root 1 0 R/Info 3 0 R>>\nstartxref\n(\d+)\n%%EOF\n$"
            );
            if (!m.Success)
                throw new Exception(Lang.T("The PDF is incomplete."));
            var f = new FileStream(destinationPath, FileMode.CreateNew);
            try
            {
                using (f)
                {
                    source.CopyTo(f);
                    long info = f.Position;
                    string program;
                    if (!properties.TryGetValue("Producer", out program)) // from the outbox of an older version
                        program = PdfProperties.OwnProgram;
                    string text =
                        "3 0 obj\n<<"
                        + (program == "" ? "" : "/Producer" + PropertyValue("Producer", program))
                        + string.Concat(
                            properties.Where(x => x.Key != "Producer").Select(x => "/" + x.Key + PropertyValue(x.Key, x.Value))
                        )
                        + ">>\nendobj\n";
                    text +=
                        "xref\n3 1\n"
                        + info.ToString("0000000000")
                        + " 00000 n \ntrailer\n<</Size "
                        + m.Groups[1].Value
                        + "/Root 1 0 R/Info 3 0 R/Prev "
                        + m.Groups[2].Value
                        + ">>\nstartxref\n"
                        + (info + text.Length)
                        + "\n%%EOF\n";
                    var b = Encoding.ASCII.GetBytes(text);
                    f.Write(b, 0, b.Length);
                }
            }
            catch
            {
                File.Delete(destinationPath); // half a file is worse than none
                throw;
            }
        }
    }

    // As UTF-16, so every character works and none needs escaping
    static string PropertyValue(string name, string value)
    {
        return name == "CreationDate"
            ? "(D:" + value.Replace("-", "") + "000000)"
            : "<FEFF" + string.Concat(Encoding.BigEndianUnicode.GetBytes(value).Select(x => x.ToString("X2"))) + ">";
    }

    // The JPEG files go in unchanged, so without loss of quality. pages: file and dpi.
    // No creation date: equal pages give the same file, this is how Paperless recognizes duplicates
    // texts: the words of each page, invisible behind the image; null = without, also for a single page
    public static void Write(IList<Tuple<string, int>> pages, string destinationPath, IList<PageText> texts = null)
    {
        Func<int, bool> hasText = i => texts != null && texts[i] != null && texts[i].Lines.Count > 0;
        int font = 4 + pages.Count * 3;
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
            Action<byte[]> whole = b =>
            {
                start("");
                f.Write(b, 0, b.Length);
                from("\nendobj\n");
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
                byte[] withText = hasText(i)
                    ? PdfText.Stream(PdfText.Ascii(content + "\n" + PdfText.Commands(texts[i], p)), "")
                    : null;
                start(
                    "<</Type/Page/Parent 2 0 R/MediaBox[0 0 "
                        + gr
                        + "]/Resources<</XObject<</B "
                        + (n + 2)
                        + " 0 R>>"
                        + (withText != null ? "/Font<</T " + font + " 0 R>>" : "")
                        + ">>/Contents "
                        + (n + 1)
                        + " 0 R>>\nendobj\n"
                );
                if (withText == null)
                    start("<</Length " + content.Length + ">>stream\n" + content + "\nendstream\nendobj\n");
                else
                    whole(withText);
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
            if (Enumerable.Range(0, pages.Count).Any(hasText))
                foreach (var b in PdfText.Font(font))
                    whole(b);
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
