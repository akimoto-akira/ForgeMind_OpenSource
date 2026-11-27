# ForgeMind DSL（領域特定語言）

> 本文檔介紹 ForgeMind DSL 是甚麼、它如何運作，以及它在整個系統中的角色。面向希望了解或使用 ForgeMind DSL 的開發者。

---

## 1. DSL 是甚麼

**DSL（Domain-Specific Language，領域特定語言）** 是 ForgeMind 中讓 AI 批次建立／修改遊戲引擎資產的**宣告式程式碼通道**。

它允許 AI 用接近 C# 語法風格的可讀文字，描述要建立或修改的引擎資產（如藍圖、材質、行為樹等），然後透過翻譯器轉換為結構化的中間表示（IR，Intermediate Representation），再發送到引擎編輯器中套用。

### 1.1 核心模型

理解 ForgeMind DSL 的核心，是理解以下這條管線：

```
AI
  ↓  輸出 DSL 字串
DSL
  ↓  翻譯器翻譯
IR（中間表示）
  ↓  Bridge 傳輸
Companion（引擎適配器）
  ↓  套用
Engine Asset（引擎資產）
```

這條管線分為兩個階段：

- **翻譯期**（MCP 伺服器端側）：DSL 文字被解析器翻譯為 IR JSON。翻譯器只做語法分析，不編譯、不解析外部引用、不存取磁碟。任何翻譯錯誤都會終止整批，IR 不會發送到引擎。
- **套用期**（引擎側）：Companion 接收 IR JSON，逐一資產套用建立／更新／刪除操作。某一資產的失敗不影響同批次的其他資產。

### 1.2 DSL 與 MCP Action 的關係

ForgeMind 的 AI 控制能力來自兩類工具：

| 維度 | MCP Action | DSL |
|------|-----------|-----|
| 粒度 | 單一實體精確控制 | 批次宣告式建立／修改 |
| 示例 | 新增一個變數、連接一條連線 | 一段文字建立整個藍圖資產 |
| 通道 | 直接透過 Bridge 發往引擎 | 先翻譯為 IR，再透過 Bridge 發送 |
| 定位 | 細節調整 | 整體架構搭建 |

兩者是**互補**關係——DSL 負責「從無到有」批次建構，Action 負責「從有到優」精確調整。

---

## 2. DSL 在系統中的位置

```
┌─────────────┐   MCP   ┌──────────────────────────┐
│  AI 用戶端    │ ◄────► │  ForgeMindServer（宿主）   │
└─────────────┘         │  • 接收 DSL 字串             │
                        │  • 呼叫翻譯器產出 IR          │
                        │  • 透過 Bridge 發送 IR       │
                        └────────────┬─────────────┘
                                     │ 本地 TCP 橋
                        ┌────────────▼─────────────┐
                        │  Companion（引擎適配器）    │
                        │  • 接收 IR                │
                        │  • 逐一資產套用            │
                        │  • 編譯 / 儲存             │
                        └──────────────────────────┘
```

DSL 在 ForgeMind 中的位置：
- AI 輸出 DSL 宣告文字
- MCP `dsl` 工具接收文字，呼叫翻譯器產出 IR JSON
- IR JSON 透過 TCP Bridge 發送到線上引擎編輯器
- Companion（引擎適配器）在編輯器中套用，完成資產生成

---

## 3. DSL 基本語法風格

DSL 借用 C# 的語法形狀，但**不經過 C# 編譯器**。它模仿 C# 的書寫習慣，但對編譯器內部的語意分析（型別檢查、重載決議等）由翻譯器自行接管。

### 3.1 宣告塊結構

每個 DSL 宣告塊是一個帶有 `[Attribute]` 的頂層類別（或 struct/enum）宣告：

```csharp
[DomainAttr(Path = "/Game/Path/AssetName", Mode = Create)]
[AdditionalAttributes]
public class AssetName
{
    // 變數、元件、函式等成員宣告
}
```

### 3.2 Create / Update / Delete 模式

所有領域統一支援三種操作模式：

| Mode 值 | 含義 | 載荷 |
|---------|------|------|
| `Create` | 建立新資產 | `definition`（完整資產定義） |
| `Update` | 修改既有資產 | `patches`（成員級目標狀態陣列） |
| `Delete` | 刪除整個資產 | 空 `patches` |

