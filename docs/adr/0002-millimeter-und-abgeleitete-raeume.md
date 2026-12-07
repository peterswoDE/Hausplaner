# ADR 0002: Ganzzahlige Millimeter, Räume aus dem Wandgraph abgeleitet

- **Status:** angenommen
- **Datum:** 2026-12-07

## Kontext
Gleitkomma führt bei Fangen, Schnittpunkten und Vergleichen zu Rundungsfehlern. Räume separat zu zeichnen
führt zu Inkonsistenzen zwischen Wänden und Räumen.

## Entscheidung
Alle Modellkoordinaten sind ganze Millimeter. Räume werden immer aus geschlossenen Wandzyklen berechnet;
gespeichert werden nur Raum-Metadaten mit Ankerpunkt. Höhenunterschiede im Raum werden über
geordnete Bodenzonen (`FloorZone`) modelliert.

## Konsequenzen
+ Robuste Geometrie, exakte Vergleiche, lesbare Dateien.
+ Podeste, Stufen, Sitzgruben und Split-Level ohne Sonderlogik.
− Schnittpunkte schräger Wände müssen gerundet werden (auf 1 mm; dokumentiert in `Geometry`).
− Zuordnung der Raum-Metadaten über Anker kann bei starken Umbauten „springen“; akzeptiert.
