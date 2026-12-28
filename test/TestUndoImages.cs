// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Undo and redo for rotating and straightening, also while it is still running and after a restart
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

partial class T
{
    // 1 = undo, 2 = redo
    string Tip(int which)
    {
        string start = which == 1 ? "Rückgängig:" : "Wiederherstellen:";
        return Buttons(this).Select(x => x.ToolTip as string).FirstOrDefault(x => x != null && x.StartsWith(start)) ?? "";
    }

    async Task UndoImagesTest(string o)
    {
        Clear();
        await Open(o + @"\letters.pdf", ImportKind.Finished);
        Func<Task> ready = () => WaitFor(() => !images.Pending(workspace.AllPages()) && !texts.Pending(workspace.AllPages()));
        await ready();
        await Task.Delay(300);
        var p = workspace.Pages.ToArray();
        var original = p.Select(x => x.Jpg).ToArray();
        string folder = Path.GetDirectoryName(original[0]);
        Func<string> changed = () => string.Join(" ", p.Select((x, i) => x.Jpg == original[i] ? 0 : 1));
        int steps = workspace.Elapsed.Count;

        Rotate(p[0], 90, null);
        await ready();
        await Task.Delay(100);
        string rotated = p[0].Jpg;
        Ok("rotated: one step", changed() == "1 0 0" && workspace.Elapsed.Count == steps + 1, changed());
        Ok("  the tooltip says what", (Tip(1) + "").Contains("Rückgängig: 1 Seite gedreht"), Tip(1));
        bool across = p[0].Image.PixelWidth > p[0].Image.PixelHeight;
        Undo();
        await ready();
        await Task.Delay(100);
        Ok("  undo: the original file", changed() == "0 0 0" && workspace.Elapsed.Count == steps, changed());
        Ok("  and its picture", across && p[0].Image.PixelWidth < p[0].Image.PixelHeight);
        Ok(
            "  so do the message and redo",
            status.Text.Contains("1 Seite gedreht") && Tip(2).StartsWith("Wiederherstellen: 1 Seite gedreht")
        );
        Redo();
        await ready();
        Ok("  redo: rotated again", p[0].Jpg == rotated, p[0].Jpg);
        Undo();

        selected.UnionWith(p.Take(2));
        RotateHere(90);
        await ready();
        Ok("two pages are one step", changed() == "1 1 0" && workspace.Elapsed.Count == steps + 1, changed());
        Undo();
        await ready();
        Ok("  one undo for both", changed() == "0 0 0", changed());
        SelectNothing();

        for (int i = 0; i < 5; i++)
        {
            Rotate(p[2], 90, null);
            Rotate(p[2], 180, null);
            Undo();
            Undo();
            Redo();
            Undo();
        }
        await ready();
        Ok("undo while it is still running: the original", changed() == "0 0 0", changed());

        Rotate(p[1], 270, null);
        Split(p[1]);
        Undo();
        await ready();
        Ok("undoing something else leaves it rotated", changed() == "0 1 0" && Docs.Count == 1, changed());

        var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        var later = new Workspace();
        later.BringBack(js.Deserialize<SavedState>(js.Serialize(workspace.Accept(1))), folder, PageImage.Small);
        var step = later.Elapsed.Peek();
        var page = later.Pages.ElementAt(1);
        Ok("after a restart: the step still has its name", step.What == "1 Seite gedreht", step.What);
        Ok("after a restart: the step still knows the file", step.Files != null && step.Files.ContainsKey(page));
        later.Undo();
        step.Files[page].Swap(page);
        Ok("  and brings back the original", Path.GetFileName(page.Jpg) == Path.GetFileName(original[1]), page.Jpg);
        Undo();
        await ready();

        // a crooked page
        string crooked = Path.Combine(folder, "crooked.jpg");
        using (var from = new Bitmap(original[0]))
        using (var to = new Bitmap(from.Width, from.Height))
        {
            to.SetResolution(from.HorizontalResolution, from.VerticalResolution);
            using (var g = Graphics.FromImage(to))
            {
                g.Clear(Color.White);
                g.TranslateTransform(from.Width / 2f, from.Height / 2f);
                g.RotateTransform(2);
                g.DrawImage(from, -from.Width / 2f, -from.Height / 2f, from.Width, from.Height);
            }
            to.Save(crooked, System.Drawing.Imaging.ImageFormat.Jpeg);
        }
        p[0].Jpg = crooked;
        bool done = false;
        Straighten(p, false, () => done = true);
        await WaitFor(() => done);
        Ok("straightened: one step", p[0].Jpg != crooked && p[0].Before == crooked && workspace.Elapsed.Count == steps + 1);
        Undo();
        await ready();
        Ok("  undo: crooked again", p[0].Jpg == crooked && p[0].Before == null, p[0].Jpg);
        Redo();
        await ready();
        Ok("  redo: straight, can still be taken back", p[0].Jpg != crooked && p[0].Before == crooked);
        done = false;
        Straighten(new[] { p[2] }, false, () => done = true);
        await WaitFor(() => done);
        Ok("already straight: no empty step", workspace.Elapsed.Count == steps + 1, workspace.Elapsed.Count - steps);
    }
}
