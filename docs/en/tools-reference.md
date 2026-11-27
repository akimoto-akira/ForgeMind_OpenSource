# ForgeMind Tools Reference

All tools are divided into "built into the host" and "injected by plugins". The current OpenSource release slice contains **14 MCP tools**: 4 built into the host + 10 injected by plugins (OfflineEngineKit 7, Assets 1, Knowledge 1, Candela 1); commercial plugins can add further tools on top of these (such as DSL asset generation, see §3, which is not part of the open-source list).

## 1. Host Built-in Tools

The host (`OpenSource\ForgeMindServer`) ships with the following tools, which need no plugin:

| Tool | Description |
|---|---|
| `settings` | Reads and writes server settings (`McpSettingsManager`; changes are persisted immediately) |
| `get_task_result` | Queries the execution result of long tasks (launch / build, etc.) |
| `list_executing_tasks` | Lists currently running long tasks |
| `cleanup_tasks` | Cleans up records of finished tasks |

## 2. Plugin-Injected Tools

Plugins inject tools via `PluginContext.RegisterTool` in `OnLoad`; they become visible once a client connects. The plugin directory defaults to `plugins\` under the directory containing the host assembly (it can be overridden with the `FORGEMIND_PLUGINS_DIR` environment variable, see `ForgeMindServerHost.cs`). Each plugin package = main DLL + same-named `.manifest.json` (+ dependencies); before loading, SHA-256 and signature verification (`PluginIntegrityVerifier` / `PluginSigningKeys`) plus a licensing check are performed; when tool names collide, the later registration is ignored (`PluginContext.cs`).

### ForgeMind.OfflineEngineKit (7)

| Tool | Description |
|---|---|
| `engine` | Detects local engine installations and resolves the "project → engine" association. `action`: `list` (list installation locations, versions and identifiers of installed engines), `is_installed` (whether an engine exists on this machine), `match` (resolve the `.uproject` `EngineAssociation` to a matching installed engine) |
| `project` | Detects and validates projects. `action`: `check` (whether it is a valid project for the target engine and locate the `.uproject`), `analyze` (analyze the project structure: type, modules, plugins, companion plugins, code/asset status), `validate` (integrity validation returning a score of 0–100 and the missing items) |
| `project_files` | **Regenerates** the project's IDE solution and project files (through engine scripts); takes from tens of seconds to several minutes |
| `switch_version` | Opens the official Unreal version switcher dialog to change the project's engine version, and reports the `EngineAssociation` change before and after the switch |
| `launch` | Launches the project. `configuration`: `development` / `debug` / `shipping`; `mode`: `editor` / `game`. `shipping` does not support editor mode; game mode requires the corresponding executable to already exist under `Binaries\Win64` (if missing, it prompts to build/package first); before launching it checks whether the project is already open in an editor and refuses to open it twice; the engine version is resolved from `EngineAssociation` |
| `build` | Compiles the project through the engine's `Build.bat` (when `target` is `editor`, the "project name + Editor" suffix is used, or `game`; default `editor`) |
| `editor` | Bridges to a running editor through the companion plugin; built-in actions that do not require an online editor: `status` (whether an editor is online), `list` (connected editors and the actions they support) |

The parameters of the above tools live in fields such as `path` / `action`; for schemas see `GetParameterSchema()` in each tool's source (`OpenSource\ForgeMind.OfflineEngineKit\*Tool.cs`). Actions that carry risk are constrained by `ServerPermissionChecker` permissions.

### ForgeMind.Assets (1)

| Tool | Description |
|---|---|
| `asset` | Reads `.uasset` structure offline (names, objects, properties, Blueprint graphs; supports queries by graph/property) |

The implementation is based on `UAsset\UAssetSerializer` / `BlueprintGraphReader` and similar (`OpenSource\ForgeMind.Assets\`).

### ForgeMind.Knowledge (1)

| Tool | Description |
|---|---|
| `knowledge` | Knowledge retrieval: queries project / engine knowledge entries (sources: the folder source `FolderKnowledgeSource`, the SPK index pack source `IndexPackSource`) |

The implementation lives in `OpenSource\ForgeMind.Knowledge\Knowledge\`.

### ForgeMind.Candela (1)

| Tool | Description |
|---|---|
| `candela` | Entry point for the Candela local translation model (CPU only): `inspect` reports the deployed model packages, tokenizer scale and the selected CPU kernel; `tokenize` encodes text with the model package tokenizer and verifies round-trip consistency (requires `text`); `translate` translates `text` from `sourceLang` to `targetLang` (requires a deployed generation kernel) |

Parameters: `action` (required, `inspect` / `tokenize` / `translate`), `text`, `sourceLang`, `targetLang`, `packageDir` (optional, overrides the model package directory). The tool only reads model package directories deployed next to the plugin and **never downloads models from the network**. The implementation is in `OpenSource\ForgeMind.Candela\CandelaTool.cs`; the plugin manifest `ForgeMind.Candela.manifest.json` declares `capabilities: ["translate"]` and version `0.1.0`.

## 3. Commercial Tools (Overview)

The commercial version can add DSL asset generation and related query tools, injected by a commercial plugin; the specific tool names, APIs and DSL capabilities follow the commercial documentation. OpenSource does not include DSL tools.

## 4. Tool Call Conventions

- When a synchronous tool call exceeds `commandTimeoutMs` (30000 ms by default), the host automatically upgrades it to a long task and returns a task ID; use `get_task_result` to fetch the result by ID, `list_executing_tasks` to see running tasks, and `cleanup_tasks` to clean up records (`Mcp\McpRequestHandler.cs`, `LongTaskManager.cs`).
- On failure a tool returns a `ToolResult` failure message (which can be shown directly to the client).
- Tool descriptions and parameter schemas are exactly what MCP `tools/list` reports, and they stay consistent with the source code.
