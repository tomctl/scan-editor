# Many documents

[← Start page](../README.md) · [Scanning](scanning.md) · [Editing](editing.md) · **Many documents** · [Paperless](paperless.md) · [Updates](updates.md)

**English** · [Deutsch](many.de.md)

For large archives, and for everybody who wants to set names and suggestions themselves. You do not need this page for normal mail.

- [Large archives](#large-archives)
- [List](#list)
- [Edit many](#edit-many)
- [Placeholders](#placeholders)
- [Customize suggestions](#customize-suggestions)

## Large archives

The fastest way through a large archive:

1. Open several PDFs at once, or scan stack after stack.
2. Split with ✂, or [many at once](editing.md#split-many-at-once) with Ctrl+F: every so many pages or before certain words. With [separator sheets](scanning.md#separator-sheets) in the stack this happens by itself.
3. Press Ctrl+E to set names by pattern, plus correspondent, type and tags.
4. Press Ctrl+L to check the titles in the list (the names without Paperless), Enter jumps to the next one. Or press Ctrl+Enter to send and go to the next.
5. Send the rest. This runs in the background, go on with the next stack.

## List

Switch to **List** at the bottom right (Ctrl+L). It shows one row per document with a preview next to it. With Paperless each row starts with the title, without it with the name.

![List with title, date, correspondent, type, tags and pages, the preview on the right](../assets/en/list.png)

- **Columns:** **Columns** at the bottom right or a right-click on the list header shows or hides fields, for example name, status and source. Drag a header to move it, drag its edge to resize it. A double-click on the edge makes the column as wide as its contents.
- **Title and name:** the title comes from the pattern under **Suggestions**. If that gives nothing, the editor uses the name without date and correspondent. Changing it leaves the name alone, clearing it brings back the automatic one. When saving as PDF, the file is always called like the name.
- **Selecting several:** the check boxes on the left, Shift+click for everything in between, the one in the header or Ctrl+A for all, Ctrl+Space for the current row. If everything is selected while scanning, further documents are selected as they arrive. The top then offers **Edit many**, **Send**, **Save** and **Delete** for these documents only.
- **Editing:** the current row shows all its fields as boxes. Type into the first column right away, into the others after a click or with F2. Enter then goes to the next document in the same column, Tab to the next field, Esc restores the old value.
- **Changing a page:** split, rotate, straighten or leave out the page right above the preview. After splitting (also Ctrl+T) you go on in the title of the new document.
- **Preview:** show or hide it with **Preview** at the bottom right or F3; without it the list gets the full width. Drag the divider to resize, all the way right to hide, double-click for half and half.
- **View a page large:** Shift+F3 or click the page count, also without the preview.

**Back to default** under **Columns** brings back the default columns.

## Edit many

**Edit many** (Ctrl+E) changes all open documents, or only the selected ones. While scanning, documents that arrive later are changed in the same way, except with `{Counter}` or if you selected only some. **Undo** brings everything back.

![Edit many documents: pattern for name and title, common fields and preview](../assets/en/bulk-edit.png)

Name and title may contain [placeholders](#placeholders), for example `{Date} {Correspondent} {Title}` or `Folder 3 {No}`. Buttons insert them and show the value they have in the first document, or in the one you click in the preview.

- **Remembered:** the pattern you used last is there again next time, **Recent ▾** shows the ones before. If a document was already changed with it and something would be repeated, a warning appears.
- **Default** inserts the pattern from the suggestions, **Save as default** makes yours the default.
- **Counter:** the next number is shown and can be changed, `0001` means four digits. No number is used twice, unless you set the counter back. Undo returns numbers as long as none was used since and nothing was saved or sent.
- **Read again** fills in everything from the text again, even what you changed by hand.

## Placeholders

| Placeholder | Meaning |
|---|---|
| `{Name}`, `{Title}` | name and title as they are now |
| `{Date}`, `{Year}`, `{Month}`, `{Day}` | date (2024-12-16), year, month, day |
| `{Correspondent}`, `{Type}` | correspondent, document type |
| `{Name from text}`, `{Date from text}` … | the same from the text, no matter what is there now. Can be applied as often as you like without repeating anything |
| `{Kind}`, `{Location}` | kind (invoice, contract, bank statement …), where the flat is, for example "1. OG links" (German letters only) |
| `{Period}`, `{Period year}`, `{Period month}` | period of a bill, invoice or bank statement: 2025-01 for a month, else 2025. Not clear = empty |
| `{No}` | running number, starts at 1 every time |
| `{Counter}` | counter, goes on even after a restart |
| `{Pages}`, `{From}`, `{To}` | number of pages, first and last page in the original PDF or stack |

In German the placeholders have German names. Both are always understood, so your patterns keep working after changing the language.

## Customize suggestions

**Settings** → **Suggestions** sets how new documents are filled in. The preview at the bottom shows the result for the open document.

- **Name and title:** patterns with the [placeholders](#placeholders), except `{No}` and `{Title}`; `{Name}` only works in the title. A title with `{Kind}`, `{Location}` or a period is only suggested if the kind or subject was recognized. For the name, the correspondent is enough, too.
- **Counter:** with `{Counter}` in the pattern, the placeholder stays in the name at first. The number is added when saving or sending, so splitting and moving use up none. **Next counter** sets which number comes next. It is the same counter as in **Edit many**.
- **Recommended for Paperless:** one click sets the name to `{Date} {Correspondent} {Kind} {Period}` and the title to `{Kind} {Period}`. Paperless has its own fields for date and correspondent. This is how it is set at first.
- **Date:** from the text, the day it was scanned or opened, or empty.
- **Correspondent and type:** from the text, always the same, or empty. For tags you can choose some that are always added.
- **If no period is found, title of its own:** **⋯** at the rule. Instead of the period it can use the month of the date, the month before or the year. For payslips it is the month of the date. **Edit many** shows for which documents this is so.
- **Rules:** if a word is on the first page, the editor fills in kind, correspondent, type and tags. For example “warranty, guarantee” → kind “Warranty”. Separated by commas, one of them is enough, `insur*` finds everything that starts like this, and `…` stands for a few words in between. Your own rules come before the built-in ones. Those for German words can be changed and reset, those for English letters are fixed and are not shown; delete all built-in rules to switch both off. Correspondent, type and tags are only suggested if they already exist in Paperless. If no rule fits, the subject or the line above “Dear …” takes the place of the kind.
- **Remembered correspondents:** if no correspondent is found in the text, the editor takes the one you sent this kind of letter with before, for example “Payslip” → your employer. Only if it was always the same one, and not for invoices and other letters that come from everybody. You can look at the list there and delete entries.

![Settings, suggestions: patterns for name and title, the preview at the bottom](../assets/en/settings.png)

With the box at the bottom ticked, **Apply** renews the open documents, too. What you changed by hand stays, and undo brings back the old suggestions. With several Paperless servers, each has its own fixed values and rules.
