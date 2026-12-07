# ADR 0001: Natives Tool mit Godot 4 (.NET) und C#

- **Status:** angenommen
- **Datum:** 2026-12-07

## Kontext
Das Tool soll installierbar und nativ sein, sich spielerisch anfühlen und 2D-Grundriss sowie 3D-Ansicht bieten.
Der Entwickler kommt aus dem Microsoft-Umfeld (C#/.NET naheliegend).

## Entscheidung
Godot 4 in der .NET-Edition, ausschließlich C#. Fachlogik in einer separaten, engine-freien Bibliothek `Hausplaner.Core`.

Verworfen: WPF/Avalonia + 3D-Bibliothek (3D und Spielgefühl mühsam), Unity (Ballast, Lizenzrisiko),
Unreal (zu schwer), Tauri/Electron + Three.js (nicht wirklich nativ).

## Konsequenzen
+ 2D und 3D in einer Engine, gute Interaktivität, glTF-Export eingebaut, MIT-Lizenz, Export für Windows/macOS/Linux.
+ Core ist testbar und notfalls in eine andere Oberfläche übertragbar.
− Godot-.NET-Version und SDK-Version müssen zusammenpassen; Web-Export mit C# ist eingeschränkt (für uns egal).
− Klassische UI-Elemente (Panels, Eigenschaftslisten) sind in Godot etwas mehr Handarbeit als in WPF.
