# Paperless, saving and settings

[← Start page](../README.md) · [Scanning](scanning.md) · [Editing](editing.md) · [Many documents](many.md) · **Paperless** · [Updates](updates.md)

**English** · [Deutsch](paperless.de.md)

- [Connect Paperless](#connect-paperless)
- [Several Paperless servers](#several-paperless-servers)
- [Send or save](#send-or-save)
- [Outbox](#outbox)
- [Language](#language)
- [Reset](#reset)
- [Error report](#error-report)

## Connect Paperless

1. In Paperless, click your user at the top right → "My Profile" and copy the API token ([guide](https://docs.paperless-ngx.com/api/#authorization)).
2. In Scan-Editor open **Settings** → **Paperless** → **Connect Paperless**, enter address and token and click **Connect**. Without a name, the editor uses the title of your Paperless, otherwise the address. If Paperless is off right now, **Save** keeps it without checking.

The user needs permission to add and view documents, and to view tags, document types and correspondents. With permission to add those as well, new ones are created when sending, after asking you.

Settings are stored in `%LOCALAPPDATA%\Scan-Editor`. The token is encrypted there and can only be read with your Windows account. It is only valid for the address you entered it for: if you change the address, enter the token again.

The top right of the window shows which Paperless you are connected to and whether it can be reached. Click the name to open Paperless in the browser, or the choice if there are several. If it is red, the tooltip shows the reason and a click on the state opens the settings.

A Paperless in your home network also works without encryption and with a port, for example `http://192.168.1.10:8000`. With a self-signed certificate, the editor shows the fingerprint on the first connection and asks whether you trust exactly this certificate.

## Several Paperless servers

**Settings** → **Paperless** → **Connect Paperless**, for example for a test server. The list there shows all of them with their state, click a row to use it. You can also switch at the top right or with Ctrl+1 to Ctrl+9. What you have already entered stays when you switch.

Documents waiting in the outbox always go to the Paperless you sent them to, even if you have switched since. If one server is down, sending to the others continues.

## Send or save

**Everything at once:** **Send to Paperless** or **Save** at the top. The window is empty afterwards and ready for the next stack. **Undo** brings the documents back, what was sent stays sent.

**One by one, while you go on with the rest:**

- **Send** at the document, in the list the arrow at the end of the row.
- Ctrl+Enter sends the current one and jumps to the next.
- Several: select pages in them, then **⋯** → **Send documents** at the top.
- File one differently: **⋯** at the document → **Save as PDF**.

Without Paperless, or if **Save** is the big button, these save instead of sending.

**Folder for PDFs:** The small arrow next to **Save** shows the last folders and **Another folder …**. The chosen one stays. If it is missing, for example a USB stick, the editor asks for another one and nothing is lost.

**Searchable text:** in saved PDFs you can search, select and copy the text. It lies invisibly over the pages, exactly as the text recognition of Windows read it, so it can contain mistakes. PDFs for Paperless and the copy when sending stay without it, because Paperless reads the text itself and recognizes duplicates by equal files.

**Title, date and more in the PDF itself:** **Settings** → **Save** → **PDF properties**. Other programs then show them, for example under "Properties".

- Off at the start, then a PDF only says that it was made with Scan-Editor. The preview always shows what is in the file.
- Title, author and subject are filled with title, correspondent and type. You can change that with placeholders. An empty field is left out.
- The creation date is the date of the document, the day of the scan, or nothing.
- **Whoever gets the file can read the properties.** So tags are not included at the start, click **Tags** if you want them under the keywords.
- This applies to saved PDFs and to the copy when sending. The PDF for Paperless stays without them, because Paperless keeps its own fields and recognizes duplicates by equal files.

## Outbox

Sending runs in the background. Whatever is still on its way or needs your help is in the outbox at the bottom right.

If you close the editor or Paperless cannot be reached, it continues later on its own. After several errors in a row or with an invalid token it waits for you.

**Open log** (there or under **Settings** → **Paperless**) shows every step as a table.

## Language

**Settings** → **General** → **Language**: automatic (like Windows), Deutsch or English. In German the placeholders have German names, for example `{Datum}` for `{Date}`; both are always understood. Letters are recognized in English and German, whatever is chosen here.

## Reset

**Settings** → **General** → **Reset …** Choose what goes back to the start, for example only the view or the connections; it shows first what will be gone. **Delete everything** makes the program as on its first start. Saved PDFs and everything in Paperless stay. The program restarts afterwards; close a second window first.

## Error report

After an unexpected error, **Error report** appears at the bottom. You see the whole report and submit it on GitHub yourself, or discard it. It only contains versions, the kind of error and places in the program. Switch it off under **Settings** → **General**.
