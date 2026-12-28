# Changelog

One section `## 1.2.3` per version, `## 1.2.3-beta.1` for a beta. The release uses it as its text.

## 1.5.0

- Select pages by a rule (arrow beside **Select all** at the top right, or Ctrl+F): every second page, for example, or all with certain words in the text. **Split before them** makes a new document at each of them in one step
- **Select all** at the top right selects all pages of all documents
- **Split before each** in the menu of the selection, the same as Ctrl+T
- Guides, help and tooltips checked against the program: wrong, missing and unnecessary statements corrected, above all about back pages, undo, titles and privacy

## 1.4.0

- License: GPL-3.0-or-later

## 1.3.0

- English letters: name, date, kind, type, tags and period are suggested, too. The editor notices the language of each letter by itself. If Windows has the English text recognition, it is used
- A date such as 03/05/2025 is read as other dates in the same letter show, otherwise as the region set in Windows writes it
- More is filled in if no rule knows the kind of letter: the subject or the line above “Dear …” is used for name and title, and date and correspondent are entered anyway
- Built-in rule for warranty cards

## 1.2.0

**Scan**
- More scanners should work now. The devices of other makers are only simulated so far, please report how yours behaves
- The scan follows what the device can do: size, resolution, color and format. If it cannot do the chosen resolution, the next finer one is used
- Scanners Windows does not know are found in the network, also with another port or path
- Scanners that only work with https
- Known peculiarities of some devices from Brother, Epson, Ricoh and Xerox are taken into account, and the job is always closed at the end, so the device does not stay busy

**List**
- The columns fit their contents from the start, as long as you have not set a width yourself
- A double-click on the edge of a column makes it as wide as its contents. The title takes the remaining space, so at its edge the column next to it is fitted
- The preview starts as small as possible, so there is more room for the columns. A width you have set yourself stays

## 1.1.0

- `{Counter}` also works in “Settings” → “Suggestions”, for name and title. The number is given out when saving or sending, until then the placeholder stays in the name
- “Next counter” can also be set there. It is the same counter as in “Edit many”

## 1.0.0

The first final version.

**Scan**
- Stacks with front and back pages, even if the feeder only scans one side: the back pages are sorted in automatically. Or both sides in one pass, if the scanner can do it (only tested with a simulated scanner so far)
- Single pages from the glass, rescan or replace pages
- Blank pages are dropped, crooked ones straightened, upside-down ones turned
- A note if the stack was not turned over, or if pages or whole documents are there twice

**Edit**
- Split, join, move, rotate and leave out pages, also many at once. Undo works for everything, and the open pages survive a crash
- Open PDFs, append them, insert them anywhere, or mix two into front and back pages
- “Edit many” changes names, titles, correspondent, type and tags of many documents at once, with placeholders and a preview
- A list for large archives, still fast with 500 documents
- Shortcuts for all frequent steps, the help (F1) can be searched

**File**
- Name, date, correspondent, type and tags are suggested, also with your own patterns and rules. Reading happens only on your PC, so far for German letters
- Send to one or several Paperless-ngx servers in the background, with a log and a question if the document already exists there. Goes on after an outage or a restart
- Or save as PDF, also completely without Paperless

**Program**
- In English and German, without installation
- Looks for updates once a day and tells you, nothing is installed without your click. Every release comes with a checksum and a proof of origin

**New since beta.3**
- “Reverse back pages” is in the menu “⋯” of the document it changes, no longer at the top. If the stack is already split, it says which documents change
- Ctrl+Shift+J sorts a document in as the back pages of the one before, Ctrl+J appends it
- With several lines of tags, the other fields no longer grow with them
- If GitHub accepts no more requests from your internet connection, the search for updates says from when on it works again, instead of “error 403”

## 1.0.0-beta.3

- Ctrl and the mouse wheel change the size of the page images, the page under the mouse stays in place
- Name and title of a document are next to each other, and “Join with document …” is back at the top beside “Send”. More pages fit on the screen
- New keys: F6 scans the feeder, F7 from the glass, Ctrl+J joins with the document before, Ctrl+← and Ctrl+→ rotate
- The help (F1) can be searched
- “Reverse back pages” at the top is a real button now, in the place of “Scan back pages”, instead of the link “Wrong way round? Reverse”

## 1.0.0-beta.2

