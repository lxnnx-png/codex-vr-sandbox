# Spatial

Windows-Sandbox mit zwei Clients. **Unity-Desktop.cmd** startet den Windows-Player, **Unity-VR.cmd** fordert zusätzlich OpenXR an. **Start.cmd** öffnet die umfangreichere Browser-Oberfläche. Jeder Starter benötigt einen freien Port 9417. Vor einem Wechsel das bisherige Spatial-Serverfenster schließen. Die Physik wird im jeweiligen Client simuliert.

## Aus dem Repository starten

- **Browser:** Unter Windows mit Node.js 24 im Projektordner `npm ci` ausführen und `Start.cmd` öffnen.
- **Unity:** Den Ordner `Unity` mit Unity 6000.7.1f1 und Windows Build Support öffnen. Im Editor **Spatial → Build Windows** wählen. Dann `Unity-Desktop.cmd` oder `Unity-VR.cmd` öffnen. Der Build wird lokal in `WindowsLive` erzeugt.
- **KI:** Für Codex-Befehle die Codex-CLI installieren und `codex login` ausführen. Die Weltbearbeitung per Menü funktioniert auch ohne KI.

## Monitor und eigene Bedienelemente

**Unity-Desktop.cmd** starten und im Spiel unter Esc über den Monitor-Knopf die gewünschte Anzeige wählen. Mit **F4** oder „Lokal freigeben“ schaltest du das Bild ein. Die Knöpfe TV, Decke und Auswahl belegen eine Fläche. Ein zweiter Klick entfernt die Zuordnung. Alternativ ins normale Codex-Feld schreiben:

- „Spiegle meinen Windows-Bildschirm auf dem vorhandenen Fernseher und an der Decke.“
- „Mache einen roten Würfel neben mir zum Schalter für die Deckenanzeige.“
- „Lass den ausgewählten Gegenstand beim Anklicken die Windows-Medientaste Play/Pause auslösen.“
- „Entferne die Spiegelung vom Fernseher. Zeige wieder den Browser.“

**F4** beendet die Übertragung jederzeit bei aktivem Spielfenster. Sie endet auch beim Wechsel der Welt und beim Schließen. Die Zuordnungen bleiben gespeichert. Spiegelungen erscheinen in MCP-Ansichten schwarz. Es wird ein kompletter Monitor lokal dargestellt, einschließlich sichtbarer Benachrichtigungen. Für ein Bild ohne Wiederholung Spatial auf einem anderen Monitor öffnen. Geschützte Inhalte und manche Vollbildanwendungen können schwarz bleiben. Bis zu 1280 × 900 Pixel und etwa 15 Bilder pro Sekunde. Keine Audioübertragung über die Monitorquelle, keine Maussteuerung fremder Programme.

Jedes anklickbare Objekt kann eine Aktion erhalten. Die Aktion hat Vorrang vor Greifen. Mit switchAction none wird die Bindung entfernt. Windows-Medientasten betreffen die gerade aktive Mediensitzung. Sie werden nur durch lokalen Klick oder Grip gesendet. Die Wirkung hängt vom jeweiligen Player ab. Frei konfigurierbare Shell-Befehle sind keine Eigenschaften einer Welt.

| MCP-Werkzeug | Funktion |
| --- | --- |
| bind_display | id der Fläche, display desktop, browser oder normal. Bei einem TV mit Browserteil wird dieses Teil verwendet. |
| bind_control | id des Schalters, switchAction und ggf. target. Für toggle_light, toggle_display, toggle_spin, toggle_float und toggle_slide eine Ziel-ID angeben. |
| bind_control ohne target | play_pause und mute steuern den Spatial-Browser. media_play_pause, media_next und media_previous steuern Windows. |
| press_object | Schaltaktion über die ID im Spiel testen. Windows-Medientasten bleiben auf lokale Bedienung beschränkt. |

## YouTube auf dem Fernseher in Unity

Unity-Desktop.cmd öffnen. Ein vorhandenes Browserobjekt lädt automatisch seine HTTPS-Adresse. **F3**, der Menüknopf Fernseher oder ein Klick auf den Bildschirm öffnet die große Ansicht. Dort kannst du scrollen, klicken, tippen und über die Adresszeile navigieren. Bei YouTube die Cookie-Auswahl selbst treffen. **Esc** verlässt die Ansicht bei laufendem Video. **TV aus** schließt Chrome. F3 startet den Fernseher wieder.

