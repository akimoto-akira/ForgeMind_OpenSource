# ForgeMind 開發指南

面向希望擴展 ForgeMind 的開發者：如何建置、調試、新增 MCP 工具、新增引擎介面卡以及執行測試。本文基於**公開切片**（`OpenSource\`、`UEProject\`、`tests\`）中的真實程式碼編寫。

## 1. 專案總覽

| 專案 | 職責 |
|---|---|
| `OpenSource\ForgeMindServer` | MCP 伺服器端宿主：內建 4 個工具，啟動 TCP 橋，載入外掛 |
| `OpenSource\ForgeMind.OfflineEngineKit` | 外掛：engine / project / project_files / switch_version / launch / build / editor 工具 |
| `OpenSource\ForgeMind.Assets` | 外掛：asset 工具（離線讀取 `.uasset`） |
| `OpenSource\ForgeMind.Knowledge` | 外掛：knowledge 工具（知識檢索） |
| `OpenSource\ForgeMind.Candela` | 外掛：candela 工具（Candela 本地翻譯模型，僅 CPU；inspect / tokenize / translate） |
| `OpenSource\ForgeMind.Candela.Core` | 共享類別庫：BPE 分詞器、語料儲存、模型包格式、CPU 特性探測（被 Candela 外掛與 `Tools/Wick` 訓練器引用） |
| `OpenSource\ForgeMind.EngineScanner` | 命令列掃描器：列舉引擎並打包 `.spk` |
| `OpenSource\ForgeMind.Scan` / `.Scan.Abstractions` / `.Scan.Unreal` | 掃描索引：抽象、打包、UE 實作（DocumentEngine） |
| `OpenSource\ForgeMind.Speedy` | SPK 打包格式（高效能套件檔） |
| `tests\ForgeMind.PublicTests` | 公共單元測試（無引擎相依） |
| `tests\ForgeMind.SpkTool` | SPK 讀取 / 類與函式查詢 / 名稱解析仲裁 / 離線 DSL→IR dump 命令列（引用 `Commercial\ForgeMind.Dsl`，公開切片中缺該商業專案，無法獨立建置） |
| `tests\ForgeMindServerTest` | 伺服器端整合測試（需 UE 編輯器） |
| `UEProject\ForgeMind_5_0` | 範例 UE 專案（5.0–5.8） |

## 2. 建置

```powershell
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# 外掛與庫專案：見 contributing.md §3（不要直接建置整個 ForgeMind.sln，其含商業專案引用）
```

- 宿主進入點：`OpenSource\ForgeMindServer\Program.cs`（HTTP 常駐預設 `127.0.0.1:8765`，`--stdio` 切換，`--port` / `FORGEMIND_PORT` 覆寫連接埠）。
- 日誌：`LogManager`；工具回傳 `ToolResult`（成功 / 失敗含訊息）。

## 3. 外掛機制與新增 MCP 工具

宿主僅內建 4 個工具：`settings`、`get_task_result`、`list_executing_tasks`、`cleanup_tasks`。其餘工具由 **plugins 目錄下的外掛**注入：

- 外掛目錄：`<宿主目錄>\plugins\`（環境變數 `FORGEMIND_PLUGINS_DIR` 覆寫）。
- 外掛套件佈局：`plugins\<外掛名>\` 內放主 DLL + 同名 `.manifest.json` + 相依；也支援根目錄鬆散 DLL（手動 drop-in）。
- 宿主 `PluginLoader` 掃描外掛 → `PluginContext` 注入（工具表、引擎註冊表、橋）→ 外掛 `OnLoad` 呼叫 `RegisterTool` 註冊工具。
- 外掛完整性：`PluginIntegrityVerifier` / `PluginSigningKeys` 負責外掛清單與簽章校驗；受信任外掛可透過 ServiceOverride 擴展服務（見 §7）。

新增一個 MCP 工具：

1. 實作 `ITool` 契約（`OpenSource\ForgeMindServer\Compat\ITool.cs`）：
   - `Name` / `DisplayName`：工具名與展示名；
   - `Description`：面向 AI 用戶端的說明；
   - `GetParameterSchema()`：JSON Schema 風格參數宣告；
   - `Execute(Guid callerId, Dictionary<string, object> parameters)`：回傳 `ToolResult`。
2. 新建外掛專案（或加入現有外掛，如 OfflineEngineKit），編寫 `IPlugin` 實作，在 `OnLoad` 中 `RegisterTool`。
3. 同目錄放置同名 `.manifest.json`（外掛描述 / 相依宣告）。
4. 需要引擎側能力時，透過橋命令發送並在介面卡側實作命令處理器（見 §5）。
5. 編寫測試用例（§6），更新 `tools-reference.md`。

## 4. 如何新增引擎介面卡

ForgeMind 以「介面卡」承接引擎特有邏輯，新增引擎遵循同一套橋協定（4 位元組長度前綴 + JSON 信封，見 `api-reference.md`）：

1. 實作橋用戶端：讀取 `%USERPROFILE%\.forgemind\bridge.json` 完成發現與鑑權，連線 → 握手 → 訊息迴圈。
2. 按命令名註冊白名單處理器；所有命令在引擎主執行緒（對應 UE 的遊戲執行緒）上執行。
3. 實作引擎側能力（資產讀寫、專案操作等），映射到伺服器端工具回傳。
4. 補充該引擎的測試用例與文檔。

目前首個實作為 UE 介面卡 `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\`（Editor 模組外掛，橋用戶端 + IR 套用器）。

## 5. 引擎側橋命令（目前 UE 實作）

- 介面卡側 `ForgeMindForUE` 外掛內含橋用戶端；命令處理器在遊戲執行緒執行。
- 資產級操作可複用外掛內 IR 域處理器，避免重複實作編輯器邏輯。
- 調試：UE 編輯器日誌中 `LogForgeMindBridge` 類別；斷線指數退避重連。

## 6. 執行測試

### 公共單元測試（無需編輯器）

```powershell
dotnet run --project tests\ForgeMind.PublicTests\ForgeMind.PublicTests.csproj
```

覆蓋 SPK 打包往返、多版本 SPK、掃描資料提供者等（`EmbeddedSpkTests` / `ScanPackRoundTripTests` / `SpkMultiVersionTests` / `SpkScanDataProviderTests`）。

### 伺服器端整合測試（需 UE 編輯器 + 範例專案）

```powershell
# 預設：預建置宿主與外掛並 staging 到 plugins 目錄，然後啟動宿主載入外掛，反射執行全部 ITestCase
ForgeMindServerTest.exe

