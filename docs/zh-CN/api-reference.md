# ForgeMind API 参考

本文描述 ForgeMind 对外接口的公开部分：MCP 协议接入、桥协议、工具契约与长任务机制。商业能力（DSL）仅 §6 概述。

## 1. MCP 接入

- **HTTP 模式**（默认）：`http://127.0.0.1:8765/mcp`，Streamable HTTP（`POST /mcp` 请求、`DELETE /mcp` 关闭会话），并保留旧版 HTTP+SSE 兼容路径（`GET /sse`，`GET /mcp` 作为 SSE 回退）。宿主进程常驻，一次连接可跨多个客户端会话。
- **stdio 模式**：`ForgeMindServer.exe --stdio`，换行分隔的 JSON-RPC 2.0，spawn-per-client（`Mcp\McpStdioServer.cs`）。
- 端口优先级：`--port N` > 环境变量 `FORGEMIND_PORT` > 默认 `8765`（`Program.cs`）。监听地址固定为 `127.0.0.1`。
- 协议版本：`2025-06-18`（客户端传 `protocolVersion` 时按客户端值回显，缺省回退此常量）。

已实现的 JSON-RPC 方法（`Mcp\McpRequestHandler.cs`）：

| 方法 | 行为 |
|---|---|
| `initialize` | 返回 `protocolVersion`、`capabilities.tools.listChanged=false`、`serverInfo`（名 `ForgeMindServer`，版本取程序集版本） |
| `ping` | 返回空结果 |
| `tools/list` | 逐个返回 `name` / `description` / `inputSchema`，`inputSchema` 由 `ITool.GetParameterSchema()` 提供 |
| `tools/call` | 按 `params.name` 定位工具并执行 |

- 无 `id` 的**通知（notification）**只执行不返回结果；带 `id` 的未知方法返回 `-32601 Method not found`；工具执行异常返回 `-32603 Internal error`。

## 2. 工具契约

服务端工具实现统一接口（`OpenSource\ForgeMindServer\Compat\ITool.cs`）：

- `Name`：工具唯一名（作为 AI 请求中的函数名）；
- `Description`：面向 AI 客户端的说明文本；
- `GetDisplayName()`：按语言返回本地化展示名；
- `GetParameterSchema()`：参数声明，返回 `Dictionary<string, object>`，顶层必须是 `"type": "object"`；
- `Execute(Guid callerId, Dictionary<string, object> parameters)`：同步执行并返回 `ToolResult`（成功结果或失败消息，见 `Compat\ToolResult.cs`）。

调用流程：客户端 `tools/call` → 宿主定位 `ITool` → 参数校验 → `Execute` → 结果回传。宿主不在 `tools/call` 时做异步改造，而是按超时阈值把慢调用升级为长任务（见 §4）。涉及引擎侧能力的工具内部经 TCP 桥下发命令。

## 3. 桥协议（宿主 ↔ 引擎适配器）

- 传输：本地 TCP（监听 `127.0.0.1`，端口由系统动态分配）；帧格式 = 4 字节长度前缀 + JSON 信封（`BridgeMessage`，见 `Bridge\BridgeMessage.cs` / `FrameCodec.cs`）。
- 发现与鉴权：宿主把 `port` / `token` / `reserve1` / `reserve2` / `reserve3`（AES 密钥）/ `pid` / `hostVersion` 写入 `%USERPROFILE%\.forgemind\bridge.json`；引擎侧伴生插件（`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE`，`ForgeMindBridgeClient.cpp`）读取该文件后连接 → 握手 → 消息循环。停止服务时删除该发现文件。
- 命令语义：请求含命令名与参数；服务端按命令路由到适配器实现；响应含状态码、消息与数据。引擎侧命令在引擎主线程（UE 游戏线程）执行。
- 生命周期：宿主启动即监听桥；伴生插件断线后按指数退避重连（1 s 起、翻倍、上限 60 s）；会话与项目路径关联（`GetSessionByProject`），可按项目定位编辑器进程。

## 4. 长任务机制

- 同步调用在 `McpSettingsManager` 的 `CommandTimeoutMs`（缺省 30000 ms；批量 DSL 应用使用更长阈值）内等待结果；**超时即自动升级为长任务**：立即返回 `taskId` 给 AI，宿主在后台继续等待并记录结果状态。
- 相关内置工具：
  - `get_task_result`：按 `taskId` 查询任务结果；
  - `list_executing_tasks`：列出进行中的任务；
  - `cleanup_tasks`：清理已结束的任务记录。
- 长任务记录由 `LongTaskManager` 管理（`LongTaskManager.cs` / `LongTaskTools.cs`），包含并发上限、按项目关联引擎 PID、失败标记等逻辑。
- AI 侧只传项目路径，不传 PID；宿主通过桥会话反查编辑器 PID。

## 5. 内置工具（宿主自带，无需插件）

| 工具 | 说明 |
|---|---|
| `settings` | 读写服务端设置（`McpSettingsManager`，改动即时持久化） |
| `get_task_result` | 查询长任务结果 |
| `list_executing_tasks` | 查看进行中任务 |
| `cleanup_tasks` | 清理任务记录 |

插件注入的完整工具清单见 `tools-reference.md`。

## 6. 商业能力（DSL，概述）

- OpenSource 提供 **DSL 扩展基础契约**（`ParserFactory` / `ITranslator` / `TranslatorRegistry` / `IIrConverter` / `IrConverterRegistry` / `DiagnosticReporter` 等抽象接口，可继续公开使用）；具体 DSL 语法实现、Parser、Translator、IR 规则及资产生成逻辑属于 Commercial，不随 OpenSource 发布。
- DSL 工具由商业插件注入，具体工具名称与 API 以商业版文档为准；OpenSource 工具列表不含 DSL 工具。

| 能力 | 归属 |
|---|---|
| DSL 扩展接口 | OpenSource ✅ |
| DSL Parser | Commercial 🔒 |
| DSL Translator | Commercial 🔒 |
| IR 规则 | Commercial 🔒 |
| 资产生成逻辑 | Commercial 🔒 |

## 7. 兼容性说明

- 桥协议帧格式与工具 Schema 以本文为准；破坏性变更会先发布迁移说明。
