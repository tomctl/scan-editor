@echo off
rem SPDX-License-Identifier: GPL-3.0-or-later
rem Copyright (c) 2026 tomctl and contributors
rem Builds Scan-Editor.exe in this folder. Copy the folder to Windows first, it does not work from within WSL.
cd /d "%~dp0"
set N=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
rem Every file in src\languages becomes a language of the program
setlocal enabledelayedexpansion
set S=
for %%f in (src\languages\*.txt) do set S=!S! /resource:%%f,language.%%~nf
"%N%\csc.exe" /nologo /codepage:65001 /optimize /target:winexe /out:Scan-Editor.exe /win32icon:src\icon.ico %S% /r:"%N%\WPF\PresentationFramework.dll" /r:"%N%\WPF\PresentationCore.dll" /r:"%N%\WPF\WindowsBase.dll" /r:System.Xaml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xml.dll /r:System.Net.Http.dll /r:System.Security.dll /r:System.Web.Extensions.dll src\*.cs
