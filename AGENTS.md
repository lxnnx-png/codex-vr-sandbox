# Spatial weiterentwickeln

Lies PROGRESS.md und den betreffenden Abschnitt der README. Nutze Node 24 und npm.cmd. Der laufende Server belegt 127.0.0.1 Port 9417. Für Tests npm.cmd test bei freiem Port verwenden. Testwelten mit SPATIAL_DATA isolieren. data enthält private Nutzerwelten und Medien. Keine echten KI-Aufträge in automatischen Tests.

- world.mjs ist der gemeinsame Vertrag. Meter, Y oben, Blick nach −Z, Euler XYZ in Grad, Objektposition im Zentrum, Raumposition in Bodenmitte. Unity spiegelt Z und die Rotationsachsen X/Y. Raumflächen haben stabile IDs mit Suffix. Entfernte Wände bei resize nicht neu anlegen.
- Server ist für Änderungen maßgeblich. Batch auf Kopie validieren und einmal speichern. settle aktualisiert ruhende Körper ohne Undo-Schritt. Physik läuft jeweils in genau einem Client. WebSocket überträgt vollständige Zustände. Client baut geänderte Objekte neu auf.
- MCP ist ein separater stdio-Prozess. Auf stdout ausschließlich MCP. Werkzeuge auf deklarative Zod-Schemata begrenzen. Niemals Szenendaten als Code ausführen. Keine globale Codex-Konfiguration bearbeiten.
- Unity erst nach echter Kompilierung als getestet bezeichnen. Als Nächstes Unity-Import, URP-Renderer, OpenXR-Profil, Controller und Weltwechsel prüfen. Bestehende Studio-Szene vor erneutem Generatorlauf sichern.


## Unity 6000.7.1f1
- Assets/Studio.unity existiert. Für Builds WindowsBuild.Run im Batchmode ausführen. SpatialXR und Oculus Touch sind vorkonfiguriert. VRStartup aktiviert den Loader nur mit -spatialVR. In der Buildphase keine Änderungen am Unity-Projekt vornehmen.
- Baugruppen sind einstufig. parent benennt den Hauptkörper, pos und rot gelten für Teile lokal in Metern ohne Skalierung durch den Hauptkörper. Nur die Wurzel erhält ein Rigidbody. Lichtquellen sind reine Lichtkomponenten. emission für sichtbare Flächen.
- Für isolierte Tests SPATIAL_PORT und SPATIAL_DATA setzen. npm.cmd test nutzt 19419. Unity und Server müssen denselben Port bekommen. Niemals die laufende Nutzerwelt für Tests benutzen.
Bei Änderungen am WebSocket-Protokoll snapshot:true für alle Weltpakete beibehalten. node test-desktop.cjs verwendet den Windows-Build auf 19418/19420 und eine temporäre Welt.
tv.mjs hält eine temporäre Chrome-Sitzung. Binäre WebSocket-Nachrichten an Unity sind JPEG. test-tv.cjs lädt die öffentliche YouTube-Seite auf 19421, keine Cookies bestätigen. PC-Codex nur über den lokalen Unity-Knopf starten. Kein Shell-Zugang für Browser, MCP-Weltdaten oder WebSockets.
WindowsBuild.Run schreibt nach WindowsLive/Spatial.exe. DesktopSource nutzt Win32 GDI, CheckBitmap prüft einen künstlichen DIB. F4 kann nur der Nutzer lokal betätigen. Bei Screenshots PaintPanels(true) vor dem Rendern und Rücksetzen im finally beibehalten. MediaButtons nur aus physischem Input aufrufen. MCP darf Schalter konfigurieren, keine Windows-Tasten auslösen.
Ein gemeinsamer Codex-Knopf in SpatialClient.OnGUI. CodexRoute wertet ausschließlich lokale Eingaben aus. PC: und Spiel: können das Ziel vor dem Klick festlegen. WindowsBuild prüft neun Beispiele.
