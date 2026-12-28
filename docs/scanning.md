# Scanning and opening PDFs

[← Start page](../README.md) · **Scanning** · [Editing](editing.md) · [Paperless](paperless.md) · [Updates](updates.md)

**English** · [Deutsch](scanning.de.md)

- [Scan the feeder](#scan-the-feeder)
- [Back pages](#back-pages)
- [Open PDFs](#open-pdfs)

## Scan the feeder

Put the stack into the feeder and click **Scan feeder**. Single-sided mail is done with that: split it and send it. The next stack becomes its own document.

![Start window with the large button for scanning](../assets/en/start.png)

The editor asks the scanner what it can do and only shows the buttons that fit:

| Scanner | |
|---|---|
| Feeder, one side | **Scan feeder**, then **Scan back pages** if there are any |
| Feeder, both sides in one pass | **Scan feeder** gets front and back pages, blank ones are dropped. Switch it off: **Settings** → **Scanning** → **Scan both sides** |
| Glass only | **Scan from glass** |

The tooltip of the scan buttons and **Settings** → **Scanning** show which scanner is used. **Automatic** takes one that answers, the one used last first. If Windows knows several, switch with the small arrow next to the button. Scanners Windows does not know are looked for in the network. If none is found, enter its IP address there, with port and path if needed (`192.168.1.20:8080/eSCL`).

Scanning both sides in one pass has only been tested with a simulated scanner so far, not with a real device. [Tell us](https://github.com/tomctl/scan-editor/issues/new?template=feedback.yml) whether it works for you.

## Back pages

Turn the stack over as a whole, do not re-sort it, and click **Scan back pages**.

![After the front pages: turn the stack over and load it again](../assets/en/flip.png)

Each back page goes right behind its front page, blank ones are left out.

![Back pages are sorted in while scanning, the newest one is marked in blue](../assets/en/backs.png)

Forgot to turn it over? The editor notices when the front pages come again, stops and removes them if you want. If back pages end up with the wrong sheets, click **⋯** at the document, then **Reverse back pages**. If the stack is already split, this changes all documents from it.

## Open PDFs

Every PDF you open becomes its own document. **Join with document 1** at the document appends it; if the page count matches, a menu also offers **Sort in as back pages**. Both already work while the PDF is loading, and one undo takes them back. You can also drag a PDF onto a document or a row in the list: the target is marked in blue and the pages go to its end. Dropped anywhere else, for example on the buttons at the top, it becomes its own document. Ctrl+H appends several PDFs you just opened at once.

**Already scanned to a PDF?** A PDF with all front pages first, then all back pages: **⋯** at the document, then **Sort in back pages**. This also works with two imports of the same length: click both at the top right, then **⋯** at the top; the first one is the front pages. **Reverse back pages** in the same place reverses the back pages, undo restores the old order.

Scans go into the PDF without any loss of quality. Pages of existing PDFs are turned into images (300 dpi). Selectable text is lost, Paperless reads it again.
