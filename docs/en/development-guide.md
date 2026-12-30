# ForgeMind Development Guide

For developers who want to extend ForgeMind: how to build, debug, add MCP tools, add engine adapters and run tests. This document is written against the real code in the **public slice** (`OpenSource\`, `UEProject\`, `tests\`).

## 1. Project Overview

| Project | Responsibility |
|---|---|
| `OpenSource\ForgeMindServer` | MCP server host: 4 built-in tools, starts the TCP bridge, loads plugins |
| `OpenSource\ForgeMind.OfflineEngineKit` | Plugin: engine / project / project_files / switch_version / launch / build / editor tools |
| `OpenSource\ForgeMind.Assets` | Plugin: asset tool (offline `.uasset` reading) |
| `OpenSource\ForgeMind.Knowledge` | Plugin: knowledge tool (knowledge retrieval) |
| `OpenSource\ForgeMind.Candela` | Plugin: candela tool (Candela local translation model, CPU only; inspect / tokenize / translate) |
| `OpenSource\ForgeMind.Candela.Core` | Shared class library: BPE tokenizer, corpus storage, model package format, CPU feature detection (referenced by the Candela plugin and the `Tools/Wick` trainer) |
| `OpenSource\ForgeMind.EngineScanner` | Command-line scanner: enumerates engines and packages `.spk` |
| `OpenSource\ForgeMind.Scan` / `.Scan.Abstractions` / `.Scan.Unreal` | Scan index: abstractions, packaging, UE implementation (DocumentEngine) |
| `OpenSource\ForgeMind.Speedy` | SPK packing format (high-performance pack files) |
| `tests\ForgeMind.PublicTests` | Public unit tests (no engine dependency) |
| `tests\ForgeMind.SpkTool` | SPK reading / class and function queries / name resolution arbitration / offline DSL→IR dump command line (references `Commercial\ForgeMind.Dsl`, which is missing from the public slice, so it cannot be built standalone) |
| `tests\ForgeMindServerTest` | Server integration tests (requires the UE editor) |
| `UEProject\ForgeMind_5_0` | Sample UE project (5.0–5.9) |

## 2. Building

```powershell
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# Plugin and library projects: see §3 of contributing.md (do not build the whole ForgeMind.sln directly; it contains commercial project references)
```

- Host entry point: `OpenSource\ForgeMindServer\Program.cs` (HTTP resident on `127.0.0.1:8765` by default, `--stdio` to switch, `--port` / `FORGEMIND_PORT` to override the port).
- Logging: `LogManager`; tools return `ToolResult` (success / failure with a message).

## 3. Plugin Mechanism and Adding MCP Tools

The host only bundles 4 tools: `settings`, `get_task_result`, `list_executing_tasks`, `cleanup_tasks`. All other tools are injected by **plugins in the plugins directory**:

- Plugins directory: `<host directory>\plugins\` (overridable through the `FORGEMIND_PLUGINS_DIR` environment variable).
- Plugin package layout: `plugins\<plugin-name>\` holds the main DLL + same-named `.manifest.json` + dependencies; loose DLLs in the root directory (manual drop-in) are also supported.
- Host `PluginLoader` scans plugins → `PluginContext` injects (tool table, engine registry, bridge) → the plugin's `OnLoad` calls `RegisterTool` to register tools.
- Plugin integrity: `PluginIntegrityVerifier` / `PluginSigningKeys` handle plugin manifest and signature verification; trusted plugins can extend services through ServiceOverride (see §7).

To add an MCP tool:

1. Implement the `ITool` contract (`OpenSource\ForgeMindServer\Compat\ITool.cs`):
   - `Name` / `DisplayName`: tool name and display name;
   - `Description`: the description shown to AI clients;
   - `GetParameterSchema()`: a JSON Schema-style parameter declaration;
   - `Execute(Guid callerId, Dictionary<string, object> parameters)`: returns `ToolResult`.
2. Create a plugin project (or add to an existing plugin such as OfflineEngineKit), write an `IPlugin` implementation and call `RegisterTool` in `OnLoad`.
3. Place a same-named `.manifest.json` in the same directory (plugin description / dependency declaration).
4. When engine-side capabilities are needed, send bridge commands and implement the command handler on the adapter side (see §5).
5. Write test cases (§6) and update `tools-reference.md`.

## 4. Adding an Engine Adapter

ForgeMind uses "adapters" to carry engine-specific logic; a new engine follows the same bridge protocol (4-byte length prefix + JSON envelope, see `api-reference.md`):

1. Implement the bridge client: read `%USERPROFILE%\.forgemind\bridge.json` to complete discovery and authentication, then connect → handshake → message loop.
2. Register whitelist handlers by command name; all commands execute on the engine main thread (the corresponding UE game thread).
3. Implement engine-side capabilities (asset read/write, project operations, etc.) and map them to server tool responses.
4. Add test cases and documentation for that engine.

The current first implementation is the UE adapter `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\` (an Editor module plugin, with a bridge client + IR applier).

## 5. Engine-Side Bridge Commands (Current UE Implementation)

- The `ForgeMindForUE` plugin on the adapter side contains the bridge client; command handlers execute on the game thread.
- Asset-level operations can reuse the IR domain handlers inside the plugin, avoiding a duplicate implementation of editor logic.
- Debugging: the `LogForgeMindBridge` category in the UE editor log; reconnection uses exponential backoff after a disconnect.

## 6. Running Tests

### Public unit tests (no editor required)

```powershell
dotnet run --project tests\ForgeMind.PublicTests\ForgeMind.PublicTests.csproj
```

Covers SPK packing round-trips, multi-version SPK, scan data providers and more (`EmbeddedSpkTests` / `ScanPackRoundTripTests` / `SpkMultiVersionTests` / `SpkScanDataProviderTests`).

### Server integration tests (require the UE editor + sample project)

```powershell
# Default: pre-build the host and plugins and stage them into the plugins directory, then start the host, load plugins and run every ITestCase by reflection
ForgeMindServerTest.exe

# Filtering: by group + order
ForgeMindServerTest.exe [group] [order]          # or --Test [group] [order]
# Skip the pre-build
ForgeMindServerTest.exe --NoBuild
```

Mechanics:

- Pre-build: build `ForgeMindServer.csproj` first, then discover plugin projects under `ForgeMind.*` that have a same-named `.manifest.json`, build each one and stage it to `<entry directory>\plugins\<plugin-name>\`.
- Execution: discover `ITestCase` by reflection, sort by `Group` / `Order`, and **fail-fast**; "start editor / close editor" are ordinary cases too (`Order=0` to start, `Order=int.MaxValue` to close), and cases in the same group share a session.
- Cases call tools directly through `ITool.Execute` (bypassing the MCP protocol); inside a tool, communication with UE goes over the bridge.
- Output: a JSON report and a readable summary after the run (the output directory is shown in the run output).
- Test assets: 30+ `Blueprint_*_Tests.cs` under `Task\UE5_0\` (covering Blueprint domains such as variables / functions / events / materials / macros / interfaces) plus `Task\Base\Engine_List_Tests.cs`; `BlueprintTestHelper` wraps bridge commands, text dispatch and IR snapshot comparison (to prevent accidental changes).

> Note: cases involving "text paths (DSL)" in the tests depend on commercial DSL capabilities; the integration tests in the public slice are mainly bridge-command paths — refer to the actual cases under `Task\` in the slice.

## 7. Authorization and Commercial Capabilities (Overview)

- Default `OpenAuthorizationService` (`ForgeMindServer\Authorization\Open\`): fixed community capabilities; parses no license file.
- Commercial licensing replaces the `IAuthorizationService` implementation through the plugin manifest's ServiceOverride (the host's `ApplyServiceOverride`). The public slice does not contain that commercial plugin and only keeps the replacement mechanism (the host is unaware of the "commercial" concept and replaces only by abstract type).

## 8. Coding Conventions

- Header comments contain the SPDX license identifier and the copyright statement (Apache-2.0).
- Do not reference commercial modules; new plugins must respect the slice boundaries in `contributing.md`.
