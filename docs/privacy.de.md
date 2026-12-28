# Datenschutz

[English](privacy.md) · **Deutsch**

Dieser Text steht auch im Programm: „Einstellungen“ → „Info“ → „Datenschutz“.

## Kurz gesagt

Deine Dokumente bleiben auf diesem PC und gehen nur an das Paperless, das du einträgst. Es gibt keine Werbung, keine Statistik und keinen Server des Herausgebers.

## Womit sich das Programm verbindet

- Scanner: im eigenen Netz, zum Suchen und Scannen. Beim Start und in den Einstellungen fragt es die Scanner, die Windows kennt, ob sie da sind und was sie können. In den Einstellungen und wenn keiner davon antwortet, fragt es im selben Netz auch nach weiteren.
- Paperless: nur die eingetragenen Adressen. Gesendet werden das PDF und seine Angaben. Beim Start, beim Umschalten und in den Einstellungen prüft es, ob sie erreichbar sind, und lädt Tags, Typen und Korrespondenten. Vor dem Senden fragt es dort, ob es das Dokument schon gibt. Eine Adresse mit http:// ist unverschlüsselt.
- GitHub: nur beim Suchen und Laden von Updates. Gesucht wird bei jedem Start, und einmal am Tag, solange es offen bleibt. Abschalten kannst du das in den Einstellungen unter „Updates“. GitHub sieht dabei wie bei jeder Webseite deine IP-Adresse und den Namen des Programms, sonst nichts.
- Links wie „Fehler melden“ öffnen deinen Browser. Dort steht vorab nur die Version von Scan-Editor und Windows. Meldest du einen Fehlerbericht, steht auch er dort, so wie du ihn vorher gesehen hast. Von selbst wird nie einer gesendet.

## Texterkennung und Vorschläge

Beides läuft auf diesem PC, mit der Texterkennung von Windows. Es wird nichts hochgeladen.

## Was gespeichert wird

In `%LOCALAPPDATA%\Scan-Editor`:

- Einstellungen, Adressen und Token. Der Token ist verschlüsselt und nur mit deinem Windows-Konto lesbar.
- Zuletzt benutzte Muster und Speicherordner, der zuletzt benutzte Scanner, der Zähler für Namen.
- Mit welchem Korrespondenten du welche Art Brief gesendet hast, bis du es löschst.
- Offene Seiten samt erkanntem Text, damit nach einem Absturz nichts fehlt.
- Postausgang: jedes PDF, bis Paperless den Empfang bestätigt.
- Protokoll: was wann wohin gesendet wurde, mit Titel, Datum, Korrespondent, Typ und Tags. Bleibt, bis du es zurücksetzt.
- Nach einem unerwarteten Fehler ein Bericht mit Versionen, Fehlerart und Stellen im Programm, bis du ihn meldest oder verwirfst. Abschaltbar.
- Bei Betas eine Sicherung von Einstellungen, Token (verschlüsselt) und der Liste des Postausgangs, bei Updates die neue Version.

Gespeicherte PDFs liegen in dem Ordner, den du wählst. Titel, Korrespondent und Typ stehen nur dann in ihren Eigenschaften, wenn du das einschaltest, Tags nur, wenn du sie dort dazunimmst. Wer die Datei bekommt, kann sie lesen.

## Alles löschen

„Einstellungen“ → „Allgemein“ → „Zurücksetzen …“ → „Alles löschen“. Das Programm startet dann leer neu. Willst du es ganz entfernen, schließe es danach und lösche diesen Ordner und Scan-Editor.exe. Was in Paperless liegt, löschst du dort.
