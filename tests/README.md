# Tests

`Hausplaner.Core.Tests` (xUnit, `net8.0`) wurde in M0 so erzeugt:

```powershell
dotnet new xunit -n Hausplaner.Core.Tests -o tests/Hausplaner.Core.Tests
dotnet add tests/Hausplaner.Core.Tests reference core/Hausplaner.Core.csproj
```

Das xUnit-Template eines neueren .NET-SDKs setzt ggf. ein neueres Zielframework; im `.csproj` auf `net8.0`
zurückgesetzt, damit es zu Core und Godot-Projekt passt.

Ausführen: `dotnet test tests/Hausplaner.Core.Tests`

Testdaten (alte Dateiformat-Versionen usw.) unter `tests/Hausplaner.Core.Tests/TestData/`.
