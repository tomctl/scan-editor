// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Load page images, set them upright, straighten and read them, in the background
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

public partial class Editor
{
    static Page NewPage(string pdf, int number, string file, int dpi)
    {
        double dark = PageImage.Dark(file);
        return new Page
        {
            Pdf = pdf,
            Number = number,
            Jpg = file,
            Dpi = dpi,
            Dark = dark,
            Omitted = dark < PageImage.EmptyLimit,
            Image = PageImage.Small(file),
        };
    }

    // Read text for the suggestions, in the background; without text recognition there simply are none
    void ReadText(Page s)
    {
        // A sheet with nothing but a small code looks blank
        bool blank = s.Omitted;
        if (blank && SeparatorSheet.Own.Length == 0)
            return;
        string image = s.Jpg;
        texts.Add(
            s,
            () =>
            {
                try
                {
                    PageText words;
                    string codes = ReadCodes(image);
                    string text = SheetText(image, Suggestion.Read(image, out words), codes);
                    if (blank && !SeparatorSheet.Is(text, codes))
                        return;
                    if (words != null)
                        words.Save(image);
                    InWindow(() =>
                    {
                        s.Content = text;
                        s.Codes = codes;
                        DrawSoon();
                        PageRead(s);
                    });
                }
                catch { }
            }
        );
    }

    // null = none. Takes a moment for each page, so only for those who have separator sheets of their own
    static string ReadCodes(string image)
    {
        if (SeparatorSheet.Own.Length == 0)
            return null;
        try
        {
            var codes = Barcode.Read(image);
            return codes.Length == 0 ? null : string.Join("\n", codes);
        }
        catch (Exception)
        {
            return null;
        }
    }

    // A separator sheet of the user's own often has too few words to notice that it is upside down: then it is read that way, too
    static string SheetText(string image, string text, string codes)
    {
        if (SeparatorSheet.Own.Length == 0 || !SeparatorSheet.LittleText(text) || SeparatorSheet.Is(text, codes))
            return text;
        string z = image + ".turned.jpg";
        try
        {
            Rotation.Rotate(image, z, 180);
            string turned = Suggestion.Read(z);
            return SeparatorSheet.Is(turned) ? turned : text;
        }
        catch (Exception)
        {
            return text;
        }
        finally
        {
            File.Delete(z);
        }
    }

    // Set upright and straighten in the background while the rest is still scanning. If something fails, the page stays as it is
    void Prepare(Page s, bool straighten, bool setUpright)
    {
        bool toRead = setUpright && !s.Omitted;
        if (!toRead)
            ReadText(s);
        if (!toRead && !straighten)
            return;
        bool straight = Straight;
        stillToRead++;
        images.Add(
            s,
            () =>
            {
                string text = null;
                string codes = toRead ? ReadCodes(s.Jpg) : null;
                bool fresh = false;
                if (toRead)
                    try
                    {
                        PageText words;
                        int g = Rotation.Status(s.Jpg, out text, out words);
                        text = SheetText(s.Jpg, text, codes);
                        if (g != 0)
                        {
                            Toggle(s, g);
                            fresh = true;
                            if (straight && g != 180)
                                straighten = true;
                        }
                        if (words != null)
                            words.Save(s.Jpg);
                    }
                    catch { }
                if (straighten)
                    try
                    {
                        string z = NewImage();
                        s.Checked = true;
                        if (Rotation.Straighten(s.Jpg, z))
                        {
                            s.Before = s.Jpg;
                            s.Jpg = z;
                            fresh = true;
                        }
                    }
                    catch { }
                BitmapSource b = null;
                if (fresh)
                    try
                    {
                        b = PageImage.Small(s.Jpg);
                    }
                    catch { }
                InWindow(() =>
                {
                    stillToRead--;
                    if (b != null)
                        s.Image = b;
                    if (text != null)
                    {
                        s.Content = text;
                        s.Codes = codes;
                    }
                    if (b != null || text != null)
                        DrawSoon();
                    if (!busy)
                        ShowStep();
                    if (text != null)
                        PageRead(s);
                });
            }
        );
    }

    string NewImage()
    {
        return Path.Combine(Folder, "d" + Guid.NewGuid().ToString("N") + ".jpg");
    }

