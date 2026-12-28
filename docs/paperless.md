# Paperless, saving and settings

[← Start page](../README.md) · [Scanning](scanning.md) · [Editing](editing.md) · **Paperless** · [Updates](updates.md)

**English** · [Deutsch](paperless.de.md)

- [Connect Paperless](#connect-paperless)
- [Several Paperless servers](#several-paperless-servers)
- [Send or save](#send-or-save)
- [Language](#language)
- [Reset](#reset)
- [Error report](#error-report)

## Connect Paperless

1. In Paperless, click your user at the top right → "My Profile" and copy the API token ([guide](https://docs.paperless-ngx.com/api/#authorization)).
2. In Scan-Editor open **Settings** → **Paperless** → **Connect Paperless**, enter address and token and click **Connect**. If something is wrong, the reason is shown at the field. Without a name, the editor uses the title of your Paperless, otherwise the address.

The user needs permission to add and view documents, and to view tags, document types and correspondents. With permission to add those as well, new ones are created when sending.

Settings are stored in `%LOCALAPPDATA%\Scan-Editor`. The token is encrypted there and can only be read with your Windows account. It is only valid for the address you entered it for: if you change the address, enter the token again.

The top right of the window shows which Paperless you are connected to and whether it can be reached. Click it to open Paperless in the browser. If it is red, the tooltip shows the reason and the click opens the settings.

A Paperless in your home network also works without encryption and with a port, for example `http://localhost:8000`. With a self-signed certificate, the editor shows the fingerprint on the first connection and asks whether you trust exactly this certificate.

## Several Paperless servers

**Settings** → **Paperless** → **Connect Paperless**, for example for a test server. The list there shows all of them with their state, click a row to use it. You can also switch at the top right or with Ctrl+1 to Ctrl+9. The send button names the target. What you have already entered stays when you switch.

Documents waiting in the outbox always go to the Paperless you sent them to, even if you have switched since. If one server is down, sending to the others continues.

## Send or save

The small arrow next to **Save** shows the last folders and **Another folder …**. The chosen one applies at once and stays until you pick another, the tooltip shows the full path. If the folder is missing, for example a USB stick, the editor asks for another one and nothing is lost.

The window is empty afterwards and ready for the next stack. **Undo** brings the documents back.

With large stacks you can send finished documents one by one and go on with the rest: **Send** at the document (the arrow in the list), or Ctrl+Enter, which also jumps to the next one. For several at once, select pages in them and click **⋯** → **Send documents** at the top. This works even while a PDF is still loading. Without Paperless, or if saving is your main button, the document is saved as PDF instead. With **⋯** next to it or a right click, also in the list, you can file just this document the other way (**Save as PDF**), read it again or delete it.

Sending runs in the background. Whatever is still on its way or needs your help is in the outbox at the bottom right. If you close the editor or Paperless cannot be reached, it continues later on its own. **Open log** (there or under **Settings** → **Paperless**) shows every step as a table.

## Language

**Settings** → **General** → **Language**: like Windows, Deutsch or English. The window changes at once. In German the placeholders have German names, for example `{Datum}` for `{Date}`; both are always understood. Letters are recognized in English and German, whatever is chosen here.

## Reset

**Settings** → **General** → **Reset …** Choose what goes back to the start, for example only the view or the connections; it shows first what will be gone. **Delete everything** makes the program as on its first start. Saved PDFs and everything in Paperless stay. The program restarts afterwards; close a second window first.

## Error report

After an unexpected error, **Error report** appears at the bottom. You see the whole report and submit it on GitHub yourself, or discard it. It only contains versions, the kind of error and places in the program. Switch it off under **Settings** → **General**.
