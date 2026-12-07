# Bedienkonzept

## Grundprinzip

Ein Fenster, links Werkzeugleiste, rechts Eigenschaften der Auswahl, Mitte die Arbeitsfläche.
**Tab** wechselt zwischen 2D-Grundriss und 3D-Ansicht (später optional geteilte Ansicht).
Geschoss-Umschalter oben (EG / OG / +).

## Werkzeuge (2D)

| Taste | Werkzeug | Verhalten |
|---|---|---|
| V | Auswählen | Klick wählt Wand/Zone/Öffnung/Raum; Ziehen verschiebt; Entf löscht; Doppelklick in einen Raum → Name bearbeiten |
| W | Wand | Klick-Klick-Klick zeichnet eine Wandkette; Doppelklick oder Esc beendet; Klick auf Startpunkt schließt |
| R | Raum | Rechteck aufziehen (oder zwei Ecken klicken) → vier Wände; schließt an bestehende Wände an |
| D | Tür | Klick auf Wand setzt Tür (Standard 885 × 2010 mm) |
| F | Fenster | Klick auf Wand setzt Fenster (Standard 1010 × 1260 mm, Brüstung 900 mm) |
| P | Podest/Bodenzone | Rechteck oder Polygon aufziehen; danach Höhe per Mausrad oder im Panel (+/− 10 mm, mit Shift 100 mm) |
| M | Messen | Abstand zwischen zwei Punkten anzeigen |

## Rückmeldung beim Zeichnen

- Live-Maße an der Wand, die gerade gezeichnet wird; Zahl eintippen + Enter setzt die Länge exakt
  (in Metern, Komma oder Punkt, z. B. `3,65`; Richtung = Richtung zum Mauszeiger). Beim Ziehen eines Knotens
  stehen die Längen der angeschlossenen Wände dran, beim Raum-Werkzeug Breite, Tiefe und Fläche.
- Fang an: Raster, Knoten, Wandmitte, Verlängerungen bestehender Wände, 0/45/90°. Fangpunkt wird markiert.
- **Alt** gedrückt halten: feiner Fang (10 mm) / Winkelfang aus.
- Räume erscheinen sofort als Fläche mit Name und m², sobald sie geschlossen sind.
- Bodenzonen werden nach Höhe eingefärbt (höher = heller), Stufenkanten als Linien angedeutet.

## Navigation

- 2D: Mausrad zoomt zum Cursor, mittlere Maustaste oder Leertaste+Ziehen verschiebt. **Pos1** zeigt den ganzen
  Grundriss (passiert auch nach dem Öffnen).
- 3D: Orbit mit rechter Maustaste, Verschieben mit mittlerer, Zoom per Rad. Später: Begehen (WASD).
- **F** im 3D: auf Auswahl fokussieren. **Pos1**: alles zeigen.

## Allgemein

- Strg+Z / Strg+Y: Rückgängig / Wiederholen (unbegrenzt innerhalb der Sitzung).
- Strg+N neu, Strg+O öffnen, Strg+S speichern, Strg+Umschalt+S unter neuem Namen. Autosave alle 2 Minuten
  (nur bei Änderungen) in `%APPDATA%/Hausplaner/autosave/<Dateiname>.hausplan`. Vor Neu/Öffnen/Beenden mit
  ungespeicherten Änderungen kommt eine Rückfrage. Eine `.hausplan`-Datei als Startargument wird direkt geöffnet.
- Esc bricht das laufende Werkzeug ab, zweites Esc wechselt zu Auswählen.
- Keine modalen Dialoge beim Zeichnen. Einstellungen nur im Eigenschaften-Panel.

## Optik

- Grundriss: helle, ruhige Fläche, Wände dunkel gefüllt, Räume pastellig, Schrift gut lesbar.
- 3D: weiches Licht, leichte Umgebungsverdeckung, Boden und Wände mit einfachen Materialien.
