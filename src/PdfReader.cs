// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Open an existing PDF and get it page by page as an image (Windows API)
using System;
using System.IO;

public class PdfReader : IDisposable
{
    static readonly Type DocumentType = WinRt.TypeOf("Data.Pdf.PdfDocument");
    static readonly Type PageType = WinRt.TypeOf("Data.Pdf.PdfPage");
    static readonly Type OptionsType = WinRt.TypeOf("Data.Pdf.PdfPageRenderOptions");
    readonly IDisposable stream;
    readonly object document;
    public readonly int Count;

    public PdfReader(string pdf)
    {
        stream = WinRt.FilePath(pdf, false);
        try
        {
            document = WinRt.WaitFor(WinRt.Call(DocumentType, "LoadFromStreamAsync", null, stream), DocumentType);
        }
        catch
        {
            stream.Dispose();
            throw new Exception(Lang.T("The PDF file cannot be opened. Is it damaged or protected with a password?"));
        }
        Count = (int)(uint)DocumentType.GetProperty("PageCount").GetValue(document, null);
        if (Count > 0)
            return;
        stream.Dispose();
        throw new Exception(Lang.T("There are no pages in the file."));
    }

    // Write page nr (from 0) as JPEG to the destination, with 300 dpi, very large ones with less. Returns the dpi
    public int Page(int number, string destinationPath)
    {
        using (var page = (IDisposable)WinRt.Call(DocumentType, "GetPage", document, (uint)number))
        {
            var size = PageType.GetProperty("Size").GetValue(page, null); // in 1/96 inch
            double width = (double)size.GetType().GetProperty("Width").GetValue(size, null);
            double height = (double)size.GetType().GetProperty("Height").GetValue(size, null);
            double factor = Math.Min(300 / 96.0, 7000 / Math.Max(width, height));
            var options = Activator.CreateInstance(OptionsType);
            Action<string, object> set = (name, value) => OptionsType.GetProperty(name).SetValue(options, value, null);
            set(
                "BitmapEncoderId",
                WinRt.TypeOf("Graphics.Imaging.BitmapEncoder").GetProperty("JpegEncoderId").GetValue(null, null)
            );
            set("DestinationWidth", (uint)Math.Max(1, Math.Round(width * factor)));
            set("DestinationHeight", (uint)Math.Max(1, Math.Round(height * factor)));
            File.WriteAllBytes(destinationPath, new byte[0]);
            using (var output = WinRt.FilePath(destinationPath, true))
                WinRt.WaitFor(WinRt.Call(PageType, "RenderToStreamAsync", page, output, options), null);
            return Math.Max(1, (int)Math.Round(96 * factor));
        }
    }

    public void Dispose()
    {
        stream.Dispose();
    }
}
