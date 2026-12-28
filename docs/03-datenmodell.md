# Datenmodell

## Einheiten und Koordinaten

- Alle Längen im Modell in **ganzen Millimetern** (`int`, Flächen als `long`).
- Grundriss-Koordinaten: **X nach rechts, Y nach oben** (wie auf Papier, Norden = +Y).
- Höhen: Millimeter über Geschossboden (Geschoss selbst hat eine absolute Höhe).
- Umrechnung nach Godot 3D (Meter, Y-up): `x3d = X/1000`, `y3d = (Level.Elevation + Höhe)/1000`, `z3d = -Y/1000`.
- Rasterfang Standard 100 mm, mit Alt feiner (10 mm).

## Übersicht

```
Project
 ├─ formatVersion, name, settings
 └─ levels[]                 Geschosse
     ├─ nodes[]              Wandknoten
     ├─ walls[]              Wände zwischen zwei Knoten
     ├─ openings[]           Türen/Fenster in Wänden
     ├─ floorZones[]         Bodenbereiche mit Höhenversatz (Podest, Stufe, Senke)
     ├─ roomInfos[]          Metadaten zu (abgeleiteten) Räumen
     ├─ stairs[]             Treppen ins Geschoss darüber (M6)
     ├─ roofs[]              Dächer über Rechtecken (Dach-Werkzeug)
     ├─ furniture[]          Möbel (eingebaute Formen oder importierte .glb-Modelle)
     └─ pipes[]              Leitungen und Fall-/Steigleitungen (nur Markierung)
```

IDs sind kurze Strings (`"w_8f3a"`), stabil über Speichern/Laden.

## Level (Geschoss)

| Feld | Typ | Bedeutung |
|---|---|---|
| id, name | string | z. B. „EG“, „OG“ |
| elevation | int mm | Höhe der Rohdecke über Null |
| wallHeight | int mm | Standard-Wandhöhe (2500) |
| slabThickness | int mm | Deckenstärke zum nächsten Geschoss (200) |
| stairs[] | Stair | Treppen, die von diesem Geschoss ins nächste darüber führen (ab M6, optional) |
| roofs[] | Roof | Dächer auf diesem Geschoss (optional) |
| furniture[] | Furniture | Möbel auf diesem Geschoss (optional) |
| pipes[] | Pipe | Leitungen auf diesem Geschoss (optional, nur geschrieben, wenn vorhanden) |

- Die Liste `levels[]` ist von unten nach oben sortiert. Geschosse **stapeln sich** (M6): Ändert ein Command
  Wandhöhe oder Deckenstärke, werden alle darüberliegenden neu gesetzt:
  `elevation(n+1) = elevation(n) + wallHeight(n) + slabThickness(n)`. Beim Laden bleiben gespeicherte Werte unverändert.
- Keller (M-Nachtrag): Geschosse unter dem Erdgeschoss haben eine negative `elevation`. Das **Erdgeschoss** ist das
  unterste Geschoss mit `elevation ≥ 0` (`Project.GroundLevel`); es behält beim Stapeln seine Höhe, darüber wird nach
  oben, darunter nach unten gestapelt (`elevation(k) = elevation(k+1) − wallHeight(k) − slabThickness(k)`). Das
  Gelände liegt am Erdgeschossboden. Kein neues Feld im Dateiformat.
- Ein neues Geschoss kommt oben drauf (Name OG, 2. OG, …), ein Keller unten drunter (KG, 2. KG, …); beide übernehmen die **Außenwände und tragenden Wände** des
  Nachbargeschosses (gleiche Dicke, ohne Öffnungen; kollineare Teilstücke werden wieder zu einer Wand).
  Alles andere wird neu gezeichnet. Löschen nimmt das Geschoss mit Inhalt weg; das letzte bleibt.

## WallNode, Wall

