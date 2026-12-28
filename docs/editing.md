# Editing

[← Start page](../README.md) · [Scanning](scanning.md) · **Editing** · [Paperless](paperless.md) · [Updates](updates.md)

**English** · [Deutsch](editing.de.md)

- [Split and check](#split-and-check)
- [Duplicate pages](#duplicate-pages)
- [Select and change pages](#select-and-change-pages)
- [Large archives](#large-archives)
- [Many documents at once](#many-documents-at-once)
- [Customize suggestions](#customize-suggestions)
- [List](#list)
- [Shortcuts](#shortcuts)

## Split and check

Click ✂ between pages to split them into documents, and check the suggestions. In the page view, all imports are shown at the top right. With several, a label on every page shows which one it came from.

Type tags into the field, Enter takes the suggestion. New ones are created the same way.

## Duplicate pages

Orange pages may be duplicates. Click the note or press Ctrl+D to compare both side by side, then leave one out (**Leave this one out**) or keep both (**Keep both**). If a whole document is the same as another, page by page, there is one note on its first page instead, with **Leave out** and **Compare**. When comparing, the arrow keys turn the pages of both, and **Keep both** counts for the whole document.

## Select and change pages

| Select several pages | |
|---|---|
| Check box in the picture or Ctrl+click | single page |
| Shift+click | everything up to there |
| Click on **Document 1** or Ctrl+A | whole document, Ctrl+A again = all documents |
| Click on an import in the bar | all its pages, several imports work, too |
| **Select all** at the top right | all pages of all documents, a second click clears the selection |
| the arrow beside it → **By number or words …** or Ctrl+F | by a rule, see below |
| Del | leave out the selection |
| Shift+Del | delete the selection completely |
| Esc | clear the selection |

A bar with everything you can do with the selection then takes the place of the other buttons at the top, for example **Rotate** or **Own document**. Less common things such as **Into single documents** are behind **⋯**.

**By number or words …** (Ctrl+F) finds pages by itself: **By number**, for example every 2nd page, or **By words in the text**, for example `invoice number, insur*`. It works in all open documents, or only in those with selected pages, and with **⋯** at a document → **Select pages …** only in that one; each document is counted on its own. Left out pages count, too, so blank back pages do not shift anything. **Select them** marks the pages, **Split before them** starts a new document at each of them right away: a stack of two-page letters is split in one step.

Reorder pages by dragging, with **⋯** → **Reverse order** for the selection, or in the large view with **One place forward** and **One place back**. As soon as pages are left out or may be duplicates, a filter for them appears at the top.

![Large view of a page with buttons for splitting, leaving out, rotating, straightening and moving](../assets/en/preview.png)

If **Settings** → **Scanning** → **Straighten crooked pages** is off, you can still do it later: for all pages, for the selection, with **↻** at the page or in the large view.

**＋** between the pages rescans a page or inserts a PDF there. **Undo** and **Redo** work for splitting, joining, moving, leaving out, deleting, rotating, straightening and **Edit many**, not for typing in the fields. Point at them to see which step comes next. The open pages survive closing and even a crash.

## Large archives

The fastest way through a large archive:

1. Open several PDFs at once, or scan stack after stack.
2. Split with ✂, or for many at once with Ctrl+F: every so many pages or before certain words.
3. Press Ctrl+E to set names by pattern, plus correspondent, type and tags.
4. Press Ctrl+L to check the titles in the list (the names without Paperless), Enter jumps to the next one. Or press Ctrl+Enter to send and go to the next.
5. Send the rest. This runs in the background, go on with the next stack.

## Many documents at once

**Edit many** (Ctrl+E) changes all open documents, or only those with selected pages. Names and titles may contain placeholders:

| Placeholder | Meaning |
|---|---|
| `{Name}`, `{Title}` | name and title as they are now |
| `{Date}`, `{Year}`, `{Month}` | date (2024-12-16), year, month |
| `{Correspondent}`, `{Type}` | correspondent, document type |
| `{Name from text}`, `{Date from text}` … | the same from the text, no matter what is there now. Can be applied as often as you like without repeating anything |
| `{Kind}`, `{Location}` | kind (invoice, contract, bank statement …), where the flat is, for example "1. OG links" (German letters only) |
| `{Period}`, `{Period year}`, `{Period month}` | period of a bill, invoice or bank statement: 2025-01 for a month, else 2025. Not clear = empty. Also its year and month |
| `{No}` | running number, starts at 1 every time |
| `{Counter}` | counter, goes on even after a restart |
| `{Pages}`, `{From}`, `{To}` | number of pages, first and last page in the original PDF or stack |

Buttons insert them, grouped into **Current**, **From text** and **Numbers**.

- **Remembered:** the pattern you used last is there again next time, **Recent ▾** shows the ones before. If a document was already changed with it and something would be repeated, a warning appears.
- **Default** inserts the pattern from the suggestions, **Save as default** makes yours the default.
- **Counter:** the next number is shown and can be changed, `0001` means four digits. No number is used twice, unless you set the counter back. Undo returns numbers as long as none was used since and nothing was saved or sent.
- **Read again** fills in everything from the text again, even what you changed by hand.

![Edit many documents: pattern for name and title, common fields and preview](../assets/en/bulk-edit.png)

In German the placeholders have German names. Both are always understood, so your patterns keep working after changing the language.

## Customize suggestions

**Settings** → **Suggestions** sets how new documents are filled in. The preview at the bottom shows the result for the open document.

- **Name and title:** patterns with the placeholders above, except `{No}` and `{Title}`; `{Name}` only works in the title. A title with `{Kind}`, `{Location}` or a period is only suggested if the kind or subject was recognized. For the name, the correspondent is enough, too.
- **Counter:** with `{Counter}` in the pattern, the placeholder stays in the name at first. The number is added when saving or sending, so splitting and moving use up none. **Next counter** sets which number comes next. It is the same counter as in **Edit many**.
- **Recommended for Paperless:** one click sets the name to `{Date} {Correspondent} {Kind} {Period}` and the title to `{Kind} {Period}`. Paperless has its own fields for date and correspondent. New installations start like this. If you already use the editor, your names stay until you change them.
- **Date:** from the text, the day it was scanned or opened, or empty.
- **Correspondent and type:** from the text, always the same, or empty. For tags you can choose some that are always added.
- **Rules:** if a word is on the first page, the editor fills in kind, correspondent, type and tags. For example “warranty, guarantee” → kind “Warranty”. Separated by commas, one of them is enough, `insur*` finds everything that starts like this, and `…` stands for a few words in between. Your own rules come before the built-in ones. Those for German words can be changed and reset, those for English letters are fixed and are not shown; delete all built-in rules to switch both off. Correspondent, type and tags are only suggested if they already exist in Paperless. If no rule fits, the subject or the line above “Dear …” takes the place of the kind.

![Settings, suggestions: patterns for name and title, the preview at the bottom](../assets/en/settings.png)

With the box at the bottom ticked, **Apply** renews the open documents, too. What you changed by hand stays, and undo brings back the old suggestions. With several Paperless servers, each has its own fixed values and rules.

## List

Switch to **List** at the bottom right (Ctrl+L). It shows one row per document with a preview next to it. With Paperless each row starts with the title, without it with the name.

![List with title, date, correspondent, type, tags and pages, the preview on the right](../assets/en/list.png)

- **Columns:** **Columns** at the bottom right or a right-click on the list header shows or hides fields, for example name, status and source. Drag a header to move it, drag its edge to resize it. A double-click on the edge makes the column as wide as its contents.
- **Title and name:** the title comes from the pattern under **Suggestions**. If that gives nothing, the editor uses the name without date and correspondent. Changing it leaves the name alone, clearing it brings back the automatic one. When saving as PDF, the file is always called like the name.
- **Editing:** type into the first column right away. Other fields open on click or with F2. Enter then goes to the next document in the same column, Tab to the next field, Esc restores the old value.
- **Preview:** show or hide it with **Preview** at the bottom right or F3; without it the list gets the full width. Drag the divider to resize, all the way right to hide, double-click for half and half.
- **View a page large:** Shift+F3 or click the page count, also without the preview.

**Back to default** under **Columns** brings back the default columns.

## Shortcuts

| Keys | |
|---|---|
| F5 | the big blue button |
| Ctrl+O | open PDF |
| Ctrl+H, Ctrl+R | append the PDF you just opened, use it as back pages |
| Ctrl+T | split before the page under the mouse or the selected pages, in the large view also T (page view only) |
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
