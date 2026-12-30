# ForgeMind 貢獻指南

感謝你關注 ForgeMind。公開倉庫對應 ForgeMind 的 OpenSource 發佈切片，僅包含對外發佈的開源專案、測試與範例工程。商業模組（DSL 領域翻譯器、授權體系等）不在公開倉庫內，貢獻前請先了解範圍劃分。

## 1. 公開倉庫結構

開源切片（即你 clone 到的倉庫）頂層結構如下：

```
ForgeMind.sln                          # 解決方案（含對商業專案的引用，見下）
OpenSource\                            # 開源專案
  ForgeMindServer\                     # MCP 伺服器端（宿主）
  ForgeMind.OfflineEngineKit\          # 引擎離線工具外掛（engine/project/launch/build/editor 等）
  ForgeMind.Assets\                    # 資產讀取外掛（asset）
  ForgeMind.Knowledge\                 # 知識檢索外掛（knowledge）
  ForgeMind.Candela\                   # Candela 本地翻譯模型外掛（candela，僅 CPU）
  ForgeMind.Candela.Core\              # Candela 共享類別庫（BPE 分詞器 / 語料儲存 / 模型包格式 / CPU 特性探測）
  ForgeMind.EngineScanner\             # 引擎掃描器（命令列）
  ForgeMind.Scan\                      # 掃描打包
  ForgeMind.Scan.Abstractions\         # 掃描抽象
  ForgeMind.Scan.Unreal\               # UE 掃描實作（DocumentEngine）
  ForgeMind.Speedy\                    # SPK 打包格式
UEProject\
  ForgeMind_5_0\                       # 範例 UE 工程（5.0–5.9 相容）
tests\
  ForgeMind.PublicTests\               # 公共單元測試（SPK / 掃描資料）
  ForgeMind.SpkTool\                   # SPK 讀取 / 名稱解析仲裁命令列（引用 Commercial\ForgeMind.Dsl，公開切片中無法獨立建置）
  ForgeMindServerTest\                 # 伺服器端整合測試（需 UE 編輯器）
```

> 注意：當前開發倉庫的解決方案檔（`ForgeMind.sln`）包含 Commercial 專案引用（如 `Commercial\ForgeMindLicenseGenerator`、`Commercial\ForgeMindLicenseServer`）；公開發佈物**不包含 `Commercial/` 目錄**，因此 OpenSource 用戶應按公開專案逐個建置（見 §3），不要直接 `dotnet build ForgeMind.sln`。

## 2. 開源邊界

- **OpenSource\**：全部開源（Apache-2.0），是貢獻的主要區域。
- **UEProject\**：範例工程開源，但切片匯出時排除 `*.uasset` 二進位資產（Content 下僅保留地圖等文字資產與目錄骨架）。
- **tests\**：開源，貢獻需配套測試。
- **Commercial 不在公開倉庫**：DSL 領域翻譯器、商業授權等不出現於切片；開源程式碼禁止引用商業模組型別。
- 匯出時自動排除 `bin` / `obj` / `Binaries` / `Intermediate` / `Saved` / `DerivedDataCache` 等建置產物與臨時目錄；檔頭的許可證標識在匯出時統一替換為 Apache-2.0。

## 3. 建置

```powershell
# 逐個建置（不要直接建置整個 sln，見上）
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
dotnet build OpenSource\ForgeMind.Scan.Abstractions\ForgeMind.Scan.Abstractions.csproj
dotnet build OpenSource\ForgeMind.Scan\ForgeMind.Scan.csproj
dotnet build OpenSource\ForgeMind.Scan.Unreal\ForgeMind.Scan.Unreal.csproj
dotnet build OpenSource\ForgeMind.Speedy\ForgeMind.Speedy.csproj
# 外掛專案（建置後需將產物 + 同名 .manifest.json 放入宿主 plugins 目錄）
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
# 命令列工具（非外掛，不放入 plugins 目錄）
dotnet build OpenSource\ForgeMind.EngineScanner\ForgeMind.EngineScanner.csproj
```

`ForgeMind.Candela` 依賴 `ForgeMind.Candela.Core`（建置時自動作為專案引用一併編譯）；`tests\ForgeMind.SpkTool` 引用 `Commercial\ForgeMind.Dsl`，公開切片中缺該商業專案，**不能**作為公開貢獻的建置目標。

宿主從 `<宿主目錄>\plugins\` 載入外掛（可用環境變數 `FORGEMIND_PLUGINS_DIR` 覆寫）；外掛包 = 主 DLL + 同名 `.manifest.json` + 依賴（見 `development-guide.md` §3）。

## 4. 程式碼規範

- 所有原始檔頭部保留 SPDX 許可證標識與版權聲明（當前為 Apache-2.0）。
- 命名空間按模組組織（`ForgeMindServer.*` / `ForgeMind.*`），公共契約走 `ITool` / `IPlugin` 等抽象介面。
- 伺服器端工具類別必須提供完整 `Description` 與參數 Schema（這些文字會直接暴露給 AI 用戶端）。
- 引擎適配器程式碼遵守對應引擎編碼規範（當前 UE 側：型別前綴 F / U / T、`TEXT()` 巨集、遊戲執行緒安全約束）。
- 新增程式碼不得引用、依賴任何商業模組。

## 5. PR 流程

1. 從 `main` 拉取分支，命名建議 `feat/<描述>` 或 `fix/<描述>`。
2. 提交訊息：`<型別>: <一句話說明>`。
3. 提交前自檢：
   - 按 §3 逐個建置，全部通過；
   - 涉及橋命令 / 工具行為改動時，`ForgeMindServerTest` 相關 Group 通過（執行方式見 `development-guide.md` §6）；
   - 涉及 SPK / 掃描資料改動時，`ForgeMind.PublicTests` 通過；
   - 未引入對商業模組的引用；
   - 同步更新 `docs\zh-CN\` 對應篇目。
4. 發起 PR 時填寫：改動內容、測試結果摘要、是否需要維護者複核特定模組。
5. 維護者審核要點：開源邊界、API 相容、測試覆蓋。

## 6. 測試要求

- 橋命令 / 工具行為 / 適配器邏輯變更必須配套測試用例（`tests\ForgeMindServerTest\Task\` 下新增 `*_Tests.cs`）。
- 伺服器端整合測試需要 UE 編輯器環境；純資料處理（SPK、掃描）測試放 `tests\ForgeMind.PublicTests\`，無引擎依賴。
- 用例需能在預設順序下穩定通過（fail-fast，首個失敗即停）。

## 7. 文件貢獻

- 中文文件位於 `docs\zh-CN\`；內容需與原始碼事實一致，不確定的標註「待確認」。
- 修改對外工具清單時同步更新 `tools-reference.md`。
- 商業能力（DSL 語法、授權機制）在文件中僅作概述，不展開內部細節。

## 8. 行為準則

- 尊重既有設計決策（橋協議、工具契約、SPK 格式），重大變更先發起討論。
- 不對外貶低競品；宣傳性內容見 `promo.md` 的對外紀律。
