# ToDo – Wünsche und Fehler aus dem Praxistest

Gesammelt am 07.12.2026 nach dem ersten Ausprobieren. Reihenfolge = Abarbeitungsreihenfolge (erst Fehler, dann
kleine Bedien-Verbesserungen, dann größere Funktionen). Erledigtes wird abgehakt; größere Punkte wandern bei Bedarf
in `05-roadmap.md`.

## Fehler

- [x] **Gerade Treppe:** Beim Setzen einer geraden Treppe entsteht immer eine Ecke (L); gerade Treppen sind nicht möglich.
- [x] **Wände wieder verbinden:** Eine Wand, die von einer einmündenden Wand (T-Stoß) geteilt wurde, bleibt geteilt,
      wenn die einmündende Wand wieder gelöscht wird. Erwartet: die beiden Teilstücke werden wieder eine Wand.
- [x] **Außenwände ins nächste Geschoss:** Beim Anlegen eines Geschosses werden die Außenwände nicht wie geplant
      übernommen.
- [x] **Wände verschiedener Dicke:** Treffen Wände mit unterschiedlicher Dicke aufeinander, rasten sie nur an der
      Achse (Mitte) ein; die Außenkanten haben einen Versatz. Erwartet: bündige Außenkante möglich.

## Bedienung

- [x] **Wandstärken-Vorgaben einstellbar:** dickere Wände planen können, eigene Standardwerte festlegen,
      eine dritte Vorgabe-Schaltfläche (z. B. 36,5 cm).
- [x] **Einstellungen vor dem Setzen:** Bei aktivem Werkzeug (Tür, Fenster, Treppe, Podest …) die Maße für neue
      Elemente im Panel einstellen können (z. B. Türformat), bevor man klickt.
- [x] **Wände fixieren:** Wände als „fix“ markieren, damit sie nicht versehentlich verschoben werden.
- [x] **Wände in Achsrichtung verschieben:** Wand nur senkrecht zu sich selbst (bzw. nur in X oder Y) verschieben,
      ohne dass sie verkippt.
- [x] **Winkel zwischen Wänden einstellen:** Winkel einer Wand zur Nachbarwand im Panel eingeben.
- [x] **Starre Linie:** (als Werkzeug „Fluchten“, K) Werkzeug, um zwei getrennte Wände auf eine gemeinsame Flucht zu bringen (keine
      Versätze/Knicke).

## Neue Funktionen

- [x] **Mess-Werkzeug (L):** Abstand zwischen zwei Punkten anzeigen (mit Fang).
- [x] **Tore:** Garagentore (Sektionaltor, breite Öffnung) als Öffnungsart.
- [x] **Keller:** Geschoss unterhalb des Erdgeschosses anlegen (Elevation < 0, im Gelände).
- [x] **Freitragende Treppen:** Treppen ohne Unterbau (Stufen an der Wand / schwebend), damit man mehrere
      übereinander bauen kann.
- [x] **Leitungen:** Leitungen (z. B. Abwasser) markieren; sie werden im Geschoss darüber angedeutet, um
      Wasserwege zu planen.
- [x] **Mehr Türarten:** Doppeltür, Schiebetür vor der Wand, Schiebetür in der Wand, Pendeltür, Glaseinsatz.
- [x] **Treppen bearbeiten:** Spiegeln, Umkehren, Drehen, Zwischenpodest einfügen/entfernen, Podest verschieben.
- [x] **Maßketten:** automatische Außenbemaßung (Öffnungen, Versprünge, Gesamtmaß) und lichte Raummaße, im Plan
      und im Export, umschaltbar („Maße“).
- [x] **Flächenübersicht:** Wohnfläche je Raum, Geschoss und ganzes Haus im Panel.
- [x] **Zuletzt geöffnet** und **Tastenkürzel-Übersicht (F1)**.
- [x] **Mehrfachauswahl:** Rahmen, Shift+Klick, Strg+A; gemeinsam verschieben, löschen; Kopieren/Einfügen
      (Strg+C/X/V/D), auch in ein anderes Geschoss.
- [x] **Vorbauten für Leitungen:** Wand einseitig verdicken; Vorwand-Element (Länge, Tiefe, Höhe frei) im Katalog.
