# ForgeMind 疑難排解

常見問題與解決方法（基於公開切片的真實機制）。

## 1. 建置失敗

**建置整個 `ForgeMind.sln` 失敗**
目前 `ForgeMind.sln` 只登記 `OpenSource\`（宿主、Speedy、Scan 三件套、EngineScanner、Candela、Candela.Core）、`tests\`（ForgeMindServerTest、PublicTests、SpkTool）與 `Tools\`（Website、VideoCut 系列、Wick、EngineSource）中的專案，**不含 Commercial 專案參照**，因此「找不到商業專案」已不再是失敗原因。若只想驗證宿主與工具鏈，按 `contributing.md` §3 逐專案建置更快，也能把編譯錯誤定位到單一專案。
> 註：`contributing.md` 中「sln 含商業專案參照、不要直接建置整個 sln」的說明與目前 sln 內容已不一致（本次核查僅修正本檔案，未改 `contributing.md`）。

**UE 側 C++ 介面卡編譯失敗**
`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE` 是 UE C++ 模組，**不在 sln 內**，必須用 UE 5.x 的 UBT / 編輯器編譯；用 `dotnet build` 處理它必然失敗。

**外掛建置後宿主仍看不到工具**
- 產物需落到宿主進程目錄下的 `plugins\`：`plugins\<套件名>\<套件名>.dll` + 同名 `.manifest.json` + 相依元件（staging 標準），或直接把 DLL 與同名 manifest 一起拖進 `plugins\` 根目錄；
- 載入**只掃一層**：`plugins\` 根目錄的鬆散 DLL 會被載入，`plugins\` 的每個直接子目錄被當作一個外掛套件整體載入，但**套件內更深層子目錄裡的 DLL 不會被發現**；
- 看日誌裡的 `[Plugins]` 前綴：`Plugin directory not found, skipping scan` / `contains no DLLs` 是正常跳目錄；`Refusing to load ... manifest corrupt` / `PayloadHash does not match` / `signature could not be verified` 是完整性校驗拒絕；`Failed to load ...` 是型別或相依載入失敗。每次掃描結束會印出 `[Plugins] Scan complete: ... — N DLL(s), M plugin(s) loaded`，可據此對帳實際載入數量；單一套件失敗僅跳過，不會中斷宿主；
- 外掛在進程啟動時由 `EnsurePluginsLoaded()` 一次性載入，**不支援熱載入**，改完外掛必須重啟宿主。

## 2. 伺服器端啟動問題

**連接埠被佔用**
預設監聽 `127.0.0.1:8765`，佔用時報 `[ForgeMindServer] Cannot listen on port {port}: {message} (already in use?)` 並以結束碼 1 退出。
解決：換連接埠，優先順序為 `--port N` > 環境變數 `FORGEMIND_PORT` > 預設 8765；用戶端位址同步更新。

**用戶端連不上 / tools/list 為空或只有內建工具**
- 啟動成功的日誌是這對：`[ForgeMindServer] Listening on http://127.0.0.1:<port>/mcp` 與 `[ForgeMindServer] Server is ready and waiting for connections.`；沒有這兩行說明進程沒起來（或起在 stdio 模式）；
- 用戶端 URL 必須是 `http://127.0.0.1:<port>/mcp`（JSON-RPC 走 `POST /mcp`，SSE 走 `GET /sse`，上行訊息 `POST /messages`）；
- **只有 4 個工具（`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`）= 外掛沒載入**，見上一節；
- 只有 stdio 語意的用戶端啟動宿主時加 `--stdio`（預設已改為 HTTP 常駐，不再每個用戶端起一個進程）。

**日誌混進協定通道導致用戶端解析失敗**
宿主所有日誌都寫 **stderr**（stdout 專供 MCP JSON-RPC），這是刻意設計。把日誌重導向進 stdout 會直接破壞協定訊框。

## 3. 引擎 / 橋連線問題

