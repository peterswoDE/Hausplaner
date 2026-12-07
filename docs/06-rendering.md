# 3D, Export und Renderings

## Stufe 1 – Echtzeit in Godot
- Renderer: Forward+.
- Licht: `DirectionalLight3D` (Sonne) mit Schatten + `WorldEnvironment` mit Himmel; SSAO an, SDFGI optional (Einstellung „Qualität“).
- Materialien: `StandardMaterial3D`, wenige Presets (Putz weiß, Eiche, Fliese, Beton, Teppich).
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
- „Dach ab“: Wände oberhalb einer Schnitthöhe ausblenden oder Geschosse darüber verstecken (Puppenhaus-Ansicht).

## Stufe 2 – Export für Blender
- Godot `GLTFDocument` + `GLTFState`: aktuelle 3D-Szene als `.glb` speichern.
- Ein Mesh pro Raum/Element mit sprechenden Namen (`EG_Wohnzimmer_Boden`, `EG_Wand_w12`), Materialien mit Preset-Namen,
  damit man sie in Blender schnell ersetzen kann.
- Maßstab 1 Einheit = 1 Meter, Y-up (Blender konvertiert beim Import).

## Stufe 3 – KI-Renderings (optional)
Idee: Aus der 3D-Ansicht Bild + Tiefenkarte (+ evtl. Kantenbild) exportieren und mit einem Bildmodell
(z. B. lokal über ComfyUI mit ControlNet Depth) zu einem fotorealistischen Bild machen lassen.
- Export: Farbbild, Tiefenbild (normalisiert, 16 bit PNG), Kamera-Parameter als JSON.
- Die eigentliche KI-Anbindung ist **nicht** Teil des Kerns; zunächst nur Export der Eingabebilder.
- Später denkbar: Plugin-Schnittstelle, die die Bilder an einen lokalen Dienst schickt und das Ergebnis anzeigt.
