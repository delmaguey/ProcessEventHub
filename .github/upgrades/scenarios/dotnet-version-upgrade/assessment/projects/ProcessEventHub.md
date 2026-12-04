# ProcessEventHub/ProcessEventHub.csproj

[← Back to the assessment index](../../assessment.md)

## Project Info

- **Current Target Framework:** net9.0
- **Proposed Target Framework:** net10.0
- **SDK-style**: True
- **Project Kind:** ClassLibrary
- **Dependencies**: 0
- **Dependants**: 0
- **Number of Files**: 2
- **Number of Files with Incidents**: 2
- **Lines of Code**: 94
- **Estimated LOC to modify**: 1+ (at least 1.1% of the project)

## Dependency Graph

Legend:
📦 SDK-style project
⚙️ Classic project

```mermaid
flowchart TB
    subgraph current["ProcessEventHub.csproj"]
        MAIN["<b>📦&nbsp;ProcessEventHub.csproj</b><br/><small>net9.0</small>"]
        click MAIN "../projects/ProcessEventHub.md"
    end

```

## API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 0 | High - Require code changes |
| 🟡 Source Incompatible | 1 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 0 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 113 |  |
| ***Total APIs Analyzed*** | ***114*** |  |

## NuGet Package Issues

| Package | Current Version | Suggested Version | Severity | Issue |
| :--- | :---: | :---: | :---: | :--- |
| Microsoft.Azure.WebJobs.Extensions.EventHubs | 6.5.5 | — | 🔴 Mandatory | La funcionalidad del paquete NuGet se incluye con la referencia del marco |
| Microsoft.NET.Sdk.Functions | 4.6.0 | Replace with new package Microsoft.Azure.Functions.Worker.Extensions.Http=3.3.0;Microsoft.Azure.Functions.Worker.Sdk=2.1.0;Microsoft.Azure.Functions.Worker=2.52.0 | 🟡 Potential | Se recomienda actualizar el paquete NuGet |

Every project affected by these packages, and the versions the repository settles on: [aggregate NuGet packages](../nuget/aggregate-packages.md).

