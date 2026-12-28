# Bedienkonzept

## Grundprinzip

Ein Fenster, links Werkzeugleiste, rechts Eigenschaften der Auswahl, Mitte die Arbeitsfläche.
**Tab** wechselt zwischen 2D-Grundriss und 3D-Ansicht (später optional geteilte Ansicht).
Geschoss-Umschalter oben (KG / EG / OG / „+ oben“ / „+ Keller“), **Bild↑/Bild↓** wechseln das Geschoss. „+ oben“
legt ein Geschoss oben an, „+ Keller“ eines unter dem untersten (KG, 2. KG …); beide übernehmen die Außenwände und die
tragenden Wände des Nachbargeschosses. Das Erdgeschoss bleibt immer auf ±0 (dort liegt das Gelände). Das Geschoss darunter ist blass zu sehen (Wandumrisse), Treppen von unten erscheinen
als gestrichelte Deckenöffnung. Ohne Auswahl zeigt das Panel Name, Raumhöhe und Deckenstärke des Geschosses
(darüberliegende rücken automatisch mit, bei Kellern rücken die darunterliegenden) und „Geschoss löschen“. Rückgängig auf einem anderen Geschoss wechselt dorthin.
Tragende Wände sind dunkel, nicht tragende heller; umschaltbar im Panel („Tragende Wand“).

## Werkzeuge (2D)

