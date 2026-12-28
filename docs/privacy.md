# Privacy

**English** · [Deutsch](privacy.de.md)

The program shows this text, too: “Settings” → “Info” → “Privacy”.

## In short

Your documents stay on this PC and only go to the Paperless you enter. There are no ads, no statistics and no server run by the publisher.

## What the program connects to

- Scanner: in your own network, to find it and to scan. When it starts and in the settings, it asks the scanners Windows knows whether they are there and what they can do. In the settings, and if none of them answers, it also asks around in this network for others.
- Paperless: only the addresses you enter. The PDF and its details are sent. In the settings it checks whether all of them can be reached. An address with http:// is not encrypted.
- GitHub: only when looking for and downloading updates. It looks once a day, you can switch that off in the settings under “Updates”. As with any website, GitHub sees your IP address and the name of the program, nothing else.
- Links such as “Report a problem” open your browser. Only the versions of Scan-Editor and Windows are filled in. If you report an error report, it is filled in, too, just as you saw it before. None is ever sent on its own.

## Text recognition and suggestions

Both run on this PC, using the text recognition built into Windows. Nothing is uploaded.

## What is stored

In `%LOCALAPPDATA%\Scan-Editor`:

- Settings, addresses and tokens. Tokens are encrypted and can only be read with your Windows account.
- Recently used patterns and save folders, the scanner used last, the counter for names.
- Open pages with their recognized text, so nothing is missing after a crash.
- Outbox: every PDF until Paperless confirms that it has arrived.
- Log: what was sent when, with title, correspondent and tags.
- After an unexpected error a report with versions, kind of error and places in the program, until you report or discard it. Can be switched off.
- With betas a backup of the settings, with updates the new version.

Saved PDFs are in the folder you choose.

## Delete everything

**Settings** → **General** → **Reset …** → **Delete everything**. The program then restarts empty. To remove it completely, close it afterwards and delete this folder and Scan-Editor.exe. Delete what is in Paperless there.
