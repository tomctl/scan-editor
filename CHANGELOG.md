# Changelog

One section `## 1.2.3` per version, `## 1.2.3-beta.1` for a beta. The release uses it as its text.

## 1.4.0

- **Separator sheets**: put a printed sheet between the documents of a stack, and the editor splits there by itself. The sheet and its back do not go into the PDF. Works with one and with both sides, and with opened PDFs. **Settings** → **Scanning** → **Separator sheet** opens it to print
- **Separator sheets of your own**: right-click such a page → **Use as separator sheet**, only this time or always. Recognized by its text, a barcode (Code 128, Code 39) or a QR code, for example “PATCHT”. All of them are listed in the settings
- **Searchable text in saved PDFs**: words can be found, selected and copied in PDF programs. PDFs sent to Paperless stay as they are, it reads the text itself
- **Copy text**: select it with the mouse in the large view or the preview beside the list
- **Select pages** by words: the beginning of a word is enough, pages are found while you type. Or choose **Whole word**, **Anywhere** or **Regex** beside it
- PDF properties: the fields are empty when you switch them on, nothing is filled in by itself any more. If they were already on, everything stays as it was
- PDF properties: **Program** can be changed or left empty, too
- Reset: waits longer if a page is still being read, instead of stopping with an error

## 1.3.1

- Correspondents are also found if the text recognition confuses l, I and 1 or O and 0 in their name
- Income tax certificates: the recipient is no longer taken as the correspondent if the postcode was misread. If no date is printed, it is the last day of the year
- Notices from authorities: the recipient is no longer taken as the correspondent, also with couples (“Herrn und Frau …”). The field then stays empty
- Scanning front and back pages: if the scanner delivers a blank page too many, the editor offers to leave it out and sorts in the others correctly
- Income tax notices are also recognized if their heading is widely spaced or has several lines
- Running numbers and remembered values: no error any more if the disk is very busy

## 1.3.0

- **Edit many**: the buttons for placeholders show their value right away, from the first document or the one you click in the preview
- **Own document** is now called **Into one document**, and **Into single documents** is right next to it instead of behind **⋯**
- List: select several documents with the check boxes, Shift+click or Ctrl+A, then edit, send, save or delete only these. The selection stays when switching between list and pages
- List: split, rotate, straighten and leave out pages right beside the list, without the large view. **Ctrl+T** splits there as well
- List: the current row shows all its fields as fields, not only the title
- Rules can say what counts if no period was read (month of the date, the month before, the year) and have a title of their own: **⋯** at the rule. Payslips use the month of the date. **Edit many** shows where that happened
- Scanning the feeder: **Split up right away** next to **Stop** makes every sheet its own document, what is already there and every further one. While you type a name, the view no longer moves on to the new page
- Everything can be selected while scanning, and what arrives afterwards is then selected as well
- **Edit many** also works while scanning. What is still being read or arrives later is changed in the same way
- Sending is faster: all documents are uploaded first, instead of waiting for Paperless to read them after every ten
- Closing while documents are still being sent asks whether to wait: the editor then closes by itself once everything is sent. What is left is sent at the next start, as before
- Outbox: if Paperless is restarted while it reads, it may never report back. After five minutes **Try again** sends these documents again
- New placeholder `{Day}`
- Correspondent and type: typing narrows the list down to the names that contain it
- Payslips headed “Abrechnung der Brutto/Netto-Bezüge” and the notice to the social insurance (“Meldebescheinigung zur Sozialversicherung”) are recognized
- The month of a bill or payslip is also found if it was misread or torn apart (“Au qust”)
- Your own name in the address is no longer taken as the correspondent if another one is in the letter. In payslips and certificates from the employer never, the field then stays empty
- Payslips: the birthday and the date of joining the company are no longer taken as the date. If none is printed, it is the last day of the month. The month is also found if the dot got lost (“122018”)
- The income tax certificate (“Lohnsteuerbescheinigung”) gets the type “Bescheinigung”
- The editor remembers which correspondent you sent a kind of letter with, and suggests it if none is found in the text. **Settings** → **Suggestions** → **Remembered correspondents** shows the list, entries can be deleted
- List: a click on the tags opens their field again, it closed at once
- Pages can be rotated, straightened and left out while the scan is still running, also several at once

## 1.2.2

- A Paperless connection can be saved without connecting, for example if the server is off right now: **Save** is now always there, not only after a failed attempt
- **What’s new?** next to an available update opens the list of changes

## 1.2.1

- PDF properties: the preview always shows what is in the file, also while they are off. Tags are no longer written unless you add them, because whoever gets the file could read them
- German: the setting for updates is called “Automatisch aktualisieren”

## 1.2.0

- Looks for updates at every start instead of once a day. A new version is shown at the bottom as before. Can still be switched off

## 1.1.0

- Saved PDFs can carry title, author, subject, keywords and a date in their properties, so other programs show and find them. What goes in is up to you: **Settings** → **Save** → **PDF properties**. Off at the start

## 1.0.0

The first public version.

**Scan**
- Stacks with front and back pages, even if the feeder only scans one side: the back pages are sorted in automatically. Or both sides in one pass, if the scanner can do it (only tested with a simulated scanner so far)
- Single pages from the glass, rescan or replace pages
- Scanners Windows knows, and others found in the network. The devices of most makers are only simulated so far, please report how yours behaves
- Blank pages are left out, crooked ones straightened, upside-down ones turned
- A note if the stack was not turned over, or if pages or whole documents are there twice

**Edit**
- Split, join, move, rotate, straighten and leave out pages, also many at once, with undo and redo that tell you what they take back. The open pages survive a crash
- Select every second page, for example, or all with certain words in the text, and split before them in one step
- Open PDFs, append them, insert them anywhere, or mix two into front and back pages
- “Edit many” changes names, titles, correspondent, type and tags of many documents at once, with placeholders and a preview
- A list for large archives, with a preview and columns that fit their contents
- Shortcuts for all frequent steps, the help (F1) can be searched

**File**
- Name, date, correspondent, type and tags are suggested for English and German letters, also with your own patterns and rules. Reading happens only on your PC
- Send to one or several Paperless-ngx servers in the background, with a log and a question if the document already exists there. Goes on after an outage or a restart
- Or save as PDF, also completely without Paperless

**Program**
- In English and German, without installation
- Looks for updates once a day and tells you, or with a click on the version at the bottom. Nothing is installed without your click. Every release comes with a checksum and a proof of origin
- Free software under GPL-3.0-or-later
