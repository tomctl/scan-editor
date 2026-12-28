# Scannen und PDFs öffnen

[← Startseite](../README.de.md) · **Scannen** · [Bearbeiten](editing.de.md) · [Paperless](paperless.de.md) · [Updates](updates.de.md)

[English](scanning.md) · **Deutsch**

- [Einzug scannen](#einzug-scannen)
- [Rückseiten](#rückseiten)
- [PDFs öffnen](#pdfs-öffnen)

## Einzug scannen

Stapel in den Einzug legen und „Einzug scannen“ anklicken. Einseitige Post ist damit fertig: gleich trennen und senden. Der nächste Stapel wird ein eigenes Dokument.

![Startfenster mit dem großen Knopf zum Scannen](../assets/de/start.png)

Der Editor fragt den Scanner, was er kann, und zeigt nur die passenden Knöpfe:

| Scanner | |
|---|---|
| Einzug, eine Seite | „Einzug scannen“, danach bei Bedarf „Rückseiten scannen“ |
| Einzug, beide Seiten in einem Durchgang | „Einzug scannen“ holt Vorder- und Rückseiten, leere fallen weg. Abschalten: „Einstellungen“ → „Scannen“ → „Beide Seiten scannen“ |
| nur Glas | „Vom Glas scannen“ |

Mit welchem Scanner gescannt wird, steht im Tooltip der Knöpfe und unter „Einstellungen“ → „Scannen“, zusammen mit seiner Adresse. „Automatisch“ nimmt den, der antwortet, den zuletzt benutzten zuerst. Kennt Windows mehrere, wechselst du mit dem kleinen Pfeil neben dem Knopf. Scanner, die Windows nicht kennt, werden im Netz gesucht. Wird keiner gefunden, trag dort seine IP-Adresse ein, falls nötig mit Port und Pfad (`192.168.1.20:8080/eSCL`).

Das beidseitige Scannen in einem Durchgang ist bisher nur mit einem nachgemachten Scanner getestet, nicht mit einem echten Gerät. Sag gern Bescheid, ob es bei dir klappt.

## Rückseiten

Den Stapel als Ganzes umdrehen, nicht umsortieren, und „Rückseiten scannen“ anklicken.

![Nach den Vorderseiten: umdrehen und wieder einlegen](../assets/de/flip.png)

Jede Rückseite landet sofort hinter ihrer Vorderseite, leere werden weggelassen.

![Rückseiten werden beim Scannen einsortiert, die neueste ist blau markiert](../assets/de/backs.png)

Umdrehen vergessen? Der Editor merkt, wenn nochmal die Vorderseiten kommen, hält an und entfernt sie auf Wunsch. Sitzen die Rückseiten bei den falschen Blättern, dreht am Dokument „⋯“ → „Rückseiten umdrehen“ ihre Reihenfolge um. Ist der Stapel schon getrennt, ändert das alle Dokumente daraus.

## PDFs öffnen

Jedes geöffnete PDF wird ein eigenes Dokument, auch wenn du mehrere auf einmal öffnest. Gehört es zum Dokument davor, klickst du dort auf „Mit Dokument 1 verbinden“. Könnten es die Rückseiten dazu sein (gleich viele Seiten), fragt ein Menü: „Hinten anhängen“ oder „Als Rückseiten einsortieren“. Das geht schon, während es noch lädt, und mit einem „Rückgängig“ zurück. In der Liste steht dasselbe im Menü der rechten Maustaste. Strg+H hängt mehrere gerade geöffnete PDFs auf einmal an.

Du kannst ein PDF auch auf ein Dokument oder eine Zeile der Liste ziehen: Das Ziel wird blau markiert, die Seiten kommen dort ans Ende. Daneben fallen gelassen, zum Beispiel oben auf die Knöpfe, wird es ein eigenes Dokument.

**Schon als PDF da?** Sind darin erst alle Vorder-, dann alle Rückseiten: am Dokument „⋯“ → „Rückseiten einsortieren“. Dasselbe geht mit zwei Importen, die gleich viele Seiten haben: rechts oben beide anklicken, dann oben „⋯“ → „Rückseiten einsortieren“, der erste sind die Vorderseiten. „Rückseiten umdrehen“ an derselben Stelle ordnet sie andersherum zu, „Rückgängig“ stellt die alte Reihenfolge wieder her.

Scans kommen ohne Qualitätsverlust ins PDF. Beim Öffnen vorhandener PDFs werden die Seiten zu Bildern (300 dpi), markierbarer Text geht dabei verloren. Paperless liest ihn beim Einlesen neu.
