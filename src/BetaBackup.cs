// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Before the first start of each beta version: copy settings, token and details of the outbox into a subfolder
using System;
using System.IO;
using System.Linq;
using System.Threading;

public static class BetaBackup
{
    // One text file instead of the single JSON files: this way the outbox does not become active again and
    // nothing is sent twice if someone copies the whole backup back
    public const string Outbox = "postausgang-nur-zum-nachsehen.txt";

    public static string Folder(string data, AppVersion apiVersion)
    {
        return Path.Combine(data, "vor-beta", apiVersion.ToString());
    }

    // null = fine, otherwise why it did not work; the next start then tries again
    public static string Make(string data, AppVersion apiVersion)
    {
        string destinationPath = Folder(data, apiVersion);
        if (!apiVersion.IsBeta || Directory.Exists(destinationPath))
            return null;
        // first beside it, then rename: half a backup does not count
        string fresh = destinationPath + ".neu-" + System.Diagnostics.Process.GetCurrentProcess().Id;
        try
        {
            // Create it even without data, otherwise what the beta wrote would look like the old data on the second start
            Directory.CreateDirectory(fresh);
            foreach (var x in Directory.GetFiles(data))
                File.Copy(x, Path.Combine(fresh, Path.GetFileName(x)), true);
            string outbox = Path.Combine(data, "ausgang");
            var pending = Directory.Exists(outbox)
                ? Directory
                    .GetFiles(outbox, "*.json", SearchOption.AllDirectories)
                    .OrderBy(x => x)
                    .Select(Read)
                    .Where(x => x != null)
                    .ToArray()
                : new string[0];
            if (pending.Length > 0)
                File.WriteAllLines(Path.Combine(fresh, Outbox), pending);
            Directory.Move(fresh, destinationPath);
            return null;
        }
        catch (Exception e)
        {
            try
            {
                Directory.Delete(fresh, true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            // an editor started at the same time was faster
            return Directory.Exists(destinationPath) ? null : e.Message;
        }
    }

    // null = sent in the meantime. Another editor may be replacing the file right now
    static string Read(string file)
    {
        for (int i = 0; ; i++)
            try
            {
                return File.ReadAllText(file);
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (IOException)
            {
                if (i == 5)
                    throw;
                Thread.Sleep(50);
            }
    }
}
