# Hausplaner

Ein einfaches, natives Desktop-Tool, mit dem man **mit Spaß ein Haus entwirft**: Wände ziehen, Räume entstehen von selbst,
Podeste und Stufen mitten im Raum setzen, das Ganze in 3D ansehen und später als Rendering exportieren.

Kein CAD, kein Architekten-Werkzeug. Eher wie der Baumodus eines Aufbauspiels, aber mit echten Maßen.

## Stack

- **Godot 4 (.NET-Edition)** mit **C#**: UI, 2D-Editor, 3D-Ansicht
- **Hausplaner.Core**: reine C#-Bibliothek ohne Godot-Abhängigkeit (Datenmodell, Geometrie, Undo/Redo, Speichern)
- **xUnit**-Tests für den Core

## Loslegen

1. Godot 4 **.NET**-Edition installieren (nicht die Standard-Edition), dazu das .NET SDK 8 oder neuer.
2. Ordner in Godot öffnen (`project.godot`) und einmal bauen.
3. Tests: `dotnet test tests/Hausplaner.Core.Tests`

## Dokumentation

| Datei | Inhalt |
|---|---|
| [CLAUDE.md](CLAUDE.md) | Arbeitsanweisungen für die Entwicklung mit Claude Code |
| [docs/01-vision.md](docs/01-vision.md) | Was das Tool sein soll und was ausdrücklich nicht |
| [docs/02-architektur.md](docs/02-architektur.md) | Aufbau, Schichten, Ordnerstruktur |
| [docs/03-datenmodell.md](docs/03-datenmodell.md) | Wände, Räume, Bodenzonen, Geschosse, Dateiformat |
| [docs/04-bedienkonzept.md](docs/04-bedienkonzept.md) | Werkzeuge, Maus, Tastenkürzel |
| [docs/05-roadmap.md](docs/05-roadmap.md) | Meilensteine mit Abnahmekriterien |
| [docs/06-rendering.md](docs/06-rendering.md) | 3D-Ansicht, Export, Renderings |
| [docs/adr/](docs/adr/) | Architekturentscheidungen |
