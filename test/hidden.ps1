# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (c) 2026 tomctl and contributors
# Starts a script on an invisible desktop of its own, so nothing flashes up during tests: hidden.ps1 <script>
param($script)
Add-Type @'
using System; using System.Runtime.InteropServices; using System.Text;
public static class Hidden {
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct SI { public int cb; public string r, desktop, title; public int x, y, w, h, cx, cy, f, flags; public short show, r2; public IntPtr r3, input, output, err; }
  [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr p, t; public int pid, tid; }
  [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateDesktop(string n, IntPtr d, IntPtr m, int f, uint a, IntPtr s);
  [DllImport("user32")] static extern bool CloseDesktop(IntPtr d);
  [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcess(string a, StringBuilder c, IntPtr p, IntPtr t, bool i, uint f, IntPtr e, string o, ref SI s, out PI r);
  [DllImport("kernel32")] static extern uint WaitForSingleObject(IntPtr h, uint ms); [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
  public static bool Run(string line, uint ms) {
    string name = "scan-editor-test-" + System.Diagnostics.Process.GetCurrentProcess().Id; IntPtr d = CreateDesktop(name, IntPtr.Zero, IntPtr.Zero, 0, 0x1FF, IntPtr.Zero); if (d == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
    try { var s = new SI { desktop = name }; s.cb = Marshal.SizeOf(typeof(SI)); PI r; if (!CreateProcess(null, new StringBuilder(line), IntPtr.Zero, IntPtr.Zero, false, 0x08000000, IntPtr.Zero, null, ref s, out r)) throw new System.ComponentModel.Win32Exception(); bool ok = WaitForSingleObject(r.p, ms) == 0; CloseHandle(r.t); CloseHandle(r.p); return ok; }
    finally { CloseDesktop(d); }
  }
}
'@
$out = "$script.log"
if (-not [Hidden]::Run("cmd.exe /d /c `"powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$script`" > `"$out`" 2>&1`"", 155000)) { 'TIME IS UP' }
Get-Content $out