| Taste | Werkzeug | Verhalten |
|---|---|---|
| V | Auswählen | Klick wählt Knoten/Öffnung/Wand/Möbel/Treppe/Dach/Zone/Raum (in dieser Reihenfolge); Ziehen verschiebt (Zonen im Raster; Wände nur parallel, quer zu sich selbst – Shift = frei; „Fixiert“ im Panel sperrt eine Wand samt Endpunkten, Schloss-Symbol im Plan; „Winkel zur Nachbarwand“ im Panel dreht die Wand um den Knoten an der Nachbarwand, ohne Nachbarwand gilt die Richtung, 0° = nach rechts); Entf löscht; Doppelklick in einen Raum (auch auf einer Zone) → Name bearbeiten |
| V (mehrere) | Mehrfachauswahl | Rahmen auf freier Fläche (oder in einem Raum) aufziehen wählt alles, was ganz darin liegt (Wände mit ihren Öffnungen, Podeste, Treppen, Dächer, Möbel, Leitungen); Shift+Klick nimmt ein Element dazu oder heraus, Shift+Rahmen ergänzt. Ziehen an einem ausgewählten Element verschiebt alle (10-cm-Raster, Alt 1 cm; Wände außerhalb der Auswahl, die an verschobenen Wänden hängen, werden mitgezogen; fixierte Wände blockieren). Strg+A wählt alles im Geschoss, Entf löscht, Esc hebt auf. Panel: Kopieren, Duplizieren, „In anderes Geschoss kopieren“ (gleiche Stelle, z. B. Bad über Bad), Löschen |
| W | Wand | Klick-Klick-Klick zeichnet eine Wandkette; Doppelklick oder Esc beendet; Klick auf Startpunkt schließt |
| R | Raum | Rechteck aufziehen (oder zwei Ecken klicken) → vier Wände; schließt an bestehende Wände an |
| D | Tür | Klick auf Wand setzt Tür, Durchgang oder Garagentor (Art und Format im Panel, Standard 885 × 2010 mm; Tor 2500 × 2125 mm, Paneele auf der Seite des Mauszeigers); Vorschau unter dem Mauszeiger, rastet in der Wandmitte ein, Abstände zu den Wänden stehen dran; rot = passt nicht. Aufschlag zur Seite des Mauszeigers; Aufschlag/Anschlag im Panel umschaltbar, dort auch Tür ↔ Durchgang, Türart (Drehtür, Doppeltür, Schiebetür vor/in der Wand, Pendeltür; bei Schiebetüren heißt „Anschlag“ „Parkseite“) und „Mit Glaseinsatz“ |
| F | Fenster | Klick auf Wand setzt Fenster (Standard 1010 × 1260 mm, Brüstung 900 mm); Breite, Höhe, Brüstung im Panel. Ausgewählte Öffnungen lassen sich mit V entlang der Wand ziehen |
| P | Podest/Bodenzone | Rechteck aufziehen oder Eckpunkte klicken (schließen: erster Punkt, Doppelklick oder Enter; Rücktaste nimmt den letzten Punkt zurück). Neue Zonen starten mit der zuletzt gewählten Höhe (anfangs +170 mm) und sind danach ausgewählt. Höhe per Mausrad über der ausgewählten Zone (±10 mm, mit Shift ±100 mm; eine Raddrehfolge = ein Rückgängig-Schritt) oder im Panel, dort auch Kante: Stufen / senkrechte Kante |
| T | Treppe | Antritt klicken, Richtung mit der Maus; die Länge ergibt sich aus Stufenhöhe und Auftritt. Klick am Treppenende setzt eine gerade Treppe; Klick davor setzt dort ein Podest (markiert „Podest hier“, bis zu zwei: L, U), Enter fertig, Rücktaste nimmt das letzte Podest zurück. Im Grundriss mit Stufen, Lauflinie, Pfeil nach oben und „15 × 180 mm“ |
| A | Dach | Rechteck über die Außenwände aufziehen (Fang wie beim Raum) oder Doppelklick → Dach über alle Wände des Geschosses. Form und Neigung wie beim zuletzt angelegten/bearbeiteten Dach (anfangs Satteldach 35°), danach ausgewählt. Die Wände auf der Traufe bekommen „Bis unters Dach“. Im Grundriss: Dachkante gestrichelt, First/Grate durchgezogen, „Satteldach 35°“ darüber, beim Pultdach ein Gefällepfeil. Mit V: an First/Grat (Flach-/Pultdach: Mitte) ziehen verschiebt, an der Dachkante ziehen ändert die Größe. Panel: Form, Neigung, Dachüberstand, Kniestock, „First drehen“, „Gefälle umkehren“; bei Wänden die Checkbox „Bis unters Dach“ |
| M | Möbel | Rechts erscheint die Möbel-Bibliothek (Wohnen, Essen, Schlafen, Arbeiten, Küche, Bad, Eigene Modelle). Eintrag anklicken, dann im Grundriss klicken (mehrfach möglich) – oder Eintrag in den Grundriss ziehen. Nahe einer Wand dreht sich das Möbel mit dem Rücken zur Wand (Alt = frei), sonst Rasterfang. Q dreht die Vorschau um 90°. „Eigenes Modell importieren …“ kopiert eine `.glb` in die Möbel-Bibliothek. Mit V: Ziehen verschiebt (mit Wandfang), Q / Shift+Q dreht um 90°, Mausrad über dem ausgewählten Möbel dreht um 15° (Shift 1°, eine Raddrehfolge = ein Rückgängig-Schritt), Strg+D dupliziert. Panel: Breite, Tiefe, Höhe, Drehung, „90° drehen“, „Originalgröße“ |
| K | Fluchten | Bezugswand anklicken (ihre Linie erscheint gestrichelt), dann jede Wand, die auf diese Linie soll: deren Endpunkte rücken senkrecht auf die Linie, angeschlossene Wände gehen mit (gegen kleine Versätze und Knicke). Esc wählt eine neue Bezugswand |
| I | Leitung | Art im Panel wählen (Abwasser braun, Trinkwasser blau, Heizung rot, Strom gelb). Punkte klicken; den letzten Punkt nochmal klicken, Enter oder Rechtsklick beendet die Leitung, Rücktaste nimmt den letzten Punkt zurück. Einen einzelnen Punkt doppelt klicken setzt eine Fall-/Steigleitung (Kreis mit Kreuz). Fängt auch an Leitungspunkten des Geschosses darüber und darunter, die dort blass gestrichelt zu sehen sind. Mit V: Ziehen verschiebt (Raster), Panel ändert die Art, Entf löscht. Nur Markierung, kein 3D |
| L | Messen | Zwei Punkte klicken (Fang wie beim Zeichnen): Abstand, Winkel und Δx/Δy werden angezeigt und bleiben bis zur nächsten Messung stehen; ändert nichts am Plan |

## Einstellungen für neue Elemente

Ist ein Werkzeug aktiv und nichts ausgewählt, zeigt das Panel rechts seine Einstellungen für das nächste Element
(beim Werkzeugwechsel wird die Auswahl aufgehoben):
- **Wand/Raum:** Wanddicke, drei Vorgabe-Schaltflächen (Standard 24 / 11,5 / 36,5 cm; mit ✎ anpassbar, gespeichert in
  `%APPDATA%/Hausplaner/einstellungen.json` für alle Projekte; ab 17,5 cm gilt die Vorgabe als tragend), „Tragende
  Wand“ und die Lage zur Linie: beim Wand-Werkzeug mittig / links / rechts der Zeichenlinie (in Zeichenrichtung), beim
  Raum-Werkzeug „Wände mittig“, „Rechteck = Außenkante“ oder „Rechteck = Innenkante“. Bei einer ausgewählten Wand
  zeigt ein Pfeil auf der (gestrichelten) Achse die Richtung, die Lage heißt dort links/rechts der Achse.
