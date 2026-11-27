# ForgeMind 對外宣傳

## 一句話介紹

ForgeMind 是以 MCP 為介面的遊戲引擎控制平台：把 Unreal Engine 的工程管理、資產讀取、啟動 / 建置 / 編輯器操作開放給 AI 用戶端，讓 AI 像操作工具一樣操作引擎。

## 核心亮點

- **MCP 原生接入**：標準 MCP 協議，`POST /mcp` 走 JSON-RPC，`GET /sse` + `POST /messages` 走 SSE 會話，另有 `--stdio` 模式供不支援 HTTP 的用戶端直連。預設 `127.0.0.1:8765`，主流 AI 用戶端改一行設定即可連上。
- **開源切片可自建**：公開倉庫含宿主、5 個開源外掛（`OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`）、共享庫（`Candela.Core`、`Scan` 系列、`Speedy`）、UE 適配器外掛與測試工程的完整原始碼，可自行建置、本地除錯與擴展；原始碼頭部統一標註 `LicenseRef-Proprietary`，倉庫 README 的 License 章節為 `Proprietary — See LICENSE`，**並非 Apache-2.0**，再分發與商用授權以發佈方許可條款為準。
- **引擎適配器架構**：宿主與引擎透過本機 TCP 橋解耦，橋訊框為「4 位元組長度 + JSON」的通用協議，宿主側不依賴任何引擎型別；UE 側是一個獨立外掛（`Plugins/ForgeMindForUE`，單一 Editor 模組，藍圖 IR 抽取也在此實作）。
- **工具集克制且可裁剪**：宿主只內建 4 個執行控制工具（`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`），其餘 10 個（`engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` / `asset` / `knowledge` / `candela`）全部由外掛注入，按目錄放置即生效、移除即下線。
- **離線資產讀取**：無需開啟編輯器即可解析 `.uasset`（`ForgeMind.Assets` 自帶讀取/寫入實作），並可透過 `asset` 工具的 `read_ir` 直接讀取藍圖 IR；掃描結果按 SPK 分包落盤，供知識檢索複用。
- **本地 CPU 翻譯**（`candela` 工具）：`inspect` / `tokenize` / `translate` 三個動作在本機 CPU 上跑，模型目錄按 `DirOverride` → `CANDELA_MODEL_DIR` → 外掛目錄順序探測，不連網下載任何模型。

## 商業版（一句話）

商業版在 OpenSource 基礎上提供 DSL 資產生成（以人類可讀文字生成引擎資產）、商業授權能力與企業支援；DSL 語法細節與授權方式請聯繫發佈方。

## 對外紀律

- 不承諾未發佈功能；路線圖以 `roadmap.md` 為準。
- 不貶低同類工具；不對外披露商業模組內部實作（授權演算法、DSL 內部 IR 規則等）。
- 涉及原始碼行為一律以公開切片為準，不確定事項標註「待確認」。
