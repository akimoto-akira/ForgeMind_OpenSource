# ForgeMind 工具參考

全部工具按「宿主內建」與「外掛注入」劃分。目前 OpenSource 發佈切片包含 **14 個 MCP 工具**：4 個宿主內建工具 + 10 個外掛注入工具（OfflineEngineKit 7、Assets 1、Knowledge 1、Candela 1）；商業外掛可以在此基礎上提供額外工具（如 DSL 資產生成，見 §3，不在開源清單）。

## 1. 宿主內建工具

宿主（`OpenSource\ForgeMindServer`）自帶以下工具，無需外掛：

| 工具 | 說明 |
|---|---|
| `settings` | 讀寫伺服器端設定（`McpSettingsManager`，改動即時持久化） |
| `get_task_result` | 查詢長任務（launch / build 等）的執行結果 |
| `list_executing_tasks` | 列出目前進行中的長任務 |
| `cleanup_tasks` | 清理已結束的任務記錄 |

## 2. 外掛注入工具

外掛在 `OnLoad` 時經 `PluginContext.RegisterTool` 注入；用戶端連線後即可看到。外掛目錄預設是宿主組件所在目錄下的 `plugins\`（可用環境變數 `FORGEMIND_PLUGINS_DIR` 覆寫，見 `ForgeMindServerHost.cs`）。每個外掛套件 = 主 DLL + 同名 `.manifest.json`（+ 相依），載入前做 SHA-256 與簽章校驗（`PluginIntegrityVerifier` / `PluginSigningKeys`）及授權檢查；同名工具後註冊者被忽略（`PluginContext.cs`）。

### ForgeMind.OfflineEngineKit（7 個）

| 工具 | 說明 |
|---|---|
| `engine` | 偵測本機引擎安裝並解析「專案 → 引擎」關聯。`action`：`list`（列出已安裝引擎的安裝位置、版本與標識）、`is_installed`（本機是否存在引擎）、`match`（把 `.uproject` 的 `EngineAssociation` 解析到匹配的已安裝引擎） |
| `project` | 偵測與校驗專案。`action`：`check`（是否為目標引擎的合法專案並定位 `.uproject`）、`analyze`（分析專案結構：類型、模組、外掛、伴生外掛、程式碼/資產情況）、`validate`（完整性校驗並給出 0–100 分及缺失項） |
| `project_files` | **重新生成**專案的 IDE 解決方案與專案檔（經引擎腳本），耗時數十秒至數分鐘 |
| `switch_version` | 打開官方 Unreal 版本切換對話框切換專案的引擎版本，並對比切換前後的 `EngineAssociation` 報告變化 |
| `launch` | 啟動專案。`configuration`：`development` / `debug` / `shipping`；`mode`：`editor` / `game`。`shipping` 不支援 editor 模式；game 模式要求 `Binaries\Win64` 下已存在對應可執行檔（缺失時提示先建置/打包）；啟動前會檢查專案是否已在編輯器中打開並拒絕重複打開；引擎版本由 `EngineAssociation` 解析 |
| `build` | 經引擎 `Build.bat` 編譯專案（`target` 為 `editor` 時使用「專案名 + Editor」後綴，或 `game`；預設 `editor`） |
| `editor` | 經伴生外掛橋接執行中的編輯器；不依賴線上編輯器的內建動作：`status`（是否有編輯器在線）、`list`（已連線編輯器及其支援的動作） |

以上工具的參數均在 `path` / `action` 等欄位上，Schema 見各工具原始碼 `GetParameterSchema()`（`OpenSource\ForgeMind.OfflineEngineKit\*Tool.cs`）。帶風險的動作受 `ServerPermissionChecker` 權限約束。

### ForgeMind.Assets（1 個）

| 工具 | 說明 |
|---|---|
| `asset` | 離線讀取 `.uasset` 結構（名稱、物件、屬性、藍圖圖，支援按圖/屬性查詢） |

實作基於 `UAsset\UAssetSerializer` / `BlueprintGraphReader` 等（`OpenSource\ForgeMind.Assets\`）。

### ForgeMind.Knowledge（1 個）

| 工具 | 說明 |
|---|---|
| `knowledge` | 知識檢索：查詢專案 / 引擎知識條目（來源：資料夾源 `FolderKnowledgeSource`、SPK 索引包源 `IndexPackSource`） |

實作見 `OpenSource\ForgeMind.Knowledge\Knowledge\`。

### ForgeMind.Candela（1 個）

| 工具 | 說明 |
|---|---|
| `candela` | Candela 本地翻譯模型（僅 CPU）入口：`inspect` 報告已部署模型包、分詞器規模與選中的 CPU 核心；`tokenize` 用模型包分詞器編碼文字並校驗往返一致（需 `text`）；`translate` 將 `text` 從 `sourceLang` 譯為 `targetLang`（需已部署生成核心） |

參數：`action`（必填，`inspect` / `tokenize` / `translate`）、`text`、`sourceLang`、`targetLang`、`packageDir`（可選，覆寫模型包目錄）。工具只讀取外掛旁部署的模型包目錄，**不聯網下載模型**。實作見 `OpenSource\ForgeMind.Candela\CandelaTool.cs`；外掛清單 `ForgeMind.Candela.manifest.json` 宣告 `capabilities: ["translate"]`、版本 `0.1.0`。

## 3. 商業版工具（概述）

商業版可追加 DSL 資產生成及相關查詢工具，由商業外掛注入；具體工具名稱、API 與 DSL 能力以商業版文檔為準。OpenSource 不包含 DSL 工具。

## 4. 工具呼叫約定

- 工具呼叫同步等待超出 `commandTimeoutMs`（缺省 30000 ms）時，宿主自動升級為長任務並回傳任務 ID；用 `get_task_result` 按 ID 取結果，`list_executing_tasks` 查看在跑任務，`cleanup_tasks` 清理記錄（`Mcp\McpRequestHandler.cs`、`LongTaskManager.cs`）。
- 工具失敗回傳 `ToolResult` 失敗訊息（可直接展示給用戶端）。
- 工具描述與參數 Schema 即 MCP `tools/list` 所見內容，保持與原始碼一致。
*（內容由 AI 生成，僅供參考）*