- `WallNode { id, x, y }`
- `Wall { id, a, b, thickness, height?, loadBearing, toRoof, align?, locked?, material?, bias? }`, `a`/`b` sind Knoten-IDs, `height` null = Level-Standard.
  `loadBearing` (ab M6, fehlt = `false`): tragende Wand, wird dunkler gezeichnet und in neue Geschosse übernommen.
  `toRoof` („Bis unters Dach“, fehlt = `false`): unter einem Dach des Geschosses folgt die Wandoberkante der
  Dachunterseite (Giebel, Kniestock, hohe Pultseite). Wird beim Anlegen eines Dachs für die Traufwände gesetzt
  (ADR 0003).
  Neue Wände sind standardmäßig tragend; Dicken-Vorgaben unter 17,5 cm schalten das für neue Wände ab.
  `align` (fehlt = `center`): Lage des Wandkörpers zur Achse (Linie zwischen den Knoten), gesehen von `a` nach `b`:
  `center` mittig, `left` ganz links, `right` ganz rechts der Achse. Bei `left`/`right` ist die Achse eine Wandkante;
  eine dickere Wand wächst nur zur anderen Seite, die Kante bleibt bündig (z. B. Außenmaß beim Raum-Werkzeug).
  Beim Zusammenführen kollinearer Wände muss die Lage (in gemeinsamer Richtung) übereinstimmen.
  `bias` (nur geschrieben, wenn ≠ 0): Verschiebung des Wandkörpers nach links von `a`→`b` über `align` hinaus, in
  **halben Millimetern** (bleibt so auch bei ungeraden Maßen ganzzahlig). Entsteht durch „Einseitig dicker“
  (`Wall.Thickened`): die Wand wächst nur auf einer Seite, die andere Wandkante bleibt stehen (z. B. Vorbau für
  Leitungen). Ein neues `align` setzt `bias` auf 0; beim Zusammenführen muss es (in gemeinsamer Richtung) gleich sein.
  `locked` („Fixiert“, nur geschrieben wenn `true`): Verschieben der Wand oder eines ihrer Knoten wird abgelehnt.
  `material` (nur geschrieben, wenn nicht Putz weiß): Oberfläche der ganzen Wand im 3D, Schlüssel aus
  `Model/MaterialCatalog.Walls` (`plaster_sand`, `plaster_grey`, `brick`, `concrete_wall`, `wood_wall`). Wände mit
  verschiedenem Material werden nicht zusammengeführt.
- Die Wandachse liegt standardmäßig mittig. Wandkörper werden an Knoten verschnitten (Gehrung bei 2 Wänden; ab 3 Wänden füllt ein
  Knotenpolygon den Stoß, siehe `Geometry/WallOutlines`).
- Invarianten: keine zwei Knoten an derselben Position, keine Wand der Länge 0, Wände kreuzen sich nur an Knoten
  (Kreuzungen werden beim Einfügen aufgelöst, indem beide Wände geteilt werden).
- Durchgesetzt nach jedem Command von `Geometry/WallGraph.Normalize`: Knoten näher als 1 mm an einer Wandachse
  teilen die Wand (deckt die Rundung schräger Schnittpunkte ab), kollinear überlappende Wände werden zusammengeführt,
  die zuerst vorhandene Wand behält ihre Dicke.

## Opening (Tür/Fenster)

`Opening { id, wallId, kind (door|window|passage|gate), offset, width, height, sillHeight, flip, hingeAtB, style?, glazed? }`
- `offset` = Abstand der Öffnungsmitte vom Knoten `a` entlang der Achse.
- `sillHeight` = Unterkante über Geschossboden (Tür 0, Fenster Standard 900). Standardmaße: Tür 885 × 2010,
  Fenster 1010 × 1260, Garagentor (`gate`, Sektionaltor) 2500 × 2125.
- Die Öffnung sitzt mittig im Wandkörper (bei `align` ≠ `center` also neben der Achse).
- `flip`: Tür schlägt nach rechts der Wandrichtung a→b auf (sonst links). `hingeAtB`: Band (Scharnier) an der
  Laibung Richtung `b` (sonst Richtung `a`). `hingeAtB` kam in M5 dazu; fehlt es in einer Datei, gilt `false`
  (rein additive Erweiterung, daher kein neues `formatVersion`). Beim Tor gibt `flip` die Seite an, auf der die
  Torpaneele sitzen (innen).