**Create 示例：**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Create)]
[Extends(typeof(Actor))]
public class BP_Chest
{
    [Variable] float Health = 100f;
}
```

**Update 示例：**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Update)]
public class BP_Chest
{
    [Variable] float MaxHealth = 200f;     // 資產中不存在 → 新增
    [Variable(Category = "Stats")]
    float Health = 90f;                    // 資產已存在 → 取代
    [Delete]                              // 標註刪除
    float LegacyVariable;                  // → 刪除既有成員
}
```

Delete 的實際操作型別（add / replace / delete）由 Companion 根據成員在目標資產中是否存在以及是否標註了 `[Delete]` 來推斷，而非由 DSL 宣告。

**Delete 示例：**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_OBSOLETE", Delete = true)]
public class BP_OBSOLETE { }
```

### 3.3 引用其他資產 — using 別名

DSL 支援 using 別名語法，用於簡化跨資產引用：

```csharp
// 檔案級 using（對所有塊生效）
using WoodTex = "/Game/Textures/T_Wood.uasset";

// 塊內 using（僅該塊有效）
[Blueprint(Path = "/Game/Chest/BP_GoldenChest", Mode = Create)]
public class BP_GoldenChest
{
    using GoldMat = "/Game/Materials/M_Gold.uasset";
    [Variable] MaterialInstance Mat = MaterialInstance(GoldMat);
}
```

這是 DSL 的語法約定——可以使用 `using` 將識別碼映射為資產路徑字串，方便在宣告中引用。

### 3.4 跨塊型別引用

除顯式 using 外，DSL 還支援隱式的跨塊型別引用：

如果一個頂層宣告是 `[Blueprint(Path="/Game/AI/BP_Hunter")] public class BP_Hunter { ... }`，則後續塊中可以直接使用 `BP_Hunter` 識別碼，它會自動解析為資產路徑 `"/Game/AI/BP_Hunter"`。

### 3.5 註釋

DSL 支援 C# 風格註釋：
- `//` 單行註釋
- `/* */` 塊註釋

註釋不產生 IR 輸出。

---

## 4. IR（中間表示）

IR 是翻譯器與 Companion 之間的中間翻譯產物——JSON 格式的結構化資產描述。它是 DSL 和引擎之間的「橋樑語言」。

### 4.1 Batch IR 與單資產 IR

**Batch IR**（多資產批次）：
```json
{
  "version": "5.6",
  "batch": true,
  "assets": [
    { "assetType": "blueprint", "path": "/Game/BP_A", "mode": "create", ... },
    { "assetType": "material",  "path": "/Game/M_Wood", "mode": "create", ... }
  ]
}
```

**單資產 IR**：
```json
{
  "version": "5.6",
  "assetType": "blueprint",
  "path": "/Game/Blueprints/BP_Chest",
  "mode": "create",
  "compile": true,
  "save": false,
  "definition": { ... }
}
```

### 4.2 單資產 IR 欄位說明

| 欄位 | 型別 | 說明 |
|------|------|------|
| `version` | string | 引擎版本（如 `"5.6"`），必須精確匹配引擎主版本 |
| `assetType` | string | 領域型別（由塊上的 Attribute 決定） |
| `path` | string | 資產路徑（必填） |
| `mode` | string | `create` / `update` / `delete` |
| `compile` | bool | 套用後是否編譯（預設 true） |
| `save` | bool | 套用後是否儲存到磁碟 |
| `patches` | array | update 模式必填（成員級目標狀態，無 op 欄位） |
| `definition` | object | create 模式必填（資產完整定義） |

> **模式與載荷的強制約束**：`mode=create` 必須攜帶 `definition`、不得出現 `patches`；`mode=update` 必須攜帶 `patches`、不得出現 `definition`；`mode=delete` 攜帶空 `patches`。不一致即為無效載荷。

### 4.3 雙向對稱性

ForgeMind 的 IR 在「寫方向」（`apply_asset_ir`）和「讀方向」（`get_asset_ir`）使用**相同的 payload 結構**：

| 方向 | 命令 | `mode` 值 |
|------|------|----------|
| 寫 | `apply_asset_ir` | `create` / `update` / `delete` |
| 讀 | `get_asset_ir` | `read` |

