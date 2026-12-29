# Paperless, Speichern und Einstellungen

[← Startseite](../README.de.md) · [Scannen](scanning.de.md) · [Bearbeiten](editing.de.md) · [Viele Dokumente](many.de.md) · **Paperless** · [Updates](updates.de.md)

[English](paperless.md) · **Deutsch**

- [Paperless verbinden](#paperless-verbinden)
- [Mehrere Paperless](#mehrere-paperless)
- [Senden oder speichern](#senden-oder-speichern)
- [Postausgang](#postausgang)
- [Sprache](#sprache)
- [Zurücksetzen](#zurücksetzen)
- [Fehlerbericht](#fehlerbericht)

## Paperless verbinden

1. In Paperless oben rechts auf den Benutzer → „Mein Profil“ und dort den API-Token kopieren ([Anleitung](https://docs.paperless-ngx.com/api/#authorization)).
2. Im Scan-Editor „Einstellungen“ → „Paperless“ → „Paperless verbinden“: Adresse und Token eintragen und „Verbinden“ anklicken. Ohne Namen nimmt der Editor den Titel deines Paperless, sonst die Adresse. Ist Paperless gerade aus, geht auch „Speichern“ ohne Prüfung.

Der Benutzer muss Dokumente hinzufügen und ansehen dürfen, außerdem Tags, Dokumenttypen und Korrespondenten ansehen. Darf er diese auch hinzufügen, legt der Editor neue beim Senden nach Rückfrage an.

Die Einstellungen liegen in `%LOCALAPPDATA%\Scan-Editor`. Der Token ist dort verschlüsselt und nur mit deinem Windows-Konto lesbar. Er gilt nur für die Adresse, für die du ihn eingetragen hast: Änderst du die Adresse, trägst du auch den Token neu ein.

Oben rechts im Fenster steht danach, mit welchem Paperless du verbunden bist und ob es erreichbar ist. Ein Klick auf den Namen öffnet Paperless im Browser, bei mehreren die Auswahl. Bei Rot steht der Grund im Tooltip, ein Klick auf den Zustand öffnet die Einstellungen.

Paperless im Heimnetz geht auch ohne Verschlüsselung und mit Port, zum Beispiel `http://192.168.1.10:8000`. Bei einem selbst ausgestellten Zertifikat zeigt der Editor beim ersten Verbinden den Fingerabdruck und fragt, ob du genau diesem Zertifikat vertraust.

## Mehrere Paperless

„Einstellungen“ → „Paperless“ → „Paperless verbinden“, zum Beispiel für ein Paperless zum Testen. Die Liste dort zeigt alle mit ihrem Zustand, ein Klick auf eine Zeile benutzt sie. Umschalten geht auch oben rechts oder mit Strg+1 bis Strg+9. Was du schon eingetragen hast, bleibt beim Umschalten stehen.

Was im Postausgang wartet, geht immer an das Paperless, an das du es gesendet hast, auch wenn du inzwischen umgeschaltet hast. Ist eins nicht erreichbar, läuft das Senden an die anderen weiter.

## Senden oder speichern

**Alles auf einmal:** „An Paperless senden“ oder „Speichern“ oben. Danach ist das Fenster leer und bereit für den nächsten Stapel. „Rückgängig“ holt die Dokumente zurück, schon Gesendetes bleibt gesendet.

**Einzeln, während du am Rest weiterarbeitest:**

- „Senden“ rechts am Dokument, in der Liste das Symbol am Ende der Zeile.
- Strg+Enter sendet das aktuelle und springt zum nächsten.
- Mehrere: Seiten darin markieren, dann oben „⋯“ → „Dokumente senden“.
- Einmal anders ablegen: „⋯“ am Dokument → „Als PDF speichern“.

Ist „Speichern“ der große Knopf oder kein Paperless eingerichtet, wird hier gespeichert statt gesendet.

**Ordner für PDFs:** Der kleine Pfeil neben „Speichern“ zeigt die letzten Ordner und „Anderer Ordner …“. Der gewählte bleibt. Fehlt er, zum Beispiel ein USB-Stick, fragt der Editor nach einem anderen, und nichts geht verloren.

**Durchsuchbarer Text:** In gespeicherten PDFs kannst du den Text suchen, markieren und kopieren. Er liegt unsichtbar über den Seiten, so wie ihn die Texterkennung von Windows gelesen hat, Lesefehler sind also möglich. PDFs für Paperless und die Kopie beim Senden bleiben ohne, denn Paperless liest den Text selbst und erkennt Doppelte an gleichen Dateien.

**Titel, Datum und mehr in der PDF-Datei selbst:** „Einstellungen“ → „Speichern“ → „PDF-Eigenschaften“. Andere Programme zeigen sie dann, zum Beispiel unter „Eigenschaften“.

- Am Anfang ist das aus, dann steht im PDF nur, dass es mit Scan-Editor gemacht wurde. Die Vorschau zeigt immer, was in der Datei steht.
- Nach dem Einschalten sind die Felder noch leer. Trag ein, was du möchtest, eigenen Text oder Platzhalter, zum Beispiel `{Titel}` als Titel und `{Korrespondent}` als Verfasser. Ein leeres Feld wird weggelassen.
- Das Erstelldatum bleibt leer, ist das Datum des Dokuments oder der Tag des Scans.
- Bei „Programm“ steht Scan-Editor. Das lässt sich ändern oder leeren.
- **Wer die Datei bekommt, kann die Eigenschaften lesen.**
- Das gilt für gespeicherte PDFs und für die Kopie beim Senden. Das PDF für Paperless bleibt ohne, denn Paperless hat eigene Felder und erkennt Doppelte an gleichen Dateien.

## Postausgang

Gesendet wird im Hintergrund. Was noch unterwegs ist oder deine Hilfe braucht, steht unten rechts im Postausgang.

Schließt du den Editor oder ist Paperless nicht erreichbar, geht es später von selbst weiter. Nach mehreren Fehlern hintereinander oder bei ungültigem Token wartet er auf dich.

„Protokoll öffnen“ (dort oder unter „Einstellungen“ → „Paperless“) zeigt jeden Schritt als Tabelle.

## Sprache

„Einstellungen“ → „Allgemein“ → „Sprache“: automatisch (wie Windows), Deutsch oder English. Platzhalter wie `{Datum}` heißen auf Englisch `{Date}`, verstanden wird immer beides. Briefe erkennt der Editor auf Deutsch und Englisch, egal was hier gewählt ist.

## Zurücksetzen

„Einstellungen“ → „Allgemein“ → „Zurücksetzen …“. Du wählst aus, was auf den Anfang soll, zum Beispiel nur die Ansicht oder die Verbindungen, und siehst vorher, was weg ist. „Alles löschen“ macht das Programm wie beim ersten Start. Gespeicherte PDFs und alles in Paperless bleiben. Danach startet es neu; ein zweites Fenster musst du vorher schließen.

## Fehlerbericht

Nach einem unerwarteten Fehler steht unten „Fehlerbericht“. Du siehst den ganzen Bericht und meldest ihn selbst auf GitHub oder verwirfst ihn. Darin stehen nur Versionen, Fehlerart und Stellen im Programm. Abschalten: „Einstellungen“ → „Allgemein“.
