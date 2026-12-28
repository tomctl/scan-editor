# Updates

[← Start page](../README.md) · [Scanning](scanning.md) · [Editing](editing.md) · [Paperless](paperless.md) · **Updates**

**English** · [Deutsch](updates.de.md)

- [Update](#update)
- [Trying a beta](#trying-a-beta)

## Update

Click **Settings** → **Updates** → **Check for updates**, then **Update now**. The editor downloads and checks the new version and restarts, settings and open pages are kept. Replacing the old `Scan-Editor.exe` by hand still works.

The program checks once a day and tells you, nothing is installed without your click. Change it under **Settings** → **Updates**:

| Setting | Meaning |
|---|---|
| Only check when I click | no request to the internet otherwise |
| Check once a day and tell me | default, shows a note at the bottom with **Update now** |
| Update automatically | download in the background and install when you close the program |

None of this happens while scanning, loading or sending. If it does not work, for example because the folder is not writable, a cloud program locks the file or a second editor is open, your version stays untouched and you see the reason.

**The new version does not start?** It is tried once invisibly before it is installed. The previous one stays next to it as `Scan-Editor (vorherige Version).exe` until the window of the new one has been open for a few seconds. If the new one quits before that, the previous one comes back: at once after **Update now**, otherwise on the third attempt. If Windows or a virus scanner blocks the start completely, or the new version hangs, the program cannot fix that itself. Double-click the previous version then, it puts itself back in place. Bugs that only show up while working are not detected.

**Security:** Downloads come only via https from the releases of this project, and the SHA-256 checksum must match. It is part of the same release: this protects against download errors, not against somebody taking over the GitHub account. Only a signature helps there, it is planned.

**Check where a file comes from:** GitHub confirms for every `Scan-Editor.exe` that it was built from the source code of this project. With the [GitHub CLI](https://cli.github.com):

```
gh attestation verify Scan-Editor.exe -R tomctl/scan-editor
```

## Trying a beta

New features sometimes appear as a beta first, for example `1.1.0-beta.1`. You find it under [Releases](https://github.com/tomctl/scan-editor/releases), marked "Pre-release". Betas are only offered if you already use one or tick the box under **Settings** → **Updates**. **Info** shows whether you use one.

The beta works with your existing settings, open documents and outbox. On the first start of each new beta it backs up settings, token (still encrypted) and a list of the outbox to `%LOCALAPPDATA%\Scan-Editor\vor-beta\<version>`.

**Back to the normal version:** Close the program and use the normal `Scan-Editor.exe` again, your documents and the outbox are still there. If the settings are no longer right, copy `einstellungen.txt`, `einstellungen.verbindungen.json` (if present) and the `.dat` files from the backup to `%LOCALAPPDATA%\Scan-Editor` before starting.

The outbox is not restored, otherwise documents could arrive in Paperless twice. Its list in the backup is for reference only.
