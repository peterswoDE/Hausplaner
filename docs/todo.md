# ToDo – Wünsche und Fehler aus dem Praxistest

Gesammelt am 07.12.2026 nach dem ersten Ausprobieren. Reihenfolge = Abarbeitungsreihenfolge (erst Fehler, dann
kleine Bedien-Verbesserungen, dann größere Funktionen). Erledigtes wird abgehakt; größere Punkte wandern bei Bedarf
in `05-roadmap.md`.

## Fehler

- [ ] **Gerade Treppe:** Beim Setzen einer geraden Treppe entsteht immer eine Ecke (L); gerade Treppen sind nicht möglich.
- [ ] **Wände wieder verbinden:** Eine Wand, die von einer einmündenden Wand (T-Stoß) geteilt wurde, bleibt geteilt,
      wenn die einmündende Wand wieder gelöscht wird. Erwartet: die beiden Teilstücke werden wieder eine Wand.
- [ ] **Außenwände ins nächste Geschoss:** Beim Anlegen eines Geschosses werden die Außenwände nicht wie geplant
      übernommen.
- [ ] **Wände verschiedener Dicke:** Treffen Wände mit unterschiedlicher Dicke aufeinander, rasten sie nur an der
      Achse (Mitte) ein; die Außenkanten haben einen Versatz. Erwartet: bündige Außenkante möglich.

## Bedienung

- [ ] **Wandstärken-Vorgaben einstellbar:** dickere Wände planen können, eigene Standardwerte festlegen,
      eine dritte Vorgabe-Schaltfläche (z. B. 36,5 cm).
- [ ] **Einstellungen vor dem Setzen:** Bei aktivem Werkzeug (Tür, Fenster, Treppe, Podest …) die Maße für neue
      Elemente im Panel einstellen können (z. B. Türformat), bevor man klickt.
- [ ] **Wände fixieren:** Wände als „fix“ markieren, damit sie nicht versehentlich verschoben werden.
- [ ] **Wände in Achsrichtung verschieben:** Wand nur senkrecht zu sich selbst (bzw. nur in X oder Y) verschieben,
      ohne dass sie verkippt.
- [ ] **Winkel zwischen Wänden einstellen:** Winkel einer Wand zur Nachbarwand im Panel eingeben.
- [ ] **Starre Linie:** Werkzeug, um zwei getrennte Wände auf eine gemeinsame Flucht zu bringen (keine
      Versätze/Knicke).

## Neue Funktionen

- [ ] **Mess-Werkzeug (L):** Abstand zwischen zwei Punkten anzeigen (mit Fang).
- [ ] **Tore:** Garagentore (Sektionaltor, breite Öffnung) als Öffnungsart.
- [ ] **Keller:** Geschoss unterhalb des Erdgeschosses anlegen (Elevation < 0, im Gelände).
- [ ] **Freitragende Treppen:** Treppen ohne Unterbau (Stufen an der Wand / schwebend), damit man mehrere
      übereinander bauen kann.
- [ ] **Leitungen:** Leitungen (z. B. Abwasser) markieren; sie werden im Geschoss darüber angedeutet, um
      Wasserwege zu planen.
