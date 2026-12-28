// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Report after an unexpected error. It only stays on this PC, nothing is sent by itself. Usable without a window.
// Only parts that come from the program itself go in: kind of error, number and places in the code. Never error messages,
// because they often contain paths, names and addresses
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;

public static class CrashReport
{
    const int MaxFrames = 25; // per error, otherwise the address for GitHub gets too long
    const int MaxChars = 4000;

    public static string FilePath(string configFile)
    {
        // A folder of its own: the backup before a beta only copies what is right beside the settings
        return Path.Combine(Path.GetDirectoryName(configFile), "report", "report.txt");
    }

    // Without a manifest Environment.OSVersion stays at 6.2
    public static string Windows
    {
        get
        {
            var v = Environment.OSVersion.Version;
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    int number;
                    string build = k == null ? null : k.GetValue("CurrentBuildNumber") as string;
                    return int.TryParse(build, out number) && number >= 10240 ? "10.0." + number : v.ToString();
                }
            }
            catch (Exception)
            {
                return v.ToString();
            }
        }
    }

    public static string Text(Exception error, string operation, string version)
    {
        var lines = new List<string> { "Scan-Editor: " + version, "Windows: " + Windows, "While: " + operation };
        for (var e = error; e != null; e = e.InnerException)
        {
            lines.Add("");
            lines.Add("Error: " + e.GetType().FullName + " (0x" + e.HResult.ToString("X8") + ")");
            lines.AddRange(Digits(e).Take(MaxFrames));
        }
        string text = string.Join("\n", lines);
        return text.Length > MaxChars ? text.Substring(0, MaxChars) + "\n…" : text;
    }

    static IEnumerable<string> Digits(Exception e)
    {
        // false: without file names
        foreach (var f in new StackTrace(e, false).GetFrames() ?? new StackFrame[0])
        {
            var m = f.GetMethod();
            if (m != null)
                yield return "  at "
                    + (m.DeclaringType == null ? "" : m.DeclaringType.FullName.Split('[')[0] + ".")
                    + m.Name
                    + " +"
                    + f.GetILOffset();
        }
    }

    // Switched off? From the file, because in a crash there may not even be a window yet
    static bool From(string configFile)
    {
        return File.Exists(configFile) && File.ReadAllLines(configFile).Any(x => x.Trim() == "fehlerberichte=0");
    }

    // false = none created. Must never cause an error itself
    public static bool Remember(string configFile, Exception error, string operation, string version)
    {
        try
        {
            if (error == null || From(configFile))
                return false;
            string file = FilePath(configFile);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, Text(error, operation, version));
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    // null = there is none
    public static string Read(string configFile)
    {
        try
        {
            string file = FilePath(configFile);
            return File.Exists(file) ? File.ReadAllText(file) : null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static void Delete(string configFile)
    {
        try
        {
            string folder = Path.GetDirectoryName(FilePath(configFile));
            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
        }
        catch (IOException) { } // then it is there again on the next start
        catch (UnauthorizedAccessException) { }
    }
}
