# <picture><img src="assets/icon.png" width="40" align="top" alt=""></picture> Scan-Editor

**Papierstapel scannen, in Dokumente trennen und ablegen. Ideal zusammen mit Paperless-ngx.**

[![Version](https://img.shields.io/github/v/release/tomctl/scan-editor?sort=semver&label=Version)](https://github.com/tomctl/scan-editor/releases)
[![Prüfung](https://github.com/tomctl/scan-editor/actions/workflows/check.yml/badge.svg?branch=main)](https://github.com/tomctl/scan-editor/actions/workflows/check.yml)
[![Downloads](https://img.shields.io/github/downloads/tomctl/scan-editor/Scan-Editor.exe?label=Downloads&displayAssetName=false)](https://github.com/tomctl/scan-editor/releases)
![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)
[![Lizenz: GPL-3.0-or-later](https://img.shields.io/badge/Lizenz-GPL--3.0--or--later-green)](LICENSE)

[English](README.md) · **Deutsch**

Viele Drucker mit Einzug scannen nur eine Seite des Blatts und machen aus dem ganzen Stapel eine einzige Datei. Der Scan-Editor sortiert die Rückseiten von selbst ein. Du trennst den Stapel am Bildschirm in Dokumente, prüfst die Vorschläge für Name, Datum und Tags und schickst alles an [Paperless-ngx](https://github.com/paperless-ngx/paperless-ngx). Oder du speicherst PDFs, ganz ohne Paperless.

Ein kleines Programm für Windows, ohne Installation, auf Deutsch und Englisch.

**[⬇ Herunterladen](https://github.com/tomctl/scan-editor/releases/latest)** · [Anleitungen](#anleitungen) · [Problem melden](https://github.com/tomctl/scan-editor/issues/new/choose) · [Was ist neu?](CHANGELOG.md)

<picture><img src="assets/de/editor.png" alt="Zwei getrennte Dokumente mit vorgeschlagenem Namen, Datum, Korrespondent, Typ und Tags"></picture>

## Bilder

Antippen klappt das Bild auf.

<details>
<summary>Scannen: der Start</summary>

<picture><img src="assets/de/start.png" alt="Startfenster mit dem großen Knopf zum Scannen"></picture>

</details>

<details>
<summary>Rückseiten: Stapel umdrehen und wieder einlegen</summary>

<picture><img src="assets/de/flip.png" alt="Nach den Vorderseiten: umdrehen und wieder einlegen"></picture>

</details>

<details>
<summary>Rückseiten werden von selbst einsortiert</summary>

<picture><img src="assets/de/backs.png" alt="Rückseiten werden beim Scannen einsortiert, die neueste ist blau markiert"></picture>

</details>

<details>
<summary>Eine Seite groß ansehen</summary>

<picture><img src="assets/de/preview.png" alt="Große Ansicht einer Seite mit Knöpfen zum Trennen, Weglassen, Drehen, Begradigen und Umsortieren"></picture>

</details>

<details>
<summary>Viele Seiten auf einmal markieren</summary>

<picture><img src="assets/de/select.png" alt="Seiten markieren: nach Anzahl oder nach Wörtern im Text"></picture>

</details>

<details>
<summary>Listenansicht für viele Dokumente</summary>

<picture><img src="assets/de/list.png" alt="Listenansicht mit Titel, Datum, Korrespondent, Typ, Tags und Seiten, rechts die Vorschau"></picture>

</details>

<details>
<summary>Mehrere Dokumente auf einmal bearbeiten</summary>

<picture><img src="assets/de/bulk-edit.png" alt="Mehrere bearbeiten: Muster für Namen und Titel, gemeinsame Felder und Vorschau"></picture>

</details>

<details>
<summary>Eigene Muster für Namen und Titel</summary>

<picture><img src="assets/de/settings.png" alt="Einstellungen, Vorschläge: Muster für Name und Titel, unten die Vorschau"></picture>

</details>

## Was es kann

**Scannen**
- Vorder- und Rückseiten, auch wenn der Einzug nur eine Seite kann, oder einzelne Seiten vom Glas
- Leere Seiten werden weggelassen, schiefe begradigt, auf dem Kopf stehende aufgerichtet
- Hinweis, wenn eine Seite doppelt ist oder du das Umdrehen vergessen hast
- Vorhandene PDFs öffnen, anhängen oder zwei davon zu Vorder- und Rückseiten mischen

**Sortieren und trennen**
- Seiten mit der Maus an die richtige Stelle ziehen, auch in ein anderes Dokument und mehrere auf einmal
- Mit ✂ zwischen zwei Seiten trennen, oder viele auf einmal: zum Beispiel vor jeder 2. Seite oder vor bestimmten Wörtern
- Drehen, weglassen, verbinden, eine schlechte Seite nachscannen oder an jeder Stelle etwas einfügen
- Fast alles lässt sich rückgängig machen, und offene Seiten überstehen sogar einen Absturz

**Ausfüllen**
- Name, Datum, Korrespondent, Typ und Tags werden vorgeschlagen, auch nach eigenen Mustern und Regeln
- Viele Dokumente auf einmal umbenennen, mit Platzhaltern, fortlaufenden Nummern und Vorschau
- Listenansicht für große Bestände, Tasten für alle häufigen Schritte

**Ablegen**
- An Paperless senden, im Hintergrund, während du weiterarbeitest. Gibt es ein Dokument dort schon, fragt das Programm nach
- Nach einem Ausfall oder Neustart geht es von selbst weiter, ein Protokoll zeigt, was wann gesendet wurde
- Mehrere Paperless, zwischen denen du umschaltest
- Oder als PDF speichern, ganz ohne Paperless. Titel und Datum können dabei mit in die PDF-Datei

**Privat:** Der Text wird nur auf deinem PC gelesen.

## Schnellstart

1. `Scan-Editor.exe` [herunterladen](https://github.com/tomctl/scan-editor/releases/latest) und starten. Windows warnt vielleicht, weil das Programm [noch nicht signiert](https://github.com/tomctl/scan-editor/issues/2) ist: „Weitere Informationen“ → „Trotzdem ausführen“.
2. Stapel in den Einzug legen und „Einzug scannen“ anklicken. Gibt es Rückseiten: den ganzen Stapel umdrehen und „Rückseiten scannen“.
3. Mit ✂ zwischen den Seiten trennen und die Vorschläge prüfen.
4. „An Paperless senden“ anklicken (vorher einmal [verbinden](docs/paperless.de.md#paperless-verbinden)) oder „Speichern“ für PDFs.

Kein Scanner zur Hand? Mit „PDF öffnen“ kannst du alles ausprobieren.

## Voraussetzungen

- Windows 10 oder 11
- Zum Scannen: ein Drucker oder Scanner **im Netzwerk** (WLAN oder Kabel), der das Scannen per AirPrint kann, auch „eSCL“ oder „AirScan“ genannt. Viele Multifunktionsgeräte können das: [Geht mein Drucker?](docs/scanning.de.md#geht-mein-drucker)
- Nur per USB angeschlossene Geräte gehen nicht direkt. Damit gescannte PDFs kannst du aber öffnen und bearbeiten
- Zum Senden: Paperless-ngx, getestet mit 3.6, 2.20 und 2.10

## Gut zu wissen

- **Heb das Papier auf**, bis du die Dokumente in Paperless geprüft hast.
- **Scanner:** Mit einem echten Gerät getestet ist bisher nur ein HP, andere Hersteller und das Scannen beider Seiten in einem Durchgang bisher nur simuliert. [Sag gern Bescheid](https://github.com/tomctl/scan-editor/issues/new?template=feedback.yml), wie es bei dir läuft.
- **Vorhandene PDFs** werden beim Öffnen zu Bildern (300 dpi). Markierbarer Text geht dabei verloren, Paperless liest ihn beim Einlesen neu.
- **Vorschläge** gibt es für deutsche und englische Briefe. Dafür braucht Windows die Texterkennung für die jeweilige Sprache.
- **Mit KI entwickelt:** Programm und Anleitungen sind mit viel Hilfe von KI entstanden. Automatische Tests prüfen jede Änderung.

## Anleitungen

| Anleitung | Inhalt |
|---|---|
| [Scannen](docs/scanning.de.md) | Geht mein Drucker? Einzug, Rückseiten, Glas, PDFs öffnen |
| [Bearbeiten](docs/editing.de.md) | Trennen, Seiten markieren und ändern, Tasten |
| [Viele Dokumente](docs/many.de.md) | Großer Bestand, Liste, Namen nach Muster, eigene Vorschläge |
| [Paperless](docs/paperless.de.md) | Verbinden, senden, speichern, Postausgang, Sprache, Zurücksetzen |
| [Updates](docs/updates.de.md) | Aktualisieren, Beta ausprobieren |
| [Entwicklung](docs/development.md) (Englisch) | Bauen, Testen, Veröffentlichen |

## Mitmachen

Ideen, Fehlermeldungen, Übersetzungen und Code sind willkommen, siehe [Mitmachen](CONTRIBUTING.md) (Englisch, du kannst aber gern Deutsch schreiben).

## Datenschutz

Deine Dokumente bleiben auf deinem PC und gehen nur an das Paperless, das du einträgst. Ausführlich: [Datenschutz](docs/privacy.de.md).

## Lizenz

[GPL-3.0-or-later](LICENSE)
