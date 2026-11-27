# ForgeMind 安全

本文描述公開切片中的安全設計與使用建議。

## 1. 本地通訊邊界

- **HTTP 模式僅監聽回環**：`McpHttpServer` 固定註冊 `http://127.0.0.1:{port}/`（預設 `8765`，可由 `--port` / `FORGEMIND_PORT` 覆寫），端點只有 `POST /mcp`、`DELETE /mcp`、`GET /sse`、`GET /mcp`（SSE）、`POST /messages`。**該通道沒有任何 token / API Key 校驗**，其邊界完全依賴「只綁定回環」；一旦被反向代理或連接埠轉發到外部，等同於把本機引擎控制權公開。
- **橋為本機 TCP**：宿主 `ForgeMindServerBridgeServer` 只綁定 `127.0.0.1`，連接埠由系統動態分配（非固定值），發現資訊寫入 `%USERPROFILE%\.forgemind\bridge.json` 後由引擎介面卡讀取並握手。
- **橋存取憑證**：`bridge.json` 中 `token` 用於首訊框握手，`reserve2` 是 20 個請求 token 的加密集合（請求時以 `rt` 欄位攜帶，不在池內即拒絕）；`reserve1`/`reserve2` 用 AES-128-CBC/PKCS7 加密，金鑰由機器碼 SHA-256 前 16 位元組派生，並且**以明文 `reserve3` 欄位寫在同一檔案裡**——因此該檔案不能視為機密，刪除它也不會重置任何狀態（同機可重新派生金鑰並解出 `reserve1` 記錄的首次啟動時間）。
- **橋為單宿主獨佔**：宿主啟動橋前會檢查 `bridge.json` 的 `pid`，已有存活宿主時僅告警並跳過橋啟動（`[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup`），避免兩個宿主爭搶同一介面卡連線。
- **訊框與會話上限**：橋訊框上限 `MaxFrameBytes` = 16MB，超限直接拒絕；會話 90s 無活動被丟棄（`[Bridge] Dropping silent session`）。訊框內容本身**不加密**，只做長度前綴 + JSON。
- 請勿將伺服器端連接埠暴露到公網；若需遠端使用，請置於受信網路並透過安全通道（如 SSH 通道）轉發。

## 2. 外掛完整性

- 宿主 `PluginLoader` 在載入每個 DLL 時呼叫 `PluginIntegrityVerifier.Verify(manifest, dllBytes)`，結果分四態：

| 狀態 | 觸發條件 | 宿主行為 |
|---|---|---|
| `Trusted` | 有 manifest、`PayloadHash` 與 DLL 的 SHA-256 一致、`Signature` 被某個可信公鑰驗證通過 | 載入，日誌 `integrity verified (Trusted)` |
| `Development` | 無 manifest，或 manifest 未宣告 `Signature` | 載入（開放信任，僅記日誌） |
| `IntegrityMismatch` | `PayloadHash` 與 DLL 實際內容不符 | **拒絕載入**：`PayloadHash does not match the DLL content` |
| `SignatureInvalid` | 宣告了 `Signature`，但沒有任何可信公鑰能驗證通過 | **拒絕載入**：`signature could not be verified by any trusted public key` |

