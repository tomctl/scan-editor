# Editing

[← Start page](../README.md) · [Scanning](scanning.md) · **Editing** · [Many documents](many.md) · [Paperless](paperless.md) · [Updates](updates.md)

**English** · [Deutsch](editing.de.md)

- [Split and check](#split-and-check)
- [Split many at once](#split-many-at-once)
- [Select pages](#select-pages)
- [Change pages](#change-pages)
- [Duplicate pages](#duplicate-pages)
- [Shortcuts](#shortcuts)

## Split and check

1. Click ✂ between two pages: a new document starts there. Together after all? **Join with document 1**.
2. Check the suggestions for name, date, correspondent, type and tags.
3. [Send or save](paperless.md#send-or-save).

Type tags into the field, Enter takes the suggestion. New ones are created the same way.

## Split many at once

With large stacks, the program finds the pages itself: at the top right, the arrow beside **Select all** → **By number or words …**, or Ctrl+F.

![Select pages: by number or by words in the text](../assets/en/select.png)

- **By number:** for example every 2nd page, if every letter has two pages.
- **By words in the text:** for example `invoice number, insurance`. One of them is enough. Beside it you choose how to search: **Start of word** (`insur` finds “insurance”), **Whole word**, **Anywhere** (`voice` finds “invoice”) or **Regex** for everything else, for example `invoice\s+no\.?\s*\d+`. Capitals do not matter. In a regex they do with `(?-i)` in front.

**Split before them** starts a new document at each page found, **Select them** only selects them.

It searches all open documents, or only those with selected pages. For a single document: **⋯** at the document → **Select pages …**. Each document is counted on its own. Left out pages count, too, so blank back pages do not shift anything.

## Select pages

| What | How |
|---|---|
| a single page | check box in the picture or Ctrl+click |
| everything up to there | Shift+click |
| a whole document | click **Document 1** or press Ctrl+A |
| everything from one scan or PDF | click the import at the top right, several work, too |
| all documents | **Select all** at the top right, or Ctrl+A twice |
| clear the selection | Esc |

The top then shows what you can do with the selection, for example **Rotate**, **Into one document** or **Leave out**. Less common things are behind **⋯**. While scanning you can already rotate, straighten and leave out.

## Change pages

- **Sort by hand:** drag the page to the right place with the mouse, also into another document. If several are selected, all of them come along.
- **Reverse the order:** select pages, then **⋯** → **Reverse order** at the top.
- **Own document:** select pages, also from several documents, then **Into one document** at the top. **Into single documents** next to it turns every page into one.
- **Copy text:** in the large view or the preview beside the list, drag over the text with the mouse, then Ctrl+C or right-click.
- **View large:** click the page. There you can also turn pages, split, leave out, rotate, straighten and move the page by one place.
- **Rotate and straighten:** **↻** at the page. Crooked pages are straightened while scanning if this is on under **Settings** → **Scanning**.
- **Leave out:** **✕** at the page or Del. The page stays visible in pale and does not go into the PDF, **Keep** brings it back. Shift+Del deletes it completely.
- **Replace a bad page:** **↻** at the page → **Replace page**, from the feeder or the glass.
- **Insert something:** **＋** between the pages scans a page or inserts a PDF there.

![Large view of a page with buttons for splitting, leaving out, rotating, straightening and moving](../assets/en/preview.png)

**Undo** (Ctrl+Z) takes back the last step. Point at the button to see which one that is. Text typed into the fields is not included. Open pages survive closing and even a crash.

## Duplicate pages

Orange means: maybe scanned twice. Click it or press Ctrl+D to see both side by side, with **Leave this one out** and **Keep both**.

If a whole document is there twice, there is only one note on its first page. **Keep both** then counts for the whole document.

As soon as pages are left out or may be duplicates, a filter for them appears at the top.

## Shortcuts

| Keys | Effect |
|---|---|
| F5 | the big blue button |
| Ctrl+O | open PDF |
| Ctrl+H, Ctrl+R | append the PDF you just opened, use it as back pages |
| Ctrl+T | split before the page under the mouse or the selected pages, in the large view also T; in the list before the page in the preview |
| Ctrl+F | select pages by number or by words |
| Ctrl+D | compare duplicate pages and documents |
| Ctrl+click, Shift+click | select a page, select a range |
| Ctrl+A | whole document, again = all documents |
| Del, Shift+Del | leave out (again = bring back), delete completely |
| Ctrl+Z, Ctrl+Y | undo, redo |
| Ctrl+Enter | send the current document, go to the next |
| Ctrl+S | save all as PDF |
| Ctrl+1 to Ctrl+9 | choose the Paperless, if there are several |
| F6, F7 | scan feeder, scan from glass |
| Ctrl+J | append the document under the mouse to the one before (page view only) |
| Ctrl+Shift+J | sort it in as the back pages of the one before, with the same number of pages (page view only) |
| Ctrl+←, Ctrl+→ | rotate the page under the mouse or the selected pages (page view only) |
| Ctrl+mouse wheel | image size |
| Ctrl+L | switch between pages and list |
| Ctrl+E | edit many documents |
| Tab or Enter, Page Up/Down | in the list: next document, turn page |
| F2 | in the list: edit the next field |
| F3, Shift+F3 | in the list: preview on/off, view page large |
| ←, → | turn page in the large view |
| Esc | clear selection |
| F1 | help in the program |