- `style` (nur Türen, optional, fehlt = `single`): `single` Drehtür, `double` zweiflügelig (je ein Band an beiden
  Laibungen, `hingeAtB` ohne Bedeutung), `sliding` Schiebetür vor der Wand (auf der `flip`-Seite), `pocket` Schiebetür
  in der Wand, `swing` Pendeltür. Bei Schiebetüren ist `hingeAtB` die Seite, zu der die Tür aufgeschoben wird.
  `glazed` (nur geschrieben, wenn wahr): Türblatt mit Glaseinsatz.
- Wird eine Wand geteilt, wandert die Öffnung in das Teilstück, in dem ihre Mitte liegt. Werden doppelte Wände
  zusammengelegt, wandert sie auf die bleibende (bei umgekehrter Richtung mit gespiegeltem `offset`/`flip`/`hingeAtB`).
  Mit der Wand wird auch die Öffnung gelöscht; wird die Wand kürzer, wird `offset` auf die Wand geklemmt.
- Platzierung (`OpeningPlacement`): Die Öffnung hält von anschließenden Wänden die halbe Dicke Abstand und darf
  andere Öffnungen derselben Wand nicht überlappen (Berühren ist erlaubt); sonst lehnt das Command ab.

## Räume (abgeleitet)

Räume werden **nicht gespeichert**, sondern aus dem Wandgraph berechnet (siehe Architektur, `Geometry/RoomDetection`).
Ein berechneter Raum hat: Achsfläche (bis zur Wandmitte, Inseln als Löcher), Bodenfläche (bis zur Innenkante der Wände,
per Clipper2 = Achsfläche minus Wandkörper), Triangulierung der Bodenfläche, **Netto-Fläche** in mm² (wird als m² angezeigt),
Liste angrenzender Wände und einen Beschriftungspunkt mit möglichst viel Abstand zu den Wänden.
Eine geschlossene Wandgruppe innerhalb eines Raums („Raum im Raum“) ist ein eigener Raum und ein Loch im umgebenden.

`RoomInfo { id, anchorX, anchorY, name, floorMaterial, ceilingHeight? }` speichert, was der Nutzer am Raum einstellt.
`floorMaterial`: Schlüssel aus `Model/MaterialCatalog.Floors` (`oak`, `walnut`, `tile`, `slate`, `terrazzo`, `concrete`,
`carpet`; null = `floor`, Holz hell). Eine Bodenzone kann einen eigenen Belag haben (`material`, leer = wie der Raum).
Unbekannte Schlüssel (neuere Dateien) zeigt die App mit dem Standardbelag.
Zuordnung: der Raum, in dessen Polygon der Anker liegt. Wird ein Raum geteilt, behält der Teil mit dem Anker die Infos.
Verwaiste RoomInfos (Anker in keinem Raum) werden beim Speichern nicht mitgeschrieben (im Modell bleiben sie,
damit Rückgängig den Namen wiederherstellt). Liegen mehrere Anker in einem Raum (Räume verschmolzen), gewinnt der erste.
Eine RoomInfo entsteht erst, wenn der Nutzer einen Raum benennt; ihr Anker ist dann der Beschriftungspunkt.

## FloorZone (Bodenzone): das Herzstück für Stufen und Podeste

`FloorZone { id, polygon: [ {x,y} … ], heightOffset, material?, edgeStyle }`

- Polygon in Geschoss-Koordinaten, gegen den Uhrzeigersinn, einfach (nicht selbstüberschneidend).
- `heightOffset` in mm relativ zum Geschossboden: `+400` = Podest, `-300` = abgesenkte Sitzecke.
- Zonen liegen **in Listenreihenfolge übereinander**: Die spätere Zone gewinnt dort, wo sie eine frühere überdeckt.
  So entsteht ein Podest auf dem Podest, ohne Sonderfälle.