# 過濾：按組 + 順序
ForgeMindServerTest.exe [group] [order]          # 或 --Test [group] [order]
# 跳過預建置
ForgeMindServerTest.exe --NoBuild
```

機制：

- 預建置：先建置 `ForgeMindServer.csproj`，再發現 `ForgeMind.*` 目錄下帶同名 `.manifest.json` 的外掛專案並逐項建置、staging 到 `<進入目錄>\plugins\<外掛名>\`。
- 執行：反射發現 `ITestCase`，按 `Group` / `Order` 排序，**fail-fast**；「啟動編輯器 / 關閉編輯器」也是普通用例（`Order=0` 啟動、`Order=int.MaxValue` 關閉），同組共享會話。
- 用例透過 `ITool.Execute` 直接呼叫工具（不走 MCP 協定），工具內部經橋與 UE 通訊。
- 輸出：執行結束後輸出 JSON 報告與可讀 summary（輸出目錄見執行結果提示）。
- 測試資產：`Task\UE5_0\` 下 30+ `Blueprint_*_Tests.cs`（藍圖各領域：變數 / 函式 / 事件 / 材質 / 巨集 / 介面等）+ `Task\Base\Engine_List_Tests.cs`；`BlueprintTestHelper` 封裝橋命令、文字分發與 IR 快照比對（防誤改）。

> 說明：測試中涉及「文字路徑（DSL）」的用例依賴商業 DSL 能力；公開切片的整合測試以橋命令路徑為主，具體以切片內 `Task\` 實際用例為準。

## 7. 授權與商業能力（概述）

- 預設 `OpenAuthorizationService`（`ForgeMindServer\Authorization\Open\`）：社群固定能力，不解析任何 license 檔案。
- 商業授權透過外掛 Manifest 的 ServiceOverride 替換 `IAuthorizationService` 實作（宿主 `ApplyServiceOverride`）。公開切片不含該商業外掛，僅保留替換機制（宿主不感知「商業」概念，只按抽象型別替換）。

## 8. 編碼規範

- 標頭註解含 SPDX 授權標識與版權聲明（Apache-2.0）。
- 不引用商業模組；新增外掛遵守 `contributing.md` 的切片邊界。
*（內容由 AI 生成，僅供參考）*
