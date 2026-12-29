# Development

[← Start page](../README.md) · [Contributing](../CONTRIBUTING.md)

## Build

The program only uses what comes with Windows. Copy the folder to Windows and start `build.cmd` (only .NET Framework 4, hence C# 5). The result is `Scan-Editor.exe`.

## Release

On GitHub under "Actions" → "Release" → "Run workflow". Checks, build and version number run automatically, the checksum (SHA-256) of the EXE and a proof of origin from GitHub are included. Normal versions only come from `main`. "Beta" also works from the branch `beta` (`gh workflow run release.yml --ref beta -f kind=Beta`): a number like `1.1.0-beta.1`, a pre-release on GitHub, and the latest version stays the last normal one. For this, the files in `.github/workflows` must be the same on `main`, otherwise GitHub rejects the release. Before that, write a section for the new version in `CHANGELOG.md` (without one, the commits are listed) and run `test/run.sh`, which only works on your own PC.

## Test

`test/run.sh` in WSL, with Docker and [NAPS2](https://www.naps2.com) for cross-checking. It needs no real scanner and no real Paperless, and runs on an invisible desktop. `test/screenshots.sh` takes the pictures for the guides again, all letters in them are made up.

`test/run.sh files state` only starts single parts, `test/preview.sh <folder>` quickly builds a version to try out, `BIG=1 test/run.sh speed` measures the speed, `PAPERLESS=2.20.0 test/run.sh post` tests against another version of Paperless. The code is formatted with [CSharpier](https://csharpier.com), the settings are in `.csharpierrc`.

## Languages

English texts are in the code, every other language is a file in `src/languages`, one line per text.

## Files

The source code is in `src/`:

| File | Purpose |
|---|---|
| `Workspace.cs` | Documents and pages in the window, all changes to them, history |
| `Document.cs` | Page and document |
| `PageWorker.cs` | Work on several pages at once in the background |
| `EnglishLetters.cs` | Recognizing English letters, their rules and dates |
| `Scanner.cs`, `ScannerSource.cs` | Scanning with eSCL; sizes, resolutions and colors a device allows |
| `ScannerNetwork.cs` | Looks for scanners in the own network (mDNS) |
| `Paperless.cs` | Sending to Paperless |
| `Connection.cs` | The Paperless connections, what differs per connection, and their file |
| `Outbox.cs`, `Sender.cs`, `SendLog.cs` | All items to send; sending in the background per connection, also after an outage or restart; log as CSV |
| `Columns.cs` | Columns of the list: choice, order, width |
| `BulkEdit.cs`, `Remembered.cs` | Change many documents at once, placeholders; recently used patterns and folders, counter |
| `Suggestion.cs`, `Period.cs`, `FileNames.cs` | Text recognition and suggestions; what a bill is for; titles and file names |
| `PageRule.cs` | Finds pages by number or by words |
| `SeparatorSheet.cs` | Makes the separator sheet and recognizes it, also those of the user |
| `Barcode.cs`, `QrCode.cs` | Read barcodes and QR codes from a page |
| `Presets.cs` | What suggestions are made with: patterns, fixed values, rules |
| `Pdf.cs`, `PdfReader.cs`, `PdfProperties.cs` | Create PDFs; open existing ones; title, author and more inside saved ones |
| `TextSelection.cs` | Select and copy the text on the picture of a page |
| `PageText.cs`, `PdfText.cs` | Words of a page and their places; the invisible text and its font in saved PDFs |
| `Rotation.cs`, `PageImage.cs` | Straighten pages and set them upright; load images, detect blank pages |
| `StateStore.cs` | Continuous backup of the current state |
| `AppVersion.cs`, `Version.cs`, `BetaBackup.cs` | Compare version numbers; own number; backup before a beta |
| `Updater.cs` | Search, download, verify, install and take back new versions |
| `CrashReport.cs`, `Reset.cs` | Error report without personal details; reset the settings |
| `WinRt.cs` | Access to Windows APIs |
| `Lang.cs`, `languages/` | Texts in the chosen language; one file per language |
| `Program.cs`, `Editor.cs` | Start; layout of the window and next step |
| `EditorControls.cs`, `EditorStyles.cs` | Buttons, menus, fields and dialogs; colors and shapes |
| `Editor….cs` | One part of the window or one task each, the first lines of the file say which |