- Zonen dürfen Raumgrenzen überschreiten; im Mesh werden sie pro Raum gegen die Raumfläche geclippt
  (unter Wänden kein Boden).
- `edgeStyle`: `steps` (Standard) oder `wall` (senkrechte Kante, z. B. Brüstung) oder `ramp` (später; bis dahin wie `wall`).
  Maßgeblich ist der `edgeStyle` der Zone, der die höhere Seite einer Kante gehört.

### Effektive Bodenhöhe

`h(p) = heightOffset der obersten Zone, die p enthält, sonst 0`.

### Stufenerzeugung

An jeder Kante, an der sich `h` ändert, entsteht eine Kante mit Höhendifferenz `Δ`.
- `Δ ≤ maxRiser` (Einstellung, Standard 180 mm): eine senkrechte Stufenfläche.
- `Δ > maxRiser` und `edgeStyle = steps`: `n = ceil(Δ / maxRiser)` gleich hohe Stufen, jede mit Auftritt
  `tread` (Standard 280 mm), immer **in die tiefere Fläche hineingebaut**.
  Die Stufenhöhen werden auf ganze mm gerundet (`+400` → 133/134/133). Die Auftritte liegen als Bänder
  der Tiefe `k · tread` (k = 1 … n−1) entlang der Kante in der tieferen Fläche, Ecken auf Gehrung.
  Passt die Treppe dort nicht hin (tiefere Fläche schmaler als `(n−1) · tread`), liefert `FloorLayout` eine
  Warnung (`FloorWarning`, im Grundriss rot markiert) und es wird eine senkrechte Kante erzeugt.
- `edgeStyle = wall`: immer eine senkrechte Fläche.
- Liegt eine Fläche unter 0 direkt an einer Wand, bekommt sie dort eine Schürze bis 0 (sonst sähe man unter der Wand durch).

Umsetzung: `Hausplaner.Core.Geometry.FloorLayout` liefert pro Raum `RoomFloor` mit Höhenflächen (`FloorRegion`,
auch die erzeugten Auftritte mit `IsStep`), senkrechten Flächen (`Riser`, zeigen zur tieferen Seite) und Warnungen.
Daraus zeichnet die App den Grundriss und der `LevelMesher` die 3D-Böden.

### Beispiele

- Wohnzimmer 8 × 5 m, Podest 3 × 2 m in der Ecke, +170 mm → eine Stufe.
- Sitzgrube 3 × 3 m in der Mitte, −450 mm → drei Stufen nach innen. Bei negativer Zone liegt die tiefere
  Seite innen, also werden die Stufen in die Zone hineingebaut.
- Split-Level: Hälfte des Raums +600 mm mit `edgeStyle = wall`, plus separate Treppenzone.

## Stairs (Treppen, M6)

`Stair { id, path: [ {x,y} … ], width, floating? }`, gespeichert im **unteren** Geschoss; sie führt immer ins Geschoss direkt
darüber und überwindet `wallHeight + slabThickness` des unteren Geschosses.
- `path` = Lauflinie vom Antritt bis zur Austrittskante, 2–4 Punkte. Jeder innere Punkt ist ein quadratisches Podest von
  `width` × `width`, mittig auf dem Punkt: ein rechtwinkliger Knick oder – wenn beide Läufe in dieselbe Richtung gehen –
  ein Zwischenpodest einer geraden Treppe. Die Form (gerade/L/U/Z) wird aus den Knicken abgeleitet, nicht gespeichert.
- Bearbeiten (`StairLayout`): spiegeln (Knicke zur anderen Seite, an der Achse des ersten Laufs), umkehren (Antritt ↔
  Austritt), um 90° drehen, Zwischenpodest einfügen/entfernen (die Treppe wird um die Podesttiefe länger/kürzer, die
  Stufenzahl bleibt), Podest um ganze Auftritte verschieben (Lauf davor länger, Lauf danach kürzer – Stufenzahl bleibt;
  an einem Knick wandert der obere Teil der Treppe mit).
