# 3D, Export und Renderings

## Stufe 1 – Echtzeit in Godot
- Renderer: Forward+.
- Licht: `DirectionalLight3D` (Sonne) mit Schatten + `WorldEnvironment` mit prozeduralem Himmel; SSAO an.
  Tageszeit (`HouseView3D.Daylight`): Monat + Uhrzeit aus der Geschossleiste → Sonnenstand (`Core.Geometry.SunPosition`,
  Breite 51°, Uhrzeit in MEZ/MESZ, Sonnenmittag 12:20 bzw. 13:20) → Richtung mit der Nordrichtung des Projekts
  (`settings.northAngle`). Farbe der Sonne von warm (tief) zu weiß (ab 30°), Himmel und Umgebungslicht von Nacht
  (−6°) bis Tag (+10°) überblendet. SDFGI/„Qualität“ folgt später.
- Materialien: `StandardMaterial3D` je Schlüssel mit Farbe und Rauheit. Texturen werden beim ersten Gebrauch im
  Code erzeugt (`app/View3D/Textures.cs`, 512 px, nahtlos kachelnd, keine Bilddateien): Dielen (`floor`, `oak`,
  `walnut`, `stair`, `wood_wall`, `roof_under`), Fliesen 60 × 60 cm (`tile`), Schiefer 80 × 40 cm (`slate`),
  `terrazzo`, Rauschen für Beton/Putz/Teppich/Gras, Klinker 240 × 71 mm im Läuferverband (`brick`), Dachziegel
  (`roof`). Die UVs der Meshes sind Meter; `Uv1Scale` = 1 / Mustergröße. Der glTF-Export nimmt die Texturen mit.
  Wählbar: Bodenbeläge und Wandoberflächen aus `Core.Model.MaterialCatalog`.
  Schlüssel heute: `wall`, `wall_cut` (Wandoberkante, dunkel wie im Grundriss), `floor` (Standardboden),
  `oak`, `tile`, `concrete`, `carpet`; unbekannte Schlüssel fallen auf `floor` zurück (`app/View3D/Materials.cs`).
- Umgesetzt in M3: Sonne mit Schatten, prozeduraler Himmel, SSAO, Orbit-Kamera. SDFGI/„Qualität“ folgt später.
- Gelände (M4): `GroundMesher` erzeugt eine große Fläche 10 mm unter dem untersten Geschoss, aus der der Hausgrundriss
  (Wände + Räume) ausgeschnitten ist – sonst würde das Gelände abgesenkte Böden (Sitzgrube) verdecken. Material `ground`.
- Böden (M4): pro Raum ein Mesh `{Geschoss}_{Raum}_Boden` mit allen Höhenflächen, Auftritten und Stufenflächen;
  Zonen mit eigenem Material bekommen ein eigenes Mesh `{Geschoss}_{Raum}_Boden_{ZonenId}`.
- Öffnungen (M5): Wandseiten bekommen rechteckige Löcher (Clipper-Differenz, dann trianguliert), dazu Laibungen,
  Sturzunterseite und Brüstung/Schwelle über die volle Wanddicke. Fenster: weißer Rahmen 60 mm, 70 mm tief,
  mittig in der Wand, mit Glasscheibe (`frame`, `glass` – halbtransparent). Tür: Zarge über die Wanddicke und
  geschlossenes Türblatt bündig zur Aufschlagseite (`frame`, `door`). Durchgang: nur das Loch.
  Meshes: `{Geschoss}_Fenster_{id}_Rahmen/_Glas`, `{Geschoss}_Tuer_{id}_Zarge/_Blatt`.
- Materialschlüssel kommen aus dem Core (`MeshData.MaterialKey`), die App ordnet sie Godot-Materialien zu.
- „Dach ab“ (M6, Schalter in der Geschossleiste): blendet alle Geschosse über dem aktiven und dessen Decke aus
  (Puppenhaus-Ansicht). Später evtl. zusätzlich eine Schnitthöhe für Wände.
- Geschosse (M6): Jedes Geschoss mit einem Geschoss darüber bekommt eine Decke `{Geschoss}_Decke` (Material `slab`)
  über seinem Umriss, von Wandoberkante bis 5 mm unter den Fußboden darüber, mit den Treppen ausgeschnitten.
  Treppen sind massiv: jede Stufe ein Block vom Fußboden bis zu ihrer Höhe, `{Geschoss}_Treppe_{id}` (Material `stair`).

