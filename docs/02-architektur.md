# Architektur

## Schichten

```
┌───────────────────────────────────────────────┐
│ app/  (Godot, C#)                             │
│  Editor2D   View3D   Ui   Export   Persistence │
└───────────────▲───────────────────────────────┘
                │ liest Modell, schickt Commands
┌───────────────┴───────────────────────────────┐
│ core/  Hausplaner.Core (reines .NET)          │
│  Model  Geometry  Commands  Meshing           │
│  Serialization  Validation                    │
└───────────────────────────────────────────────┘
```

- **Core** kennt kein Godot. Er ist vollständig per Unit-Test prüfbar.
- **App** zeigt den Zustand an und übersetzt Eingaben in Commands. Nach jedem Command meldet der Core ein
  `ProjectChanged`-Ereignis (mit betroffenem Geschoss), App aktualisiert 2D und 3D.

## Ordnerstruktur

```
Hausplaner/
├─ project.godot            Godot-Projekt
├─ Hausplaner.csproj        Godot-C#-Projekt (kompiliert nur app/)
├─ Hausplaner.sln
├─ app/
│  ├─ Main.tscn / Main.cs   Hauptfenster, Umschaltung 2D/3D
│  ├─ Editor2D/             Grundriss-Ansicht, Werkzeuge, Raster, Snapping
│  ├─ View3D/               3D-Szene, Kamera, Mesh-Aufbau aus Core-Daten
│  ├─ Ui/                   Werkzeugleiste, Eigenschaften-Panel, Dialoge
│  ├─ Export/               glTF-, PNG-Export
│  └─ Persistence/          Öffnen/Speichern, Autosave
├─ core/
│  ├─ Hausplaner.Core.csproj
│  ├─ Model/                Project, Level, WallNode, Wall, Opening, FloorZone, RoomInfo
│  ├─ Geometry/             Vektoren (mm), Polygone, Raumerkennung, Wandverschneidung
│  ├─ Commands/             ICommand, CommandStack, konkrete Commands
│  ├─ Meshing/              Wand-, Boden-, Stufen-Meshes als neutrale MeshData
│  ├─ Serialization/        JSON (System.Text.Json), Versionen, Migrationen
│  └─ Validation/           Prüfungen (überlappende Zonen, offene Wände …)
├─ tests/
│  └─ Hausplaner.Core.Tests/
└─ docs/
```

## Wichtige Abläufe

### Wand zeichnen
Werkzeug erzeugt `AddWallCommand(levelId, startPoint, endPoint, thickness)`. Der Command
1. fängt Start/Ende an bestehenden Knoten oder Wänden (Wand wird ggf. am Treffpunkt geteilt),
2. legt Knoten und Kante an,
3. triggert Neuberechnung der Räume dieses Geschosses.

### Räume erkennen
Wandgraph eines Geschosses → planarer Graph → Flächen (Faces) per „kleinster Winkel links abbiegen“-Traversierung.
Die äußere unbeschränkte Fläche wird verworfen. Jede innere Fläche ist ein Raum. Raum-Metadaten werden über
einen Ankerpunkt (Punkt im Raum) zugeordnet; nach Neuberechnung bekommt jede Fläche die Metadaten,
deren Anker in ihr liegt.

### Bodenhöhe und Stufen
Siehe `03-datenmodell.md` → Bodenzonen. Der Mesher erzeugt aus Raumfläche + Zonen ein Höhenprofil:
Bodenflächen auf ihrer Höhe und senkrechte Stufenflächen an jeder Kante, an der sich die Höhe ändert.

### 3D aktualisieren
`Meshing` liefert pro Geschoss `MeshData` (Positionen, Normalen, UVs, Indizes, Materialschlüssel, sprechender Name).
Konvention: Meter, Y oben, `z = −Plan-Y`, Dreiecke gegen den Uhrzeigersinn von vorne (wie glTF); die App dreht die
Indexreihenfolge für Godot um. UVs in Metern. Pro Wand ein Mesh (Seitenflächen), dazu ein Mesh für Wandstöße,
eins für die dunkle Wandoberkante („Schnitt“) und ein Boden pro Raum auf der Netto-Bodenfläche.
`View3D` baut daraus `ArrayMesh`es. Geändert gemeldete Geschosse (`ModelChange.LevelId`) werden neu gebaut,
sobald die 3D-Ansicht sichtbar ist bzw. wird.

## Bibliotheken

- **Clipper2** (NuGet `Clipper2`, Boost-Lizenz): Polygon-Booleans und Offsets (Wandkörper, Zonen gegen Raum clippen).
- Triangulierung im Core: Ear-Clipping mit Löchern (eigene kleine Implementierung oder LibTessDotNet).
  Nicht `Godot.Geometry2D` im Core verwenden.
- JSON: `System.Text.Json`.