- `floating = true` (nur geschrieben, wenn wahr): freitragende Treppe – nur Trittstufen von 60 mm Dicke, kein
  Unterbau. Darunter bleibt Platz, z. B. für eine zweite Treppe. Im Grundriss ohne Füllung.
- Stufen (`Geometry/StairLayout`): Ein Lauf der Länge r (Segment minus halbe Podestbreite an jedem Knick) bekommt
  `round(r / tread)` gleich tiefe Auftritte (mindestens einen), jedes Podest zählt als eine Stufe. Steigungen
  `n = Auftritte + Podeste + 1`, Steigungshöhe `Höhe / n`. Ist sie größer als `maxRiser`, gibt es eine Warnung
  („Treppe zu kurz“). Das Werkzeug wählt die Länge des letzten Laufs so, dass sie passt.
- Der Treppengrundriss schneidet die Decke des unteren Geschosses und den Fußboden des oberen aus
  (Deckenöffnung; vereinfachend über die ganze Treppe).

## Roofs (Dächer)

`Roof { id, min: {x,y}, max: {x,y}, kind, pitch, ridgeAlongY, overhang, flip, kneeWall }`, gespeichert im Geschoss,
auf dessen Wänden es liegt.
- `min`/`max` = Traufrechteck, meist auf den Achsen der Außenwände (achsparallel, mindestens 1 × 1 m).
- `kind`: `gable` (Satteldach), `hip` (Walmdach), `shed` (Pultdach), `flat` (Flachdach).
- `pitch` 5–70° (Flachdach: ignoriert). `ridgeAlongY`: Satteldach-First parallel zur Y-Achse (sonst X; beim Anlegen
  entlang der längeren Seite); Pultdach: Gefälle entlang X (sonst Y), `flip` = tiefe Seite bei der größeren Koordinate.
- `overhang` 0–2000 mm (Standard 500) auf allen Seiten; `kneeWall` (Kniestock) hebt die Traufe über die Wandoberkante.
- Abgeleitet (`Geometry/RoofLayout`): Dachunterseite an der Traufe = `wallHeight + kneeWall`, steigt mit `tan(pitch)`
  nach innen; die Höhe an einem Punkt ist das Minimum der Dachflächen (Walmdach: Trapeze und Dreiecke, beim Quadrat
  eine Pyramide). Dachdicke 250 mm senkrecht zur Fläche, Flachdach 300 mm.
- Wände mit `toRoof` unter dem Dach: Oberkante = Dachunterseite (auch unterhalb der Wandhöhe, z. B. die Außenseite
  einer Traufwand); außerhalb des Dachs gilt die normale Wandhöhe.
- Vereinfachungen: nur Rechtecke (L-Häuser bekommen zwei Dächer, Verschneidungen werden nicht berechnet), keine Gauben,
  keine Dachfenster, keine Decke unter dem Dach.

## Furniture (Möbel)

`Furniture { id, type, x, y, rotation, width, depth, height }`
- `type`: Schlüssel des eingebauten Katalogs (`Model/FurnitureCatalog`, z. B. `sofa`, `double_bed`, `toilet`) oder
  `glb:Datei.glb` für ein importiertes Modell aus der Möbel-Bibliothek (`%APPDATA%/Hausplaner/moebel/`, für alle
  Projekte). Gespeichert wird nur der Dateiname; fehlt die Datei, erscheint eine Platzhalter-Kiste.
- `x`, `y` = Mitte der Grundfläche; `rotation` 0–359° gegen den Uhrzeigersinn. Ungedreht liegt die Breite entlang X,
  der Rücken zeigt nach +Y, die Vorderseite nach −Y.
- `width`/`depth`/`height` 10–20 000 mm. Eingebaute Formen werden aus Quadern auf diese Maße skaliert, importierte
  Modelle (glTF: Y oben, Vorderseite +Z) auf ihre Bounding Box gestreckt.
