# <picture><img src="assets/icon.png" width="40" align="top" alt=""></picture> Scan-Editor

**Scan stacks of paper, split them into documents and file them. Works great with Paperless-ngx.**

[![Version](https://img.shields.io/github/v/release/tomctl/scan-editor?sort=semver&label=Version)](https://github.com/tomctl/scan-editor/releases)
[![Checks](https://github.com/tomctl/scan-editor/actions/workflows/check.yml/badge.svg?branch=main)](https://github.com/tomctl/scan-editor/actions/workflows/check.yml)
[![Downloads](https://img.shields.io/github/downloads/tomctl/scan-editor/Scan-Editor.exe?label=Downloads&displayAssetName=false)](https://github.com/tomctl/scan-editor/releases)
![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)
[![License: GPL-3.0-or-later](https://img.shields.io/badge/License-GPL--3.0--or--later-green)](LICENSE)

**English** · [Deutsch](README.de.md)

Many printers with a document feeder only scan one side of the sheet and turn the whole stack into a single file. Scan-Editor sorts in the back pages by itself. You split the stack into documents on screen, check the suggested names, dates and tags, and send everything to [Paperless-ngx](https://github.com/paperless-ngx/paperless-ngx). Or you save PDFs, without any Paperless.

A small program for Windows, no installation, in English and German.

**[⬇ Download](https://github.com/tomctl/scan-editor/releases/latest)** · [Guides](#guides) · [Report a problem](https://github.com/tomctl/scan-editor/issues/new/choose) · [What is new?](CHANGELOG.md)

<picture><img src="assets/en/editor.png" alt="Two separate documents with suggested name, date, correspondent, type and tags"></picture>

## Screenshots

Tap a line to open its picture.

<details>
<summary>Scanning: the start</summary>

<picture><img src="assets/en/start.png" alt="Start window with the large button for scanning"></picture>

</details>

<details>
<summary>Back pages: turn the stack over and load it again</summary>

<picture><img src="assets/en/flip.png" alt="After the front pages: turn the stack over and load it again"></picture>

</details>

<details>
<summary>Back pages are sorted in by themselves</summary>

<picture><img src="assets/en/backs.png" alt="Back pages are sorted in while scanning, the newest one is marked in blue"></picture>

</details>

<details>
<summary>Look at a page in large</summary>

<picture><img src="assets/en/preview.png" alt="Large view of a page with buttons for splitting, leaving out, rotating, straightening and moving"></picture>

</details>

<details>
<summary>Select many pages at once</summary>

<picture><img src="assets/en/select.png" alt="Select pages: by number or by words in the text"></picture>

</details>

<details>
<summary>List view for many documents</summary>

<picture><img src="assets/en/list.png" alt="List with title, date, correspondent, type, tags and pages, the preview on the right"></picture>

</details>

<details>
<summary>Edit many documents at once</summary>

<picture><img src="assets/en/bulk-edit.png" alt="Edit many documents: pattern for name and title, common fields and preview"></picture>

</details>

<details>
<summary>Your own patterns for names and titles</summary>

<picture><img src="assets/en/settings.png" alt="Settings, suggestions: patterns for name and title, the preview at the bottom"></picture>

</details>

## What it does

**Scan**
- Front and back pages, even with a single-sided feeder, or single pages from the glass
- Blank pages are left out, crooked ones straightened, upside-down ones turned
- A note if a page is there twice or you forgot to turn the stack over
- Open existing PDFs, append them, or mix two of them into front and back pages

**Sort and split**
- Drag pages to the right place with the mouse, also into another document and several at once
- Split with ✂ between two pages, or many at once: for example before every 2nd page or before certain words
- Rotate, leave out, join, rescan a bad page, or insert something anywhere
- Almost everything can be undone, and open pages even survive a crash

**Fill in**
- Name, date, correspondent, type and tags are suggested, also by your own patterns and rules
- Rename many documents at once, with placeholders, running numbers and a preview
- A list view for large archives, shortcuts for all frequent steps

**File**
- Send to Paperless in the background while you go on working. If a document is already there, the program asks
- After an outage or a restart it continues on its own, a log shows what was sent and when
- Several Paperless servers to switch between
- Or save as PDF, without any Paperless. Title and date can go into the PDF itself

**Private:** the text is only read on your own PC.

## Quick start

1. [Download](https://github.com/tomctl/scan-editor/releases/latest) `Scan-Editor.exe` and start it. Windows may warn you because the program is [not signed yet](https://github.com/tomctl/scan-editor/issues/2): **More info** → **Run anyway**.
2. Put the stack into the feeder and click **Scan feeder**. If there are back pages: turn the whole stack over and click **Scan back pages**.
3. Click ✂ between pages to split them, and check the suggestions.
4. Click **Send to Paperless** ([connect](docs/paperless.md#connect-paperless) it once before) or **Save** for PDFs.

No scanner at hand? **Open PDF** lets you try everything.

## Requirements

- Windows 10 or 11
- For scanning: a printer or scanner **in your network** (Wi-Fi or cable) that can scan with AirPrint, also called "eSCL" or "AirScan". Many all-in-one printers can: [Does my printer work?](docs/scanning.md#does-my-printer-work)
- Devices connected only by USB do not work directly. But you can open and edit the PDFs you scan with them
- For sending: Paperless-ngx, tested with 3.6, 2.20 and 2.10

## Good to know

- **Keep the paper** until you have checked the documents in Paperless.
- **Scanners:** the only real device tested so far is an HP. Other makers, and scanning both sides in one pass, have only been simulated so far. [Tell us](https://github.com/tomctl/scan-editor/issues/new?template=feedback.yml) how it works for you.
- **Existing PDFs** are turned into images (300 dpi) when you open them. Selectable text is lost, Paperless reads it again.
- **Suggestions** work for English and German letters. Windows needs the text recognition for that language.
- **Built with AI:** the program and its guides were written with a lot of help from AI. Automatic tests check every change.

## Guides

| Guide | Content |
|---|---|
| [Scanning](docs/scanning.md) | does my printer work? Feeder, back pages, glass, opening PDFs |
| [Editing](docs/editing.md) | splitting, selecting and changing pages, shortcuts |
| [Many documents](docs/many.md) | large archives, list, names by pattern, your own suggestions |
| [Paperless](docs/paperless.md) | connecting, sending, saving, outbox, language, reset |
| [Updates](docs/updates.md) | updating, trying a beta |
| [Development](docs/development.md) | building, tests, releases |

## Contributing

Ideas, problem reports, translations and code are welcome, see [Contributing](CONTRIBUTING.md).

## Privacy

Your documents stay on your PC and only go to the Paperless you enter. Details: [Privacy](docs/privacy.md).

## License

[GPL-3.0-or-later](LICENSE)
