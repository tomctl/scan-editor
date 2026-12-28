# Privacy

**English** · [Deutsch](privacy.de.md)

The program shows this text, too: “Settings” → “Info” → “Privacy”.

## In short

Your documents stay on this PC and only go to the Paperless you enter. There are no ads, no statistics and no server run by the publisher.

## What the program connects to

- Scanner: in your own network, to find it and to scan. When it starts and in the settings, it asks the scanners Windows knows whether they are there and what they can do. In the settings, and if none of them answers, it also asks around in this network for others.
- Paperless: only the addresses you enter. The PDF and its details are sent. When it starts, when you switch and in the settings, it checks whether they can be reached and loads tags, types and correspondents. Before sending it asks whether the document already exists there. An address with http:// is not encrypted.
- GitHub: only when looking for and downloading updates. It looks at every start, and once a day while it stays open. You can switch that off in the settings under “Updates”. As with any website, GitHub sees your IP address and the name of the program, nothing else.
- Links such as “Report a problem” open your browser. Only the versions of Scan-Editor and Windows are filled in. If you report an error report, it is filled in, too, just as you saw it before. None is ever sent on its own.

## Text recognition and suggestions

Both run on this PC, using the text recognition built into Windows. Nothing is uploaded.

## What is stored

In `%LOCALAPPDATA%\Scan-Editor`:

- Settings, addresses and tokens. Tokens are encrypted and can only be read with your Windows account.
- Recently used patterns and save folders, the scanner used last, the counter for names.
- Which correspondent you sent which kind of letter with, until you delete it.
- Open pages with their recognized text, so nothing is missing after a crash.
- Outbox: every PDF until Paperless confirms that it has arrived.
- Log: what was sent when and where, with title, date, correspondent, type and tags. Stays until you reset it.
- After an unexpected error a report with versions, kind of error and places in the program, until you report or discard it. Can be switched off.
- With betas a backup of settings, tokens (encrypted) and the outbox list, with updates the new version.

Saved PDFs are in the folder you choose. Title, correspondent and type are only written into their properties if you switch that on, tags only if you add them there. Whoever gets the file can read them.

## Delete everything

**Settings** → **General** → **Reset …** → **Delete everything**. The program then restarts empty. To remove it completely, close it afterwards and delete this folder and Scan-Editor.exe. Delete what is in Paperless there.
