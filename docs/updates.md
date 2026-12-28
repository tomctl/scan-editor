# Updates

[← Start page](../README.md) · [Scanning](scanning.md) · [Editing](editing.md) · [Many documents](many.md) · [Paperless](paperless.md) · **Updates**

**English** · [Deutsch](updates.de.md)

- [Update](#update)
- [Trying a beta](#trying-a-beta)

## Update

Click the version at the bottom, for example **v1.0.0** (or **Settings** → **Updates** → **Check for updates**), then **Update now**. The editor downloads and checks the new version and restarts, settings and open pages are kept. **What’s new?** next to it shows the changes in the browser. Replacing the old `Scan-Editor.exe` by hand still works.

The program checks at every start (and once a day while it stays open) and tells you, nothing is installed without your click. Change it under **Settings** → **Updates**:

| Setting | Meaning |
|---|---|
| Only check when I click | no request to the internet otherwise |
| Check at every start and tell me | default, shows a note at the bottom with **Update now** |
| Update automatically | download in the background and install when you close the program |

While scanning, loading or sending, nothing is downloaded or installed. If it does not work, for example because the folder is not writable, a cloud program locks the file or a second editor is open, your version stays untouched. With **Update now** you see the reason at once, after an error on closing at the next start.

**The new version does not start?** If it closes right after starting, the previous one comes back by itself, after an automatic update on the third attempt. If it does not start at all or hangs, double-click `Scan-Editor (vorherige Version).exe` next to it. Bugs that only show up while working are not detected.

**Security:** Downloads come only via https from the releases of this project, and the SHA-256 checksum must match. It is part of the same release: this protects against download errors, not against somebody taking over the GitHub account. Only a signature helps there, it is planned.

**Check where a file comes from:** GitHub confirms for every `Scan-Editor.exe` that it was built from the source code of this project. With the [GitHub CLI](https://cli.github.com):

```
gh attestation verify Scan-Editor.exe -R tomctl/scan-editor
```

## Trying a beta

New features sometimes appear as a beta first, for example `1.1.0-beta.1`. You find it under [Releases](https://github.com/tomctl/scan-editor/releases), marked "Pre-release". Betas are only offered if you already use one or tick the box under **Settings** → **Updates**. **Info** shows whether you use one.

The beta works with your existing settings, open documents and outbox. On the first start of each new beta it backs up settings, token (still encrypted) and a list of the outbox to `%LOCALAPPDATA%\Scan-Editor\vor-beta\<version>`. The counter and the recent patterns (folder `gemerkt`) are left out on purpose, otherwise numbers could be used twice.

**Back to the normal version:** Close the program and use the normal `Scan-Editor.exe` again, your documents and the outbox are still there. If the settings are no longer right, copy `einstellungen.txt`, `einstellungen.verbindungen.json` (if present) and the `.dat` files from the backup to `%LOCALAPPDATA%\Scan-Editor` before starting.

The outbox is not restored, otherwise documents could arrive in Paperless twice. Its list in the backup is for reference only.
