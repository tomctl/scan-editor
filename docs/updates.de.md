# Updates

[← Startseite](../README.de.md) · [Scannen](scanning.de.md) · [Bearbeiten](editing.de.md) · [Viele Dokumente](many.de.md) · [Paperless](paperless.de.md) · **Updates**

[English](updates.md) · **Deutsch**

- [Aktualisieren](#aktualisieren)
- [Beta ausprobieren](#beta-ausprobieren)

## Aktualisieren

Klick unten auf die Version, zum Beispiel „v1.0.0“ (oder „Einstellungen“ → „Updates“ → „Nach Updates suchen“), dann „Jetzt aktualisieren“. Der Editor lädt und prüft die neue Version und startet neu, Einstellungen und offene Seiten bleiben. „Was ist neu?“ daneben zeigt die Änderungen im Browser. Von Hand geht es weiter: die alte `Scan-Editor.exe` ersetzen.

Das Programm sucht bei jedem Start (und einmal am Tag, solange es offen bleibt) und sagt Bescheid, eingesetzt wird nichts ohne deinen Klick. Ändern unter „Einstellungen“ → „Updates“:

| Neue Versionen | Bedeutung |
|---|---|
| Nur suchen, wenn ich es anklicke | sonst keine Anfrage ins Internet |
| Bei jedem Start suchen und Bescheid sagen | Standard, Hinweis unten mit „Jetzt aktualisieren“ |
| Automatisch aktualisieren | lädt im Hintergrund und setzt die neue Version beim Schließen ein |

Während gescannt, geladen oder gesendet wird, wird nichts heruntergeladen oder eingesetzt. Geht es nicht, zum Beispiel weil der Ordner nicht beschreibbar, die Datei von einem Cloud-Programm gesperrt oder ein zweiter Editor offen ist, bleibt deine Version unverändert. Den Grund siehst du bei „Jetzt aktualisieren“ sofort, bei einem Fehler beim Schließen erst beim nächsten Start.

**Startet die neue Version nicht?** Beendet sie sich gleich nach dem Start, kommt die vorherige von selbst zurück, nach einem automatischen Update beim dritten Versuch. Startet sie gar nicht oder hängt sie, doppelklicke daneben `Scan-Editor (vorherige Version).exe`. Fehler, die erst beim Arbeiten auffallen, erkennt das Programm nicht.

**Sicherheit:** Geladen wird nur über https aus den Releases dieses Projekts, und die SHA-256-Prüfsumme muss stimmen. Sie liegt im selben Release: Das schützt vor Fehlern beim Laden, nicht davor, dass jemand das GitHub-Konto übernimmt. Dagegen hilft erst eine Signatur, die ist geplant.

**Prüfen, woher eine Datei kommt:** GitHub bestätigt zu jeder `Scan-Editor.exe`, dass sie aus dem Quelltext dieses Projekts gebaut wurde. Mit der [GitHub CLI](https://cli.github.com):

```
gh attestation verify Scan-Editor.exe -R tomctl/scan-editor
```

## Beta ausprobieren

Neues erscheint manchmal zuerst als Beta, zum Beispiel `1.1.0-beta.1`. Sie steht unter [Releases](https://github.com/tomctl/scan-editor/releases) mit dem Hinweis „Pre-release“. Angeboten werden Betas nur, wenn du selbst schon eine benutzt oder es unter „Einstellungen“ → „Updates“ anhakst. Ob du eine benutzt, steht unter „Info“.

Die Beta arbeitet mit deinen vorhandenen Einstellungen, offenen Dokumenten und dem Postausgang. Beim ersten Start jeder neuen Beta sichert sie vorher Einstellungen, Token (weiter verschlüsselt) und eine Liste des Postausgangs nach `%LOCALAPPDATA%\Scan-Editor\vor-beta\<Version>`. Der Zähler und die zuletzt benutzten Muster (Ordner `gemerkt`) sind absichtlich nicht dabei, sonst kämen Nummern doppelt vor.

**Zurück zur normalen Version:** Programm schließen und wieder die normale `Scan-Editor.exe` benutzen, deine Dokumente und der Postausgang sind noch da. Stimmen die Einstellungen nicht mehr, kopiere vor dem Start `einstellungen.txt`, `einstellungen.verbindungen.json` (falls vorhanden) und die `.dat`-Dateien aus der Sicherung nach `%LOCALAPPDATA%\Scan-Editor`.

Der Postausgang wird nicht zurückgespielt, sonst käme etwas doppelt in Paperless an. Seine Liste in der Sicherung ist nur zum Nachsehen.
