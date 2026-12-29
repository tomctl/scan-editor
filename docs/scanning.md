# Scanning and opening PDFs

[← Start page](../README.md) · **Scanning** · [Editing](editing.md) · [Many documents](many.md) · [Paperless](paperless.md) · [Updates](updates.md)

**English** · [Deutsch](scanning.de.md)

- [Does my printer work?](#does-my-printer-work)
- [Scan the feeder](#scan-the-feeder)
- [Separator sheets](#separator-sheets)
- [Back pages](#back-pages)
- [Open PDFs](#open-pdfs)
- [Quality](#quality)

## Does my printer work?

The quickest way: just try it. The program needs no installation. **Settings** → **Scanning** lists every device it finds.

**What it must be able to do:**

- It is in the same network as your PC, by Wi-Fi or cable.
- It can scan over the network with the protocol **eSCL**. The data sheet often calls it "AirPrint" (also for scanning), "AirScan" or "Mopria".

**Check it yourself:** open `http://<IP address of the printer>/eSCL/ScannerCapabilities` in the browser. If a page full of technical details appears, it speaks eSCL. Some devices use another address for it, so an error message does not prove anything.

| Maker | State |
|---|---|
| HP | tested with a real device |
| Brother, Epson, Ricoh, Xerox | peculiarities of some devices are taken into account, only simulated so far |
| Canon, Kyocera, Lexmark, OKI, Pantum, Sharp and others | some models have eSCL, not tested here yet |

It depends on the model, not only on the maker. The Linux project sane-airscan keeps a long [list of single models](https://github.com/alexpevzner/sane-airscan#compatibility), look at the column "eSCL mode".

**It is not found?**

- Is it on, in the same network, and is a VPN on the PC off?
- On some devices, for example from Canon, scanning with AirPrint must first be switched on at the printer's own web page.
- Enter its IP address under **Settings** → **Scanning**.

**It cannot do it, or is only connected by USB?** Scan to a PDF with the maker's program and [open it here](#open-pdfs). Sorting, splitting and sending work just the same.

[Tell us](https://github.com/tomctl/scan-editor/issues/new?template=feedback.yml) whether yours works. It helps everybody with the same device.

## Scan the feeder

Put the stack into the feeder and click **Scan feeder**. Single-sided mail is done with that: split it and send it. The next stack becomes its own document.

![Start window with the large button for scanning](../assets/en/start.png)

The editor asks the scanner what it can do and only shows the buttons that fit:

| Scanner | Buttons |
|---|---|
| Feeder, one side | **Scan feeder**, then **Scan back pages** if there are any |
| Feeder, both sides in one pass | **Scan feeder** gets front and back pages, blank ones do not go into the PDF. Switch it off: **Settings** → **Scanning** → **Scan both sides** |
| Glass only | **Scan from glass** |

The tooltip of the scan buttons and **Settings** → **Scanning** show which scanner is used. **Automatic** takes one that answers, the one used last first. If there are several, switch with the small arrow next to the button. Scanners Windows does not know are looked for in the network. If none is found, enter its IP address there, with port and path if needed (`192.168.1.20:8080/eSCL`).

Scanning both sides in one pass has only been tested with a simulated scanner so far, not with a real device. [Tell us](https://github.com/tomctl/scan-editor/issues/new?template=feedback.yml) whether it works for you.

**Scan from glass** gets one page per click. If something is already open, you choose whether to append it or start its own document. Blank pages are kept here.

While the feeder is running, **Split up right away** is next to **Stop**: every sheet becomes its own document, what is already there and every further one. Front and back stay together. You can already enter names meanwhile. **Stop splitting up** ends it, for example for a letter with several pages; with the next scan it is off again.

## Separator sheets

For a stack with many documents: put a separator sheet between them, and the editor splits there by itself.

1. **Settings** → **Scanning** → **Separator sheet** → **Open to print**. Print it a few times, one-sided. The sheets can be used again and again.
2. Put one between two documents. It does not matter which way round, the printed side faces the same way as the front pages.
3. Scan as usual, also with back pages or from a PDF.

The split comes as soon as the text of the sheet has been read, sometimes a moment after scanning. The sheet and its back stay visible in pale but do not go into the PDF. **Undo** takes back all these splits at once.

A blank sheet does not work, because blank back pages look the same.

**Do you already have separator sheets?** Scan one or open it as a PDF, right-click the page and choose **Use as separator sheet**. The editor suggests what to recognize it by, and splits the document at every such sheet right away. **Only this time** leaves it at that, with **Always** the next stacks split by themselves. If you select several pages first, it applies to just these.

- It is recognized by a **barcode** (Code 128, Code 39), a **QR code** or its **text**. What counts is the content of a code, not its kind, and it must match exactly. Text only counts on pages with little text, at least 4 characters.
- Choose something that is on no letter: pages that are recognized as separator sheets do not go into the PDF.
- **Settings** → **Scanning** → **Own separators** lists them, one per line. You can also type them in there, for example `PATCHT`; what is already open is then searched for the new ones, too. **Open to print** then has a page for each of them, with its text.
- Pictures and logos alone are not recognized. **Use as separator sheet** then applies to this one page.

## Back pages

Turn the stack over as a whole, do not re-sort it, and click **Scan back pages**.

![After the front pages: turn the stack over and load it again](../assets/en/flip.png)

While scanning, the editor puts each back page behind its front page, starting with the last sheet. Blank pages stay visible in pale but do not go into the PDF. **Keep** brings them back.

![Back pages are sorted in while scanning, the newest one is marked in blue](../assets/en/backs.png)

Some feeders deliver a blank page too many. If the numbers match without it, the editor offers to leave it out and sorts in the other back pages.

Forgot to turn it over? The editor usually notices from the text when the front pages come again, stops and removes them if you want. If back pages end up with the wrong sheets, click **⋯** at the document, then **Reverse back pages**. If the stack is already split, this only works until the next scan or PDF and changes all documents from it.

## Open PDFs

Click **Open PDF** or drag PDFs into the window. Each one becomes its own document, blank pages do not go into the new PDF.

Existing PDFs are turned into images (300 dpi). Selectable text is lost, it is read again when saving or by Paperless.

**Does a PDF belong to another document?**

- To the one before: **Join with document 1** at the document. If the page count matches, a menu also offers **Sort in as back pages**.
- To a certain one: drag the PDF onto it. The target turns blue and the pages go to its end.
- Several you just opened at once: Ctrl+H.

This already works while loading, and one **Undo** takes it back. In the list, use the right-click menu. If the last stack has no back pages yet, the editor asks about a single PDF whether it contains them.

**Front and back pages already scanned, but not sorted?**

- All in one PDF, first all fronts, then all backs: **⋯** at the document → **Sort in back pages**. It must not be split yet and needs an even number of pages (at least 4).
- Two PDFs with the same number of pages: click both imports at the top right, then **⋯** at the top → **Sort in back pages**. The first one is the front pages.
- The wrong way round? **Reverse back pages** in the same place.

## Quality

The scanner's images go into the PDF unchanged. Only straightened or rotated pages are saved again.
