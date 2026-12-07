# ADR 0003: Giebelwände als Wandeigenschaft „Bis unters Dach“

- **Status:** angenommen
- **Datum:** 2026-12-07

## Kontext
Unter einem Satteldach müssen die Stirnwände bis zum First reichen (Giebeldreieck), beim Pultdach die hohe Seite,
bei einem Kniestock alle Traufwände. Das soll automatisch passieren, aber änderbar bleiben. Möglich wären eigene
Giebel-Objekte (Dreieck/Trapez über der Wand) oder eine Eigenschaft der Wand.

## Entscheidung
Wände bekommen `toRoof` („Bis unters Dach“). Unter einem Dach ihres Geschosses folgt ihre Oberkante der Dachunterseite;
außerhalb gilt die normale Wandhöhe. Beim Anlegen eines Dachs wird `toRoof` für die Wände auf dem Traufrechteck gesetzt,
im Panel lässt es sich pro Wand an- und abschalten. Die Form ergibt sich beim Meshen, gespeichert wird nur das Flag.

## Konsequenzen
- Verschiebt man eine Wand oder das Dach, passt sich der Giebel von selbst an; nichts kann auseinanderlaufen.
- Kein eigenes Auswählen/Löschen von Giebeln: „löschen“ = Häkchen weg.
- Öffnungen im Giebel funktionieren wie in jeder Wand (z. B. ein Fenster über der Wandhöhe).
- Wände, die nur teilweise unter einem Dach liegen, bekommen eine Stufe an der Dachkante.