- **Tür:** Art (Tür, Durchgang, Garagentor), Format (Rohbaumaße 63,5–113,5 × 201/213,5 cm, Tore 237,5 × 200 bis
  500 × 212,5 cm) oder eigene Breite/Höhe.
- **Ausgewählte Elemente** haben zusätzlich: Raum „Bodenbelag“, Podest „Belag wie der Raum“ oder ein eigener, Wand
  „Oberfläche (3D)“ (Putz weiß/sand/grau, Klinker, Sichtbeton, Holzverschalung). Ohne Auswahl im Auswählen-Werkzeug:
  Geschoss-Einstellungen und „Nordrichtung (ganzes Haus)“ in Grad gegen den Uhrzeigersinn; der Nordpfeil steht oben
  rechts im Grundriss (auch im Export).
- **Fenster:** Breite, Höhe, Brüstung. **Podest:** Höhe und Kante. **Wand:** zusätzlich „Einseitig dicker“: Maß eingeben, „Links“/„Rechts“ (zur Pfeilrichtung) macht die Wand nur auf dieser Seite dicker (negativ: dünner). **Vorwand:** im Möbel-Katalog unter „Ausbau“. **Treppe:** Breite, „Freitragend (nur Stufen)“, Spiegeln / Umkehren / Drehen, „Zwischenpodest einfügen“ (gerade Treppe), je Podest „nach Stufe n“ zum Verschieben, ✕ entfernt ein Zwischenpodest. **Dach:** Form und Neigung.
- Wird eine ausgewählte Tür/ein Fenster/ein Dach geändert, gilt das auch als Vorgabe für das nächste.

## Rückmeldung beim Zeichnen

- Live-Maße an der Wand, die gerade gezeichnet wird; Zahl eintippen + Enter setzt die Länge exakt
  (in Metern, Komma oder Punkt, z. B. `3,65`; Richtung = Richtung zum Mauszeiger). Beim Ziehen eines Knotens
  stehen die Längen der angeschlossenen Wände dran, beim Raum-Werkzeug Breite, Tiefe und Fläche.
- Fang an: Raster, Knoten, Wandmitte, Verlängerungen bestehender Wände, 0/45/90°. Fangpunkt wird markiert.
- **Alt** gedrückt halten: feiner Fang (10 mm) / Winkelfang aus.
- Räume erscheinen sofort als Fläche mit Name und m², sobald sie geschlossen sind.
- Bodenzonen werden nach Höhe eingefärbt (höher = heller, tiefer = dunkler), Stufenkanten als Linien angedeutet,
  die Höhe steht als Etikett (`+17 cm`) in der Zone. Passen Stufen nicht, erscheint ein rotes Ausrufezeichen;
  bei ausgewählter Zone steht die Meldung daneben und im Panel.

## Navigation

- 2D: Mausrad zoomt zum Cursor, mittlere Maustaste oder Leertaste+Ziehen verschiebt. **Pos1** zeigt den ganzen
  Grundriss (passiert auch nach dem Öffnen).
- 3D: Orbit mit rechter Maustaste, Verschieben mit mittlerer, Zoom per Rad.
- **Sonne** (nur im 3D, Geschossleiste): Monat und Uhrzeit (4–22 Uhr, Sommerzeit April–Oktober) stellen den
  Sonnenstand für Mitteldeutschland ein; morgens und abends warmes Licht und lange Schatten, nachts dunkel.
- **Begehen (G** oder Knopf „Begehen“ in der Geschossleiste, wechselt bei Bedarf ins 3D): Ich-Perspektive in
  1,65 m Augenhöhe. Start im ausgewählten Raum bzw. unter dem Orbit-Mittelpunkt, sonst im größten Raum des aktiven
  Geschosses. Die Maus wird eingefangen und schaut, **W/A/S/D** oder Pfeiltasten gehen (1,4 m/s), **Shift** läuft
  (3,2 m/s). Wände halten auf (man gleitet an ihnen entlang), Türen, Durchgänge und Tore lassen durch (Türblätter
  bleiben gezeichnet, man geht hindurch), Stufen, Podeste bis 40 cm und Treppen werden hinaufgestiegen, man kann ins
  nächste Geschoss gehen. „Dach ab“ ist dabei aus. **Esc**, **G**, **Pos1** oder **Tab** beenden; die Orbit-Kamera
  schaut danach auf die Stelle. Geometrie: `Core.Geometry.WalkSpace`.
