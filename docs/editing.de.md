# Bearbeiten

[← Startseite](../README.de.md) · [Scannen](scanning.de.md) · **Bearbeiten** · [Viele Dokumente](many.de.md) · [Paperless](paperless.de.md) · [Updates](updates.de.md)

[English](editing.md) · **Deutsch**

- [Trennen und prüfen](#trennen-und-prüfen)
- [Viele auf einmal trennen](#viele-auf-einmal-trennen)
- [Seiten markieren](#seiten-markieren)
- [Seiten ändern](#seiten-ändern)
- [Doppelte Seiten](#doppelte-seiten)
- [Tasten](#tasten)

## Trennen und prüfen

1. ✂ zwischen zwei Seiten anklicken: Ab dort beginnt ein neues Dokument. Doch zusammen? „Mit Dokument 1 verbinden“.
2. Die Vorschläge für Name, Datum, Korrespondent, Typ und Tags prüfen.
3. [Senden oder speichern](paperless.de.md#senden-oder-speichern).

Tags tippst du ins Feld, Enter übernimmt den Vorschlag. Neue legst du genauso an.

## Viele auf einmal trennen

Bei großen Stapeln findet das Programm die Seiten selbst: rechts oben der Pfeil neben „Alle markieren“ → „Nach Anzahl oder Wörtern …“ oder Strg+F.

![Seiten markieren: nach Anzahl oder nach Wörtern im Text](../assets/de/select.png)

- **Nach Anzahl:** zum Beispiel jede 2. Seite, wenn jeder Brief zwei Seiten hat.
- **Nach Wörtern im Text:** zum Beispiel `Rechnungsnummer, Versicherung`. Eins davon reicht. Daneben wählst du, wie gesucht wird: „Wortanfang“ (`Gehalts` findet „Gehaltsabrechnung“), „Ganzes Wort“, „Irgendwo“ (`abrechnung` findet „Gehaltsabrechnung“) oder „Regex“ für alles andere, zum Beispiel `Rechnung\s+Nr\.?\s*\d+`. Groß oder klein ist egal. Im Regex zählt es, wenn `(?-i)` davor steht.

„Davor trennen“ beginnt bei jeder gefundenen Seite ein neues Dokument, „Markieren“ wählt sie nur aus.

Gesucht wird in allen offenen Dokumenten, oder nur in denen mit markierten Seiten. Für ein einzelnes Dokument: „⋯“ am Dokument → „Seiten markieren …“. Jedes Dokument wird für sich gezählt. Weggelassene Seiten zählen mit, leere Rückseiten verschieben also nichts.

## Seiten markieren

| Was | Wie |
|---|---|
| einzelne Seite | Kästchen im Bild oder Strg+Klick |
| alle bis dorthin | Umschalt+Klick |
| ganzes Dokument | Klick auf „Dokument 1“ oder Strg+A |
| alles aus einem Scan oder PDF | Klick auf den Import rechts oben, auch mehrere |
| alle Dokumente | „Alle markieren“ rechts oben oder zweimal Strg+A |
| Auswahl aufheben | Esc |

Oben steht dann, was für die Auswahl geht, zum Beispiel „Drehen“, „Zu einem Dokument“ oder „Weglassen“. Selteneres ist hinter „⋯“. Drehen, Begradigen und Weglassen geht auch schon während des Scans.

## Seiten ändern

- **Von Hand einsortieren:** Seite mit der Maus an die richtige Stelle ziehen, auch in ein anderes Dokument. Sind mehrere markiert, kommen alle mit.
- **Reihenfolge umkehren:** Seiten markieren, dann oben „⋯“ → „Reihenfolge umkehren“.
- **Eigenes Dokument:** Seiten markieren, auch aus mehreren Dokumenten, dann oben „Zu einem Dokument“. „In einzelne Dokumente“ daneben macht aus jeder Seite eins.
- **Text kopieren:** in der großen Ansicht oder der Vorschau neben der Liste mit der Maus über den Text ziehen, dann Strg+C oder Rechtsklick.
- **Groß ansehen:** Seite anklicken. Dort kannst du auch blättern, trennen, weglassen, drehen, begradigen und die Seite um eine Stelle verschieben.
- **Drehen und begradigen:** „↻“ an der Seite. Schiefe Seiten begradigt der Editor beim Scannen von selbst, wenn es unter „Einstellungen“ → „Scannen“ an ist.
- **Weglassen:** „✕“ an der Seite oder Entf. Die Seite bleibt blass sichtbar und kommt nicht ins PDF, „Behalten“ holt sie zurück. Umschalt+Entf löscht sie ganz.
- **Schlechte Seite ersetzen:** „↻“ an der Seite → „Seite ersetzen“, vom Einzug oder vom Glas.
- **Etwas einfügen:** „＋“ zwischen den Seiten scannt dort eine Seite oder fügt ein PDF ein.

![Große Ansicht einer Seite mit Knöpfen zum Trennen, Weglassen, Drehen, Begradigen und Umsortieren](../assets/de/preview.png)

**Rückgängig** (Strg+Z) nimmt den letzten Schritt zurück. Zeig auf den Knopf, dann steht dort, welcher das ist. Getippter Text in den Feldern gehört nicht dazu. Offene Seiten überstehen das Schließen und sogar einen Absturz.

## Doppelte Seiten

Orange heißt: vielleicht doppelt gescannt. Ein Klick darauf oder Strg+D zeigt beide nebeneinander, mit „Diese weglassen“ und „Beide behalten“.

Ist ein ganzes Dokument doppelt, steht nur ein Hinweis auf seiner ersten Seite. „Beide behalten“ gilt dann für das ganze Dokument.

Sobald es weggelassene oder vielleicht doppelte Seiten gibt, erscheint oben ein Filter dafür.

## Tasten

| Taste | Wirkung |
|---|---|
| F5 | der große blaue Knopf |
| Strg+O | PDF öffnen |
| Strg+H, Strg+R | gerade geöffnetes PDF anhängen, als Rückseiten einsortieren |
| Strg+T | vor der Seite unter der Maus oder den markierten Seiten trennen, in der großen Ansicht auch T; in der Liste vor der Seite in der Vorschau |
| Strg+F | Seiten nach Anzahl oder Wörtern markieren |
| Strg+D | doppelte Seiten und Dokumente vergleichen |
| Strg+Klick, Umschalt+Klick | einzelne Seite, alle bis dorthin |
| Strg+A | ganzes Dokument, nochmal = alle Dokumente |
| Esc | Auswahl aufheben |
| Entf, Umschalt+Entf | Auswahl weglassen (nochmal = zurück), ganz löschen |
| Strg+Z, Strg+Y | rückgängig, wiederherstellen |
| Strg+E | mehrere bearbeiten |
| F6, F7 | Einzug scannen, vom Glas scannen |
| Strg+J | Dokument unter der Maus hinten an das davor anhängen (nur Seitenansicht) |
| Strg+Umschalt+J | als Rückseiten des Dokuments davor einsortieren, bei gleicher Seitenzahl (nur Seitenansicht) |
| Strg+←, Strg+→ | Seite unter der Maus oder markierte Seiten drehen (nur Seitenansicht) |
| Strg+Mausrad | Größe der Bilder |
| Strg+L | Seiten oder Liste |
| Strg+Enter | aktuelles Dokument senden, weiter zum nächsten |
| Strg+S | alles als PDF speichern |
| Strg+1 bis Strg+9 | Paperless wählen, wenn es mehrere gibt |
| Tab oder Enter, Bild auf/ab | in der Liste: nächstes Dokument, Seite blättern |
| F2 | in der Liste: nächstes Feld bearbeiten |
| F3, Umschalt+F3 | in der Liste: Vorschau an/aus, Seite groß ansehen |
| ←, → | in der großen Ansicht blättern |
| F1 | Hilfe im Programm |