- `lining` („Vorwand (Leitungen)“, Kategorie Ausbau) ist eine Installations-Vorwand: ein verputzter Quader (im 3D mit
  dem Wandmaterial, im Grundriss wie eine Wand, nur heller), frei in Länge, Tiefe und Höhe, mit dem Rücken an die Wand
  gefangen wie ein Möbel. Für einen Vorbau über die ganze Wand stattdessen die Wand einseitig verdicken (`bias`).
- Ein Möbel steht auf der Bodenhöhe an seiner Mitte (Bodenzonen zählen mit, `FurnitureLayout.FloorHeightAt`).
- Wandfang (`FurniturePlacement.SnapToWall`): innerhalb von 400 mm einer Wandseite rückt das Möbel mit dem Rücken
  an die Wand und dreht sich entsprechend.

## Pipes (Leitungen)

`Pipe { id, kind, path: [ {x,y} … ] }` – eine reine Markierung zum Planen von Leitungswegen; kein 3D-Körper,
schneidet keine Wände.
- `kind`: `wastewater` (Abwasser), `water` (Trinkwasser), `heating` (Heizung), `electric` (Strom).
- `path` mit ≥ 2 Punkten = Leitung als Linienzug; mit genau **einem** Punkt = senkrechte Fall-/Steigleitung,
  die durch das Geschoss geht. Zwei gleiche Punkte direkt hintereinander sind ungültig.
- Die Geschosse direkt darüber und darunter zeigen die Leitungen blass an, damit man die Route dort fortsetzen kann.

## Gruppen und Zwischenablage (nicht gespeichert)

`ElementSet` (Core.Commands) ist eine Mehrfachauswahl eines Geschosses: Ids von Wänden, Öffnungen, Zonen, Treppen,
Dächern, Möbeln, Leitungen (Öffnungen auf ausgewählten Wänden gehören dazu). `MoveElementsCommand` verschiebt eine
Gruppe um ein Delta (Knoten der Wände; Raum-Anker nur für Räume, deren Wände alle dabei sind). `ElementClip` ist eine
losgelöste Kopie (Wände als Endpunkte + Vorlage, Öffnungen mit Wandindex, Raum-Metadaten);
`PasteElementsCommand` fügt sie versetzt in ein Geschoss ein, mit neuen Ids, danach normalisiert wie gezeichnete Wände;
`Pasted` liefert die eingefügten Elemente (nur Wandstücke auf eingefügten Strecken).

## Dateiformat

Endung `.hausplan`, Inhalt JSON (UTF-8 ohne BOM, eingerückt, Umlaute unmaskiert, damit Git-Diffs lesbar bleiben).
Geschrieben wird atomar (temporäre Datei, dann umbenennen). Beim Laden werden IDs und Verweise geprüft
(Fehler → verständliche Meldung) und der Wandgraph normalisiert. Öffnungen müssen auf eine vorhandene Wand
verweisen und gültige Maße haben.

```json
{
  "formatVersion": 1,
  "name": "Mein Haus",
  "settings": { "maxRiser": 180, "tread": 280, "gridSize": 100, "northAngle": 0 },
  "levels": [
    {
      "id": "l_eg", "name": "EG", "elevation": 0, "wallHeight": 2500, "slabThickness": 200,
      "nodes": [ { "id": "n1", "x": 0, "y": 0 }, { "id": "n2", "x": 8000, "y": 0 } ],
      "walls": [ { "id": "w1", "a": "n1", "b": "n2", "thickness": 240 } ],
      "openings": [],
      "floorZones": [
        { "id": "z1", "polygon": [ {"x":5000,"y":3000}, {"x":8000,"y":3000}, {"x":8000,"y":5000}, {"x":5000,"y":5000} ],
          "heightOffset": 170, "edgeStyle": "steps" }
      ],
      "roomInfos": [ { "id": "r1", "anchorX": 4000, "anchorY": 2500, "name": "Wohnzimmer", "floorMaterial": "oak" } ]
    }
  ]
}
```

Formatänderungen: `formatVersion` erhöhen, Migration `vN → vN+1` in `Serialization/Migrations`, Testdatei
der alten Version unter `tests/.../TestData/` ablegen.
