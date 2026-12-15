# CLAUDE.md – Hausplaner

Arbeitsanweisungen für Claude Code in diesem Repository. Vor jeder größeren Aufgabe die passenden Dateien in `docs/` lesen.

## Worum es geht

Natives Desktop-Tool (Windows zuerst) zum spielerischen Entwerfen von Häusern: Grundriss zeichnen, Räume planen,
**Bodenzonen mit eigener Höhe** (Podest, Stufe, abgesenkte Sitzecke mitten im Raum), 3D-Ansicht, Export für Renderings.
Zielgruppe ist der Entwickler selbst und Hobby-Nutzer, **nicht** Architekten. Einfachheit schlägt Vollständigkeit.
Details: `docs/01-vision.md`.

## Stack

- Godot 4 **.NET-Edition**, C# (.NET 8+). Kein GDScript.
- `core/` → `Hausplaner.Core` (reine .NET-Bibliothek, **keine** Godot-Referenz)
- `app/` → Godot-Code (Szenen, Nodes, UI), Projektdatei `Hausplaner.csproj` im Repo-Root
- `tests/` → `Hausplaner.Core.Tests` (xUnit)

## Befehle

```powershell
dotnet build Hausplaner.sln                      # alles bauen
dotnet test  tests/Hausplaner.Core.Tests         # Core-Tests
godot --path . --headless --build-solutions --quit   # Godot-Build prüfen (godot = Godot .NET im PATH)
godot --path .                                   # App starten
./scripts/build-release.ps1                      # Release: Export + Installer + latest.json (docs/07-release.md)
```

Die Godot-SDK-Version in `Hausplaner.csproj` (`Godot.NET.Sdk/x.y.z`) und `config/features` in `project.godot`
müssen zur installierten Godot-Version passen. Bei Abweichung **diese beiden Stellen anpassen**, nicht Godot umgehen.

## Harte Regeln

1. **Core bleibt engine-frei.** Alles in `core/` kompiliert und testet ohne Godot. Kein `using Godot;` dort.
   Geometrie, Raumerkennung, Stufenerzeugung und Mesh-Daten (Vertices/Indizes) entstehen im Core;
   `app/` übersetzt nur in `ArrayMesh`, `Line2D` usw.
2. **Einheiten: ganze Millimeter (`int`/`long`)** im Modell. Gleitkomma nur für Darstellung und Mesh-Ausgabe.
   Koordinatensystem siehe `docs/03-datenmodell.md`.
3. **Jede Änderung am Modell läuft über ein Command** (`ICommand` mit `Do`/`Undo`). Kein direktes Mutieren aus der UI.
   Undo/Redo muss immer funktionieren.
4. **Räume werden abgeleitet**, nicht gezeichnet: Sie entstehen aus geschlossenen Wandzyklen. Persistiert werden nur
   Raum-Metadaten (Name, Bodenbelag), zugeordnet über einen Ankerpunkt.
5. **Geometrie-Code bekommt Tests**, bevor er in der UI benutzt wird (Raumerkennung, Wandverschneidung,
   Bodenzonen, Stufenkanten). Randfälle: kollineare Wände, T-Kreuzungen, Inseln, Zonen am Raumrand.
6. Dateiformat ist versioniertes JSON (`"formatVersion"`). Formatänderungen → Migration im Core + Test + Doku.

## Konventionen

- Code, Bezeichner und Commit-Messages auf **Englisch**; Doku und UI-Texte auf **Deutsch**.
- File-scoped namespaces, `Nullable` aktiviert, Warnungen ernst nehmen.
- Namespaces: `Hausplaner.Core.Model`, `.Geometry`, `.Commands`, `.Serialization`, `.Meshing`, `.Export`;
  im App-Teil `Hausplaner.App.Editor2D`, `.View3D`, `.Ui`, `.Export`.
- Kleine, fokussierte Commits. Nach jedem Meilenstein: Checkboxen in `docs/05-roadmap.md` abhaken.

## Arbeitsweise

- Nächste Aufgabe = erster offener Punkt in `docs/05-roadmap.md`, sofern der Nutzer nichts anderes sagt.
- Wenn sich eine Designentscheidung ändert: passende Datei in `docs/` mitändern, bei größeren Entscheidungen
  ein neues ADR in `docs/adr/` anlegen (Vorlage: `docs/adr/0000-vorlage.md`).
- UI-Verhalten richtet sich nach `docs/04-bedienkonzept.md`. Lieber weniger Funktionen, die sich gut anfühlen.
- Bei Unklarheiten zum Verhalten nachfragen, statt Annahmen tief ins Datenmodell zu bauen.
