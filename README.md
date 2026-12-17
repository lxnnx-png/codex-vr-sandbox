# Spatial

Spatial ist eine 3D-Sandbox für Windows und PCVR mit der Meta Quest. Baue einen Raum mit Codex, greife Gegenstände mit der Maus oder den Controllern und teste, wie sie sich beim Tragen und Werfen verhalten. Du kannst einen Fernseher mit einem Browser verbinden, deinen Monitor auf eine Wand legen und verschiedene Stände derselben Welt sichern.

![Spatial in Unity mit dem Codex-Menü, zwei weißen Controller-Markierungen und einem Zielstrahl](docs/screenshots/quest-menu.png)

*Unity mit simulierten Quest-Controllern. Die weißen Kugeln zeigen die Position der beiden Controller.*

[Start](#schnellstart) · [Desktop](#unity-am-desktop) · [Quest](#quest-und-pcvr) · [Spielstände](#spielstände) · [Webclient](#webclient) · [Codex und MCP](#codex-und-mcp)

## Schnellstart

1. Installiere [Node.js 24](https://nodejs.org/), klone das Repository oder entpacke das ZIP. Führe im Projektordner `npm.cmd ci` aus.
2. Für den Unity-Player öffne den Ordner `Unity` mit **Unity 6000.7.1f1** und Windows Build Support. Wähle **Spatial → Build Windows**. Der Build erzeugt `WindowsLive/Spatial.exe` und das lokale Sprachmodul `SpatialSpeech.exe`. Dafür braucht Windows den .NET-Framework-Compiler und `System.Speech`.
3. Starte eine der folgenden Dateien und lass das Konsolenfenster geöffnet. Alle drei Varianten verwenden den lokalen Port 9417. Beende die laufende Sitzung vor einem Wechsel.

| Einstieg | Startdatei | Voraussetzung |
| --- | --- | --- |
| Unity am Desktop | [Unity-Desktop.cmd](Unity-Desktop.cmd) | Lokaler Windows-Build |
| Meta Quest über PCVR | [Unity-VR.cmd](Unity-VR.cmd) | Windows-Build, Quest Link oder Air Link, SteamVR mit OpenXR |
| Webclient | [Start.cmd](Start.cmd) | Browser mit WebGL. Der Webclient läuft direkt nach Schritt 1. |

Für KI-Aufträge installiere die Codex-CLI und führe `codex login` aus. Die Menüs und die Physik funktionieren auch ohne KI. Für den Fernseher im Unity-Player brauchst du Google Chrome.

## Unity am Desktop

| Eingabe | Aktion |
| --- | --- |
| Esc | Menü öffnen oder in den Raum zurückkehren |
| WASD, Maus, Leertaste | Laufen, umsehen, springen |
| F2 | Würfel vor dir erzeugen |
| Linke Maustaste halten | Greifen und tragen. Zum Werfen in Bewegung loslassen. |
| Beim Greifen R halten und Maus bewegen | Gegenstand drehen und kippen. R loslassen, um dich wieder umzusehen. |
| Beim Greifen R halten und Mausrad drehen | In 15°-Schritten um die Blickachse drehen |
| F3 / F4 | Browser öffnen oder schließen / lokale Monitorfreigabe umschalten |

**Physik ausprobieren** · Erzeuge mit F2 einen Würfel. Greife ihn und bewege ihn gegen eine Wand. Du kannst ihn an der Wand entlangschieben. Auch bei einer Baugruppe kann ein hervorstehendes Teil den gesamten Gegenstand stoppen. Objekte mit Masse 0 bleiben nach dem Loslassen an ihrer neuen Position.

## Quest und PCVR

**Quest 2 über PCVR** · Quest Link bzw. Air Link verbinden, SteamVR starten und als OpenXR-Laufzeit auswählen. Unity-VR.cmd lädt OpenXR nach dem Szenenstart. Darum bleibt Initialize XR on Startup aus. Das Oculus-Touch-Profil für Windows ist im Projekt aktiviert. Spatial wartet auf das Kopftracking und startet direkt im Bewegungsmodus. **B** oder **Y** öffnet das Menü in Blickrichtung und schließt es wieder. Auf dem Desktop übernimmt **Esc** diese Funktion.

| Quest Touch | Funktion |
| --- | --- |
| Linker Stick | Laufen in horizontaler Blickrichtung |
| Rechter Stick | Drehen in 30°-Schritten oder fließend, beim Zielen auf einen Bildschirm vertikal scrollen |
| A kurz drücken | Springen beim Loslassen |
| Griff links oder rechts | Objekt direkt oder per Strahl greifen, zum Werfen in Bewegung loslassen |
| Trigger | Schalter, Menü und Bildschirm bedienen. Für Texte zuerst das Feld anklicken, dann **Tastatur** am Bildschirmrand wählen |
| X + A halten | Mit Codex diktieren, loslassen, Transkript prüfen und mit **Codex** senden |

**Einstellungen** enthält Laufgeschwindigkeit, Drehmodus und die gemessene Augenhöhe. Bei falscher Höhe aufrecht sitzen oder stehen und **Augen auf 1,65 m** auswählen. **Boden zurücksetzen** stellt den OpenXR-Ursprung wieder her. Kleine weiße Kugeln markieren die Touch-Controller.

Das Diktat nutzt die lokale deutsche Windows-Spracherkennung und bevorzugt das Quest- oder Oculus-Mikrofon. Alternativ wird das Standardmikrofon verwendet. Du brauchst Mikrofonzugriff und das deutsche Windows-Sprachpaket. Der Player übergibt die Aufnahme im Arbeitsspeicher an `SpatialSpeech.exe`. Diktate dauern maximal 24 Sekunden.

![Virtuelle deutsche Tastatur unter dem Codex-Eingabefeld in der Quest-Simulation](docs/screenshots/keyboard.png)

## Spielstände

**Spielstände** öffnest du in Unity mit **B oder Y** auf der Quest und **Esc** am Desktop. Gib der Sicherung einen Namen und wähle **Speichern**. Mit den Pfeilen wählst du einen Spielstand oder eine bestehende Welt und bestätigst **Laden**. Im Webclient findest du die gleichen Funktionen unter **Welt**.

![Spielstände im simulierten Quest-Menü mit Namensfeld, Speichern, Laden und Zurücksetzen](docs/screenshots/saves.png)

Ein Spielstand unter `data/saves` hält den Raum samt Objekten und ihren Positionen fest. Die aktive Welt speichert beim Weiterspielen automatisch weiter. **Raum zurücksetzen** stellt den leeren Standardraum her. Das Zurücksetzen und das Laden einer Sicherung kannst du im Codex-Menü mit **Rückgängig** zurücknehmen. Beim Wechsel der aktiven Welt beginnt der Verlauf neu.

Jede bestätigte Bearbeitung aktualisiert `data/<Weltname>.json`. `data/active` merkt sich die letzte Welt. Mit **Welt → Kopie** wechselst du im Webclient in eine neue Kopie. Undo speichert bis zu 60 Schritte im Arbeitsspeicher. Spatial speichert Positionen und Rotationen ruhender Körper. Laufende Bewegungen, Medienzeit, Spielerkamera und Türöffnungswinkel gehören zum aktuellen Spielbetrieb und werden beim Laden zurückgesetzt.

## Ein Codex-Knopf in Unity

Unter **Einstellungen → Codex-Modell** mit den Pfeilen das Modell wählen. Spatial merkt sich die Auswahl für Spiel- und PC-Aufträge. Die Liste stammt aus dem lokalen Modellcache der Codex-CLI. Ohne Cache verwendet Spatial den CLI-Standard. Längere Antworten durch Anklicken weiterblättern.

Auftrag eingeben und **Codex** oder Enter drücken. Eine Zeile über der Eingabe zeigt vor dem Senden das automatisch erkannte Ziel. Die Auswahl erfolgt lokal über Schlüsselwörter. Spiegelungen, Schalter und Weltbearbeitung bleiben in Spatial. Für PC-Aufträge wie „Öffne Spotify“ startet die interaktive Codex-CLI mit Spatial-MCP, deinen lokalen Einstellungen und verfügbaren Werkzeugen. Bei falscher Zuordnung erzwingt das Präfix `PC:` den Terminalmodus und `Spiel:` den Spielmodus. Antworten und Rückfragen erscheinen im Terminal. Falls das Terminal nach einer Aktualisierung fragt, kannst du sie überspringen. Unter /mcp und /permissions sind Werkzeuge und Zugriffsrechte einsehbar. Das Spielverzeichnis ist der Arbeitsbereich. Weitergehende Aktionen können Freigaben erfordern. Die CLI übernimmt weder automatisch Administratorrechte noch sämtliche Werkzeuge der Desktop-App. Mit Strg+C beendest du die Sitzung. Der lokale WebSocket kann keine PC-Sitzung starten.

## YouTube auf dem Fernseher in Unity

Unity-Desktop.cmd öffnen. Ein vorhandenes Browserobjekt lädt automatisch seine HTTPS-Adresse. **F3**, **Bildschirme → Browser öffnen** oder ein Klick auf den Bildschirm öffnet die große Ansicht. Dort kannst du scrollen, klicken, tippen und über die Adresszeile navigieren. Bei YouTube die Cookie-Auswahl selbst treffen. **Esc** verlässt die Ansicht bei laufendem Video. **Aus** schließt Chrome. F3 startet den Fernseher wieder.

![YouTube mit der Einwilligungsseite auf einem Fernseher im Unity-Testlauf](docs/screenshots/browser-tv.jpg)

Pro Spiel läuft ein aktiver Bildschirm. Spatial startet dafür einen separaten Chrome mit temporärem Profil über Playwright Core. Kein Zugriff auf deine normalen Chrome-Cookies. Eine erneute Einwilligung kann bei jedem Neustart nötig sein. Kein Passwort oder vertrauliches Material eingeben, wenn du den Bildschirm mit einem Agenten teilst. Geladene Webseiten bleiben externe Inhalte. Pop-ups und Downloads sind gesperrt. Einbettung im Webclient ist weiterhin auf iframe-kompatible Seiten begrenzt.

Die Bildübertragung nutzt JPEG mit maximal 1280 × 720 und bis zu 25 Bildern pro Sekunde. Chrome gibt Ton über das Standardgerät aus. Keine räumliche Tonortung. Werbung, geschützte Inhalte, Anmeldezwang und Wiedergaberegeln der Anbieter gelten weiterhin. Zur Steuerung aus Codex dient tv_control mit status, youtube_search, play, pause und mute. Für eine bestimmte Adresse die url am Browserobjekt setzen. Ein gestarteter Browser allein bestätigt keine Videowiedergabe.

## Monitor und eigene Bedienelemente

**Unity-Desktop.cmd** starten und im Spiel unter **Esc → Bildschirme** über den Monitor-Knopf die gewünschte Anzeige wählen. Mit **F4** oder „Monitor freigeben“ schaltest du das Bild ein. Die Knöpfe Fernseher, Decke und Auswahl belegen eine Fläche. Ein zweiter Klick entfernt die Zuordnung. Alternativ ins normale Codex-Feld schreiben:

- „Spiegle meinen Windows-Bildschirm auf dem vorhandenen Fernseher und an der Decke.“
- „Mache einen roten Würfel neben mir zum Schalter für die Deckenanzeige.“
- „Lass den ausgewählten Gegenstand beim Anklicken die Windows-Medientaste Play/Pause auslösen.“
- „Entferne die Spiegelung vom Fernseher. Zeige wieder den Browser.“

**F4** beendet die Übertragung jederzeit bei aktivem Spielfenster. Sie endet auch beim Wechsel der Welt und beim Schließen. Die Zuordnungen bleiben gespeichert. Spiegelungen erscheinen in MCP-Ansichten schwarz. Es wird ein kompletter Monitor lokal dargestellt, einschließlich sichtbarer Benachrichtigungen. Für ein Bild ohne Wiederholung Spatial auf einem anderen Monitor öffnen. Geschützte Inhalte und manche Vollbildanwendungen können schwarz bleiben. Bis zu 1280 × 900 Pixel und etwa 15 Bilder pro Sekunde. Keine Audioübertragung über die Monitorquelle. In VR kannst du unter **Bildschirme** zusätzlich die Windows-Maus und Tastatur freigeben. Der Strahl bewegt dann den echten Zeiger, der Trigger klickt und die virtuelle Tastatur schreibt ins aktive Windows-Fenster. F4, Monitorwechsel, Weltwechsel und Spielende beenden diese Freigabe.

Jedes anklickbare Objekt kann eine Aktion erhalten. In VR bedient der Trigger die Aktion und der Griff bewegt greifbare Körper. Mit switchAction none wird die Bindung entfernt. Windows-Medientasten betreffen die gerade aktive Mediensitzung. Sie werden nur durch lokalen Klick oder Trigger gesendet. Die Wirkung hängt vom jeweiligen Player ab. Frei konfigurierbare Shell-Befehle sind keine Eigenschaften einer Welt.

| MCP-Werkzeug | Funktion |
| --- | --- |
| bind_display | id der Fläche, display desktop, browser oder normal. Bei einem TV mit Browserteil wird dieses Teil verwendet. |
| bind_control | id des Schalters, switchAction und ggf. target. Für toggle_light, toggle_display, toggle_spin, toggle_float und toggle_slide eine Ziel-ID angeben. |
| bind_control ohne target | play_pause und mute steuern den Spatial-Browser. media_play_pause, media_next und media_previous steuern Windows. |
| press_object | Schaltaktion über die ID im Spiel testen. Windows-Medientasten bleiben auf lokale Bedienung beschränkt. |

## Webclient

Öffne **Start.cmd** oder starte den Server mit `npm.cmd start` und öffne [Spatial im Browser](http://127.0.0.1:9417/). Erzeuge unter **Objekte** eine Kugel oder ändere unter **Welt** die Raumgröße. Für einen ersten Codex-Auftrag kannst du etwa „Stelle zwei blaue Sessel und einen kleinen runden Tisch vor mich“ eingeben.

![Studio im Webclient](Vorschau.png)

### Steuerung im Browser

| Eingabe | Wirkung |
| --- | --- |
| Raum betreten, Maus, WASD | Blick und Bewegung |
| Leertaste, Esc | Springen, Maus freigeben und Menü zeigen |
| Linksklick auf Objekt | Auswählen oder benutzen. Bei greifbaren Objekten halten und mit Mausrad Abstand regeln |
| Beim Greifen R + Maus oder Mausrad | Drehen, kippen oder um die Blickachse rollen |
| Rechtsklick während des Greifens | Werfen |
| Objekte → Auswahl | Auch Wände und Decke im Inspektor bearbeiten. Masse 0 fixiert ein Objekt, positive Werte aktivieren Schwerkraft im Modus none |
| V oder Mikrofon halten | Deutsch diktieren, loslassen, Transkript prüfen und senden |
| Einstellungen | Auflösung und Schatten reduzieren, Drehmodus wechseln oder zum Ursprung zurückkehren |

Mit Esc bleibt die Blickrichtung erhalten. „Hier“ bezieht sich auf den Treffer des Fadenkreuzes. Für „dieses Objekt“ zuerst auswählen. Mikrofonzugriff erlauben und bei PCVR das Headset als Standardmikrofon auswählen. Die Web Speech API ist browserabhängig, kann Audiodaten an einen Dienst übertragen und benötigt ggf. Internet. Alternativ im Textfeld Win + H nutzen.

**WebXR-Versuch** · Quest 2 per Link oder Air Link verbinden, SteamVR starten und als aktive OpenXR-Laufzeit auswählen. Falls der Desktopbrowser immersive WebXR unterstützt, Spatial dort öffnen und VR starten. Links bewegen, rechts drehen und mit rechtem Trigger greifen oder bedienen. Das Menü sitzt am linken Controller. Mit dem rechten Strahl Diktat starten und stoppen, anschließend Senden wählen. Die Verfügbarkeit von Sprache im immersiven Modus hängt vom Browser ab. Kein Standalone-APK.

### Medien und Import im Browser

- JSON-Export speichert Assetnamen. Für einen Umzug **data/assets mitkopieren**. JSON-Import ersetzt die aktuelle Szene nach Rückfrage. Zuerst eine Kopie anlegen. Neue Räume über create_room platzieren. Die sechs Flächen sind unabhängige Objekte. Für Öffnungen eine Wand durch mehrere Quader ersetzen. Kein automatischer Geometrieschnitt.
- Bilder per + oder Drag-and-drop laden. Unter Medien als Poster oder Textur zuweisen. Das Bild bleibt bis zum × als Referenz für Codex angehängt. PNG, JPEG, WebP, eingebettete GLB-Dateien und lokale MP4/WebM bis 100 MB. GLB auf Einheitsgröße normalisiert, einfache Boxkollision. Nur vertrauenswürdige Dateien verwenden.
- Video durch Anklicken abspielen oder pausieren. Nach Auswahl mit Esc die nativen Steuerelemente für Zeit und Lautstärke verwenden. Räumliches Audio über Web Audio. VR-Menü für Sprünge und Lautstärke. Browsercodec entscheidet über Wiedergabe.
- Medien → Browser setzt eine CSS3D-Fläche mit eingeschränktem HTTPS-iframe. Im Menümodus per Maus scrollen, Links öffnen oder Text eingeben. Adresse im Inspektor ändern. Externe Seiten laden beim Weltstart automatisch. Frame-Sperren, Cookies, Anmeldung, DRM und Pop-ups begrenzen die Kompatibilität. HTML liegt über der WebGL-Ansicht und kann durch Wände sichtbar sein. Kein iframe in VR. Unity verwendet die separate Chrome-Anbindung oben.
- Keine aktive Bildgenerierung. In public/images.js kann ein vertrauenswürdiges Modul über registerImageProvider einen Anbieter mit asynchroner Funktion für prompt und reference registrieren. Rückgabe ist ein File. Der Medienbereich zeigt registrierte Anbieter automatisch an. Keine Schlüssel im Client ablegen.

## Codex und MCP

`codex login status` prüfen und bei Bedarf `codex login` mit ChatGPT ausführen. Getestet mit CLI 0.163.0. Kein API-Key erforderlich. Pro abgesendetem Auftrag läuft eine neue kurzlebige CLI-Sitzung unter dem vorhandenen Konto. Das verbraucht Kontingent. Die Welt ist das Gedächtnis. Eingaben, abgerufene Szenendaten und gegebenenfalls Referenzbilder oder Ansichten gehen an Codex. Manuelle Bedienung benötigt nach Installation keinen KI-Dienst.

Für Spielaufträge startet **Codex** die CLI mit read-only, deaktiviertem Shell-Werkzeug und ohne Nutzerkonfiguration. Nur der für diesen Aufruf eingetragene Spatial-MCP erhält automatische Werkzeugfreigabe. Das umfasst auch Löschen, Speichern, Screenshots und das Erstellen von HTTPS-Browserflächen. Keine globalen Freigaben werden verändert. Für einen unabhängigen Codex-Client bei laufendem Server optional im Projektordner ausführen:

~~~powershell
codex mcp add spatial -- node "$PWD\mcp.mjs"
~~~

Der Adapter verwendet stdio. Andere MCP-Clients können denselben absoluten Node- und Skriptpfad nutzen. `get_scene` liefert Objekte, Räume und verfügbare Assetnamen, `get_player_context` den letzten Blicktreffer, `get_viewport_screenshot` die Desktop-Ansicht in Unity oder WebGL ohne Menüs oder externe HTML-Inhalte. Beispiel für das Werkzeug batch:

~~~json
{"steps":[
  {"op":"create_light","id":"lampe","pos":[2,2,0],"size":[0.2,0.2,0.2],"color":"#fff0cc","power":8},
  {"op":"create_object","kind":"switch","target":"lampe","pos":[2,1,0],"size":[0.15,0.15,0.1],"grab":false},
  {"op":"create_object","kind":"sphere","id":"ball","pos":[0,1.3,0],"size":[0.4,0.4,0.4],"mass":1}
]}
~~~

## Aufbau und Weiterentwicklung

| Datei | Aufgabe |
| --- | --- |
| world.mjs | Zod-Schema, IDs, Raumgeometrie, Änderungen |
| server.mjs | Loopback-HTTP, WebSocket, Dateien, Undo, Codex-Prozess |
| mcp.mjs | MCP SDK und Werkzeugdefinitionen |
| public/app.js, scene.js, index.html | Bedienung, WebXR, Three.js, cannon-es und Oberfläche |
| Unity/Assets | C#-Client, OpenXR-Tracking, Physik, Menü und Editor-Einrichtung |
| Unity/Tools/SpatialSpeech.cs | Lokale deutsche Spracherkennung für den Windows-Player |
| test.mjs | MCP-Integrationstest mit temporärer Welt. npm.cmd test verwendet den separaten Port 19419 |

Eine Baugruppe hat einen Hauptkörper und direkt untergeordnete Teile. Im batch bekommen die Teile parent mit der ID des Hauptkörpers. Ihre pos und rot sind lokal zum unskalierten Hauptkörper. Masse, Greifbarkeit und Bewegung werden am Hauptkörper konfiguriert. Lichtquellen haben keine sichtbare Geometrie und keine Collider. Nutze emission an einer farbigen Oberfläche für eine sichtbare Leuchte. Mehrstufig verschachtelte Gruppen sind nicht unterstützt.

Für einen neuen Typ kind in world.mjs erweitern, Felder validieren, in scene.js unter sync erzeugen, Interaktion in app.js unter interact ergänzen und in SpatialClient.Sync abbilden. Für neue Bewegungen behavior erweitern und step ergänzen. Zugelassen sind derzeit none, float, spin, slide und door. Die Welt enthält keinen ausführbaren Code.

**Grenzen** · 500 Objekte, 50 Räume und 100 Schritte pro Batch. Der lokale Port ist ohne Benutzeranmeldung für lokale Programme erreichbar. Die Browser-Origin wird überprüft. Kein Mehrspielerbetrieb. Keine garantierte VR-Bildrate. Bei komplexen Welten Qualität reduzieren. Noch offen sind Hardwaretests, Funktionsgleichheit in Unity, Gelenke und Fahrzeuge, Teleportation, externe glTF-Dateigruppen, Video-URLs, Sprachsynthese und Bildanbieter.

### Tests

- `npm.cmd test` prüft die MCP-Werkzeuge mit einer temporären Welt.
- `node test-desktop.cjs` prüft den gebauten Windows-Player, Spawn, Screenshot und Physik.
- `node test-tv.cjs` öffnet mit dem Windows-Player und Chrome eine öffentliche YouTube-Seite in einer Testwelt.

Der OpenXR-Start wurde mit der Unity-Testlaufzeit geprüft. Für Blickrichtung, Greifen, Kollisionen und Menüeingaben wurden simulierte Controller verwendet. Der vollständige Test mit einem physischen Quest-Headset steht aus.

## Offizielle Grundlagen

[Codex CLI](https://developers.openai.com/codex/noninteractive/) · [MCP-Konfiguration](https://developers.openai.com/codex/mcp/) · [Unity OpenXR](https://docs.unity3d.com/6000.0/Documentation/Manual/com.unity.xr.openxr.html) · [XR Interaction Toolkit](https://docs.unity3d.com/6000.0/Documentation/Manual/com.unity.xr.interaction.toolkit.html) · [WebXR](https://developer.mozilla.org/en-US/docs/Web/API/WebXR_Device_API) · [WebView2](https://learn.microsoft.com/en-us/microsoft-edge/webview2/)





