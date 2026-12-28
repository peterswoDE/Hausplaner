# Roadmap

Jeder Meilenstein endet mit etwas, das man anfassen kann. Abnahmekriterien müssen erfüllt sein, bevor der nächste beginnt.

## M0 – Gerüst
- [x] Godot .NET öffnet das Projekt, `Main.tscn` startet mit leerem Fenster (SDK-Version in `Hausplaner.csproj` und `project.godot` ggf. an installierte Version anpassen)
- [x] `Hausplaner.sln` anlegen (`dotnet new sln`, alle drei Projekte hinzufügen), Testprojekt laut `tests/README.md` erzeugen; `dotnet build` und `dotnet test` laufen grün
- [x] Core hat `Project`/`Level`-Grundtypen und einen Beispieltest

**Abnahme:** App startet, ein Test läuft, alles in Git.

## M1 – Wände zeichnen (2D)
- [x] Rasteransicht mit Zoom/Pan
- [x] Wand-Werkzeug mit Ketten, Rasterfang, Knotenfang, Winkelfang
- [x] Wände treffen sich sauber (Knoten teilen, Kreuzungen auflösen) – mit Tests
- [x] Wandkörper mit Dicke und sauberen Ecken gezeichnet
- [x] Commands + Undo/Redo
- [x] Auswählen, Verschieben von Knoten, Löschen

**Abnahme:** Ein Grundriss mit 5 Räumen lässt sich in < 5 Minuten zeichnen, jede Aktion ist rückgängig machbar.

## M2 – Räume und Speichern
- [x] Raumerkennung aus Wandgraph (Tests: Rechteck, L-Form, T-Kreuzung, Raum im Raum)
- [x] Räume mit Fläche (m²), Name editierbar im Panel
- [x] Raum-Werkzeug (Rechteck → vier Wände)
- [x] Speichern/Laden `.hausplan`, Autosave
- [x] Live-Maße und exakte Längeneingabe

**Abnahme:** Haus speichern, App neu starten, laden: alles identisch, Raumnamen erhalten.

## M3 – 3D-Ansicht
- [x] Mesher im Core: Wände (mit Höhe), Böden pro Raum
- [x] View3D mit Orbit-Kamera, Licht, einfachen Materialien
- [x] Tab-Umschaltung, nur geänderte Geschosse neu bauen

**Abnahme:** Grundriss aus M2 erscheint korrekt in 3D, Änderungen in 2D sind nach Umschalten sofort sichtbar.

## M4 – Bodenzonen, Podeste, Stufen ⭐
- [x] FloorZone im Modell + Werkzeug P (Rechteck und Polygon)
- [x] Höhe per Mausrad/Panel, Farbcodierung in 2D
- [x] Effektive Höhe + Stufenkanten im Core (Tests: Podest, Sitzgrube, gestapelte Zonen, Zone über Raumgrenze)
- [x] Mehrstufige Übergänge mit maxRiser/tread, Warnung wenn kein Platz
- [x] Stufen und Podeste im 3D-Mesh

**Abnahme:** Wohnzimmer mit +170-mm-Podest und −450-mm-Sitzgrube sieht in 3D richtig aus.

## M5 – Türen und Fenster
- [x] Öffnungen setzen/verschieben auf Wänden, Symbole im Grundriss (Türaufschlag)
- [x] Aussparungen im 3D-Wandmesh, einfache Tür-/Fensterrahmen

## M6 – Mehrere Geschosse
- [x] Geschosse anlegen/umschalten, darunterliegendes Geschoss blass einblenden
- [x] Decken zwischen Geschossen, Treppen mit Deckenöffnung
- [x] 3D: alle Geschosse, oberes optional ausblenden („Dach ab“)

## M7 – Export und Renderings
- [x] Grundriss als PNG/PDF
- [x] 3D als glTF (.glb) für Blender
- [x] Screenshot in hoher Auflösung aus der 3D-Ansicht
- [x] Optional: Tiefenbild + Screenshot für KI-Renderings exportieren (siehe `06-rendering.md`)

## Später / Ideen
- [x] Möbel (Bibliothek einfacher Modelle, eigene .glb-Modelle, Drag & Drop, Wandfang, Drehen)
- [x] Dach-Werkzeug (Satteldach/Walmdach/Pultdach/Flachdach über Rechtecken, Giebelwände, Kniestock)
- [x] Begehen in Ich-Perspektive (G, W/A/S/D, Kollision mit Wänden, Treppen steigen)
- [x] Materialien/Texturen (Bodenbeläge, Wandoberflächen, erzeugte Texturen), Tageszeit-Licht (Monat, Uhrzeit, Nordrichtung)
- [x] Maßketten im Grundriss und Export, Flächenübersicht, zuletzt geöffnete Dateien, F1-Hilfe
- [x] Mehrfachauswahl, gemeinsames Verschieben, Kopieren/Einfügen auch zwischen Geschossen
- [x] Installer (Inno Setup), Auto-Update (`docs/07-release.md`; erstes Release v0.9.0 auf GitHub veröffentlicht)