**編輯器打開了，但工具報「引擎未連線 / 橋不可用」**
- 確認 `ForgeMindForUE` 外掛已在專案啟用（`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\`，單一 Editor 模組）；
- 發現檔案由**宿主**寫到 `%USERPROFILE%\.forgemind\bridge.json`（欄位：`port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`）。介面卡固定從這個路徑讀取（`ForgeMindBridgeClient.cpp` 用 `FPaths::Combine(UserProfile, ".forgemind", "bridge.json")`）；宿主沒啟動過、或檔案被刪，介面卡就一直等；
- 介面卡啟動只印出 `Bridge client started - will connect to the ForgeMind host when it publishes bridge.json`，宿主啟動後才連上；斷線按指數退避重連（1s 起翻倍，上限 60s），日誌類別 `LogForgeMindBridge`；
- 常見日誌與含義：
  - `Connect to 127.0.0.1:<port> failed - error <code>`：宿主沒起，或 `bridge.json` 指向的是已退出的舊宿主；
  - `Handshake failed - could not send auth frame` / `could not send handshake frame`：連線建立了但首幀鑑權沒發出去，通常是連接埠被別的進程佔用；
  - `Handshake failed - no reply from host within 10s`：token 與 `bridge.json` 不一致（或舊檔案殘留），刪掉 `bridge.json` 讓宿主重寫後重啟兩邊；
- 同一台機器同時跑兩個宿主：後啟動的偵測到 `bridge.json` 裡的 `pid` 仍存活，會**跳過橋啟動**，只有先啟動的那個能連編輯器。

**`launch` / `build` 卡住**
這兩個工具提交的是長任務，回傳的是任務句柄而非執行結果：用 `get_task_result` 取結果、`list_executing_tasks` 看佇列、`cleanup_tasks` 清記錄。編輯器編譯可能持續數分鐘，先確認任務仍在佇列中再判斷為故障。

## 4. 測試問題

**`ForgeMindServerTest` 預建置失敗**
啟動時先建置**宿主**、再依次建置每個外掛專案並 staging 到 `<宿主輸出目錄>\plugins\<外掛名>\`（目標目錄先清空，避免舊 DLL 被重複載入）；任何一步失敗即退出回傳 1，一個用例都不跑。外掛識別標準是「目錄內含 `*.manifest.json`」。CI 已保證產物新鮮時可加 `--NoBuild` 跳過整個預建置。

**測試執行日誌 / 輸出找不到**
執行目錄被硬編碼為 `d:\ForgeMind\TestRuns\<yyyyMMdd_HHmm>\`（日誌 `test.log`、每個用例的 IR 落盤也在其下）。**機器上沒有 D 碟、或 D 碟不可寫時這一步會直接失敗**，需改原始碼中的執行目錄常數或調整磁碟代號。

**測試 fail-fast 中斷**
用例按 Group 分組、組內按 Order 升序執行，首個失敗即停止該組。`launch editor`（Order=0）與 `close editor`（Order=int.MaxValue）帶 `MustRun` 標記，單用例過濾時也會被執行，保證編輯器被正確開關。修復後用 `ForgeMindServerTest.exe --Test <group>` 重跑該組。

**測試依賴編輯器 / 範例專案**
`Task\UE5_0\` 用例需要 UE 編輯器與會話；純資料處理用例（SPK / 掃描）在 `ForgeMind.PublicTests` 執行，無編輯器依賴。

## 5. 資料 / 資產問題

**`asset` 讀取失敗**
離線讀取 `.uasset` 的版本表在 `ForgeMind.Assets\UAsset\UAssetVersions.cs`；版本不在表內即解析失敗，需升級工具或換用匹配引擎版本匯出的資產。開源側 `asset` 的 `read_ir` 只能讀已有 IR。

**`.spk` 無法載入**
- `ForgeMind.EngineScanner` **不接受命令列參數**：它從自身目錄向上找 `*.sln` 定位儲存庫根，再在儲存庫內找標記檔案 `engine.spk.log`，並在**標記檔案所在目錄**寫出（或覆寫）`engine.spk`；找不到標記即報 `no 'engine.spk.log' found under ...` 並回傳 1。因此「手動指定輸出路徑」是不可行的，移動過目錄樹就會失敗；
- 寫出前會先刪除同名舊檔案，避免新舊條目混雜；
- CRC 由 `Speedy` 的 Crc32 保證，被截斷或竄改的套件會校驗失敗。

## 6. 其他

**日誌怎麼開**
`LogManager`（`OpenSource\ForgeMindServer\Compat\Log.cs`）所有輸出走 stderr，類別名預設取呼叫方形別名（`GetLogger<T>()`），訊息文字本身帶 `[ForgeMindServer]` / `[Bridge]` / `[Plugins]` 等前綴用於區分模組；需要落盤時用 `LogManager.Instance.AddSink(...)` 掛自訂 sink（測試宿主即用檔案 logger 寫 `test.log`）。橋側日誌看 UE 編輯器的 `LogForgeMindBridge` 輸出。

**`candela` 工具報模型缺失**
提示形如 `No Candela model package is deployed - expected <manifest> in one of: Candela/, Models/Candela/ next to the plugin, or the CANDELA_MODEL_DIR directory`。模型**不會聯網下載**，需手動放置模型套件，或用 `CANDELA_MODEL_DIR` 指向模型目錄（優先順序：工具參數 `DirOverride` > `CANDELA_MODEL_DIR` > 外掛旁目錄）。

**商業能力相關問題**
DSL 語法、授權與 License 問題請聯絡發佈方；OpenSource 版本不解析 license、無權限閘門，能力固定開放（見 `security.md`）。
*（內容由 AI 生成，僅供參考）*
