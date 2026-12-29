# Viele Dokumente

[← Startseite](../README.de.md) · [Scannen](scanning.de.md) · [Bearbeiten](editing.de.md) · **Viele Dokumente** · [Paperless](paperless.de.md) · [Updates](updates.de.md)

[English](many.md) · **Deutsch**

Für einen großen Bestand und für alle, die Namen und Vorschläge selbst festlegen wollen. Für normale Post brauchst du diese Seite nicht.

- [Großer Bestand](#großer-bestand)
- [Liste](#liste)
- [Mehrere bearbeiten](#mehrere-bearbeiten)
- [Platzhalter](#platzhalter)
- [Vorschläge anpassen](#vorschläge-anpassen)

## Großer Bestand

Für einen großen Bestand geht es so am schnellsten:

1. Mehrere PDFs auf einmal öffnen oder Stapel für Stapel scannen.
2. Mit ✂ trennen, oder [viele auf einmal](editing.de.md#viele-auf-einmal-trennen) mit Strg+F: nach fester Seitenzahl oder vor bestimmten Wörtern. Mit [Trennblättern](scanning.de.md#trennblätter) im Stapel geht das von selbst.
3. Mit Strg+E Namen nach Muster setzen, dazu Korrespondent, Typ und Tags.
4. Mit Strg+L die Titel in der Liste prüfen (ohne Paperless die Namen), Enter springt zum nächsten. Oder gleich Strg+Enter: senden und zum nächsten.
5. Den Rest senden. Das läuft im Hintergrund, du machst gleich mit dem nächsten Stapel weiter.

## Liste

Unten rechts auf „Liste“ umschalten. Dann stehen die Dokumente untereinander, daneben die Vorschau. Mit Paperless beginnt jede Zeile mit dem Titel, ohne mit dem Namen.

![Listenansicht mit Titel, Datum, Korrespondent, Typ, Tags und Seiten, rechts die Vorschau](../assets/de/list.png)

- **Spalten:** „Spalten“ unten rechts oder ein Rechtsklick auf den Kopf der Liste blendet Felder ein und aus, zum Beispiel Name, Status und Quelle. Spaltenköpfe ziehen ändert die Reihenfolge, am Rand ziehen die Breite. Ein Doppelklick auf den Rand macht die Spalte so breit wie ihren Inhalt.
- **Titel und Name:** Der Titel kommt aus dem Muster unter „Vorschläge“. Ergibt das nichts, nimmt der Editor den Namen ohne Datum und Korrespondent. Änderst du ihn, bleibt der Name, wie er ist; leerst du ihn, gilt wieder der automatische. Beim Speichern als PDF heißt die Datei immer wie der Name.
- **Mehrere auswählen:** die Kästchen links, mit Umschalt + Klick alles dazwischen, mit dem Kästchen im Kopf oder Strg+A alle, mit Strg+Leertaste die aktuelle Zeile. Ist beim Scannen alles ausgewählt, kommen neue Dokumente gleich mit ausgewählt dazu. Oben stehen dann „Mehrere bearbeiten“, „Senden“, „Speichern“ und „Löschen“ nur für diese Dokumente.
- **Bearbeiten:** In der aktuellen Zeile sind alle Felder als Kästchen zu sehen. In die erste Spalte schreibst du sofort, in die anderen nach einem Klick oder mit F2. Enter geht dann in derselben Spalte zum nächsten Dokument, Tab zum nächsten Feld, Esc holt den alten Wert zurück.
- **Seite ändern:** Über der Vorschau trennst, drehst und begradigst du die Seite oder lässt sie weg. Nach dem Trennen (auch Strg+T) geht es im Titel des neuen Dokuments weiter.
- **Vorschau:** Mit „Vorschau“ unten rechts oder F3 ein- und ausblenden, ohne sie hat die Liste die ganze Breite. Die Trennlinie lässt sich ziehen, ganz nach rechts blendet aus, Doppelklick stellt sie auf halb und halb.
- **Seite groß ansehen:** Umschalt+F3 oder ein Klick auf die Seitenzahl, auch ohne Vorschau.

„Wie am Anfang“ unter „Spalten“ stellt die ursprünglichen Spalten wieder her.

## Mehrere bearbeiten

„Mehrere bearbeiten“ (Strg+E) ändert alle offenen Dokumente, oder nur die ausgewählten. Beim Scannen werden Dokumente, die später dazukommen, genauso geändert, außer mit `{Zähler}` oder wenn du nur einzelne ausgewählt hast. „Rückgängig“ holt alles zurück.

![Mehrere bearbeiten: Muster für Namen und Titel, gemeinsame Felder und Vorschau](../assets/de/bulk-edit.png)

Name und Titel dürfen [Platzhalter](#platzhalter) enthalten, zum Beispiel `{Datum} {Korrespondent} {Titel}` oder `Ordner 3 {Nr}`. Knöpfe setzen sie ein und zeigen den Wert im ersten Dokument, oder in dem, das du in der Vorschau anklickst.

- **Gemerkt:** Das zuletzt benutzte Muster steht beim nächsten Mal wieder da, „Letzte ▾“ zeigt die davor. Wurde ein Dokument schon damit geändert und würde etwas doppelt, steht unten eine Warnung.
- **Standard** setzt das Muster aus den Vorschlägen ein, **Als Standard speichern** macht deines dazu.
- **Zähler:** Die nächste Nummer steht daneben und lässt sich ändern, `0001` heißt vier Stellen. Keine Nummer kommt doppelt vor, solange du den Zähler nicht zurückstellst. „Rückgängig“ gibt sie zurück, solange danach keine vergeben und nichts gespeichert oder gesendet wurde.
- **Neu auslesen** füllt alles noch einmal aus dem Text aus, auch was du von Hand geändert hast.

## Platzhalter

| Platzhalter | wird zu |
|---|---|
| `{Name}`, `{Titel}` | Name und Titel, wie sie gerade dastehen |
| `{Datum}`, `{Jahr}`, `{Monat}`, `{Tag}` | 2024-12-16, 2024, 12, 16 |
| `{Korrespondent}`, `{Typ}` | Absender, Dokumenttyp |
| `{Name ausgelesen}`, `{Datum ausgelesen}` … | dasselbe aus dem Text, egal was gerade dasteht. Lässt sich beliebig oft anwenden, ohne dass etwas doppelt wird |
| `{Art}`, `{Lage}` | Rechnung, Vertrag, Kontoauszug …; Lage der Wohnung, zum Beispiel „1. OG links“ (nur deutsche Briefe) |
| `{Zeitraum}`, `{Zeitraum Jahr}`, `{Zeitraum Monat}` | wofür eine Abrechnung, Rechnung oder ein Kontoauszug ist: 2025-01 bei einem Monat, sonst 2025. Nicht eindeutig = leer |
| `{Nr}` | laufende Nummer, beginnt jedes Mal bei 1 |
| `{Zähler}` | zählt immer weiter, auch nach einem Neustart |
| `{Seiten}`, `{Von}`, `{Bis}` | Anzahl der Seiten, erste und letzte Seite im ursprünglichen PDF oder Stapel |

## Vorschläge anpassen

„Einstellungen“ → „Vorschläge“ legt fest, womit neue Dokumente ausgefüllt werden. Unten steht, was beim offenen Dokument herauskommt.

- **Name und Titel:** Muster mit den [Platzhaltern](#platzhalter), außer `{Nr}` und `{Titel}`; `{Name}` geht nur im Titel. Ein Titel mit `{Art}`, `{Lage}` oder Zeitraum wird nur vorgeschlagen, wenn Art oder Betreff erkannt wurde. Für den Namen reicht auch der Korrespondent.
- **Zähler:** Mit `{Zähler}` im Muster steht der Platzhalter erst mal im Namen. Die Nummer kommt beim Speichern oder Senden dazu, Trennen und Verschieben verbrauchen also keine. „Nächster Zähler“ legt fest, womit es weitergeht. Es ist derselbe Zähler wie bei „Mehrere bearbeiten“.
- **Für Paperless empfohlen:** Ein Klick setzt den Namen auf `{Datum} {Korrespondent} {Art} {Zeitraum}` und den Titel auf `{Art} {Zeitraum}`. Datum und Korrespondent hat Paperless als eigene Felder. So ist es am Anfang eingestellt.
- **Datum:** aus dem Text, der Tag, an dem gescannt oder geöffnet wurde, oder leer.
- **Korrespondent und Typ:** aus dem Text, immer dasselbe oder leer. Bei den Tags lassen sich welche wählen, die immer dazukommen.
- **Wenn kein Zeitraum gefunden, eigener Titel:** „⋯“ an der Regel. Als Ersatz gilt der Monat aus dem Datum, der Monat davor oder das Jahr. Bei Gehaltsabrechnungen ist es der Monat aus dem Datum. „Mehrere bearbeiten“ zeigt, bei welchen Dokumenten das so ist.
- **Regeln:** Steht ein Wort auf der ersten Seite, trägt der Editor Art, Korrespondent, Typ und Tags ein. Zum Beispiel „Garantie, Garantieschein“ → Art „Garantie“. Mit Komma getrennt reicht eins davon, `Versicherung*` findet alles, was so anfängt, und `…` steht für ein paar Wörter dazwischen. Eigene Regeln gelten vor den mitgelieferten, und auch die lassen sich ändern und zurücksetzen. Für englische Briefe gibt es feste Regeln, die hier nicht stehen; wer alle mitgelieferten löscht, schaltet auch sie ab. Korrespondent, Typ und Tags werden nur vorgeschlagen, wenn es sie in Paperless schon gibt. Passt keine Regel, steht statt der Art der Betreff oder die Zeile über „Sehr geehrte …“.
- **Gemerkte Korrespondenten:** Steht kein Korrespondent im Text, nimmt der Editor den, mit dem du diese Art Brief schon gesendet hast, zum Beispiel „Gehaltsabrechnung“ → dein Arbeitgeber. Nur wenn es immer derselbe war, und nicht bei Rechnungen und anderen Briefen, die von jedem kommen können. Die Liste kannst du dort ansehen und Einträge löschen.

![Einstellungen, Vorschläge: Muster für Name und Titel, unten die Vorschau](../assets/de/settings.png)

Mit dem Haken unten erneuert „Übernehmen“ gleich die offenen Dokumente. Was du von Hand geändert hast, bleibt, und „Rückgängig“ holt die alten Vorschläge zurück. Bei mehreren Paperless hat jedes eigene feste Werte und Regeln.
