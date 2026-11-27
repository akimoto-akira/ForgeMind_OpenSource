# ForgeMind 架構

ForgeMind 是一個**以 MCP 為介面的遊戲引擎控制平台**：伺服器端（宿主）透過 MCP 協定對 AI 用戶端暴露工具，工具能力主要由外掛注入；引擎側由介面卡外掛透過本地 TCP 橋承接操作。UE 是目前實作，平台能力可擴展至其他引擎。本文基於**公開切片**可見程式碼描述，商業能力僅在 §7 概述。

## 1. 總體視圖

```
┌─────────────┐   MCP(HTTP/stdio)   ┌──────────────────────┐
│ AI 用戶端     │ ◄────────────────► │ ForgeMindServer(宿主)  │
└─────────────┘                     │  • 內建工具 ×4         │
                                    │  • PluginLoader       │
                                    │  • TCP 橋伺服器         │
                                    │  • 引擎註冊表           │
                                    └──────────┬───────────┘
                                               │ 本地 TCP 橋（4 位元組長度 + JSON 信封）
                                    ┌──────────▼───────────┐
                                    │ UE 介面卡外掛          │
                                    │ (ForgeMindForUE)      │
                                    └──────────────────────┘
```

- **宿主**（`OpenSource\ForgeMindServer`）：MCP 伺服器端本體，內建 4 個工具 + 外掛載入 + 本地 TCP 橋 + 引擎註冊表。
- **外掛**（`OpenSource\ForgeMind.OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`）：各自實作 `IPlugin`（進入類別分別為 `OfflineEngineKitPlugin`、`AssetsPlugin`、`KnowledgePlugin`、`CandelaPlugin`、`EngineScannerPlugin`），透過 `RegisterTool` 注入工具；宿主只內建最小工具集。**不是所有外掛都註冊工具**——`EngineScanner` 註冊的是掃描資料提供者（見 §4）。
- **共享庫**（`OpenSource\ForgeMind.Candela.Core` / `Scan.Abstractions` / `Scan` / `Scan.Unreal` / `Speedy`）：被外掛引用的公共類別庫，隨外掛部署，不單獨作為外掛載入。
- **引擎介面卡**（`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE`）：編輯器內 C++ 外掛，作為橋用戶端實作引擎側能力。
- **掃描 / 打包**（`ForgeMind.Scan.Abstractions`、`ForgeMind.Scan`、`ForgeMind.Scan.Unreal`、`ForgeMind.Speedy`、`ForgeMind.EngineScanner`）：為引擎離線能力提供索引與 SPK 打包。
- **範例專案**（`UEProject\ForgeMind_5_0\ForgeMind_5_0`）：供測試與聯合調試。
- **工具鏈**（`Tools\`）：`EngineSource`（引擎原始碼索引）、`Website`（官網生成器）、`Wick`（Candela 模型訓練器，無命令列參數，路徑與超參全部固化在 `WickConfig`）、`VideoCut`（獨立的影片處理工具，自帶 `VideoCut.sln`、FFmpeg 與 MCP 伺服器端，不屬於本儲存庫的宿主執行時），均不參與宿主執行時。

## 2. 宿主（ForgeMindServer）

- **進入點**：`Program.cs` 預設以 HTTP 常駐服務運行於 `127.0.0.1:8765`（Streamable HTTP + 相容 SSE），`--stdio` 切換 spawn-per-client 模式；連接埠由 `--port` / `FORGEMIND_PORT` 覆寫。
- **內建工具**（`ForgeMindServerHost` 的工具表，僅 4 個）：
  - `settings`（`SettingsTool`，讀/寫設定，持久化到 `%USERPROFILE%\.forgemind\settings.json`）；
  - `get_task_result` / `list_executing_tasks` / `cleanup_tasks`（`LongTaskManager` 提供的長任務查詢與清理）。
- **外掛載入**：`PluginLoader` 掃描 `plugins\`（預設 `<宿主目錄>\plugins\`，`FORGEMIND_PLUGINS_DIR` 覆寫），經 `PluginContext` 注入工具表、引擎註冊表與橋，外掛 `OnLoad` 調 `RegisterTool` 注入工具。**佈局由 `EnsurePluginsLoaded()` 決定，`PluginLoader` 本身只認單一目錄的頂層**：先掃 `plugins\` 根目錄（鬆散 DLL 直接拖入即可），隨後把 `plugins\` 下的**每個子目錄當作一個外掛套件**（主 DLL + 同名 manifest + 相依）逐個載入；套件內不再向下遞迴。載入**不是**首次存取工具表時觸發：`Program.cs` 在開始服務前顯式呼叫 `ForgeMindServerHost.EnsurePluginsLoaded()`（註解明確「漏掉這步用戶端會只看到內建工具」），單一套件失敗僅跳過（日誌前綴 `[Plugins]`），不影響宿主。
- **引擎註冊表**：`EngineRegistry` 在啟動時列舉本機引擎（`UnrealEngineLocator` 優先讀 Epic Launcher 的 `LauncherInstalled.dat`，再回退原始碼建置），只讀快照注入外掛。
- **TCP 橋伺服器**：`ForgeMindServerBridgeServer`，動態分配回環連接埠並把發現資訊寫入 `%USERPROFILE%\.forgemind\bridge.json`；已有其他宿主持有橋時僅告警並跳過橋啟動（見 §5）。

## 3. 外掛與工具注入

| 外掛 | 提供工具 | 職責 |
|---|---|---|
| `ForgeMind.OfflineEngineKit` | `engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` | 引擎與專案管理、啟動/建置/編輯器操作 |
| `ForgeMind.Assets` | `asset` | 離線讀取 `.uasset`：`UAssetSerializer` → `UAssetPackage`，底層流讀寫為 `UAssetReader` / `UAssetWriter`（`UAsset\UAssetArchive.cs`），藍圖圖為 `BlueprintGraphReader`；動作含 `info` / `imports` / `exports` / `properties` / `graph` / `read_ir` |
| `ForgeMind.Knowledge` | `knowledge` | 知識檢索：`IKnowledgeSource` 的兩種實作 `FolderKnowledgeSource`（資料夾源）與 `IndexPackSource`（索引包源），統一由 `KnowledgeStore` 檢索 |
| `ForgeMind.Candela` | `candela` | 本地 CPU 翻譯模型入口：`inspect`（報告已部署模型包、詞表規模與選中的 CPU 核心）/ `tokenize` / `translate`；模型包需本地部署，**不聯網下載**（`Candela.Core` 提供 BPE 分詞器、語料儲存、模型包格式與 CPU 特性探測） |
| `ForgeMind.EngineScanner` | （不註冊任何工具） | 以命令列（`Program`）為主介面：列舉引擎 → `UnrealScanner` 掃描 → 寫 `.spk`；作為外掛時只註冊掃描資料提供者 `ScanIndexDataProvider`，掃描實作封閉在該組件內 |

開放切片合計 **14 個 MCP 工具**：宿主內建 4 個 + 外掛注入 10 個（OfflineEngineKit 7、Assets 1、Knowledge 1、Candela 1）。外掛數量取決於 `plugins\` 實際部署。

宿主與外掛透過 `ITool` 契約互動（`Compat\ITool.cs`）：名稱 / 描述 / 參數 Schema / `Execute` 回傳 `ToolResult`。`ForgeMindServerTest` 也基於同一 `ITool` 直呼工具（不經 MCP 協定）驗證行為。

## 4. 掃描與 SPK（離線能力底座）

- `ForgeMind.Scan.Abstractions`：`IScanner` / `IScanDataProvider` / `ScanEntry` / `ScanManifest` / `ScanSignatures` / `ScanData` 等抽象，以及排程層 `ScanDataProviderRegistry`（註冊表）與 `ChainScanDataProvider`（提供者鏈：按註冊順序**逆序**詢問，先註冊的最後被問；只有目前提供者無答案時才問下一個，命中即停，不合併、不去重；`EnqueueScan` 是寫操作，廣播給所有提供者）。
- `ForgeMind.Scan.Unreal`：`UnrealScanner` + `DocumentEngine`（`Ue5DocumentEngine`、`HeaderScanner`、`RulesCompiler`、`UAssetScanner`、`ScanIndexStore` 等）——把 UE 標頭檔、規則檔與藍圖資產解析為掃描索引。`ScanIndexStore`（`Current`，進程內唯一）**只存在於記憶體、不落盤**：查詢與建立會話只把專案路徑加入掃描佇列（冪等），由專用執行緒消費，索引未就緒時查詢走寬鬆模式；重掃以「一個根路徑 = 一個作用域」整體丟棄重建，非增量。它**不等同於舊版 ScanCache**——目前流程已不再使用 ScanCache 預載 / 散落快取。
- `ForgeMind.Scan`：`ScanPackLoader`（`FromFile` / `FromStream` / `*VersionScoped`）、`ScanPackReader`、`SpkScanDataProvider`、`SimpleScanTarget`——讀取掃描包並按版本作用域暴露給統一契約。
- `ForgeMind.Speedy`：`SpeedyPack` 提供高效能打包格式（`FilePackReader` / `IPackReader` / `IPackWriter` / `IPackTransaction`，內部含 CRC（`Internal\Crc32`）、目錄映射、寫前日誌 `WriteAheadLog` 等實作）。
- **掃描資料的三種來源**：`ScanDataProviderRegistry` 上依次註冊 `BridgeScanDataProvider`（宿主側，向已連線的引擎介面卡要資料，`ForgeMindServer\Abstractions\`）、`ScanIndexDataProvider`（`EngineScanner` 外掛載入時註冊，讀進程內 `ScanIndexStore`），以及按需裝配的 `SpkScanDataProvider`（讀 `.spk`）。工具（如 `knowledge`、DSL 查詢）只依賴契約，不直接觸碰掃描模組。
- 使用方式：`ForgeMind.EngineScanner` **不接受命令列參數**——它從自身目錄向上找 `*.sln` 定位儲存庫根，再在儲存庫內查找標記檔 `engine.spk.log`，並在標記檔所在目錄寫出（覆寫）`engine.spk`；找不到標記就報錯退出。標記檔是目錄錨點（bundle 本身可刪可重新生成），因此不能移動或刪除標記。打包由 `Program.ScanToSpk` 直接用 `SpeedyPack` 寫入（寫入前先刪除同名舊檔），**不再有獨立的 `ScanResultPacker` 類別**（`csproj` 中的註解為歷史遺留）。

## 5. 橋協定與引擎介面

- 橋：本地 TCP，訊息為 4 位元組長度前綴 + JSON 信封（`BridgeMessage` / `BridgeSession` / `FrameCodec`）。介面卡先讀 `%USERPROFILE%\.forgemind\bridge.json` 完成發現與鑑權，再連線 → 握手 → 訊息迴圈。
- **傳輸**：僅綁定 `127.0.0.1`，連接埠由系統動態分配（**不是**固定連接埠，HTTP MCP 的 `8765` 與橋無關）。發現檔 `bridge.json` 欄位為 `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`。
- **單宿主守衛**：啟動橋前先讀 `bridge.json` 的 `pid`，若已有其他宿主存活，僅告警 `[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup` 並跳過橋啟動（HTTP MCP 服務照常可用）。
- **鑑權**：TCP 首訊框必須是握手訊框並攜帶 `token`；之後每個請求須帶 `rt`（請求 token），取自 `reserve2` 解出的 20 個 token 池，不在池內即拒絕（`[Bridge] Rejecting connection: bad or missing auth` / `handshake expected`）。
- **加密與混淆**：`reserve1` = 首次啟動時間（`yyyyMMddHHmmss`）經 AES-128-CBC/PKCS7 加密後 Base64；`reserve2` = 20 個請求 token 的 JSON，同樣加密；`reserve3` 以**明文**儲存 AES 金鑰本身（由機器碼 SHA-256 前 16 位元組派生，同機恆定，刪除發現檔後仍可重新推導 `reserve1`）。因此該檔案不是保密通道，安全邊界依賴回環綁定與檔案系統權限。
- **訊框與會話**：`FrameCodec` 上限 `MaxFrameBytes` = 16MB，全訊框不加密；會話 90s 無活動即被丟棄（`SessionTimeout`，日誌 `[Bridge] Dropping silent session`）。
- 伺服器端側按命令名呼叫介面卡實作；UE 側由橋用戶端執行緒收包，外掛用 `FTSTicker` 驅動輪詢（`ForgeMindForUE.cpp`、`ForgeMindScreenCapture.cpp`）。
- 引擎介面卡（UE 側）位於 `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\Source\ForgeMindForUE\`：**單一 `Type: Editor` 模組**（`LoadingPhase: Default`）。核心用戶端為 `ForgeMindBridgeClient`，按能力拆成 `ForgeMindBridgeClient_AssetIR` / `_BlueprintGraph` / `_BlueprintVars` / `_BlueprintComponent` / `_BlueprintFunctionGraph` / `_BlueprintComment` / `_BlueprintAsset` / `_WidgetChildren` / `_EventDispatcher` / `_ScreenOutput` / `_Screenshot`，另有 `IR\`（藍圖 IR 構建）、`ForgeMindGraphLayout`、`ForgeMindGraphCommands`、`ForgeMindWireStyleRendering`、`ForgeMindMaterialCompareExpressions`、`ForgeMindLogCapture`、`ForgeMindScreenCapture`、`ForgeMindAboutWindow`。日誌類別 `LogForgeMindBridge`，斷線後指數退避重連（1s 起翻倍，上限 60s）。UE 範例專案為 `ForgeMind_5_0`。
- 新增引擎只需實作同構橋用戶端與命令處理器（見 `development-guide.md` §4），宿主與外掛無需改動。

## 6. 授權與安全（公開可見部分）

- 預設授權：`OpenAuthorizationService`（`Authorization\Open\`）——社群通配能力，對任意 capability 一律放行，**不解析 license 檔案**；`ForgeMindServerHost.Authorization` 是宿主唯一授權入口，可被 Manifest 的 ServiceOverride 替換為商業實作。
- 外掛完整性：`PluginIntegrityVerifier.Verify` 是兩層鏈——DLL 位元組 → SHA-256（比對 `PayloadHash`）→ 簽章（`Signature`，簽章資料覆蓋 manifest 身分欄位 + PayloadHash，因此 ModuleId / PublisherId / Version / Capabilities 不能各自被竄改）。結果四態：`Trusted` / `Development` / `IntegrityMismatch` / `SignatureInvalid`。
  - 放行：`Trusted`（簽章已驗證）、`Development`（無 Manifest 或無簽章，開放信任，僅記日誌）；
  - 拒絕：`IntegrityMismatch`（官方包被改動）、`SignatureInvalid`（無任何可信公鑰能驗證簽章），日誌 `[Plugins] Refusing to load ...`。
- 信任公鑰：`plugin-signing-trusted.keys`（宿主執行檔旁），每行一個 Base64 編碼的 DER RSA 公鑰，`#` 起始行與空行忽略；該檔案不入庫，由正式分發流程投放。**檔案缺失或為空時，全部外掛按 `Development` 放行，簽章校驗實際被跳過**（簽章演算法為 RSA PKCS#1 v1.5 + SHA-256）。
- ServiceOverride：僅 manifest 宣告且通過完整性校驗才會套用；替換 `IAuthorizationService` 需同時滿足「命中 `SecurityOverrideAllowlist`（目前僅 `ForgeMind.Authorization.Commercial`）」與「完整性為 `Trusted`」——僅偽造 ModuleId 的未簽章外掛會被拒絕；套用後若 `OnLoad` 失敗則回滾已生效的替換。
- 工具側權限：開源切片內各外掛的 `ServerPermissionChecker.RequirePermission` 一律回傳 `null`（不做攔截），實際邊界由 `ITool` 自身的參數/路徑校驗與「宿主 + 外掛同進程、橋僅在回環」的部署形態決定；商業部署時由 `IAuthorizationService` 承接判別。
- 橋鑑權：介面卡需讀取本機 `bridge.json` 憑證完成握手（詳見 §5 與 `security.md`）。

## 7. 商業能力（概述）

- **DSL 語言與領域翻譯器**（閉源）：以人類可讀文字生成引擎資產的商業能力。公開切片僅含 DSL 框架層（`ForgeMindServer\DSL\` 下的 `ParserFactory`、`ITranslator`、`TranslatorRegistry`、`IIrConverter`、`IrConverterRegistry`、`DiagnosticReporter` 等介面與註冊表）；具體語法、領域翻譯器與 IR 規則由商業模組提供，不在切片內。開源側只提供 IR 的**讀取**入口：`asset` 工具的 `read_ir` 動作（層級 `summary` / `graph` / `full`）與 UE 介面卡 `IR\` 目錄負責產出藍圖 IR。
- **商業授權體系**（閉源）：包括授權簽發、授權驗證、授權服務及可選的環境綁定能力。具體實作、簽章演算法、授權檔案格式與伺服器端邏輯不屬於公開切片；對外只呈現「提供額外能力」。

> OpenSource 版本提供全部開源工具集與橋能力；Commercial 版本基於相同的宿主、外掛機制與橋協定擴展商業能力（DSL 資產生成、商業授權與企業支援）。

## 8. 能力邊界表

| 能力 | 歸屬 |
|---|---|
| MCP / ForgeMindServer | OpenSource ✅ |
| OfflineEngineKit | OpenSource ✅ |
| Assets | OpenSource ✅ |
| Knowledge | OpenSource ✅ |
| Candela（本地 CPU 翻譯模型，模型包需自行部署） | OpenSource ✅ |
| Candela.Core（分詞器 / 語料 / 模型包格式 / CPU 探測） | OpenSource ✅ |
| Scan / SPK | OpenSource ✅ |
| EngineScanner | OpenSource ✅ |
| Speedy | OpenSource ✅ |
| DSL 擴充介面 | OpenSource ✅ |
| DSL Parser | Commercial 🔒 |
| DSL Translator | Commercial 🔒 |
| IR 規則 | Commercial 🔒 |
| DSL Asset Generator | Commercial 🔒 |
| IAuthorizationService | OpenSource ✅ |
| 商業授權實作 | Commercial 🔒 |
| License Generator | Commercial 🔒 |
| License Server | Commercial 🔒 |
| 私鑰 / 簽發系統 | Commercial 🔒 |
| 授權協定內部細節 | Commercial 🔒 |
*（內容由 AI 生成，僅供參考）*