- The program looks for updates once a day and tells you. Nothing is installed without your click, and it can be switched off under “Settings” → “Updates”. A choice you already saved stays
- A note appears when a Paperless address outside your own network is not encrypted (http://)
- The program only ever talks to the known address of the scanner, whatever the scanner answers

## 1.0.0-beta.1

**Language**
- The program is available in English and German. It follows Windows; choose another language under “Settings” → “General”
- Placeholders and dates follow the language, for example `{Date}` or `{Datum}`. Both are always understood, existing settings and patterns keep working
- Letters are still recognized in German only

**List**
- Compact list with date, correspondent, type, tags and page count next to the title; about 30 % more documents fit on the screen
- With Paperless connected, the title is the main column and can be typed right away; it never changes the name, which still names saved PDFs. Without Paperless the name stays the main column
- Choose, reorder and resize columns; name, status and source can be added
- Edit these fields right in the row, with a click or F2
- The preview can be switched off with “Preview” or F3, so the list gets the full width. Shift+F3 or a click on the page count still shows a page large
- Drag the divider to resize the preview, drag it to the edge to hide it, double-click for half and half
- Stays fast with 500 documents

**Scan**
- “Scan feeder” replaces “Vorderseiten scannen”: single-sided mail can be split and sent right away, without “Keine Rückseiten” in between. The next stack becomes its own document
- Scanners that report it scan both sides in one pass, blank back pages are dropped. Can be switched off with “Scan both sides”. Only tested with a simulated scanner so far
- Only buttons the scanner supports are shown, for example no feeder button for a scanner with just a glass
- The “Rückseiten” bar is gone. Back pages are sorted in when scanned, with “Wrong way round? Reverse” next to it. For PDFs, select the import and click “Sort in back pages”, click again to reverse

**Fewer clicks**
- Imports are shown at the top right from the first one on; with several, every page has a label
- Click “Duplicate?” or press Ctrl+D to compare both pages side by side, then leave one out or keep both
- Type tags directly into the field, with suggestions; new ones the same way
- New keys: F5 for the big blue button, Ctrl+T to split (T in the large view), Ctrl+O to open a PDF
- More PDFs open without a question, each as its own document, unless back pages may be missing. “Clear all” no longer asks, undo brings everything back, even after a restart
- “Read again” is now in the selection bar, a click on “Document 1” selects the whole document. “Für alle” is gone, use “Edit many”
- With pages selected, a few buttons appear at the top in place of the others: “Rotate”, “Own document”, “Leave out”, “Delete”; everything else is behind “⋯”. Esc brings the others back
- “Join with document 1” at a document replaces both “Mit vorherigem verbinden” and the note after opening another PDF. If the pages could be the back pages, a menu asks
- “⋯” at a document, or a right click on it (also in the list): file just this one the other way (“Save as PDF”), read it again, sort in back pages, select its pages, delete it
- Scanning from the glass asks only the very first time whether the page is in place. Closing no longer asks while documents are being sent, sending goes on at the next start
- “Delete shown” only shows up when it can be used
- “Info” moved from the bottom into the settings, “Check for updates” is there under “Updates”

**More PDFs and duplicates**
- After opening another PDF, a note at the bottom offers “Append” and, if the page count matches, “As back pages”, also with Ctrl+H and Ctrl+R. Several PDFs get one note with “Append all”. Works while still loading, one undo takes it back
- Drag PDFs onto a document or a list row to append them there, the target is marked. Dropped elsewhere they become their own documents
- If a whole document is the same as another, page by page, it gets one note with “Leave out” and “Compare” instead of one on every page. The comparison turns the pages of both documents together

**Updates**
- “Update now” replaces the program by itself and restarts it, settings and open pages are kept
- New setting “Updates”: only on click (default, as before), check once a day and show a note, or update automatically when closing. A second setting offers betas, too
- The download is checked (SHA-256, version, test start) before anything is replaced. If the new version does not start, the previous one comes back
- The settings window scrolls on small screens

**Settings**
- Split into areas: general, scanning, saving, Paperless, suggestions and updates. One “Apply” applies everything, a red dot shows where something is wrong, and the last area opens again
- Paperless connections are a list with address and state, checked when you open it. Click a row to use it, “Edit” and “✕” are next to it. Changes there apply at once
- “Connect Paperless” is its own small window: address, token, name. “Connect” checks and saves in one step and shows a problem right at the field, “Save anyway” saves anyway. An empty name is filled with the title of your Paperless
- The name of a connection is used everywhere, also with only one: “Send to Home”. The address is in the tooltip
- The settings show which scanner is used and what it can do: “Automatic: HP OfficeJet Pro”. The list contains all scanners Windows knows and marks those that do not answer
- The scan buttons show the scanner in their tooltip, and while scanning it says “Scanning with …”. With several scanners, a small arrow next to the button switches, and “Automatic” tries the one used last first

**Reset settings**
- “Reset …” under “General” puts single parts back to the start: view, scanning and saving, suggestions, connections, open documents, outbox. “Delete everything” makes the program as on its first start
- It shows beforehand what will be gone, and only asks again if documents would be lost. Saved PDFs and everything in Paperless stay

**Log**
- The log of sent documents can always be opened under “Settings” → “Paperless”, not only from the outbox. “All months” opens the folder with older ones

**Error reports**
- After an unexpected error a report is ready at the bottom of the window. You see all of it and submit it on GitHub yourself, or discard it. It only contains versions, the kind of error and places in the program, never names, documents, folders or addresses. Nothing is sent on its own; can be switched off

**Send single documents**
- Send button on every document, or Ctrl+Enter, which jumps to the next one; everything else stays in place
- “Send documents” sends all documents that contain selected pages
- Works while a PDF is still loading. Without Paperless the document is saved instead
- After a crash while sending, the document is there exactly once

**Betas**
- New features can be tried early as a beta. “Check for updates” only offers betas if you already use one, and “Info” shows that it is a beta
- Settings, token and a list of the outbox are backed up before each beta starts for the first time
- Every download comes with a SHA-256 checksum

**Multiple Paperless connections**
- Add as many Paperless servers as you like, for example one for testing: “Settings” → “Paperless” → “Connect Paperless”. Switch at the top right or with Ctrl+1 to Ctrl+9
- The top right always shows which Paperless you are connected to and whether it can be reached. A click opens it in the browser, or the settings if something is wrong
- Fixed: documents waiting in the outbox always go to the Paperless they were meant for. Before, they went to whichever address was set at that moment
- If one Paperless is down, the others keep receiving. Outbox and log show where each document goes
- A token is only used for the address it was entered for. After changing the address, enter it again
- Self-signed certificates: the editor shows the fingerprint and asks once, then trusts exactly this certificate
- Paperless 2 works too, tested with 2.10 and 2.20. If a version does not fit, the message says so

**Your own suggestions**
- “Settings” → “Suggestions”: set how name, title, date, correspondent, type and tags are filled in. Unless you change something, everything works as before
- Patterns for name and title with placeholders like `{Date} {Correspondent} {Kind}`. Wrong placeholders are reported right away
- Date from the text, the day of scanning, or empty. Correspondent and type from the text, always the same, or empty. Tags that are always added
- Your own rules: if a word is on the first page, fill in kind, correspondent, type and tags. The built-in rules can be viewed, changed and reset
- The preview shows the result for the open document while you type. It can also be applied to all open documents, “Undo” takes it back. What you changed by hand always stays
- Fixed values and rules are kept separately for each Paperless connection
- “Edit many”: missing values no longer leave double dashes or empty brackets in the middle of a name
- New button “Recommended for Paperless”: title `{Kind} {Period}`, name `{Date} {Correspondent} {Kind} {Period}`. New installations start with it, existing ones keep their names and titles exactly as before
- `{Period}` also knows months: “2025-01” for a January bill. `{Period year}` and `{Period month}` give the parts. If the period is not clear it stays empty. Patterns you already use keep the year only until you change them

**Edit many documents**
- The last used pattern is there again next time, even after a restart. “Recent” lists the ones before, “Default” inserts the pattern from the suggestions, “Save as default” makes yours the default
- A warning appears before the same pattern is applied twice and would repeat something
- `{Name from text}`, `{Date from text}` and so on always come from the text, so they can be applied again and again
- `{Counter}` keeps counting across restarts. The next number and its digits can be changed, and no number is used twice, not even with two windows
- `{From}` and `{To}`: first and last page in the original PDF
- “Read again” fills in everything from the text again for all chosen documents, with a preview first
- Placeholder buttons are grouped, their tooltips show the value of the first document. The preview shows date, correspondent, type and tags, too, and the window can be resized

**Save folder**
- A small arrow next to “Save” shows the last folders and “Another folder …”. The chosen one applies at once and stays
- If the folder is missing, you can pick another one right away, nothing is lost

**Info and privacy**
- “Info” in the settings links to a privacy statement you can read offline, and to “Report a problem” and “Suggest an idea” on GitHub. Only the versions of Scan-Editor and Windows are filled in

**Tidied up**
- Buttons in the large view and the preview no longer move while browsing pages