    void Toggle(Page s, int degrees)
    {
        string z = NewImage();
        Rotation.Rotate(s.Jpg, z, degrees);
        s.Jpg = z;
        s.Before = null;
    }

    // Straighten later, or take it back
    public void Straighten(IEnumerable<Page> which, bool takeBack, Action afterwards)
    {
        var list = which.Where(x => !takeBack || x.Before != null).ToArray();
        int rest = list.Length;
        int different = 0;
        string error = null;
        if (rest == 0)
            return;
        foreach (var d in Docs.Where(x => x.Pages.Any(list.Contains)))
            d.Sent = null;
        Unsaved = true;
        var files = RememberFiles(list, takeBack ? Lang.T("Straightening undone") : Lang.T("Straightened"));
        stillToRead += rest;
        ShowStep();
        foreach (var x in list)
        {
            var s = x;
            images.Add(
                s,
                () =>
                {
                    BitmapSource b = null;
                    string f = null;
                    var earlier = new Workspace.PageFiles();
                    earlier.Keep(s);
                    try
                    {
                        if (takeBack)
                        {
                            if (s.Before != null)
                            {
                                b = PageImage.Small(s.Before);
                                s.Jpg = s.Before;
                                s.Before = null;
                            }
                        }
                        else
                        {
                            string z = NewImage();
                            if (Rotation.Straighten(s.Jpg, z))
                            {
                                b = PageImage.Small(z);
                                s.Before = s.Jpg;
                                s.Jpg = z;
                            }
                            s.Checked = true;
                        }
                    }
                    catch (Exception e)
                    {
                        f = e.GetBaseException().Message;
                    }
                    if (b != null)
                        files[s].Take(earlier);
                    InWindow(() =>
                    {
                        stillToRead--;
                        rest--;
                        error = error ?? f;
                        if (b != null)
                        {
                            s.Image = b;
                            different++;
                            if (!takeBack)
                                ReadText(s);
                        }
                        if (rest == 0)
                            Draw();
                        else if (b != null)
                            DrawSoon();
                        if (rest > 0)
                            return;
                        if (different == 0)
                        {
                            ForgetFiles(files);
                            Draw();
                        }
                        if (error != null)
                            Report(Lang.T("Not all pages could be straightened: {0}", error), true);
                        else
                            Report(
                                takeBack ? Lang.T("Straightening undone.")
                                : different == 0
                                    ? (
                                        list.Length == 1
                                            ? Lang.T("The page is already straight.")
                                            : Lang.T("The pages are already straight.")
                                    )
                                : Lang.N("{0} page straightened.", "{0} pages straightened.", different)
                                    + (list.Length > different ? " " + Lang.T("The others were already straight.") : "")
                            );
                        if (afterwards != null)
                            afterwards();
                    });
                }
            );
        }
    }

    // Rotate by hand; runs in the same queue as the preparation, so nothing gets mixed up
    public void Rotate(Page s, int degrees, Action afterwards)
    {
        Rotate(new[] { s }, degrees, afterwards);
    }

    // several at once are one step for undo. afterwards runs for each
    void Rotate(Page[] pages, int degrees, Action afterwards)
    {
        if (pages.Length == 0)
            return;
        var files = RememberFiles(pages, Lang.N("{0} page rotated", "{0} pages rotated", pages.Length));
        foreach (var d in Docs.Where(x => x.Pages.Any(pages.Contains)))
            d.Sent = null;
        Unsaved = true;
        foreach (var x in pages)
            Rotate(x, degrees, files[x], afterwards);
        Draw();
    }

    void Rotate(Page s, int degrees, Workspace.PageFiles files, Action afterwards)
    {
        images.Add(
            s,
            () =>
            {
                try
                {
                    var earlier = new Workspace.PageFiles();
                    earlier.Keep(s);
                    Toggle(s, degrees);
                    files.Take(earlier);
                    var b = PageImage.Small(s.Jpg);
                    InWindow(() =>
                    {
                        s.Image = b;
                        Draw();
                        ReadText(s);
                        if (afterwards != null)
                            afterwards();
                    });
                }
                catch (Exception e)
                {
                    InWindow(() => Report(Lang.T("The page could not be rotated: {0}", e.GetBaseException().Message), true));
                }
            }
        );
    }

    void StraightenSelection(Page[] l, Action afterwards)
    {
        Straighten(l, l.All(x => x.Before != null), afterwards);
    }
}
