# ForgeMind Architecture

ForgeMind is a **game engine control platform with MCP as its interface**: the server (host) exposes tools to AI clients through the MCP protocol, with tool capabilities mainly injected by plugins; on the engine side, adapter plugins carry out operations over a local TCP bridge. UE is the current implementation, and the platform capabilities are extensible to other engines. This document describes the code visible in the **public slice**; commercial capabilities are only outlined in §7.

## 1. Overall View

```
┌─────────────┐   MCP(HTTP/stdio)   ┌──────────────────────┐
│ AI Client    │ ◄────────────────► │ ForgeMindServer(Host) │
└─────────────┘                     │  • Built-in tools ×4  │
                                    │  • PluginLoader       │
                                    │  • TCP bridge server  │
                                    │  • Engine registry    │
                                    └──────────┬───────────┘
                                               │ Local TCP bridge (4-byte length + JSON envelope)
                                    ┌──────────▼───────────┐
                                    │ UE Adapter Plugin     │
                                    │ (ForgeMindForUE)      │
                                    └──────────────────────┘
```

- **Host** (`OpenSource\ForgeMindServer`): the MCP server proper, with 4 built-in tools + plugin loading + local TCP bridge + engine registry.
- **Plugins** (`OpenSource\ForgeMind.OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`): each implements `IPlugin` (entry classes are `OfflineEngineKitPlugin`, `AssetsPlugin`, `KnowledgePlugin`, `CandelaPlugin`, `EngineScannerPlugin`) and injects tools through `RegisterTool`; the host only bundles a minimal toolset. **Not every plugin registers tools** — `EngineScanner` registers a scan data provider (see §4).
- **Shared Libraries** (`OpenSource\ForgeMind.Candela.Core` / `Scan.Abstractions` / `Scan` / `Scan.Unreal` / `Speedy`): common class libraries referenced by the plugins, deployed together with them and not loaded as standalone plugins.
- **Engine Adapter** (`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE`): an in-editor C++ plugin that implements engine-side capabilities as the bridge client.
- **Scan / Packaging** (`ForgeMind.Scan.Abstractions`, `ForgeMind.Scan`, `ForgeMind.Scan.Unreal`, `ForgeMind.Speedy`, `ForgeMind.EngineScanner`): provides indexing and SPK packaging for offline engine capabilities.
- **Sample Project** (`UEProject\ForgeMind_5_0\ForgeMind_5_0`): for testing and joint debugging.
- **Toolchain** (`Tools\`): `EngineSource` (engine source indexing), `Website` (website generator), `Wick` (the Candela model trainer, which takes no command-line arguments; paths and hyperparameters are all fixed in `WickConfig`), `VideoCut` (an independent video processing tool with its own `VideoCut.sln`, FFmpeg and MCP server, not part of this repository's host runtime); none of them participate in the host runtime.

## 2. Host (ForgeMindServer)

- **Entry point**: `Program.cs` runs by default as an HTTP resident service on `127.0.0.1:8765` (Streamable HTTP + SSE compatibility); `--stdio` switches to spawn-per-client mode; the port can be overridden by `--port` / `FORGEMIND_PORT`.
- **Built-in tools** (the tool table of `ForgeMindServerHost`, only 4):
  - `settings` (`SettingsTool`, read/write settings, persisted to `%USERPROFILE%\.forgemind\settings.json`);
  - `get_task_result` / `list_executing_tasks` / `cleanup_tasks` (long-task query and cleanup provided by `LongTaskManager`).
- **Plugin loading**: `PluginLoader` scans `plugins\` (default `<host directory>\plugins\`, overridden by `FORGEMIND_PLUGINS_DIR`), and injects the tool table, engine registry and bridge through `PluginContext`; a plugin's `OnLoad` calls `RegisterTool` to inject tools. **The layout is decided by `EnsurePluginsLoaded()`, while `PluginLoader` itself only understands the top level of a single directory**: it first scans the root of `plugins\` (loose DLLs can simply be dropped in), then loads **each subdirectory under `plugins\` as one plugin package** (main DLL + same-named manifest + dependencies) one by one; it does not recurse further inside a package. Loading is **not** triggered on first access to the tool table: before starting the service, `Program.cs` explicitly calls `ForgeMindServerHost.EnsurePluginsLoaded()` (the comment states plainly that "missing this step leaves the client seeing only the built-in tools"); a single package failing is only skipped (log prefix `[Plugins]`) and does not affect the host.
- **Engine registry**: at startup `EngineRegistry` enumerates the engines on the machine (`UnrealEngineLocator` prefers Epic Launcher's `LauncherInstalled.dat`, then falls back to source builds), and injects a read-only snapshot into plugins.
- **TCP bridge server**: `ForgeMindServerBridgeServer`, which dynamically allocates a loopback port and writes the discovery information to `%USERPROFILE%\.forgemind\bridge.json`; if another host already owns the bridge, it only warns and skips bridge startup (see §5).

## 3. Plugins and Tool Injection

| Plugin | Tools provided | Responsibility |
|---|---|---|
| `ForgeMind.OfflineEngineKit` | `engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` | Engine and project management, launch/build/editor operations |
| `ForgeMind.Assets` | `asset` | Offline `.uasset` reading: `UAssetSerializer` → `UAssetPackage`, with `UAssetReader` / `UAssetWriter` for low-level stream I/O (`UAsset\UAssetArchive.cs`) and `BlueprintGraphReader` for Blueprint graphs; actions include `info` / `imports` / `exports` / `properties` / `graph` / `read_ir` |
| `ForgeMind.Knowledge` | `knowledge` | Knowledge retrieval: the two `IKnowledgeSource` implementations `FolderKnowledgeSource` (folder source) and `IndexPackSource` (index pack source), both searched uniformly by `KnowledgeStore` |
| `ForgeMind.Candela` | `candela` | Local CPU translation model entry point: `inspect` (reports the deployed model packages, vocabulary size and the selected CPU kernel) / `tokenize` / `translate`; model packages must be deployed locally and are **never downloaded from the network** (`Candela.Core` provides the BPE tokenizer, corpus storage, model package format and CPU feature detection) |
| `ForgeMind.EngineScanner` | (registers no tools) | Command line (`Program`) as its main interface: enumerate engines → `UnrealScanner` scan → write `.spk`; when loaded as a plugin it only registers the scan data provider `ScanIndexDataProvider`, and the scanning implementation stays sealed inside that assembly |

The open slice contains **14 MCP tools** in total: 4 built into the host + 10 injected by plugins (OfflineEngineKit 7, Assets 1, Knowledge 1, Candela 1). The number of plugins depends on what is actually deployed under `plugins\`.

The host and plugins interact through the `ITool` contract (`Compat\ITool.cs`): name / description / parameter schema / `Execute` returning `ToolResult`. `ForgeMindServerTest` also calls tools directly through the same `ITool` (bypassing the MCP protocol) to verify behavior.

## 4. Scanning and SPK (the Offline Capability Foundation)

- `ForgeMind.Scan.Abstractions`: abstractions such as `IScanner` / `IScanDataProvider` / `ScanEntry` / `ScanManifest` / `ScanSignatures` / `ScanData`, plus the scheduling layer `ScanDataProviderRegistry` (registry) and `ChainScanDataProvider` (provider chain: query in **reverse** registration order, so the last registered is asked first; the next provider is only asked when the current one has no answer, stopping at the first hit, with no merging and no de-duplication; `EnqueueScan` is a write operation and is broadcast to all providers).
- `ForgeMind.Scan.Unreal`: `UnrealScanner` + `DocumentEngine` (`Ue5DocumentEngine`, `HeaderScanner`, `RulesCompiler`, `UAssetScanner`, `ScanIndexStore`, etc.) — parses UE headers, rule files and Blueprint assets into a scan index. `ScanIndexStore` (`Current`, a process-wide singleton) **exists only in memory and is never written to disk**: queries and session creation only enqueue the project path into the scan queue (idempotently), which is consumed by a dedicated thread; while the index is not ready, queries run in a lenient mode; a rescan discards and rebuilds the whole scope ("one root path = one scope") rather than being incremental. It is **not** equivalent to the old ScanCache — the current flow no longer uses ScanCache preloading or scattered caches.
- `ForgeMind.Scan`: `ScanPackLoader` (`FromFile` / `FromStream` / `*VersionScoped`), `ScanPackReader`, `SpkScanDataProvider`, `SimpleScanTarget` — reads scan packs and exposes them to the unified contract under a version scope.
- `ForgeMind.Speedy`: `SpeedyPack` provides the high-performance packing format (`FilePackReader` / `IPackReader` / `IPackWriter` / `IPackTransaction`, internally including CRC (`Internal\Crc32`), directory mapping, a write-ahead log `WriteAheadLog`, and so on).
- **Three sources of scan data**: registered in turn on `ScanDataProviderRegistry` are `BridgeScanDataProvider` (host side, asking connected engine adapters for data, `ForgeMindServer\Abstractions\`), `ScanIndexDataProvider` (registered when the `EngineScanner` plugin loads, reading the in-process `ScanIndexStore`), and, assembled on demand, `SpkScanDataProvider` (reading `.spk`). Tools (such as `knowledge` and DSL queries) only depend on the contract and never touch the scanning modules directly.
- How to use: `ForgeMind.EngineScanner` **accepts no command-line arguments** — it locates the repository root by searching upwards from its own directory for `*.sln`, then looks for the marker file `engine.spk.log` inside the repository, and writes (overwrites) `engine.spk` in the directory containing the marker; if the marker is not found it reports an error and exits. The marker file is a directory anchor (the bundle itself can be deleted and regenerated), so the marker must not be moved or deleted. Packing is written directly through `SpeedyPack` by `Program.ScanToSpk` (an existing file with the same name is deleted first); there is **no longer a standalone `ScanResultPacker` class** (comments in `csproj` are historical leftovers).

## 5. Bridge Protocol and Engine Adapter

- Bridge: local TCP, with messages framed as a 4-byte length prefix + JSON envelope (`BridgeMessage` / `BridgeSession` / `FrameCodec`). The adapter first reads `%USERPROFILE%\.forgemind\bridge.json` to complete discovery and authentication, then connects → handshake → message loop.
- **Transport**: binds `127.0.0.1` only, and the port is dynamically allocated by the system (**not** a fixed port; the HTTP MCP `8765` is unrelated to the bridge). The discovery file `bridge.json` has the fields `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`.
- **Single-host guard**: before starting the bridge it reads the `pid` in `bridge.json`; if another host is already alive, it only warns `[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup` and skips bridge startup (the HTTP MCP service remains available as usual).
- **Authentication**: the first TCP frame must be a handshake frame carrying the `token`; every subsequent request must carry `rt` (request token), taken from the pool of 20 tokens decoded from `reserve2`, and is rejected when not in the pool (`[Bridge] Rejecting connection: bad or missing auth` / `handshake expected`).
- **Encryption and obfuscation**: `reserve1` = the first-start timestamp (`yyyyMMddHHmmss`) encrypted with AES-128-CBC/PKCS7 and Base64-encoded; `reserve2` = the JSON of the 20 request tokens, encrypted the same way; `reserve3` stores the AES key itself in **plaintext** (derived from the first 16 bytes of the machine code's SHA-256, constant on the same machine, so `reserve1` can be re-derived even after the discovery file is deleted). The file is therefore not a confidential channel, and the security boundary relies on loopback binding and file system permissions.
- **Frames and sessions**: `FrameCodec` has an upper bound `MaxFrameBytes` = 16MB and the whole frame is unencrypted; a session is dropped after 90s of inactivity (`SessionTimeout`, log `[Bridge] Dropping silent session`).
- On the server side the adapter implementation is invoked by command name; on the UE side the bridge client thread receives packets, and the plugin drives polling with `FTSTicker` (`ForgeMindForUE.cpp`, `ForgeMindScreenCapture.cpp`).
- The engine adapter (UE side) lives in `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\Source\ForgeMindForUE\`: **a single module with `Type: Editor`** (`LoadingPhase: Default`). The core client is `ForgeMindBridgeClient`, split by capability into `ForgeMindBridgeClient_AssetIR` / `_BlueprintGraph` / `_BlueprintVars` / `_BlueprintComponent` / `_BlueprintFunctionGraph` / `_BlueprintComment` / `_BlueprintAsset` / `_WidgetChildren` / `_EventDispatcher` / `_ScreenOutput` / `_Screenshot`, plus `IR\` (Blueprint IR construction), `ForgeMindGraphLayout`, `ForgeMindGraphCommands`, `ForgeMindWireStyleRendering`, `ForgeMindMaterialCompareExpressions`, `ForgeMindLogCapture`, `ForgeMindScreenCapture`, `ForgeMindAboutWindow`. The log category is `LogForgeMindBridge`, and after a disconnect it reconnects with exponential backoff (starting at 1s, doubling, capped at 60s). The sample UE project is `ForgeMind_5_0`.
- Adding a new engine only requires implementing an isomorphic bridge client and command handler (see §4 of `development-guide.md`); the host and plugins need no changes.

## 6. Licensing and Security (Publicly Visible Part)

- Default authorization: `OpenAuthorizationService` (`Authorization\Open\`) — community wildcard capabilities, allowing any capability unconditionally and **not parsing license files**; `ForgeMindServerHost.Authorization` is the host's only authorization entry point and can be replaced by a commercial implementation through a manifest ServiceOverride.
- Plugin integrity: `PluginIntegrityVerifier.Verify` is a two-layer chain — DLL bytes → SHA-256 (compared against `PayloadHash`) → signature (`Signature`; the signed data covers the manifest identity fields + PayloadHash, so ModuleId / PublisherId / Version / Capabilities cannot be tampered with individually). The result has four states: `Trusted` / `Development` / `IntegrityMismatch` / `SignatureInvalid`.
  - Allowed: `Trusted` (signature verified), `Development` (no manifest or no signature; trusted openly, only logged);
  - Rejected: `IntegrityMismatch` (an official package was modified), `SignatureInvalid` (no trusted public key can verify the signature), logged as `[Plugins] Refusing to load ...`.
- Trusted public keys: `plugin-signing-trusted.keys` (next to the host executable), one Base64-encoded DER RSA public key per line, with `#` comment lines and empty lines ignored; the file is not checked into the repository and is delivered by the official distribution process. **When the file is missing or empty, all plugins are allowed as `Development` and signature verification is effectively skipped** (the signature algorithm is RSA PKCS#1 v1.5 + SHA-256).
- ServiceOverride: applied only when declared in the manifest and passing the integrity check; replacing `IAuthorizationService` requires both "hitting the `SecurityOverrideAllowlist` (currently only `ForgeMind.Authorization.Commercial`)" and "integrity being `Trusted`" — an unsigned plugin that merely forges ModuleId will be rejected; after it is applied, a failing `OnLoad` rolls back the replacements that had taken effect.
- Tool-side permissions: inside the open slice, `ServerPermissionChecker.RequirePermission` in each plugin always returns `null` (no interception); the actual boundary is determined by each `ITool`'s own parameter/path validation and by the deployment form of "host and plugins in one process, bridge on loopback only"; in commercial deployments `IAuthorizationService` takes over the decision.
- Bridge authentication: the adapter must read the local `bridge.json` credentials to complete the handshake (see §5 and `security.md` for details).

## 7. Commercial Capabilities (Overview)

- **DSL language and domain translators** (closed source): the commercial capability of generating engine assets from human-readable text. The public slice only contains the DSL framework layer (the `ParserFactory`, `ITranslator`, `TranslatorRegistry`, `IIrConverter`, `IrConverterRegistry`, `DiagnosticReporter` interfaces and registries under `ForgeMindServer\DSL\`); the concrete syntax, domain translators and IR rules are provided by the commercial module and are not in the slice. The open-source side only provides the IR **reading** entry point: the `read_ir` action of the `asset` tool (levels `summary` / `graph` / `full`) and the UE adapter's `IR\` directory, which produce Blueprint IR.
- **Commercial licensing system** (closed source): including license issuance, license verification, the license service and optional environment binding. The concrete implementation, signing algorithm, license file format and server-side logic are not part of the public slice; externally only "provides additional capabilities" is presented.

> The OpenSource version provides the full open-source toolset and bridge capabilities; the Commercial version extends commercial capabilities (DSL asset generation, commercial licensing and enterprise support) on the same host, plugin mechanism and bridge protocol.

## 8. Capability Boundary Table

| Capability | Ownership |
|---|---|
| MCP / ForgeMindServer | OpenSource ✅ |
| OfflineEngineKit | OpenSource ✅ |
| Assets | OpenSource ✅ |
| Knowledge | OpenSource ✅ |
| Candela (local CPU translation model; model packages must be deployed by the user) | OpenSource ✅ |
| Candela.Core (tokenizer / corpus / model package format / CPU detection) | OpenSource ✅ |
| Scan / SPK | OpenSource ✅ |
| EngineScanner | OpenSource ✅ |
| Speedy | OpenSource ✅ |
| DSL extension interfaces | OpenSource ✅ |
| DSL Parser | Commercial 🔒 |
| DSL Translator | Commercial 🔒 |
| IR rules | Commercial 🔒 |
| DSL Asset Generator | Commercial 🔒 |
| IAuthorizationService | OpenSource ✅ |
| Commercial licensing implementation | Commercial 🔒 |
| License Generator | Commercial 🔒 |
| License Server | Commercial 🔒 |
| Private keys / signing system | Commercial 🔒 |
| Internal details of the licensing protocol | Commercial 🔒 |