Pro Spiel läuft ein aktiver Bildschirm. Spatial startet dafür einen separaten Chrome mit temporärem Profil über Playwright Core. Kein Zugriff auf deine normalen Chrome-Cookies. Eine erneute Einwilligung kann bei jedem Neustart nötig sein. Kein Passwort oder vertrauliches Material eingeben, wenn du den Bildschirm mit einem Agenten teilst. Geladene Webseiten bleiben externe Inhalte. Pop-ups und Downloads sind gesperrt. Einbettung im Webclient ist weiterhin auf iframe-kompatible Seiten begrenzt.

Die Bildübertragung nutzt JPEG mit maximal 1280 × 720 und bis zu 25 Bildern pro Sekunde. Chrome gibt Ton über das Standardgerät aus. Keine räumliche Tonortung. Werbung, geschützte Inhalte, Anmeldezwang und Wiedergaberegeln der Anbieter gelten weiterhin. Zur Steuerung aus Codex dient tv_control mit status, youtube_search, play, pause und mute. Für eine bestimmte Adresse die url am Browserobjekt setzen. Ein gestarteter Browser allein bestätigt keine Videowiedergabe.

## Ein Codex-Knopf in Unity

Auftrag eingeben und **Codex** oder Enter drücken. Eine Zeile unter der Eingabe zeigt vor dem Senden das automatisch erkannte Ziel. Die Auswahl erfolgt lokal über Schlüsselwörter. Spiegelungen, Schalter und Weltbearbeitung bleiben in Spatial. Für PC-Aufträge wie „Öffne Spotify“ startet die interaktive Codex-CLI mit Spatial-MCP, deinen lokalen Einstellungen und verfügbaren Werkzeugen. Bei falscher Zuordnung erzwingt das Präfix `PC:` den Terminalmodus und `Spiel:` den Spielmodus. Antworten und Rückfragen erscheinen im Terminal. Falls das Terminal nach einer Aktualisierung fragt, kannst du sie überspringen. Unter /mcp und /permissions sind Werkzeuge und Zugriffsrechte einsehbar. Das Spielverzeichnis ist der Arbeitsbereich. Weitergehende Aktionen können Freigaben erfordern. Die CLI übernimmt weder automatisch Administratorrechte noch sämtliche Werkzeuge der Desktop-App. Mit Strg+C beendest du die Sitzung. Der lokale WebSocket kann keine PC-Sitzung starten.

## Ampel und Wurf ausprobieren

In Unity erzeugen **F2** oder der Menüknopf **Würfel** einen Würfel an einer freien Stelle vor dir. Die reparierte Welt Ampel ist eine Kopie von Studio. Der erste Start nach dem Update öffnet diese Kopie. Die rote Leuchte ist aktiv, ein automatischer Farbwechsel ist nicht eingerichtet. In Unity schaltet Esc zwischen Menü und Bewegung um. Zum Zielen die Maus etwas nach unten bewegen. Halte die linke Maustaste über einer Linse gedrückt, schwenke die Maus und lass während der Bewegung los. Für ein ruhiges Ablegen vor dem Loslassen kurz stillhalten. Objekte mit Masse 0 bleiben fixiert. Im Browser unter Welt kannst du wieder zu Studio wechseln. Der Unity-Client lädt beim Start die zuletzt aktive Welt.

Die Dateien mit den persönlichen Welten liegen nur im lokalen Projekt. Das Quellarchiv enthält weder diese Daten noch Unity-Binärdateien.

![Studio](Vorschau.png)

## In zwei Minuten starten