- Dächer: pro Dach `{Geschoss}_Dach_{id}` (Material `roof` Ziegel bzw. `roof_flat` Kies) und
  `{Geschoss}_Dach_{id}_Unterseite` mit Traufe und Ortgang (`roof_under`, Holz), im Knoten „Dach“ des Geschosses.
  „Dach ab“ blendet auch die Dächer des aktiven Geschosses aus. Wände mit „Bis unters Dach“ bekommen eine schräge
  Oberkante (Seiten bis zur Dachunterseite, Wandoberkante schräg in `wall_cut`).
- Möbel: im Knoten „Moebel“ des Geschosses. Eingebaute Formen als Quader-Meshes aus dem Core
  (`Meshing/FurnitureMesher`), je Material ein Mesh `{Geschoss}_{Name}_{id}_{Material}` mit den Materialien
  `furniture_fabric`, `furniture_wood`, `furniture_white`, `furniture_dark`, `furniture_ceramic`. Importierte Modelle
  lädt `Persistence/FurnitureLibrary` einmal per `GLTFDocument` aus der Möbel-Bibliothek und kopiert sie für jedes
  Möbel, skaliert auf Breite/Tiefe/Höhe (Unterkante mittig auf dem Boden). Fehlt die Datei: orange Kiste
  „Platzhalter“ (`furniture_missing`). Im Grundriss: Draufsicht der Quader bzw. Kiste mit Kreuz und Namen, auch im Export.

## Grundriss-Export (M7)
- Aktives Geschoss als Blatt **DIN A4** (hoch oder quer) mit **300 dpi**, im größten passenden Maßstab
  1:50, 1:100, 1:200, 1:500 … (`Core.Export.PlanPage`). Fußzeile: Titel (Datei – Geschoss), Datum, Maßstab, Maßstabsleiste.
- Gezeichnet von `FloorPlanView` im Druckmodus (weißes Papier, ohne Raster, Auswahl, Warnungen und Geschoss darunter;
  Linien und Schrift ×300/96) in einem unsichtbaren `SubViewport`.
- PNG: das Blatt als Bild. PDF: eine Seite mit dem Blatt als Bild in Originalgröße (`Core.Export.PdfWriter`,
  selbst geschrieben, Godot kann kein PDF) – bei 100 % gedruckt stimmt der Maßstab.
- Vereinfachung: kein Vektor-PDF, nur ein Geschoss pro Datei, keine Bemaßungsketten.

## Stufe 2 – Export für Blender
- Godot `GLTFDocument` + `GLTFState`: alle Geschosse und das Gelände als `.glb` (umgesetzt in M7, „Dach ab“ wird ignoriert).
  Materialien heißen wie ihre Schlüssel (`wall`, `oak`, `glass` …).
- Ein Mesh pro Raum/Element mit sprechenden Namen (`EG_Wohnzimmer_Boden`, `EG_Wand_w12`), Materialien mit Preset-Namen,
  damit man sie in Blender schnell ersetzen kann.
- Maßstab 1 Einheit = 1 Meter, Y-up (Blender konvertiert beim Import).

## Stufe 3 – KI-Renderings (optional)
Idee: Aus der 3D-Ansicht Bild + Tiefenkarte (+ evtl. Kantenbild) exportieren und mit einem Bildmodell
(z. B. lokal über ComfyUI mit ControlNet Depth) zu einem fotorealistischen Bild machen lassen.
- Export: Farbbild, Tiefenbild (normalisiert, 16 bit PNG), Kamera-Parameter als JSON.
- Umgesetzt (M7): `name.png` (1920 px breit, aktuelle Kamera), `name_tiefe.png` und `name_kamera.json`.
  Tiefe = Abstand zur Kamera, linear: nächste Fläche weiß, hinterste Hausecke schwarz; Himmel und weiter entferntes
  Gelände ebenfalls schwarz. Ermittelt per Vollbild-Quad, das den Tiefenpuffer in einen Float-Puffer schreibt
  (`HouseView3D.RenderDistances`), normalisiert und geschrieben im Core (`DepthMap`, `PngWriter`, eigener 16-bit-Encoder).
  Glas ist für die Tiefe durchsichtig. Kamera-JSON: `position`, `target`, `fovYDegrees` (vertikal), `width`, `height`,
  `depthNear`, `depthFar` in Metern, Y oben.
- 3D-Ansicht als Bild: gleiche Kamera, 3840 px breit, Seitenverhältnis der Ansicht, 4× MSAA.
- Die eigentliche KI-Anbindung ist **nicht** Teil des Kerns; zunächst nur Export der Eingabebilder.
- Später denkbar: Plugin-Schnittstelle, die die Bilder an einen lokalen Dienst schickt und das Ergebnis anzeigt.
