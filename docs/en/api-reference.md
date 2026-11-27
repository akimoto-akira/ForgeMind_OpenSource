# ForgeMind API Reference

This document describes the public surface of the ForgeMind external interfaces: MCP protocol access, the bridge protocol, the tool contract and the long-task mechanism. Commercial capabilities (DSL) are only outlined in §6.

## 1. MCP Access

- **HTTP mode** (default): `http://127.0.0.1:8765/mcp`, Streamable HTTP (`POST /mcp` for requests, `DELETE /mcp` to close a session), plus the legacy HTTP+SSE compatible paths (`GET /sse`, with `GET /mcp` as the SSE fallback). The host process is resident, and a single connection can span multiple client sessions.
- **stdio mode**: `ForgeMindServer.exe --stdio`, newline-delimited JSON-RPC 2.0, spawn-per-client (`Mcp\McpStdioServer.cs`).
- Port precedence: `--port N` > environment variable `FORGEMIND_PORT` > default `8765` (`Program.cs`). The listen address is always `127.0.0.1`.
- Protocol version: `2025-06-18` (when the client sends `protocolVersion`, the client value is echoed back; otherwise this constant is used as fallback).

Implemented JSON-RPC methods (`Mcp\McpRequestHandler.cs`):

| Method | Behavior |
|---|---|
| `initialize` | Returns `protocolVersion`, `capabilities.tools.listChanged=false`, and `serverInfo` (name `ForgeMindServer`, version taken from the assembly version) |
| `ping` | Returns an empty result |
| `tools/list` | Returns `name` / `description` / `inputSchema` for each tool; `inputSchema` is provided by `ITool.GetParameterSchema()` |
| `tools/call` | Locates the tool by `params.name` and executes it |

- **Notifications** without an `id` are executed with no result returned; unknown methods with an `id` return `-32601 Method not found`; tool execution exceptions return `-32603 Internal error`.

## 2. Tool Contract

Server-side tools implement a unified interface (`OpenSource\ForgeMindServer\Compat\ITool.cs`):

- `Name`: the unique tool name (used as the function name in AI requests);
- `Description`: the explanatory text shown to AI clients;
- `GetDisplayName()`: returns the localized display name for the current language;
- `GetParameterSchema()`: the parameter declaration, returning `Dictionary<string, object>`, whose top level must be `"type": "object"`;
- `Execute(Guid callerId, Dictionary<string, object> parameters)`: executes synchronously and returns a `ToolResult` (either a success result or a failure message, see `Compat\ToolResult.cs`).

Call flow: the client sends `tools/call` → the host locates the `ITool` → parameter validation → `Execute` → the result is returned. The host does not convert calls into asynchronous work during `tools/call`; instead it upgrades slow calls into long tasks once the timeout threshold is exceeded (see §4). Tools that involve engine-side capabilities send commands over the TCP bridge internally.

## 3. Bridge Protocol (Host ↔ Engine Adapter)

- Transport: local TCP (listening on `127.0.0.1`, with the port dynamically assigned by the system); frame format = 4-byte length prefix + JSON envelope (`BridgeMessage`, see `Bridge\BridgeMessage.cs` / `FrameCodec.cs`).
- Discovery and authentication: the host writes `port` / `token` / `reserve1` / `reserve2` / `reserve3` (AES key) / `pid` / `hostVersion` into `%USERPROFILE%\.forgemind\bridge.json`; the companion plugin on the engine side (`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE`, `ForgeMindBridgeClient.cpp`) reads that file, connects → handshakes → runs its message loop. The discovery file is deleted when the service stops.
- Command semantics: requests carry a command name and parameters; the server routes the command to an adapter implementation; responses carry a status code, a message and data. Engine-side commands execute on the engine main thread (the UE game thread).
- Lifecycle: the host starts listening on the bridge at startup; after a disconnect, the companion plugin reconnects with exponential backoff (starting at 1 s, doubling, capped at 60 s); sessions are associated with project paths (`GetSessionByProject`), so the editor process can be located per project.

## 4. Long-Task Mechanism

- A synchronous call waits for its result within `CommandTimeoutMs` of `McpSettingsManager` (30000 ms by default; batch DSL application uses a longer threshold); **on timeout it is automatically upgraded to a long task**: a `taskId` is returned to the AI immediately, while the host keeps waiting in the background and records the result status.
- Related built-in tools:
  - `get_task_result`: queries a task result by `taskId`;
  - `list_executing_tasks`: lists running tasks;
  - `cleanup_tasks`: cleans up records of finished tasks.
- Long-task records are managed by `LongTaskManager` (`LongTaskManager.cs` / `LongTaskTools.cs`), including concurrency limits, per-project association with the engine PID, failure flags and similar logic.
- AI clients only pass the project path, never the PID; the host looks up the editor PID through the bridge session.

## 5. Built-in Tools (Shipped with the Host, No Plugin Required)

| Tool | Description |
|---|---|
| `settings` | Reads and writes server settings (`McpSettingsManager`; changes are persisted immediately) |
| `get_task_result` | Queries long-task results |
| `list_executing_tasks` | Lists running tasks |
| `cleanup_tasks` | Cleans up task records |

For the complete list of plugin-injected tools, see `tools-reference.md`.

## 6. Commercial Capabilities (DSL, Overview)

- OpenSource provides the **DSL extension base contracts** (`ParserFactory` / `ITranslator` / `TranslatorRegistry` / `IIrConverter` / `IrConverterRegistry` / `DiagnosticReporter` and other abstract interfaces, which remain publicly usable); the concrete DSL syntax implementation, Parsers, Translators, IR rules and asset generation logic belong to Commercial and are not shipped with OpenSource.
- DSL tools are injected by a commercial plugin; the specific tool names and APIs follow the commercial documentation, and the OpenSource tool list does not include DSL tools.

| Capability | Ownership |
|---|---|
| DSL extension interfaces | OpenSource ✅ |
| DSL Parser | Commercial 🔒 |
| DSL Translator | Commercial 🔒 |
| IR rules | Commercial 🔒 |
| Asset generation logic | Commercial 🔒 |

## 7. Compatibility Notes

- The bridge protocol frame format and tool schemas are defined by this document; breaking changes will be preceded by migration notes.
