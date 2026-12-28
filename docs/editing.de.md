# Bearbeiten

[← Startseite](../README.de.md) · [Scannen](scanning.de.md) · **Bearbeiten** · [Paperless](paperless.de.md) · [Updates](updates.de.md)

[English](editing.md) · **Deutsch**

- [Trennen und prüfen](#trennen-und-prüfen)
- [Doppelte Seiten](#doppelte-seiten)
- [Seiten auswählen und ändern](#seiten-auswählen-und-ändern)
- [Großer Bestand](#großer-bestand)
- [Mehrere bearbeiten](#mehrere-bearbeiten)
- [Vorschläge anpassen](#vorschläge-anpassen)
- [Liste](#liste)
- [Tasten](#tasten)

## Trennen und prüfen

Mit ✂ zwischen den Seiten in Dokumente trennen und die Vorschläge prüfen. In der Seitenansicht stehen rechts oben alle Importe. Sind es mehrere, zeigt ein Schild auf jeder Seite, aus welchem sie stammt.

Tags tippst du ins Feld, Enter übernimmt den Vorschlag. Neue legst du genauso an.

## Doppelte Seiten

Orange heißt: vielleicht doppelt gescannt. Ein Klick darauf oder Strg+D zeigt beide Seiten nebeneinander, mit „Diese weglassen“ und „Beide behalten“.

Gleicht ein ganzes Dokument einem anderen, Seite für Seite in derselben Reihenfolge, steht nur ein Hinweis auf seiner ersten Seite: „Gleich wie Dokument 1“, mit „Weglassen“ und „Vergleichen“. Beim Vergleichen blättern die Pfeiltasten in beiden zugleich, und „Beide behalten“ gilt für das ganze Dokument.

## Seiten auswählen und ändern

| Mehrere Seiten auswählen | |
|---|---|
| Kästchen im Bild oder Strg+Klick | einzelne Seite |
| Umschalt+Klick | alle bis dorthin |
| Klick auf „Dokument 1“ oder Strg+A | ganzes Dokument, nochmal Strg+A = alle Dokumente |
| Klick auf einen Import in der Leiste | alle Seiten daraus, auch mehrere Importe |
| „Alle markieren“ rechts oben | alle Seiten aller Dokumente, nochmal klicken hebt die Auswahl auf |
| der Pfeil daneben → „Nach Anzahl oder Wörtern …“ oder Strg+F | nach einer Regel, siehe unten |
| Entf | Auswahl weglassen |
| Umschalt+Entf | Auswahl ganz löschen |
| Esc | Auswahl aufheben |

Oben, an der Stelle der übrigen Knöpfe, erscheint dann eine Leiste mit allem, was für die Auswahl geht, zum Beispiel „Drehen“ oder „Eigenes Dokument“. Selteneres wie „In einzelne Dokumente“ steht hinter „⋯“.

„Nach Anzahl oder Wörtern …“ (Strg+F) findet Seiten von selbst: „Nach Anzahl“, zum Beispiel jede 2. Seite, oder „Nach Wörtern im Text“, zum Beispiel `Rechnungsnummer, Versicher*`. Das gilt für alle offenen Dokumente oder nur für die mit markierten Seiten, mit „⋯“ am Dokument → „Seiten markieren …“ nur für dieses. Gezählt wird in jedem für sich. Weggelassene Seiten zählen mit, leere Rückseiten verschieben also nichts. „Markieren“ wählt die Seiten aus, „Davor trennen“ beginnt gleich bei jeder ein neues Dokument: So ist ein Stapel zweiseitiger Briefe in einem Schritt getrennt.

Umsortieren geht durch Ziehen, mit „⋯“ → „Reihenfolge umkehren“ für die Auswahl oder in der großen Ansicht mit „Eine Stelle nach vorn“ und „Eine Stelle nach hinten“. Sobald es weggelassene oder vielleicht doppelte Seiten gibt, erscheint oben ein Filter dafür.

![Große Ansicht einer Seite mit Knöpfen zum Trennen, Weglassen, Drehen, Begradigen und Umsortieren](../assets/de/preview.png)

Ist „Einstellungen“ → „Scannen“ → „Schiefe Seiten begradigen“ aus, geht es auch nachträglich: für alle, für die Auswahl, über „↻“ an der Seite oder in der großen Ansicht.

Mit „＋“ zwischen den Seiten scannst du dort eine Seite nach oder fügst ein PDF ein. „Rückgängig“ und „Wiederherstellen“ gelten für Trennen, Verbinden, Verschieben, Weglassen, Löschen, Drehen, Begradigen und „Mehrere bearbeiten“, nicht für Tippen in den Feldern. Zeig auf den Knopf, dann steht dort, welcher Schritt dran ist. Die offenen Seiten überstehen das Schließen und sogar einen Absturz.

## Großer Bestand

Für einen großen Bestand geht es so am schnellsten:

1. Mehrere PDFs auf einmal öffnen oder Stapel für Stapel scannen.
2. Mit ✂ trennen, oder viele auf einmal mit Strg+F: nach fester Seitenzahl oder vor bestimmten Wörtern.
3. Mit Strg+E Namen nach Muster setzen, dazu Korrespondent, Typ und Tags.
4. Mit Strg+L die Titel in der Liste prüfen (ohne Paperless die Namen), Enter springt zum nächsten. Oder gleich Strg+Enter: senden und zum nächsten.
5. Den Rest senden. Das läuft im Hintergrund, du machst gleich mit dem nächsten Stapel weiter.

## Mehrere bearbeiten

„Mehrere bearbeiten“ ändert alle offenen Dokumente oder nur die mit markierten Seiten. „Rückgängig“ holt alles zurück. Name und Titel dürfen Platzhalter enthalten, zum Beispiel `{Datum} {Korrespondent} {Titel}` oder `Ordner 3 {Nr}`:

| Platzhalter | wird zu |
|---|---|
| `{Name}`, `{Titel}` | Name und Titel, wie sie gerade dastehen |
| `{Datum}`, `{Jahr}`, `{Monat}` | 2024-12-16, 2024, 12 |
| `{Korrespondent}`, `{Typ}` | Absender, Dokumenttyp |
| `{Name ausgelesen}`, `{Datum ausgelesen}` … | dasselbe aus dem Text, egal was gerade dasteht. Lässt sich beliebig oft anwenden, ohne dass etwas doppelt wird |
| `{Art}`, `{Lage}` | Rechnung, Vertrag, Kontoauszug …; Lage der Wohnung, zum Beispiel „1. OG links“ (nur deutsche Briefe) |
| `{Zeitraum}`, `{Zeitraum Jahr}`, `{Zeitraum Monat}` | wofür eine Abrechnung, Rechnung oder ein Kontoauszug ist: 2025-01 bei einem Monat, sonst 2025. Nicht eindeutig = leer |
| `{Nr}` | laufende Nummer, beginnt jedes Mal bei 1 |
| `{Zähler}` | zählt immer weiter, auch nach einem Neustart |
| `{Seiten}`, `{Von}`, `{Bis}` | Anzahl der Seiten, erste und letzte Seite im ursprünglichen PDF oder Stapel |

Knöpfe setzen sie ein, geordnet nach „Aktuell“, „Ausgelesen“ und „Nummern“.

- **Gemerkt:** Das zuletzt benutzte Muster steht beim nächsten Mal wieder da, „Letzte ▾“ zeigt die davor. Wurde ein Dokument schon damit geändert und würde etwas doppelt, steht unten eine Warnung.
- **Standard** setzt das Muster aus den Vorschlägen ein, **Als Standard speichern** macht deines dazu.
- **Zähler:** Die nächste Nummer steht daneben und lässt sich ändern, `0001` heißt vier Stellen. Keine Nummer kommt doppelt vor, solange du den Zähler nicht zurückstellst. „Rückgängig“ gibt sie zurück, solange danach keine vergeben und nichts gespeichert oder gesendet wurde.
- **Neu auslesen** füllt alles noch einmal aus dem Text aus, auch was du von Hand geändert hast.

![Mehrere bearbeiten: Muster für Namen und Titel, gemeinsame Felder und Vorschau](../assets/de/bulk-edit.png)

## Vorschläge anpassen

„Einstellungen“ → „Vorschläge“ legt fest, womit neue Dokumente ausgefüllt werden. Unten steht, was beim offenen Dokument herauskommt.

- **Name und Titel:** Muster mit den Platzhaltern von oben, außer `{Nr}` und `{Titel}`; `{Name}` geht nur im Titel. Ein Titel mit `{Art}`, `{Lage}` oder Zeitraum wird nur vorgeschlagen, wenn Art oder Betreff erkannt wurde. Für den Namen reicht auch der Korrespondent.
- **Zähler:** Mit `{Zähler}` im Muster steht der Platzhalter erst mal im Namen. Die Nummer kommt beim Speichern oder Senden dazu, Trennen und Verschieben verbrauchen also keine. „Nächster Zähler“ legt fest, womit es weitergeht. Es ist derselbe Zähler wie bei „Mehrere bearbeiten“.
- **Für Paperless empfohlen:** Ein Klick setzt den Namen auf `{Datum} {Korrespondent} {Art} {Zeitraum}` und den Titel auf `{Art} {Zeitraum}`. Datum und Korrespondent hat Paperless als eigene Felder. Neue Installationen beginnen so. Wer den Editor schon benutzt, behält seine Namen, bis er sie selbst ändert.
- **Datum:** aus dem Text, der Tag, an dem gescannt oder geöffnet wurde, oder leer.
- **Korrespondent und Typ:** aus dem Text, immer dasselbe oder leer. Bei den Tags lassen sich welche wählen, die immer dazukommen.
- **Regeln:** Steht ein Wort auf der ersten Seite, trägt der Editor Art, Korrespondent, Typ und Tags ein. Zum Beispiel „Garantie, Garantieschein“ → Art „Garantie“. Mit Komma getrennt reicht eins davon, `Versicherung*` findet alles, was so anfängt, und `…` steht für ein paar Wörter dazwischen. Eigene Regeln gelten vor den mitgelieferten, und auch die lassen sich ändern und zurücksetzen. Für englische Briefe gibt es feste Regeln, die hier nicht stehen; wer alle mitgelieferten löscht, schaltet auch sie ab. Korrespondent, Typ und Tags werden nur vorgeschlagen, wenn es sie in Paperless schon gibt. Passt keine Regel, steht statt der Art der Betreff oder die Zeile über „Sehr geehrte …“.

![Einstellungen, Vorschläge: Muster für Name und Titel, unten die Vorschau](../assets/de/settings.png)

Mit dem Haken unten erneuert „Übernehmen“ gleich die offenen Dokumente. Was du von Hand geändert hast, bleibt, und „Rückgängig“ holt die alten Vorschläge zurück. Bei mehreren Paperless hat jedes eigene feste Werte und Regeln.

## Liste

Unten rechts auf „Liste“ umschalten. Dann stehen die Dokumente untereinander, daneben die Vorschau. Mit Paperless beginnt jede Zeile mit dem Titel, ohne mit dem Namen.

![Listenansicht mit Titel, Datum, Korrespondent, Typ, Tags und Seiten, rechts die Vorschau](../assets/de/list.png)

- **Spalten:** „Spalten“ unten rechts oder ein Rechtsklick auf den Kopf der Liste blendet Felder ein und aus, zum Beispiel Name, Status und Quelle. Spaltenköpfe ziehen ändert die Reihenfolge, am Rand ziehen die Breite. Ein Doppelklick auf den Rand macht die Spalte so breit wie ihren Inhalt.
- **Titel und Name:** Der Titel kommt aus dem Muster unter „Vorschläge“. Ergibt das nichts, nimmt der Editor den Namen ohne Datum und Korrespondent. Änderst du ihn, bleibt der Name, wie er ist; leerst du ihn, gilt wieder der automatische. Beim Speichern als PDF heißt die Datei immer wie der Name.
- **Bearbeiten:** In die erste Spalte schreibst du sofort. Die anderen Felder öffnen sich beim Anklicken oder mit F2. Enter geht dann in derselben Spalte zum nächsten Dokument, Tab zum nächsten Feld, Esc holt den alten Wert zurück.
- **Vorschau:** Mit „Vorschau“ unten rechts oder F3 ein- und ausblenden, ohne sie hat die Liste die ganze Breite. Die Trennlinie lässt sich ziehen, ganz nach rechts blendet aus, Doppelklick stellt sie auf halb und halb.
- **Seite groß ansehen:** Umschalt+F3 oder ein Klick auf die Seitenzahl, auch ohne Vorschau.

„Wie am Anfang“ unter „Spalten“ stellt die ursprünglichen Spalten wieder her.

## Tasten

| Taste | |
|---|---|
| F5 | der große blaue Knopf |
| Strg+O | PDF öffnen |
| Strg+H, Strg+R | gerade geöffnetes PDF anhängen, als Rückseiten einsortieren |
| Strg+T | vor der Seite unter der Maus oder den markierten Seiten trennen, in der großen Ansicht auch T (nur Seitenansicht) |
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
