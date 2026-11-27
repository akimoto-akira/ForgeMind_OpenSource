# ForgeMind Promotional Overview

## One-Sentence Introduction

ForgeMind is a game engine control platform with MCP as its interface: it opens Unreal Engine's project management, asset reading and launch / build / editor operations to AI clients, so that AI can operate the engine the way it operates a tool.

## Core Highlights

- **MCP-native integration**: the standard MCP protocol; `POST /mcp` uses JSON-RPC, `GET /sse` + `POST /messages` use SSE sessions, and a `--stdio` mode is available for clients that do not support HTTP. The default is `127.0.0.1:8765`, so mainstream AI clients can connect by changing a single line of configuration.
- **The open-source slice can be self-built**: the public repository contains the complete source of the host, 5 open-source plugins (`OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`), the shared libraries (`Candela.Core`, the `Scan` series, `Speedy`), the UE adapter plugin and the test projects, so you can build, debug locally and extend it yourself; source headers are uniformly marked `LicenseRef-Proprietary` and the License section of the repository README reads `Proprietary — See LICENSE`, **not Apache-2.0**, so redistribution and commercial licensing follow the publisher's license terms.
- **Engine adapter architecture**: the host and the engine are decoupled through a local TCP bridge whose frames are the generic protocol of "4-byte length + JSON", so the host side depends on no engine type; on the UE side there is a standalone plugin (`Plugins/ForgeMindForUE`, a single Editor module, where Blueprint IR extraction is implemented too).
- **A restrained, trimmable tool set**: the host only bundles 4 run-control tools (`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`); the other 10 (`engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` / `asset` / `knowledge` / `candela`) are all injected by plugins — place them in the directory and they take effect, remove them and they go offline.
- **Offline asset reading**: `.uasset` files can be parsed without opening the editor (`ForgeMind.Assets` ships its own read/write implementation), and Blueprint IR can be read directly through the `asset` tool's `read_ir`; scan results are written to disk in SPK packages for reuse by knowledge retrieval.
- **Local CPU translation** (the `candela` tool): the three actions `inspect` / `tokenize` / `translate` run on the local CPU; the model directory is probed in the order `DirOverride` → `CANDELA_MODEL_DIR` → plugin directory, and no model is ever downloaded from the network.

## Commercial Edition (One Sentence)

On top of OpenSource, the commercial edition provides DSL asset generation (generating engine assets from human-readable text), commercial licensing capabilities and enterprise support; for DSL syntax details and licensing, please contact the publisher.

## External Communication Discipline

- Do not promise unreleased features; the roadmap follows `roadmap.md`.
- Do not disparage comparable tools; do not disclose the internal implementation of commercial modules (licensing algorithms, DSL internal IR rules, etc.).
- Anything involving source-code behavior always follows the public slice, and uncertain items are marked "to be confirmed".
