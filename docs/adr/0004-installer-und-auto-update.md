# ADR 0004: Installer mit Inno Setup, Auto-Update über ein Manifest mit Prüfsumme

- **Status:** angenommen
- **Datum:** 2026-12-15

## Kontext
Der Hausplaner soll sich wie ein normales Windows-Programm installieren und aktualisieren lassen, ohne Adminrechte
und ohne eigenen Server-Code. Godot bringt kein Update-System mit; ein Store (MSIX/winget) wäre für ein Hobby-Tool
zu viel Aufwand.

## Entscheidung
- Installer mit **Inno Setup** (Skript im Repo, pro Benutzer, `.hausplan`-Verknüpfung), gebaut von
  `scripts/build-release.ps1` aus dem Godot-Export.
- Auto-Update über eine statische Datei **`latest.json`** (Version, https-Adresse des Installers, SHA-256, Notizen), die
  irgendwo per https liegen kann (z. B. als Release-Anhang). Die App prüft höchstens täglich, fragt immer nach, prüft
  die Prüfsumme und lässt dann den Installer still laufen; der startet die App neu.
- Parsing und Versionsvergleich im Core (testbar), Download/Dialog in der App.

## Konsequenzen
- Kein Server-Code, beliebiges Hosting; ein Release = zwei Dateien hochladen.
- Ohne Code-Signatur warnt Windows SmartScreen beim ersten Start des Installers.
- Die Sicherheit hängt an der https-Quelle des Manifests; ein kompromittierter Host könnte Manifest und Installer
  gemeinsam austauschen. Später: Installer signieren oder das Manifest mit einem in der App hinterlegten Schlüssel signieren.