這讓 AI 可以「讀取 → 修改 mode → 寫回」同一條 IR，無需 schema 轉換。

---

## 5. 領域識別與路由

### 5.1 Attribute 決定領域

DSL 字串中的每個宣告塊透過其攜帶的 `[Attribute]` 標記自動確定資產型別：

```csharp
[Blueprint(Path = "...")]          // → 藍圖翻譯器 → assetType = "blueprint"
[Material(Path = "...")]           // → 材質翻譯器 → assetType = "material"
[BehaviorTree(Path = "...")]       // → 行為樹翻譯器 → assetType = "behavior_tree"
```

**Attribute → assetType 映射表**（與 `OpenSource\ForgeMindServer\DSL\ParserFactory.cs` 的 `DomainMap` 一一對應，共 28 項；表序即原始碼宣告順序，專有屬性在前、通用屬性在後）：

| Attribute | assetType |
|-----------|-----------|
| `[WidgetBlueprint]` | `widget_blueprint` |
| `[AnimBlueprint]` | `anim_blueprint` |
| `[MaterialInstance]` | `material_instance_constant` |
| `[MaterialFunction]` | `material_function` |
| `[BehaviorTree]` | `behavior_tree` |
| `[Blackboard]` | `blackboard` |
| `[InputAction]` | `input_action` |
| `[InputMappingContext]` | `input_mapping_context` |
| `[NiagaraEmitter]` | `niagara_emitter` |
| `[NiagaraSystem]` | `niagara_system` |
| `[MetaSoundSource]` | `meta_sound_source` |
| `[ChaosSolver]` | `chaos_solver_actor` |
| `[GroomBinding]` | `groom_binding_asset` |
| `[Landscape]` | `landscape` |
| `[FoliageType]` | `foliage_type` |
| `[PhysicsAsset]` | `physics_asset` |
| `[PaperFlipbook]` | `paper_flipbook` |
| `[PaperTileMap]` | `paper_tile_map` |
| `[PaperSprite]` | `paper_sprite` |
| `[LevelSequence]` | `level_sequence` |
| `[Enum]` | `user_defined_enum` |
| `[Struct]` | `user_defined_struct` |
| `[Material]` | `material` |
| `[LevelBlueprint]` | `level_blueprint` |
| `[BlueprintFunctionLibrary]` | `blueprint_function_library` |
| `[MacroLibrary]` | `blueprint_macro_library` |
| `[BlueprintInterface]` | `blueprint_interface` |
| `[Blueprint]` | `blueprint` |

> 上表是宿主側的**領域識別**依據（決定 `assetType`）；某個領域是否真的有翻譯器可用，取決於是否已註冊對應的 `ITranslator`（見 §9）。`material_instance_constant` 由 `[MaterialInstance]` 宣告，不由 `[Material]` 推斷。

### 5.2 路由規則

- 解析器對每個宣告塊只取**宣告頭部文字**（從塊首到第一個未加引號的 `{` 或 `;`）做領域名匹配，因此成員級 Attribute 不參與領域識別
- 匹配是 token 級精確匹配（正則 `\[([A-Za-z_][A-Za-z0-9_]*)` 抓取屬性名後在映射表中做 Ordinal 精確查找），不做子字串匹配
- 一個塊內出現多個 Attribute 時，**按原始碼中的書寫順序取第一個命中映射表的屬性**（不是按映射表順序）：
  - `[WidgetBlueprint(Path="...")]` → `widget_blueprint`
  - 若寫成 `[Serializable]`、`[Blueprint(Path="...")]`、`[WidgetBlueprint]` 這樣把 `[Blueprint]` 寫在前面，命中的是 `blueprint` —— 專有屬性必須寫在通用屬性之前
- **未識別的 Attribute 不會靜默回退**：塊內沒有任何屬性命中映射表時拋出 `UnrecognizedDomainException`（`FM1001`），終止整批

### 5.3 一份 DSL 中混合多個領域

一份 DSL 字串可以包含**任意數量、任意領域**的宣告塊：

