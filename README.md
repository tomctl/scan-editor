# <img src="assets/icon.png" width="40" align="top" alt=""> Scan-Editor

**Scan, split and file. Works great with Paperless-ngx.**

[![Version](https://img.shields.io/github/v/release/tomctl/scan-editor?sort=semver&label=Version)](https://github.com/tomctl/scan-editor/releases)
[![Checks](https://github.com/tomctl/scan-editor/actions/workflows/check.yml/badge.svg?branch=main)](https://github.com/tomctl/scan-editor/actions/workflows/check.yml)
[![Downloads](https://img.shields.io/github/downloads/tomctl/scan-editor/Scan-Editor.exe?label=Downloads&displayAssetName=false)](https://github.com/tomctl/scan-editor/releases)
![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)
[![License: GPL-3.0-or-later](https://img.shields.io/badge/License-GPL--3.0--or--later-green)](LICENSE)

**English** · [Deutsch](README.de.md)

Scan stacks of paper, split them into documents and send them straight to [Paperless-ngx](https://github.com/paperless-ngx/paperless-ngx). A small Windows program, no installation. Saving as PDF works without Paperless, too.

The program is available in English and German. It follows the language of Windows; choose another one under **Settings** → **General** → **Language**. Name, date and tags are suggested for letters in both languages; with other languages you fill them in yourself.

**[⬇ Download](https://github.com/tomctl/scan-editor/releases/latest)** · [Report a problem](https://github.com/tomctl/scan-editor/issues/new/choose) · [What is new?](CHANGELOG.md)

> Keep the paper until you have checked the documents in Paperless.

![Two separate documents with suggested name, date, correspondent, type and tags](assets/en/editor.png)

## What for?

Many printers with a document feeder only scan one side of the sheet and turn the whole stack into a single file. Scan-Editor merges front and back pages, and you split the stack into documents on screen before anything ends up in Paperless.

- **Scan:** both sides, even with a single-sided feeder, or single pages from the glass. Blank pages from the feeder do not go into the PDF, crooked ones are straightened, upside-down ones turned
- **Edit:** split, merge, move, rotate, leave out or rescan pages, also many at once. Open existing PDFs, or mix two PDFs into front and back pages
- **Rename in bulk:** change name, title, date, correspondent, type and tags of many documents at once, with placeholders and a preview
- **Send:** in the background, with a log and a question if Paperless already has the document. Continues after a short outage or a restart
- **Private:** name, date and tags are suggested by reading the text on your own PC only

## Requirements

- Windows 10 or 11, for suggestions with text recognition for the language of your letters
- A network scanner with eSCL (also called "AirScan" or "AirPrint scan"). Tested with an HP; devices of other makers have only been simulated so far. Existing PDFs can be edited without a scanner
- For sending: Paperless-ngx, tested with 3.6, 2.20 and 2.10

## Quick start

1. Download `Scan-Editor.exe` and start it. Windows may warn about an unknown publisher, because the program is [not signed yet](https://github.com/tomctl/scan-editor/issues/2): **More info** → **Run anyway**.
2. Put the stack into the feeder and click **Scan feeder**. If there are back pages: turn the whole stack over and click **Scan back pages**. Or open PDFs you already have.
3. Click ✂ between pages to split them into documents, and check the suggestions.
4. Click **Send to Paperless**, or **Save** for PDFs. To send, [connect your Paperless](docs/paperless.md#connect-paperless) once.

## Guides

| | |
|---|---|
| [Scanning](docs/scanning.md) | feeder, back pages, glass, opening PDFs |
| [Editing](docs/editing.md) | splitting, many documents at once, placeholders, suggestions, list, shortcuts |
| [Paperless](docs/paperless.md) | connecting, permissions, several servers, outbox, saving, language, reset |
| [Updates](docs/updates.md) | updating, trying a beta, going back |
| [Development](docs/development.md) | building, tests, releases, what each file is for |

## Contributing

Ideas, problem reports, translations and code are welcome, see [Contributing](CONTRIBUTING.md).

## Privacy

Your documents stay on your PC and only go to the Paperless you enter. Details: [Privacy](docs/privacy.md), also in the program under **Settings** → **Info**.

## License

[GPL-3.0-or-later](LICENSE)
