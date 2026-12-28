# <img src="assets/icon.png" width="40" align="top" alt=""> Scan-Editor

**Scannen, trennen und ablegen. Ideal zusammen mit Paperless-ngx.**

[![Version](https://img.shields.io/github/v/release/tomctl/scan-editor?sort=semver&label=Version)](https://github.com/tomctl/scan-editor/releases)
[![Prüfung](https://github.com/tomctl/scan-editor/actions/workflows/check.yml/badge.svg?branch=main)](https://github.com/tomctl/scan-editor/actions/workflows/check.yml)
[![Downloads](https://img.shields.io/github/downloads/tomctl/scan-editor/Scan-Editor.exe?label=Downloads&displayAssetName=false)](https://github.com/tomctl/scan-editor/releases)
![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)
[![Lizenz: GPL-3.0-or-later](https://img.shields.io/badge/Lizenz-GPL--3.0--or--later-green)](LICENSE)

[English](README.md) · **Deutsch**

Papierstapel scannen, in Dokumente trennen und direkt an [Paperless-ngx](https://github.com/paperless-ngx/paperless-ngx) senden. Ein kleines Windows-Programm, ohne Installation. Als PDF speichern geht auch ganz ohne Paperless.

Das Programm gibt es auf Deutsch und Englisch, es richtet sich nach Windows. Ändern: „Einstellungen“ → „Allgemein“ → „Sprache“. Name, Datum und Tags werden für Briefe in beiden Sprachen vorgeschlagen, bei anderen Sprachen füllst du sie selbst aus.

**[⬇ Herunterladen](https://github.com/tomctl/scan-editor/releases/latest)** · [Problem melden](https://github.com/tomctl/scan-editor/issues/new/choose) · [Was ist neu?](CHANGELOG.md)

> Heb das Papier auf, bis du die Dokumente in Paperless geprüft hast.

![Zwei getrennte Dokumente mit vorgeschlagenem Namen, Datum, Korrespondent, Typ und Tags](assets/de/editor.png)

## Wofür?

Viele Drucker mit Einzug scannen nur eine Seite des Blatts und machen aus dem ganzen Stapel eine einzige Datei. Der Scan-Editor sortiert Vorder- und Rückseiten zusammen, und du trennst den Stapel am Bildschirm in einzelne Dokumente, bevor etwas in Paperless landet.

- **Scannen:** beidseitig, auch wenn der Einzug nur einseitig kann, oder einzelne Seiten vom Glas. Leere Seiten aus dem Einzug kommen nicht ins PDF, schiefe werden begradigt, auf dem Kopf stehende aufgerichtet
- **Bearbeiten:** Seiten trennen, zusammenfügen, verschieben, drehen, weglassen oder nachscannen, auch viele auf einmal. Vorhandene PDFs öffnen oder zwei PDFs zu Vorder- und Rückseiten mischen
- **Viele auf einmal umbenennen:** Name, Titel, Datum, Korrespondent, Typ und Tags vieler Dokumente ändern, mit Platzhaltern und Vorschau
- **Senden:** im Hintergrund, mit Protokoll und Rückfrage, wenn es das Dokument dort schon gibt. Geht nach einem kurzen Ausfall oder einem Neustart weiter
- **Privat:** Name, Datum und Tags werden vorgeschlagen, gelesen wird nur auf deinem PC

## Voraussetzungen

- Windows 10 oder 11, für Vorschläge mit der Texterkennung für die Sprache deiner Briefe
- Netzwerkscanner mit eSCL (auch „AirScan“ oder „AirPrint-Scan“ genannt), das können viele neuere Geräte. Getestet mit einem HP, Geräte anderer Hersteller bisher nur simuliert. Vorhandene PDFs lassen sich auch ohne Scanner bearbeiten
- Für das Senden: Paperless-ngx, getestet mit 3.6, 2.20 und 2.10

## Schnellstart

1. `Scan-Editor.exe` herunterladen und starten. Windows warnt vielleicht vor einem unbekannten Herausgeber, weil das Programm [noch nicht signiert](https://github.com/tomctl/scan-editor/issues/2) ist: „Weitere Informationen“ → „Trotzdem ausführen“.
2. Stapel in den Einzug legen und „Einzug scannen“ anklicken. Gibt es Rückseiten: den ganzen Stapel umdrehen und „Rückseiten scannen“. Oder vorhandene PDFs öffnen.
3. Mit ✂ zwischen den Seiten in Dokumente trennen und die Vorschläge prüfen.
4. „An Paperless senden“ anklicken, oder „Speichern“ für PDFs. Zum Senden einmal [Paperless verbinden](docs/paperless.de.md#paperless-verbinden).

## Anleitungen

| | |
|---|---|
| [Scannen](docs/scanning.de.md) | Einzug, Rückseiten, Glas, PDFs öffnen |
| [Bearbeiten](docs/editing.de.md) | Trennen, viele Dokumente auf einmal, Platzhalter, Vorschläge, Liste, Tasten |
| [Paperless](docs/paperless.de.md) | Verbinden, Rechte, mehrere Paperless, Postausgang, Speichern, Sprache, Zurücksetzen |
| [Updates](docs/updates.de.md) | Aktualisieren, Beta ausprobieren, zurück zur alten Version |
| [Entwicklung](docs/development.md) (Englisch) | Bauen, Testen, Veröffentlichen, wofür welche Datei da ist |

## Mitmachen

Ideen, Fehlermeldungen, Übersetzungen und Code sind willkommen, siehe [Mitmachen](CONTRIBUTING.md) (Englisch, du kannst aber gern Deutsch schreiben).

## Datenschutz

Deine Dokumente bleiben auf deinem PC und gehen nur an das Paperless, das du einträgst. Ausführlich: [Datenschutz](docs/privacy.de.md), auch im Programm unter „Einstellungen“ → „Info“.

## Lizenz

[GPL-3.0-or-later](LICENSE)
