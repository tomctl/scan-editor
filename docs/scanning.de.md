# Scannen und PDFs öffnen

[← Startseite](../README.de.md) · **Scannen** · [Bearbeiten](editing.de.md) · [Viele Dokumente](many.de.md) · [Paperless](paperless.de.md) · [Updates](updates.de.md)

[English](scanning.md) · **Deutsch**

- [Geht mein Drucker?](#geht-mein-drucker)
- [Einzug scannen](#einzug-scannen)
- [Trennblätter](#trennblätter)
- [Rückseiten](#rückseiten)
- [PDFs öffnen](#pdfs-öffnen)
- [Qualität](#qualität)

## Geht mein Drucker?

Am schnellsten: einfach ausprobieren. Das Programm braucht keine Installation. Unter „Einstellungen“ → „Scannen“ stehen alle Geräte, die es findet.

**Das muss er können:**

- Er hängt im selben Netzwerk wie dein PC, per WLAN oder Kabel.
- Er kann über das Netzwerk scannen, nach dem Verfahren **eSCL**. Im Datenblatt steht dafür oft „AirPrint“ (auch fürs Scannen), „AirScan“ oder „Mopria“.

**Selbst nachsehen:** `http://<IP-Adresse des Druckers>/eSCL/ScannerCapabilities` im Browser öffnen. Kommt eine Seite voller technischer Angaben, spricht er eSCL. Manche Geräte benutzen dafür eine andere Adresse, dann sagt eine Fehlermeldung noch nichts.

| Hersteller | Stand |
|---|---|
| HP | mit einem echten Gerät getestet |
| Brother, Epson, Ricoh, Xerox | Besonderheiten einzelner Geräte sind eingebaut, bisher nur simuliert |
| Canon, Kyocera, Lexmark, OKI, Pantum, Sharp und andere | einzelne Modelle können eSCL, hier noch nicht getestet |

Es kommt auf das Modell an, nicht nur auf den Hersteller. Eine lange [Liste einzelner Modelle](https://github.com/alexpevzner/sane-airscan#compatibility) führt das Linux-Projekt sane-airscan, dort zählt die Spalte „eSCL mode“.

**Er wird nicht gefunden?**

- Ist er an, im selben Netz, und ist ein VPN am PC aus?
- Bei manchen Geräten, zum Beispiel von Canon, muss das Scannen per AirPrint erst auf der Webseite des Druckers eingeschaltet werden.
- Seine IP-Adresse unter „Einstellungen“ → „Scannen“ eintragen.

**Er kann es nicht oder hängt nur am USB-Kabel?** Scanne mit dem Programm des Herstellers in ein PDF und [öffne es hier](#pdfs-öffnen). Sortieren, trennen und senden geht genauso.

[Sag gern Bescheid](https://github.com/tomctl/scan-editor/issues/new?template=feedback.yml), ob deiner klappt. Das hilft allen mit demselben Gerät.

## Einzug scannen

Stapel in den Einzug legen und „Einzug scannen“ anklicken. Einseitige Post ist damit fertig: gleich trennen und senden. Der nächste Stapel wird ein eigenes Dokument.

![Startfenster mit dem großen Knopf zum Scannen](../assets/de/start.png)

Der Editor fragt den Scanner, was er kann, und zeigt nur die passenden Knöpfe:

| Scanner | Knöpfe |
|---|---|
| Einzug, eine Seite | „Einzug scannen“, danach bei Bedarf „Rückseiten scannen“ |
| Einzug, beide Seiten in einem Durchgang | „Einzug scannen“ holt Vorder- und Rückseiten, leere kommen nicht ins PDF. Abschalten: „Einstellungen“ → „Scannen“ → „Beide Seiten scannen“ |
| nur Glas | „Vom Glas scannen“ |

Mit welchem Scanner gescannt wird, steht im Tooltip der Knöpfe, mit Adresse unter „Einstellungen“ → „Scannen“. „Automatisch“ nimmt den, der antwortet, den zuletzt benutzten zuerst. Gibt es mehrere, wechselst du mit dem kleinen Pfeil neben dem Knopf. Scanner, die Windows nicht kennt, werden im Netz gesucht. Wird keiner gefunden, trag dort seine IP-Adresse ein, falls nötig mit Port und Pfad (`192.168.1.20:8080/eSCL`).

Das beidseitige Scannen in einem Durchgang ist bisher nur mit einem nachgemachten Scanner getestet, nicht mit einem echten Gerät. [Sag gern Bescheid](https://github.com/tomctl/scan-editor/issues/new?template=feedback.yml), ob es bei dir klappt.

„Vom Glas scannen“ holt eine Seite pro Klick. Ist schon etwas offen, wählst du: hinten anhängen oder eigenes Dokument. Leere Seiten bleiben hier drin.

Solange der Einzug läuft, steht neben „Anhalten“ „Direkt aufteilen“: Jedes Blatt wird ein eigenes Dokument, was schon da ist und jedes weitere. Vorder- und Rückseite bleiben zusammen. Namen kannst du dabei schon vergeben. „Nicht mehr aufteilen“ beendet es, zum Beispiel für einen Brief mit mehreren Seiten; beim nächsten Scan ist es wieder aus.

## Trennblätter

Für einen Stapel mit vielen Dokumenten: Leg ein Trennblatt dazwischen, dann trennt der Editor dort von selbst.

1. „Einstellungen“ → „Scannen“ → „Trennblatt“ → „Zum Drucken öffnen“. Ein paar Mal einseitig drucken. Die Blätter lassen sich immer wieder verwenden.
2. Je eins zwischen zwei Dokumente legen. Wie herum, ist egal, nur die bedruckte Seite zeigt dorthin, wo auch die Vorderseiten hinzeigen.
3. Wie gewohnt scannen, auch mit Rückseiten oder aus einem PDF.

Getrennt wird, sobald der Text des Blatts gelesen ist, manchmal erst kurz nach dem Scannen. Das Blatt und seine Rückseite bleiben blass sichtbar, kommen aber nicht ins PDF. „Rückgängig“ nimmt alle diese Trennungen auf einmal zurück.

Ein leeres Blatt geht nicht, weil leere Rückseiten genauso aussehen.

**Du hast schon Trennblätter?** Scanne eins oder öffne es als PDF, dann Rechtsklick auf die Seite → „Als Trennblatt verwenden“. Der Editor schlägt vor, woran er es erkennt, und trennt das Dokument gleich an jedem solchen Blatt. „Nur dieses Mal“ belässt es dabei, mit „Immer“ trennt er auch die nächsten Stapel von selbst. Markierst du vorher mehrere Seiten, gilt es genau für diese.

- Erkannt wird es an einem **Strichcode** (Code 128, Code 39), einem **QR-Code** oder am **Text**. Bei Codes zählt der Inhalt, nicht die Art, und er muss genau stimmen. Text zählt nur auf Seiten mit wenig Text und ab 4 Zeichen.
- Nimm etwas, das auf keinem Brief steht: Was als Trennblatt erkannt wird, kommt nicht ins PDF.
- „Einstellungen“ → „Scannen“ → „Kennzeichen“ zeigt alle, eins je Zeile. Du kannst sie dort auch eintippen, zum Beispiel `PATCHT`; was schon offen ist, wird dann auch nach den neuen durchsucht. „Zum Drucken öffnen“ hat dann für jedes eine Seite mit seinem Text.
- Bilder und Logos allein werden nicht erkannt. „Als Trennblatt verwenden“ gilt dann nur für diese eine Seite.

## Rückseiten

Den Stapel als Ganzes umdrehen, nicht umsortieren, und „Rückseiten scannen“ anklicken.

![Nach den Vorderseiten: umdrehen und wieder einlegen](../assets/de/flip.png)

Der Editor steckt beim Scannen jede Rückseite hinter ihre Vorderseite, beginnend beim letzten Blatt. Leere Seiten bleiben blass sichtbar, kommen aber nicht ins PDF. „Behalten“ nimmt sie wieder dazu.

![Rückseiten werden beim Scannen einsortiert, die neueste ist blau markiert](../assets/de/backs.png)

Manche Einzüge liefern eine leere Seite zu viel. Passt die Anzahl ohne sie, bietet der Editor an, sie wegzulassen, und sortiert die übrigen Rückseiten ein.

Umdrehen vergessen? Der Editor merkt es meist am Text, wenn nochmal die Vorderseiten kommen, hält an und entfernt sie auf Wunsch. Sitzen die Rückseiten bei den falschen Blättern, dreht am Dokument „⋯“ → „Rückseiten umdrehen“ ihre Reihenfolge um. Ist der Stapel schon getrennt, geht das nur bis zum nächsten Scan oder PDF und ändert alle Dokumente daraus.

## PDFs öffnen

„PDF öffnen“ anklicken oder PDFs ins Fenster ziehen. Jedes wird ein eigenes Dokument, leere Seiten kommen nicht ins neue PDF.

Vorhandene PDFs werden dabei zu Bildern (300 dpi). Markierbarer Text geht verloren, er wird für gespeicherte PDFs und von Paperless neu gelesen.

**Gehört ein PDF zu einem anderen Dokument?**

- An das Dokument davor: dort „Mit Dokument 1 verbinden“. Hat es gleich viele Seiten, fragt ein Menü: „Hinten anhängen“ oder „Als Rückseiten einsortieren“.
- An ein bestimmtes: das PDF darauf ziehen. Das Ziel wird blau, die Seiten kommen ans Ende.
- Mehrere gerade geöffnete auf einmal: Strg+H.

Das geht schon, während noch geladen wird, und mit einem „Rückgängig“ zurück. In der Liste steht es im Menü der rechten Maustaste. Fehlen beim letzten Stapel noch die Rückseiten, fragt der Editor bei einem einzelnen PDF, ob es die Rückseiten sind.

**Sind Vorder- und Rückseiten schon gescannt, aber nicht sortiert?**

- Alles in einem PDF, erst alle Vorder-, dann alle Rückseiten: „⋯“ am Dokument → „Rückseiten einsortieren“. Es muss noch ungetrennt sein und eine gerade Seitenzahl haben (mindestens 4).
- Zwei PDFs mit gleich vielen Seiten: rechts oben beide Importe anklicken, dann oben „⋯“ → „Rückseiten einsortieren“. Der erste sind die Vorderseiten.
- Falsch herum? „Rückseiten umdrehen“ an derselben Stelle.

## Qualität

Die Bilder des Scanners kommen unverändert ins PDF. Nur begradigte oder gedrehte Seiten werden neu gespeichert.