- 信任公鑰來自宿主執行檔旁的 `plugin-signing-trusted.keys`（每行一個 Base64 DER RSA 公鑰，`#` 註解與空行忽略），該檔案不入庫、由正式分發流程投放；**檔案缺失或為空時清單為空，所有外掛都會落到 `Development` 分支，簽章校驗事實上被跳過**——這是社群/自編譯部署的正常形態，但意味著「簽章校驗通過」不能作為預設前提。
- 簽章資料並非只覆蓋雜湊：`BuildSignPayload` 把 manifest 的身分欄位（ModuleId / PublisherId / Version / Capabilities / 相容性區間）與 `PayloadHash` 拼成規範串後簽章，因此這些欄位不能被單獨竄改（演算法為 RSA PKCS#1 v1.5 + SHA-256）。
- 外掛部署形態：`plugins\` 根目錄下的鬆散 DLL（手動拖入）與 `plugins\<套件名>\` 子目錄套件（主 DLL + 同名 `.manifest.json` + 相依，由測試宿主 staging 生成）都會被載入；`PluginLoader` 單次只掃描一個目錄的頂層，`EnsurePluginsLoaded()` 負責巡覽各套件目錄。`FORGEMIND_PLUGINS_DIR` 可覆寫根目錄。manifest 解析失敗、型別載入失敗、相依缺失都只跳過該套件（`[Plugins]` 前綴日誌），不會中斷宿主。
- 外掛注入的工具運行在**宿主同一進程**內，外掛程式碼等價於宿主程式碼權限；請只安裝可信來源的外掛（建置自公開切片或官方發佈）。

## 3. 授權模型

**可公開的安全機制**：
- `IAuthorizationService`：宿主授權入口抽象，預設實作為 `OpenAuthorizationService`（社群能力，**對任意 capability 直接回傳允許**，不解析任何 license 檔案，不生成試用授權）。入口暴露為 `ForgeMindServerHost.Authorization`，是宿主判斷「是否允許某項能力」的唯一位置。
- 受信任的 ServiceOverride：外掛可在 manifest 的 `serviceOverrides` 中按抽象型別替換宿主服務，宿主本身不感知「商業」概念，只按型別替換；`PluginLoader` 在套用後若 `OnLoad` 失敗會回滾已生效的替換。
- **安全敏感服務的替換需雙重條件**：替換 `IAuthorizationService` 必須同時滿足 ① manifest 的 `ModuleId` 命中 `SecurityOverrideAllowlist`（目前僅 `ForgeMind.Authorization.Commercial`）與 ② 完整性狀態為 `Trusted`（簽章被可信公鑰驗證）。只偽造 ModuleId 的未簽章外掛會被拒絕（日誌 `ServiceOverride denied`）。
- 外掛身分驗證與 manifest 校驗：見 §2（`PluginIntegrityVerifier` / `PluginSigningKeys`）。
- 橋連線鑑權：介面卡透過 `bridge.json` 完成本地發現與首訊框 `token` 握手、後續請求攜帶 `rt` 請求 token（見 §1）。

**商業授權**：Core 提供 `IAuthorizationService` 抽象及受信任的 ServiceOverride 擴充機制。商業授權實作屬於閉源外掛；具體授權協定、簽發、驗證和綁定邏輯不屬於公開切片。

## 4. 工具權限

- **開源切片內沒有工具級權限閘門**：各外掛裡的 `ServerPermissionChecker.RequirePermission` 一律回傳 `null`（即「不攔截」），工具的准入實際由 `ITool` 自身實作決定——是否校驗參數、是否限制路徑、是否要求已連線引擎。
- 端到端的隔離手段只有三條：回環綁定（§1）、外掛完整性（§2）、`IAuthorizationService`（§3，開源預設放行）。因此**能給 MCP 用戶端發請求的進程，事實上就能驅動本機引擎**。
- 工具異常在 MCP 層被攔截：HTTP 端點統一回傳 `500 Internal server error`（純文字，不含堆疊），細節寫日誌（`[MCP]` / `[Bridge]` / `[Plugins]` 前綴）；工具自身失敗透過 `ToolResult` 回傳結構化錯誤。

## 5. 使用建議

- 僅對受信用戶端開放 MCP 連接埠：HTTP 通道無鑑權，用戶端具備引擎操作能力，等同本機管理權限。
- `bridge.json` 內含 `token`、請求 token 集合與**明文 AES 金鑰**（`reserve3`），應視為本機憑證：不要在共享機器上把它暴露給不受信進程，也不要複製到其他機器使用（金鑰由本機機器碼派生，換機即失效）。
- 多使用者共用同一台 Windows 機器時，注意 `%USERPROFILE%\.forgemind\` 的存取權限，並留意任何進程都能讀取其中的發現檔案。
- 正式分發時透過 `plugin-signing-trusted.keys` 投放可信公鑰，否則簽章校驗形同關閉；自編譯環境務必只放置自己確認過的外掛。
- 保持外掛、宿主與範例專案更新，及時取得安全修復。
- 發現安全問題請按發佈方渠道報告，避免公開披露未修復漏洞細節。
*（內容由 AI 生成，僅供參考）*
