# ForgeMind API 參考

本文描述 ForgeMind 對外介面的公開部分：MCP 協定接入、橋協定、工具契約與長任務機制。商業能力（DSL）僅 §6 概述。

## 1. MCP 接入

- **HTTP 模式**（預設）：`http://127.0.0.1:8765/mcp`，Streamable HTTP（`POST /mcp` 請求、`DELETE /mcp` 關閉會話），並保留舊版 HTTP+SSE 相容路徑（`GET /sse`，`GET /mcp` 作為 SSE 回退）。宿主進程常駐，一次連線可跨多個用戶端會話。
- **stdio 模式**：`ForgeMindServer.exe --stdio`，換行分隔的 JSON-RPC 2.0，spawn-per-client（`Mcp\McpStdioServer.cs`）。
- 連接埠優先順序：`--port N` > 環境變數 `FORGEMIND_PORT` > 預設 `8765`（`Program.cs`）。監聽位址固定為 `127.0.0.1`。
- 協定版本：`2025-06-18`（用戶端傳 `protocolVersion` 時按用戶端值回顯，缺省回退此常數）。

已實作的 JSON-RPC 方法（`Mcp\McpRequestHandler.cs`）：

| 方法 | 行為 |
|---|---|
| `initialize` | 回傳 `protocolVersion`、`capabilities.tools.listChanged=false`、`serverInfo`（名 `ForgeMindServer`，版本取組件版本） |
| `ping` | 回傳空結果 |
| `tools/list` | 逐個回傳 `name` / `description` / `inputSchema`，`inputSchema` 由 `ITool.GetParameterSchema()` 提供 |
| `tools/call` | 按 `params.name` 定位工具並執行 |

- 無 `id` 的**通知（notification）**只執行不回傳結果；帶 `id` 的未知方法回傳 `-32601 Method not found`；工具執行異常回傳 `-32603 Internal error`。

## 2. 工具契約

伺服器端工具實作統一介面（`OpenSource\ForgeMindServer\Compat\ITool.cs`）：

- `Name`：工具唯一名（作為 AI 請求中的函式名）；
- `Description`：面向 AI 用戶端的說明文字；
- `GetDisplayName()`：按語言回傳本地化展示名；
- `GetParameterSchema()`：參數宣告，回傳 `Dictionary<string, object>`，頂層必須是 `"type": "object"`；
- `Execute(Guid callerId, Dictionary<string, object> parameters)`：同步執行並回傳 `ToolResult`（成功結果或失敗訊息，見 `Compat\ToolResult.cs`）。

呼叫流程：用戶端 `tools/call` → 宿主定位 `ITool` → 參數校驗 → `Execute` → 結果回傳。宿主不在 `tools/call` 時做非同步改造，而是按逾時閾值把慢呼叫升級為長任務（見 §4）。涉及引擎側能力的工具內部經 TCP 橋下發命令。

## 3. 橋協定（宿主 ↔ 引擎介面卡）

- 傳輸：本地 TCP（監聽 `127.0.0.1`，連接埠由系統動態分配）；訊框格式 = 4 位元組長度前綴 + JSON 信封（`BridgeMessage`，見 `Bridge\BridgeMessage.cs` / `FrameCodec.cs`）。
- 發現與鑑權：宿主把 `port` / `token` / `reserve1` / `reserve2` / `reserve3`（AES 金鑰）/ `pid` / `hostVersion` 寫入 `%USERPROFILE%\.forgemind\bridge.json`；引擎側伴生外掛（`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE`，`ForgeMindBridgeClient.cpp`）讀取該檔案後連線 → 握手 → 訊息迴圈。停止服務時刪除該發現檔案。
- 命令語意：請求含命令名與參數；伺服器端按命令路由到介面卡實作；回應含狀態碼、訊息與資料。引擎側命令在引擎主執行緒（UE 遊戲執行緒）執行。
- 生命週期：宿主啟動即監聽橋；伴生外掛斷線後按指數退避重連（1 s 起、翻倍、上限 60 s）；會話與專案路徑關聯（`GetSessionByProject`），可按專案定位編輯器進程。

## 4. 長任務機制

- 同步呼叫在 `McpSettingsManager` 的 `CommandTimeoutMs`（缺省 30000 ms；批次 DSL 套用使用更長閾值）內等待結果；**逾時即自動升級為長任務**：立即回傳 `taskId` 給 AI，宿主在背景繼續等待並記錄結果狀態。
- 相關內建工具：
  - `get_task_result`：按 `taskId` 查詢任務結果；
  - `list_executing_tasks`：列出進行中的任務；
  - `cleanup_tasks`：清理已結束的任務記錄。
- 長任務記錄由 `LongTaskManager` 管理（`LongTaskManager.cs` / `LongTaskTools.cs`），包含併發上限、按專案關聯引擎 PID、失敗標記等邏輯。
- AI 側只傳專案路徑，不傳 PID；宿主透過橋會話反查編輯器 PID。

## 5. 內建工具（宿主自帶，無需外掛）

| 工具 | 說明 |
|---|---|
| `settings` | 讀寫伺服器端設定（`McpSettingsManager`，改動即時持久化） |
| `get_task_result` | 查詢長任務結果 |
| `list_executing_tasks` | 查看進行中任務 |
| `cleanup_tasks` | 清理任務記錄 |

外掛注入的完整工具清單見 `tools-reference.md`。

## 6. 商業能力（DSL，概述）

- OpenSource 提供 **DSL 擴充基礎契約**（`ParserFactory` / `ITranslator` / `TranslatorRegistry` / `IIrConverter` / `IrConverterRegistry` / `DiagnosticReporter` 等抽象介面，可繼續公開使用）；具體 DSL 語法實作、Parser、Translator、IR 規則及資產生成邏輯屬於 Commercial，不隨 OpenSource 發佈。
- DSL 工具由商業外掛注入，具體工具名稱與 API 以商業版文檔為準；OpenSource 工具清單不含 DSL 工具。

| 能力 | 歸屬 |
|---|---|
| DSL 擴充介面 | OpenSource ✅ |
| DSL Parser | Commercial 🔒 |
| DSL Translator | Commercial 🔒 |
| IR 規則 | Commercial 🔒 |
| 資產生成邏輯 | Commercial 🔒 |

## 7. 相容性說明

- 橋協定訊框格式與工具 Schema 以本文為準；破壞性變更會先發佈遷移說明。
*（內容由 AI 生成，僅供參考）*
