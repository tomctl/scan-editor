# Scan-Editor

Windows program: scan stacks of paper, split them into documents, send them to Paperless-ngx. What it can do and how to use it: [README.md](README.md) and `docs/`. Which file is for what: [docs/development.md](docs/development.md). Open work: GitHub issues.

## Principle: as few clicks as possible

It is built for power users with a large archive. Every change has to pass these questions:

- Does it add a click to the common case? Then solve it differently.
- Does it also work with a key, and for many documents at once?
- Is "Rückgängig" (undo) enough instead of a question? Only ask if something cannot be brought back.
- Is the button needed at all? Does it do exactly what it says, and is it clear without a tooltip? Otherwise leave it out, rename it, or only show it when it fits. If you notice this about an existing one: report it, do not change it silently.
- Does it stay smooth with 500 documents?
- New setting: the default is the previous behavior, and whoever does not need it sees nothing of it in the main window.

## Look

- Keep the layout, no bright colors, same edges and heights, nothing jumps while working.
- Visible buttons instead of menus, with a text that says what they do ("Seiten löschen", not "OK").
- Dialogs, buttons and colors always from `EditorControls.cs`, no UI framework.
- Examples that fit everywhere (invoice, contract, bank statement), nothing that only fits one household or country.
- Short, simple sentences, "du" in German, no technical terms.

## Code

- C# 5, built with the compiler in Windows: no `$""`, `?.`, `nameof`, `=>` members, `out var`. Only libraries that come with Windows.
- Everything in English: names, comments, tests, scripts. Comments only where the reason is not clear from the code. Formatting: CSharpier, 130 characters.
- Every source file starts with the license header and one sentence on what it is for, see any file. `test/headers.sh` checks it.
- Logic goes into the files without a window (testable without one there), `Editor*.cs` is only for display.
- Every visible text through `Lang.T("…")`: the English text is the key, the German one goes into `src/languages/de.txt`. Whole sentences with `{0}`, no pieces glued together. The test part `translated` finds texts that were forgotten.

## Language in the project

Commits, `CHANGELOG.md`, release texts, branches, file and folder names in English. Commits short and in the imperative: "Add column chooser to list view".

## Never

- Rename German field names of saved classes (`Gesichert`, `Felder`, `Sendung` and others), keys in `einstellungen.txt`, placeholders such as `{Zeitraum}` or folders in `%LOCALAPPDATA%`: saved data would no longer be readable. New fields must be allowed to be missing. `test/data` holds files of older versions, never change them to make a test pass.
- Start the normal `Scan-Editor.exe` for testing: it takes the real settings and sends real documents. Only the version with `/define:TEST`.
- Put the token into the log, into messages or send it to another address. Recognized text only leaves the PC towards Paperless.
- Personal details (names, addresses, servers, paths) in code, pictures, commits or issues. Examples are made up: Erika Muster, `example.com`.
- Go online by itself, except for the update check at the start (and once a day while it stays open), which can be switched off.
- Add a new connection to the outside or newly stored data without changing `src/EditorPrivacy.cs`, `docs/privacy.de.md` and `docs/privacy.md`.

## Build and test (WSL)

- `test/run.sh <parts>` for what was changed. All parts only if the user wants it: offer it, do not start it yourself. Several runs at once are allowed, each gets its own folder and ports. Parts: see `ALL` in the file.
- The really slow ones (500 to 2000 documents, comparison with NAPS2) only before a release or after changes to list and outbox, on an idle PC: `BIG=1 test/run.sh list single outbox outboxwindow straight`, then `BIG=1 test/run.sh speed`.
- Window changed: `SHOTS=<folder> test/run.sh …` and look at the pictures, also narrow and with long texts.
- `test/preview.sh <folder>` puts a version to click through there. It uses the real settings: only on request.
- New function = new test. Never weaken tests to make them pass.

## Done means

Tests pass, `CHANGELOG.md` is updated, the guides are right in English and German (`.md` and `.de.md`), and so is the help (F1) if keys or workflows change.

| Changed | Guide |
|---|---|
| Scanning, back pages, opening PDFs | `docs/scanning` |
| Pages, splitting, selecting, keys | `docs/editing` |
| List, Edit many, placeholders, suggestions, large archives | `docs/many` |
| Connections, sending, outbox, saving, language, reset | `docs/paperless` |
| Updates, betas | `docs/updates` |
| Files, build, tests, release | `docs/development.md` (English only) |
| What it is, requirements, first steps | `README` – keep it short |
