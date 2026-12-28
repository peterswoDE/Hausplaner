using Godot;

namespace Hausplaner.App.Ui;

/// <summary>F1: overview of the keyboard shortcuts and mouse controls (docs/04-bedienkonzept.md).</summary>
public partial class HelpDialog : AcceptDialog
{
    private static readonly (string Group, (string Key, string What)[] Rows)[] Sections =
    [
        ("Werkzeuge", [
            ("V", "Auswählen, Ziehen verschiebt (Wände quer zu sich, Shift frei)"),
            ("W", "Wand – Klick-Klick-Klick, Doppelklick oder Esc beendet, Zahl + Enter = exakte Länge"),
            ("R", "Raum – Rechteck aufziehen"),
            ("P", "Podest / Bodenzone – Höhe per Mausrad (Shift ×10)"),
            ("D / F", "Tür / Fenster auf eine Wand setzen"),
            ("T", "Treppe – Antritt, Richtung, Klick davor = Podest, Enter fertig"),
            ("A", "Dach – Rechteck aufziehen, Doppelklick = über alles"),
            ("M", "Möbel – Q dreht 90°, Alt = ohne Wandfang"),
            ("I", "Leitung – Doppelklick auf einen Punkt = Fallrohr"),
            ("L", "Messen"),
            ("K", "Fluchten – Bezugswand, dann Wände auf ihre Linie"),
        ]),
        ("Bearbeiten", [
            ("Strg+Z / Strg+Y", "Rückgängig / Wiederholen"),
            ("Entf", "Auswahl löschen"),
            ("Rahmen / Shift+Klick", "Mehrere auswählen (Rahmen: was ganz darin liegt), Strg+A alles"),
            ("Strg+C / X / V", "Kopieren / Ausschneiden / am Mauszeiger einfügen (auch im anderen Geschoss)"),
            ("Strg+D", "Auswahl duplizieren"),
            ("Q / Shift+Q", "Ausgewähltes Möbel um 90° drehen"),
            ("Doppelklick in Raum", "Raumname bearbeiten"),
            ("Esc", "Werkzeug abbrechen, zweimal: Auswählen"),
            ("Alt (halten)", "Feiner Fang (10 mm), kein Winkelfang"),
        ]),
        ("Ansicht", [
            ("Tab", "Grundriss ↔ 3D"),
            ("Bild↑ / Bild↓", "Geschoss wechseln"),
            ("Pos1", "Alles zeigen"),
            ("Mausrad / mittlere Taste", "Zoomen / Verschieben (2D auch Leertaste + Ziehen)"),
            ("Rechte Maustaste (3D)", "Drehen"),
            ("F (3D)", "Auf die Auswahl schauen"),
            ("G", "Begehen – W/A/S/D gehen, Shift schneller, Esc beendet"),
        ]),
        ("Datei", [
            ("Strg+N / Strg+O", "Neu / Öffnen"),
            ("Strg+S", "Speichern (Strg+Umschalt+S: unter neuem Namen)"),
            ("F1", "Diese Übersicht"),
        ]),
    ];

    public override void _Ready()
    {
        Title = "Tastenkürzel";
        OkButtonText = "Schließen";
        var text = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false,
            CustomMinimumSize = new Vector2(640, 0), SelectionEnabled = true,
        };
        var b = new System.Text.StringBuilder();
        foreach (var (group, rows) in Sections)
        {
            b.Append($"[b]{group}[/b]\n[table=2]");
            foreach (var (key, what) in rows)
                b.Append($"[cell padding=0,2,16,2][code]{key}[/code][/cell][cell padding=0,2,0,2]{what}[/cell]");
            b.Append("[/table]\n\n");
        }
        b.Append("[i]Ausführlich: docs/04-bedienkonzept.md im Projektordner.[/i]");
        text.Text = b.ToString();
        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(680, 520), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        text.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        scroll.AddChild(text);
        AddChild(scroll);
    }
}
