# Release, Installer und Auto-Update

## Version
Die Version steht an **einer** Stelle: `project.godot` → `application/config/version` (z. B. `0.9.0`). Die App zeigt sie
im Tooltip von „Updates …“, das Build-Skript übernimmt sie für Installer und `latest.json`.

## Release bauen
```powershell
./scripts/build-release.ps1 -Notes "Neu: …"            # nur bauen (dist/)
./scripts/build-release.ps1 -Notes "Neu: …" -Publish   # bauen und als GitHub-Release v<Version> veröffentlichen
```
Vorher die Version in `project.godot` erhöhen – die App bietet nur neuere Versionen an.
1. Core-Tests laufen (`dotnet test`); bei Fehlern bricht das Skript ab.
2. Godot exportiert das Preset „Windows Desktop“ (`export_presets.cfg`, im Repo) nach `build/windows/`. Godot wird über `PATH` oder die winget-/Scoop-Installation
   gefunden, sonst mit `-Godot <Pfad zur *_console.exe>` angeben
   (`Hausplaner.exe` + `data_Hausplaner_windows_x86_64/` mit den .NET-Assemblies). Dafür müssen die
   **Export-Vorlagen** der installierten Godot-Version installiert sein (Godot-Editor → Editor → Export-Vorlagen verwalten).
3. Inno Setup 6 (`ISCC.exe`, wird in den üblichen Ordnern gesucht oder mit `-Iscc` angegeben) baut aus
   `installer/Hausplaner.iss` den Installer `dist/Hausplaner-Setup-<Version>.exe`.
4. `dist/latest.json` (siehe unten) zeigt auf `https://github.com/peterswoDE/Hausplaner/releases/download/v<Version>/…`
   (anderes Ziel mit `-GitHubRepo` oder `-DownloadBaseUrl`).
5. Mit `-Publish` legt die GitHub-CLI (`gh`) das Release `v<Version>` mit Installer und `latest.json` an.
   Das Repository muss **öffentlich** sein: die App lädt ohne Anmeldung.

## Installer (`installer/Hausplaner.iss`)
- Installation pro Benutzer ohne Adminrechte (`{autopf}` = `%LOCALAPPDATA%\Programs\Hausplaner`); im Assistenten
  kann auf „für alle Benutzer“ umgeschaltet werden.
- Startmenü-Eintrag, optional Desktop-Verknüpfung, Deinstallation über Windows.
- Verknüpft `.hausplan` mit dem Hausplaner (Doppelklick öffnet die Datei; die App liest den Pfad aus der Befehlszeile).
- Beim Update werden die alten Assemblies (`data_Hausplaner_windows_x86_64`) vorher gelöscht; laufende Instanzen
  schließt der Installer (Restart Manager). Nach der Installation startet die App neu – auch bei der stillen
  Installation durch das Auto-Update.

## Auto-Update
- Adresse des Manifests: `project.godot` → `hausplaner/update/manifest_url`, eingestellt auf
  `https://github.com/peterswoDE/Hausplaner/releases/latest/download/latest.json` (GitHub leitet auf die Datei des
  neuesten Releases um; leer = kein Update-Server, es wird nicht gesucht). Zum Testen kann `updateUrl` in `%APPDATA%\Hausplaner\einstellungen.json` eine andere Adresse setzen.
- Manifest `latest.json`:
  `{ "version": "0.9.1", "url": "https://…/Hausplaner-Setup-0.9.1.exe", "sha256": "<64 Hex-Zeichen>", "notes": "…" }`.
  Nur `https`-Adressen werden akzeptiert; ungültige Manifeste werden ignoriert (`Core.Updates.UpdateManifest`, mit Tests).
- Ablauf (`app/Update/Updater.cs`): höchstens einmal am Tag nach dem Start (abschaltbar: `checkForUpdates: false` in
  den Einstellungen) und über „Updates …“ in der Werkzeugleiste. Ist die Version neuer, fragt ein Dialog:
  „Installieren“, „Später“ oder „Diese Version überspringen“ (die automatische Suche schweigt dann zu ihr).
- „Installieren“ lädt den Installer nach `%TEMP%\Hausplaner-Update\`, prüft die **SHA-256-Prüfsumme** gegen das Manifest
  (bei Abweichung wird nichts ausgeführt), fragt bei ungespeicherten Änderungen wie beim Schließen, startet den Installer
  mit `/SILENT /SUPPRESSMSGBOXES /NORESTART` und beendet die App.
- Hinweis: Die Prüfsumme schützt vor beschädigten Downloads und einem ausgetauschten Installer, solange das Manifest
  selbst vertrauenswürdig ist (https). Eine Code-Signatur des Installers gibt es noch nicht.