```csharp
using WoodTex = "/Game/Textures/T_Wood.uasset";

// ── 塊 1：藍圖領域 ──
[Blueprint(Path = "/Game/AI/BP_Hunter", Mode = Create)]
[Extends(typeof(Actor))]
public class BP_Hunter
{
    [Variable(Category = "Stats")]
    float Health = 100f;
}

// ── 塊 2：行為樹領域 ──
[BehaviorTree(Path = "/Game/AI/BT_Hunter", Mode = Create)]
public class BT_Hunter { }

// ── 塊 3：材質領域 ──
[Material(Path = "/Game/Materials/M_Wood", Mode = Create)]
public function M_Wood
{
    BaseColor = Texture2D(WoodTex);
    Roughness = 0.7f;
}
```

同一份 DSL 中的所有宣告塊各自獨立翻譯、各自產出 IR，拼裝為一條 Batch IR 透過 Bridge 一併發送到引擎。

---

## 6. Bridge 與 Companion

### 6.1 Bridge 傳輸

IR 透過本地 TCP 橋發送到引擎編輯器：
- 橋接層負責將 IR 可靠送達引擎側
- Bridge 為 ForgeMind 的本地行程間通訊基礎設施，宿主側維護橋伺服器，引擎適配器側維護橋用戶端

### 6.2 Companion 的職責

Companion 是引擎內的適配器外掛（如 ForgeMindForUE）。它的職責包括：

1. **接收 IR JSON** → 按 `assetType` 分派到引擎領域處理器
2. **Create**：按 `definition` 建構完整資產 → 註冊到資產註冊表 → 可選編譯 → 可選儲存磁碟
3. **Update**：按 `patches` 套用成員級修改（add / replace / delete 由 Companion 推斷）
4. **Delete**：卸載資產包 → 從資產註冊表移除 → 刪除磁碟檔案
5. **結果回報**：逐一資產回傳 success / error，write 方向回傳 `patchResults[].actualOp`

> 某一資產的失敗不影響同批次其他資產（無交易回滾），這是 ForgeMind 的明確設計選擇——編輯器資產的狀態空間大、交易成本高，部分成功優於全部放棄。

---

## 7. 診斷與錯誤處理

DSL 的錯誤處理分兩個階段：

| 階段 | 錯誤型別 | 處理方式 |
|------|----------|----------|
| 翻譯期（MCP 側） | 語法錯誤、未識別的 Attribute、缺少必填參數等 | 任何 Error → 整批終止，IR 不上 Bridge |
| 套用期（Companion 側） | 資產不存在、型別不匹配、編譯失敗等 | 單一資產失敗，不影響同批次其他資產 |

翻譯期的警告（Warn）不影響整批，但會附在回應文字中回傳給 AI。

### 7.1 翻譯期診斷碼

翻譯期診斷碼分 `FM1xxx`（框架／批次拼裝層）與 `FM11xx`（成員與呼叫校驗層）。級別為 **Error** 時整批終止、IR 不上 Bridge；**Warning** 只記錄不中斷（見 `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`）。

| 錯誤碼 | 級別 | 含義 | 觸發位置 |
|--------|------|------|----------|
| `FM1000` | Error | DSL 程式碼為空 | `BatchIRAssembler` |
| `FM1001` | Error | 未識別的領域：塊內屬性均不在 `DomainMap` 中，或塊內沒有領域屬性 | `ParserFactory.DetectAssetType` → `UnrecognizedDomainException` |
| `FM1002` | Error | 領域翻譯失敗（翻譯器拋出異常的通用兜底碼） | `BatchIRAssembler` / 各領域翻譯器 |
| `FM1003` | Warning | 塊內出現未標註領域標記的成員（如 AnimBlueprint 塊內缺 `[Variable]` / `[NativeOverride]` / `[BlueprintEvent]` / `[LinkLayer]`），該成員被跳過 | 各領域翻譯器 |
| `FM1004` | Error | 非法 Mode 值，或布林字面量位置給了非 `true` / `false` 內容 | `DomainTranslatorBase.ResolveMode` / `ParseBoolLiteral` |
| `FM1005` | Error | 缺少必填參數：`Mode`（`Create` / `Update` / `Delete`）或 `Path` | `DomainTranslatorBase.ResolveMode` / `ResolvePath` |
| `FM1006` | Error | DSL 中沒有任何頂層宣告塊（class / struct / enum） | `BatchIRAssembler` |
| `FM1007` | Error | 塊產出的 IR 不是合法 JSON，或頂層不是 JSON 物件 | `BatchIRAssembler` |
| `FM1101` | Warning | 翻譯器遇到未知／未支援的成員或語法，跳過該成員並繼續 | `BlueprintTranslator` / `BlueprintInterfaceTranslator` / `UserDefinedEnumTranslator` / `UserDefinedStructTranslator` |
| `FM1102` | Error | 呼叫的函式在掃描索引中不存在，或存在宣告但無重載匹配呼叫點 | `DslValidator` |
| `FM1103` | Error | 位置實參個數超過函式形參個數 | `DslValidator` |
| `FM1104` | Error | 命名實參在函式形參中不存在 | `DslValidator` |