1. Auf diesem PC sind Node 24, npm, Chrome und Codex vorhanden. Bei einer frischen Installation [Node.js 24 LTS](https://nodejs.org/) installieren, das ZIP vollständig entpacken und im Projektordner einmal `npm.cmd ci` ausführen. Start.cmd versucht dies bei fehlendem Three.js automatisch.
2. Start.cmd doppelklicken. Das Konsolenfenster offen lassen. Bei Bedarf [Spatial in Chrome](http://127.0.0.1:9417/) öffnen. Alternativ startet `npm.cmd start` nur den Server. Beenden mit Strg+C. Bei belegtem Port nur eine Instanz verwenden.
3. Unter **Objekte** eine Kugel erzeugen. Sie fällt auf den Boden. Über die Pfeile oben lässt sich die Änderung zurücknehmen. Über **Welt** die Breite, Höhe und Tiefe des Raums in Metern verändern.
4. Zum ersten KI-Test „Stelle zwei blaue Sessel und einen kleinen runden Tisch vor mich. Nutze eine gemeinsame Aktion.“ eingeben und Enter drücken. Das Quadrat bricht den aktuellen Prozess ab. Bereits ausgeführte Aktionen bleiben bestehen und können einzeln rückgängig gemacht werden.

## Desktop

| Eingabe | Wirkung |
| --- | --- |
| Raum betreten, Maus, WASD | Blick und Bewegung |
| Leertaste, Esc | Springen, Maus freigeben und Menü zeigen |
| Linksklick auf Objekt | Auswählen oder benutzen. Bei greifbaren Objekten halten und mit Mausrad Abstand regeln |
| Rechtsklick während des Greifens | Werfen |
| Objekte → Auswahl | Auch Wände und Decke im Inspektor bearbeiten. Masse 0 fixiert ein Objekt, positive Werte aktivieren Schwerkraft im Modus none |
| V oder Mikrofon halten | Deutsch diktieren, loslassen, Transkript prüfen und senden |
| Einstellungen | Auflösung und Schatten reduzieren, Drehmodus wechseln oder zum Ursprung zurückkehren |

Mit Esc bleibt die Blickrichtung erhalten. „Hier“ bezieht sich auf den Treffer des Fadenkreuzes. Für „dieses Objekt“ zuerst auswählen. Mikrofonzugriff erlauben und bei PCVR das Headset als Standardmikrofon auswählen. Die Web Speech API ist browserabhängig, kann Audiodaten an einen Dienst übertragen und benötigt ggf. Internet. Alternativ im Textfeld Win + H nutzen.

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

## PCVR und Unity

**WebXR-Versuch** · Quest 2 per Link oder Air Link verbinden, SteamVR starten und als aktive OpenXR-Laufzeit auswählen. Falls der Desktopbrowser immersive WebXR unterstützt, Spatial dort öffnen und VR starten. Links bewegen, rechts drehen und mit rechtem Trigger greifen oder bedienen. Das Menü sitzt am linken Controller. Mit dem rechten Strahl Diktat starten und stoppen, anschließend Senden wählen. Die Verfügbarkeit von Sprache im immersiven Modus hängt vom Browser ab. Kein Standalone-APK.

**Unity-Projekt** · Unity 6000.7.1f1 mit URP 17.7.0. In Unity Hub den Ordner Unity hinzufügen und Assets/Studio.unity öffnen. Zum Test im Editor vorher im Projektordner npm.cmd start ausführen. Die Szene ist bereits angelegt. Spatial → Create Studio erzeugt sie neu und überschreibt die vorhandene Szene. Spatial → Build Windows kompiliert den Player unter WindowsLive/Spatial.exe. In Unity-Desktop.cmd oder Unity-VR.cmd übernimmt das Skript den Serverstart.

**Quest 2 über PCVR** · Quest Link bzw. Air Link verbinden, SteamVR starten und als OpenXR-Laufzeit auswählen. Unity-VR.cmd lädt OpenXR nach dem Szenenstart. Darum bleibt Initialize XR on Startup aus. Das Oculus-Touch-Profil für Windows ist im Projekt aktiviert. Linker Stick bewegt, rechts drehen, rechter Grip greift und A springt. Zum Werfen in Bewegung loslassen. Die VR-Steuerung wurde bisher nicht mit einem angeschlossenen Headset geprüft. XR Interaction Toolkit ist im Manifest, die aktuellen Eingaben lesen direkt Unity XR-Geräte. Der Unity-Client bietet ein einfaches Desktopmenü, Grundformen, Licht, Physik und drei Bewegungsmuster. Browserflächen in Unity nutzen Chrome. Andere Medienobjekte erscheinen dort noch als Platzhalter. Das räumliche Menü, Sprachaufnahme, Inspektor und lokaler Videoimport sind derzeit Webclient-Funktionen.

## Welten und Medien

- Jede bestätigte Bearbeitung aktualisiert data/<Weltname>.json. data/active merkt sich die letzte Welt. **Welt → Kopie** wechselt in eine neue Kopie. Undo speichert bis zu 60 Schritte im Arbeitsspeicher. Ein Weltwechsel leert die Historie. Positionen und Rotationen ruhender Körper werden nachgeführt. Laufende Bewegungen, Medienzeit, Spielerkamera und Türöffnungswinkel werden nicht gesichert.
- JSON-Export speichert Assetnamen. Für einen Umzug **data/assets mitkopieren**. JSON-Import ersetzt die aktuelle Szene nach Rückfrage. Zuerst eine Kopie anlegen. Neue Räume über create_room platzieren. Die sechs Flächen sind unabhängige Objekte. Für Öffnungen eine Wand durch mehrere Quader ersetzen. Kein automatischer Geometrieschnitt.
- Bilder per + oder Drag-and-drop laden. Unter Medien als Poster oder Textur zuweisen. Das Bild bleibt bis zum × als Referenz für Codex angehängt. PNG, JPEG, WebP, eingebettete GLB-Dateien und lokale MP4/WebM bis 100 MB. GLB auf Einheitsgröße normalisiert, einfache Boxkollision. Nur vertrauenswürdige Dateien verwenden.
- Video durch Anklicken abspielen oder pausieren. Nach Auswahl mit Esc die nativen Steuerelemente für Zeit und Lautstärke verwenden. Räumliches Audio über Web Audio. VR-Menü für Sprünge und Lautstärke. Browsercodec entscheidet über Wiedergabe.
- Medien → Browser setzt eine CSS3D-Fläche mit eingeschränktem HTTPS-iframe. Im Menümodus per Maus scrollen, Links öffnen oder Text eingeben. Adresse im Inspektor ändern. Externe Seiten laden beim Weltstart automatisch. Frame-Sperren, Cookies, Anmeldung, DRM und Pop-ups begrenzen die Kompatibilität. HTML liegt über der WebGL-Ansicht und kann durch Wände sichtbar sein. Kein iframe in VR. Unity verwendet die separate Chrome-Anbindung oben.
- Keine aktive Bildgenerierung. In public/images.js kann ein vertrauenswürdiges Modul über registerImageProvider einen Anbieter mit asynchroner Funktion für prompt und reference registrieren. Rückgabe ist ein File. Der Medienbereich zeigt registrierte Anbieter automatisch an. Keine Schlüssel im Client ablegen.

## Aufbau und Weiterentwicklung

| Datei | Aufgabe |
| --- | --- |
| world.mjs | Zod-Schema, IDs, Raumgeometrie, Änderungen |
| server.mjs | Loopback-HTTP, WebSocket, Dateien, Undo, Codex-Prozess |
| mcp.mjs | MCP SDK und Werkzeugdefinitionen |
| public/app.js, scene.js, index.html | Bedienung, WebXR, Three.js, cannon-es und Oberfläche |
| Unity/Assets | C#-Client und Editor-Einrichtung |
| test.mjs | MCP-Integrationstest mit temporärer Welt. npm.cmd test verwendet den separaten Port 19419 |

Eine Baugruppe hat einen Hauptkörper und direkt untergeordnete Teile. Im batch bekommen die Teile parent mit der ID des Hauptkörpers. Ihre pos und rot sind lokal zum unskalierten Hauptkörper. Masse, Greifbarkeit und Bewegung werden am Hauptkörper konfiguriert. Lichtquellen haben keine sichtbare Geometrie und keine Collider. Nutze emission an einer farbigen Oberfläche für eine sichtbare Leuchte. Mehrstufig verschachtelte Gruppen sind nicht unterstützt.

Für einen neuen Typ kind in world.mjs erweitern, Felder validieren, in scene.js unter sync erzeugen, Interaktion in app.js unter interact ergänzen und in SpatialClient.Sync abbilden. Für neue Bewegungen behavior erweitern und step ergänzen. Zugelassen sind derzeit none, float, spin, slide und door. Die Welt enthält keinen ausführbaren Code.

**Grenzen** · 500 Objekte, 50 Räume und 100 Schritte pro Batch. Der lokale Port ist ohne Benutzeranmeldung für lokale Programme erreichbar. Die Browser-Origin wird überprüft. Kein Mehrspielerbetrieb. Keine garantierte VR-Bildrate. Bei komplexen Welten Qualität reduzieren. Noch offen sind Hardwaretests, Funktionsgleichheit in Unity, Gelenke und Fahrzeuge, Teleportation, externe glTF-Dateigruppen, Video-URLs, Sprachsynthese und Bildanbieter.

## Offizielle Grundlagen

[Codex CLI](https://developers.openai.com/codex/noninteractive/) · [MCP-Konfiguration](https://developers.openai.com/codex/mcp/) · [Unity OpenXR](https://docs.unity3d.com/6000.0/Documentation/Manual/com.unity.xr.openxr.html) · [XR Interaction Toolkit](https://docs.unity3d.com/6000.0/Documentation/Manual/com.unity.xr.interaction.toolkit.html) · [WebXR](https://developer.mozilla.org/en-US/docs/Web/API/WebXR_Device_API) · [WebView2](https://learn.microsoft.com/en-us/microsoft-edge/webview2/)