- **F** im 3D: auf Auswahl fokussieren. **Pos1**: alles zeigen.

## Maße und Flächen

- **Maße** (Knopf in der Geschossleiste, nur im Grundriss, Zustand wird gemerkt): automatische Maßketten auf allen
  vier Seiten des Hauses, von innen nach außen: Öffnungen (Fenster, Türen, Tore in den Außenwänden, die zu dieser
  Seite zeigen), Versprünge der Fassade, Gesamtlänge. Ketten, die nur die Gesamtlänge wiederholen, entfallen.
  Architekturstriche (45°), Zahlen in Metern (`3,65`, ungerade Millimeter mit dritter Stelle: `1,678`), senkrechte
  Ketten von unten lesbar; passt eine Zahl nicht zwischen ihre Striche, fehlt sie. Rechteckige Räume zeigen unter der
  Fläche ihr lichtes Maß (`4,76 × 3,76`). Alles erscheint auch im PDF/PNG-Export. Geometrie:
  `Core.Geometry.PlanDimensions`.
- **Flächen:** Ohne Auswahl im Auswählen-Werkzeug listet das Panel die Wohnfläche des Geschosses mit allen Räumen
  und, bei mehreren Geschossen, die Summe fürs ganze Haus je Geschoss (Netto-Grundfläche bis zur Wand, ohne Abzug
  für Dachschrägen).

## Allgemein

- Strg+Z / Strg+Y: Rückgängig / Wiederholen (unbegrenzt innerhalb der Sitzung).
- **Kopieren:** Strg+C kopiert die Auswahl (ein Element oder mehrere; Öffnungen nur mit ihrer Wand, Raumnamen mit
  Räumen, deren Wände alle kopiert sind), Strg+X schneidet aus, Strg+V fügt mit der Mitte am Mauszeiger ein (auch in
  einem anderen Geschoss oder nachdem das Original geändert wurde), Strg+D dupliziert 1 m nach rechts unten (beim
  einzelnen Möbel 20 cm). Das Eingefügte ist danach ausgewählt und kann gleich gezogen werden. Eingefügte Wände
  verbinden sich mit bestehenden wie gezeichnete.
- **F1** (oder „Tastenkürzel (F1)“ in der Werkzeugleiste): Übersicht aller Tasten und Mausbefehle.
- **Zuletzt geöffnet** (Werkzeugleiste unter „Datei“): die letzten 8 geöffneten oder gespeicherten Projekte
  (gespeichert in `einstellungen.json`); eine nicht mehr vorhandene Datei wird mit Hinweis aus der Liste entfernt.
- Strg+N neu, Strg+O öffnen, Strg+S speichern, Strg+Umschalt+S unter neuem Namen. Autosave alle 2 Minuten
  (nur bei Änderungen) in `%APPDATA%/Hausplaner/autosave/<Dateiname>.hausplan`. Vor Neu/Öffnen/Beenden mit
  ungespeicherten Änderungen kommt eine Rückfrage. Eine `.hausplan`-Datei als Startargument wird direkt geöffnet.
- **Exportieren …** (Werkzeugleiste unter „Datei“, siehe `06-rendering.md`): Grundriss des aktiven Geschosses
  als PDF oder PNG, 3D-Modell als `.glb`, 3D-Ansicht als Bild (3840 px breit), Bild + Tiefenbild + Kamera für
  KI-Renderings. Nach dem Export zeigt ein Hinweis den Pfad, mit „Im Ordner zeigen“.
- Esc bricht das laufende Werkzeug ab, zweites Esc wechselt zu Auswählen.
- Keine modalen Dialoge beim Zeichnen. Einstellungen nur im Eigenschaften-Panel.

## Optik

- Grundriss: helle, ruhige Fläche, Wände dunkel gefüllt, Räume pastellig, Schrift gut lesbar.
- 3D: weiches Licht, leichte Umgebungsverdeckung, Boden und Wände mit einfachen Materialien.