> 上表依據 `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`、`OpenSource\ForgeMindServer\DSL\ParserFactory.cs` 與 `Commercial\ForgeMind.Dsl\`（`BatchIRAssembler.cs`、`DomainTranslatorBase.cs`、`Validation\DslValidator.cs`、`Translators\`）彙總；`FM11xx` 段屬商業外掛中的成員校驗實作。

### 7.2 主要資產級錯誤碼（套用期）

| 錯誤碼 | 含義 |
|--------|------|
| `ASSET_NOT_FOUND` | 資產路徑不存在（update / delete 場景） |
| `ASSET_ALREADY_EXISTS` | 路徑已存在（create 場景，預設不覆寫） |
| `ASSET_TYPE_MISMATCH` | 型別不匹配 |
| `ASSET_LOCKED` | 資產在編輯器中被鎖定 |

---

## 8. DSL 領域的擴展

### 8.1 領域的組成

一個完整的 DSL 領域由以下部分組成：

1. **Attribute 標記** — 如 `[Blueprint]`、`[Material]`，用於路由識別
2. **領域翻譯器實作** — 負責將該領域的 DSL 宣告翻譯為 IR JSON
3. **DSL 語法文件** — 定義該領域的宣告規則和 Attribute 參數
4. **IR schema 約定** — 定義該領域 `definition` / `patches` 的 JSON 結構
5. **Companion 領域處理器** — 引擎側的對應實作，按 IR 在編輯器中套用資產

### 8.2 新增領域的基本步驟

1. 定義領域的根 Attribute 名（如 `[NewDomain]`）
2. 實作領域翻譯器（繼承翻譯器基類，override 語法樹存取方法提取領域語意，產出 IR JSON）
3. 註冊到框架，使解析器能透過 `assetType` 找到該翻譯器
4. 編寫 DSL 語法文件和 IR schema 約定
5. 在引擎 Companion 側實作對應領域處理器

新領域的加入**不需要修改宿主程式碼**——框架透過註冊機制發現新領域翻譯器。

### 8.3 翻譯器的實作原則

翻譯器遵循以下行為契約，擴展 DSL 領域時應遵守：

- **純函式**：翻譯器的輸入是 DSL 字串，輸出是 IR JSON，無副作用、無狀態殘留。保證同一段 DSL 始終產出相同的 IR。
- **僅做語法分析**：翻譯器不執行 C# 編譯、不存取磁碟、不解析外部資產，只將 DSL 的語法形狀翻譯為 IR。語意校驗由引擎側負責。
- **錯誤恢復**：能容忍 DSL 中的非標準寫法（如字串賦值給 using 別名），不因此中斷翻譯。
- **未知語法降級**：遇到無法精確翻譯的語法時回報警告而非錯誤，留給引擎套用階段處理。

---

## 9. 開源與商業邊界

ForgeMind 的 DSL 能力分為兩部分：

### 9.1 OpenSource（公開核心）

開源核心提供 DSL 的宿主框架，程式碼位於 `OpenSource\ForgeMindServer\DSL\`：

- **解析框架**：`ParserFactory.cs`（Roslyn 單次 `ParseText` → 按頂層宣告切塊 → 頭部屬性識別 `assetType`，含 `DomainMap` 28 項映射）、`UnrecognizedDomainException.cs`
- **擴展契約與註冊表**：`ITranslator.cs` / `TranslatorRegistry.cs`（領域翻譯器註冊與查找）、`IIrConverter.cs` / `IrConverterRegistry.cs`（各領域 IR 轉換器註冊）
- **診斷通道**：`DiagnosticReporter.cs`（`DiagnosticEntry` / `DiagnosticSeverity`，診斷與 IR 分屬兩個通道，診斷不進入 Bridge 載荷）
- **成員目錄**：`Catalog\ParentAssetMemberIndex.cs`（父資產成員索引）
- **開源不包含領域翻譯器**：具體領域的翻譯邏輯（藍圖、材質、行為樹等）不在開源核心內

### 9.2 Commercial（商業擴展）

商業擴展模組 `Commercial\ForgeMind.Dsl\` 在開源框架之上提供：

- **全部具體領域翻譯器**：`Translators\`（Blueprint、WidgetBlueprint、AnimBlueprint、BlueprintFunctionLibrary、BlueprintInterface、MacroLibrary、LevelBlueprint、Material、MaterialInstance、MaterialFunction、BehaviorTree、Blackboard、InputAction、InputMappingContext、NiagaraEmitter、NiagaraSystem、MetaSoundSource、ChaosSolver、GroomBinding、Landscape、FoliageType、PhysicsAsset、PaperFlipbook、PaperTileMap、PaperSprite、LevelSequence、UserDefinedEnum、UserDefinedStruct，另有共享 `TranslatorKit.cs` 與 `GraphCallLowering.cs`）
- **批次拼裝與基類**：`BatchIRAssembler.cs`（切塊 → 翻譯 → 組裝 Batch IR，產出 `FM1000`–`FM1007` 診斷）、`DomainTranslatorBase.cs`（Path / Mode 解析與校驗基線）
- **成員／呼叫校驗**：`Validation\DslValidator.cs`（`FM1102`–`FM1104`）
- **MCP `dsl` 工具入口**：`DslTool.cs` + 外掛裝配 `DslPlugin.cs` / `DslRegistrar.cs` / `ForgeMind.Dsl.manifest.json`
- **IR 轉換器**：`PluginIrConverter.cs`（領域專屬 IR 處理），配合 `ParentAssetPrefetcher.cs`（父資產預取）

> 開源核心定義框架與擴展機制；具體領域能力（藍圖、材質、行為樹等的 DSL 語法與翻譯器）由商業擴展模組提供。開源用戶可以基於框架註冊自訂領域翻譯器，擴展自己的 DSL 能力。

---

## 10. 行為約束與設計原則

| 標籤 | DSL 行為 | 含義 |
|------|----------|------|
| 語法風格 | 模仿 C# | AI 訓練資料中 C# 最多，降低心智負擔 |
| 節點座標 | DSL 不表達 | 只關注「有甚麼、怎麼連」的拓撲語意；佈局由引擎自動生成 |
| Path 必填 | 是 | 命名規範與模組歸屬由 AI 顯式決定 |
| 版本匹配 | 精確主版本 | IR 的 `version` 必須匹配引擎主版本 |
| 交易策略 | 無回滾 | 同一批次內部分資產失敗不影響其他資產 |
| 試運行 | 不存在 | IR 只下發引擎，不回吐給呼叫方 |
| 未識別 Attribute | 終止整批 | 靜默回退會導致 AI 在不知不覺中建立錯誤型別的資產 |
| Update patch | 表達目標狀態 | patch 不攜帶 op 欄位，操作由 Companion 按成員存在性推斷 |

---

## 11. 快速參考

### DSL 宣告塊模板

```csharp
using SomeAsset = "/Game/Path/SomeAsset.uasset";

[DomainAttr(Path = "/Game/Path/YourAsset", Mode = Create)]
[AdditionalAttribute]
public class YourAsset
{
    using BlockAlias = "/Game/Path/AnotherAsset.uasset";
    [Variable] float YourVariable = 1f;
    [Function(Pure = true)]
    bool YourFunction() => YourVariable > 0;
}
```

### IR 單資產模板

```json
{
  "version": "<major.minor>",
  "assetType": "<snake_case_type>",
  "path": "/Game/Path/Asset",
  "mode": "create",
  "compile": true,
  "save": false,
  "definition": { }
}
```

### 管線速覽

```
AI 用戶端
  → DSL（含一個或多個領域的宣告塊文字）
  → MCP dsl 工具（翻譯期）
    → 解析器按 Attribute 路由到領域翻譯器
    → 各翻譯器產出 IR JSON
  → Batch IR（{ version, batch, assets })
  → Bridge（本地 TCP）
  → Companion（套用期）
    → 逐一資產 Create / Update / Delete / Compile / Save
  → Engine Asset
```
