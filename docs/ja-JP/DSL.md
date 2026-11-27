# ForgeMind DSL（ドメイン固有言語）

> 本書では、ForgeMind DSL とは何か、どのように動作するのか、そしてシステム全体においてどのような役割を担うのかを説明します。ForgeMind DSL の理解や利用を目指す開発者向けです。

---

## 1. DSL とは

**DSL（Domain-Specific Language、ドメイン固有言語）**は、ForgeMind において AI がゲームエンジンのアセットを一括で作成/変更するための**宣言型コードチャネル**です。

AI が C# に近い構文スタイルの可読テキストで、作成または変更するエンジンアセット（ブループリント、マテリアル、ビヘイビアツリーなど）を記述し、それをトランスレータによって構造化された中間表現（IR、Intermediate Representation）へ変換したうえで、エンジンエディタへ送信して適用することを可能にします。

### 1.1 コアモデル

ForgeMind DSL の核心は、次のパイプラインを理解することにあります：

```
AI
  ↓  输出 DSL 字符串
DSL
  ↓  翻译器翻译
IR（中间表示）
  ↓  Bridge 传输
Companion（引擎适配器）
  ↓  应用
Engine Asset（引擎资产）
```

このパイプラインは 2 つの段階に分かれます：

- **翻訳期**（MCP サーバー側）：DSL テキストはパーサーによって IR JSON に翻訳されます。トランスレータは構文解析のみを行い、コンパイルも外部参照の解決もディスクアクセスも行いません。翻訳エラーはバッチ全体を中断させ、IR がエンジンへ送信されることはありません。
- **適用期**（エンジン側）：Companion は IR JSON を受信し、アセットごとに作成/更新/削除の操作を適用します。あるアセットの失敗は、同一バッチ内の他のアセットには影響しません。

### 1.2 DSL と MCP Action の関係

ForgeMind の AI 制御能力は 2 種類のツールに由来します：

| 観点 | MCP Action | DSL |
|------|-----------|-----|
| 粒度 | 単一エンティティの精密制御 | 一括宣言型の作成/変更 |
| 例 | 変数を 1 つ追加する、線を 1 本接続する | 1 つのテキストでブループリントアセット全体を作成する |
| チャネル | Bridge 経由で直接エンジンへ送信 | まず IR に翻訳し、その後 Bridge 経由で送信 |
| 位置づけ | 詳細の調整 | 全体アーキテクチャの構築 |

両者は**補完**の関係にあります——DSL は「ゼロから作る」一括構築を担い、Action は「既存を高める」精密調整を担います。

---

## 2. DSL のシステム上の位置

```
┌─────────────┐   MCP   ┌──────────────────────────┐
│  AI 客户端    │ ◄────► │  ForgeMindServer（宿主）   │
└─────────────┘         │  • 接收 DSL 字符串           │
                        │  • 调用翻译器产出 IR          │
                        │  • 通过 Bridge 发送 IR       │
                        └────────────┬─────────────┘
                                     │ 本地 TCP 桥
                        ┌────────────▼─────────────┐
                        │  Companion（引擎适配器）    │
                        │  • 接收 IR                │
                        │  • 逐资产应用              │
                        │  • 编译 / 保存             │
                        └──────────────────────────┘
```

ForgeMind における DSL の位置づけ：
- AI が DSL 宣言テキストを出力する
- MCP の `dsl` ツールがテキストを受信し、トランスレータを呼び出して IR JSON を生成する
- IR JSON は TCP Bridge 経由で稼働中のエンジンエディタへ送信される
- Companion（エンジンアダプタ）がエディタ内で適用し、アセット生成を完了する

---

## 3. DSL の基本構文スタイル

DSL は C# の構文形状を借用していますが、**C# コンパイラを経由しません**。C# の記述習慣を模倣しつつ、コンパイラ内部の意味解析（型チェック、オーバーロード解決など）はトランスレータ自身が引き受けます。

### 3.1 宣言ブロックの構造

各 DSL 宣言ブロックは、`[Attribute]` を伴うトップレベルのクラス（または struct/enum）宣言です：

```csharp
[DomainAttr(Path = "/Game/Path/AssetName", Mode = Create)]
[AdditionalAttributes]
public class AssetName
{
    // 变量、组件、函数等成员声明
}
```

### 3.2 Create / Update / Delete モード

すべてのドメインが 3 種類の操作モードを統一的にサポートします：

| Mode 値 | 意味 | ペイロード |
|---------|------|------|
| `Create` | 新規アセットを作成 | `definition`（完全なアセット定義） |
| `Update` | 既存アセットを変更 | `patches`（メンバーレベルの目標状態配列） |
| `Delete` | アセット全体を削除 | 空の `patches` |

**Create の例：**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Create)]
[Extends(typeof(Actor))]
public class BP_Chest
{
    [Variable] float Health = 100f;
}
```

**Update の例：**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Update)]
public class BP_Chest
{
    [Variable] float MaxHealth = 200f;     // 资产中不存在 → 添加
    [Variable(Category = "Stats")]
    float Health = 90f;                    // 资产已存在 → 替换
    [Delete]                              // 标注删除
    float LegacyVariable;                  // → 删除已有成员
}
```

Delete の実際の操作種別（add / replace / delete）は、メンバーが対象アセット内に存在するかどうか、および `[Delete]` が付与されているかどうかに基づいて Companion が推論するものであり、DSL の宣言によって決まるものではありません。

**Delete の例：**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_OBSOLETE", Delete = true)]
public class BP_OBSOLETE { }
```

### 3.3 他のアセットの参照 — using エイリアス

DSL は using エイリアス構文をサポートしており、アセット間の参照を簡略化できます：

```csharp
// 文件级 using（对所有块生效）
using WoodTex = "/Game/Textures/T_Wood.uasset";

// 块内 using（仅该块有效）
[Blueprint(Path = "/Game/Chest/BP_GoldenChest", Mode = Create)]
public class BP_GoldenChest
{
    using GoldMat = "/Game/Materials/M_Gold.uasset";
    [Variable] MaterialInstance Mat = MaterialInstance(GoldMat);
}
```

これは DSL の構文上の取り決めです——`using` を用いて識別子をアセットパスの文字列にマッピングし、宣言内での参照を容易にします。

### 3.4 ブロック間の型参照

明示的な using に加えて、DSL は暗黙的なブロック間の型参照もサポートします：

あるトップレベル宣言が `[Blueprint(Path="/Game/AI/BP_Hunter")] public class BP_Hunter { ... }` である場合、後続のブロックでは `BP_Hunter` という識別子をそのまま使用でき、それは自動的にアセットパス `"/Game/AI/BP_Hunter"` に解決されます。

### 3.5 コメント

DSL は C# スタイルのコメントをサポートします：
- `//` 行コメント
- `/* */` ブロックコメント

コメントは IR 出力を生成しません。

---

## 4. IR（中間表現）

IR はトランスレータと Companion の間の中間翻訳生成物です——JSON 形式の構造化されたアセット記述であり、DSL とエンジンの間の「架け橋となる言語」です。

### 4.1 Batch IR と単一アセット IR

**Batch IR**（複数アセットの一括）：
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

**単一アセット IR**：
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

### 4.2 単一アセット IR のフィールド説明

| フィールド | 型 | 説明 |
|------|------|------|
| `version` | string | エンジンのバージョン（例 `"5.6"`）。エンジンのメジャーバージョンと厳密に一致する必要があります |
| `assetType` | string | ドメイン種別（ブロック上の Attribute によって決まります） |
| `path` | string | アセットパス（必須） |
| `mode` | string | `create` / `update` / `delete` |
| `compile` | bool | 適用後にコンパイルするか（既定値は true） |
| `save` | bool | 適用後にディスクへ保存するか |
| `patches` | array | update モードでは必須（メンバーレベルの目標状態。op フィールドを持ちません） |
| `definition` | object | create モードでは必須（アセットの完全な定義） |

> **モードとペイロードに関する厳格な制約**：`mode=create` は必ず `definition` を伴い、`patches` を出現させてはなりません。`mode=update` は必ず `patches` を伴い、`definition` を出現させてはなりません。`mode=delete` は空の `patches` を伴います。これに一致しないものは無効なペイロードです。

### 4.3 双方向の対称性

ForgeMind の IR は「書き方向」（`apply_asset_ir`）と「読み方向」（`get_asset_ir`）で**同一の payload 構造**を使用します：

| 方向 | コマンド | `mode` の値 |
|------|------|----------|
| 書き | `apply_asset_ir` | `create` / `update` / `delete` |
| 読み | `get_asset_ir` | `read` |

これにより AI は「読み取り → mode を変更 → 書き戻し」を同一の IR で実行でき、schema の変換は不要です。

---

## 5. ドメイン識別とルーティング

### 5.1 Attribute がドメインを決定する

DSL 文字列内の各宣言ブロックは、それが伴う `[Attribute]` のマークによってアセット種別が自動的に決定されます：

```csharp
[Blueprint(Path = "...")]          // → 蓝图翻译器 → assetType = "blueprint"
[Material(Path = "...")]           // → 材质翻译器 → assetType = "material"
[BehaviorTree(Path = "...")]       // → 行为树翻译器 → assetType = "behavior_tree"
```

**Attribute → assetType マッピング表**（`OpenSource\ForgeMindServer\DSL\ParserFactory.cs` の `DomainMap` と 1 対 1 で対応し、全 28 項目。表の順序はソースコードの宣言順であり、専用属性が先、汎用属性が後に配置されています）：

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

> 上表はホスト側の**ドメイン識別**の根拠（`assetType` を決定）です。あるドメインに実際に利用可能なトランスレータがあるかどうかは、対応する `ITranslator` が登録されているかによります（§9 参照）。`material_instance_constant` は `[MaterialInstance]` によって宣言されるもので、`[Material]` から推論されるものではありません。

### 5.2 ルーティング規則

- パーサーは各宣言ブロックについて**宣言ヘッダのテキスト**（ブロック先頭から、引用符で囲まれていない最初の `{` または `;` まで）のみを取得してドメイン名のマッチングを行うため、メンバーレベルの Attribute はドメイン識別に関与しません
- マッチングはトークン単位の完全一致です（正規表現 `\[([A-Za-z_][A-Za-z0-9_]*)` で属性名を抽出したうえで、マッピング表に対して Ordinal の完全一致検索を行います）。部分文字列のマッチングは行いません
- 1 つのブロック内に複数の Attribute が出現する場合、**ソースコード上の記述順で最初にマッピング表へヒットした属性**を採用します（マッピング表の順序ではありません）：
  - `[WidgetBlueprint(Path="...")]` → `widget_blueprint`
  - `[Serializable]`、`[Blueprint(Path="...")]`、`[WidgetBlueprint]` のように `[Blueprint]` を先に書いた場合、ヒットするのは `blueprint` です——専用属性は汎用属性より前に記述する必要があります
- **未認識の Attribute は暗黙にフォールバックしません**：ブロック内にマッピング表へヒットする属性が 1 つもない場合は `UnrecognizedDomainException`（`FM1001`）をスローし、バッチ全体を中断します

### 5.3 1 つの DSL で複数ドメインを混在させる

1 つの DSL 文字列には、**任意の数、任意のドメイン**の宣言ブロックを含めることができます：

```csharp
using WoodTex = "/Game/Textures/T_Wood.uasset";

// ── 块 1：蓝图域 ──
[Blueprint(Path = "/Game/AI/BP_Hunter", Mode = Create)]
[Extends(typeof(Actor))]
public class BP_Hunter
{
    [Variable(Category = "Stats")]
    float Health = 100f;
}

// ── 块 2：行为树域 ──
[BehaviorTree(Path = "/Game/AI/BT_Hunter", Mode = Create)]
public class BT_Hunter { }

// ── 块 3：材质域 ──
[Material(Path = "/Game/Materials/M_Wood", Mode = Create)]
public function M_Wood
{
    BaseColor = Texture2D(WoodTex);
    Roughness = 0.7f;
}
```

同一の DSL 内のすべての宣言ブロックはそれぞれ独立に翻訳され、それぞれ IR を生成したうえで 1 つの Batch IR として組み立てられ、Bridge 経由でまとめてエンジンへ送信されます。

---

## 6. Bridge と Companion

### 6.1 Bridge による伝送

IR はローカル TCP ブリッジ経由でエンジンエディタへ送信されます：
- ブリッジ層は IR を確実にエンジン側へ届ける役割を担います
- Bridge は ForgeMind のローカルプロセス間通信基盤であり、ホスト側がブリッジサーバーを、エンジンアダプタ側がブリッジクライアントを保持します

### 6.2 Companion の責務

Companion はエンジン内のアダプタプラグイン（例：ForgeMindForUE）です。その責務は次のとおりです：

1. **IR JSON の受信** → `assetType` に応じてエンジンのドメインハンドラへディスパッチ
2. **Create**：`definition` に従って完全なアセットを構築 → アセットレジストリへ登録 → 任意でコンパイル → 任意でディスクへ保存
3. **Update**：`patches` に従ってメンバーレベルの変更を適用（add / replace / delete は Companion が推論）
4. **Delete**：アセットパッケージをアンロード → アセットレジストリから削除 → ディスク上のファイルを削除
5. **結果の返却**：アセットごとに success / error を返し、write 方向では `patchResults[].actualOp` を返します

> あるアセットの失敗は、同一バッチ内の他のアセットには影響しません（トランザクションによるロールバックはありません）。これは ForgeMind の明確な設計上の選択です——エディタのアセットの状態空間は広くトランザクションのコストが高いため、部分的な成功は全量の放棄よりも優れています。

---

## 7. 診断とエラー処理

DSL のエラー処理は 2 つの段階に分かれます：

| 段階 | エラー種別 | 処理方法 |
|------|----------|----------|
| 翻訳期（MCP 側） | 構文エラー、未認識の Attribute、必須パラメータの欠落など | いずれかの Error → バッチ全体を中断し、IR は Bridge に送信されません |
| 適用期（Companion 側） | アセットが存在しない、型の不一致、コンパイル失敗など | 単一アセットの失敗であり、同一バッチ内の他のアセットには影響しません |

翻訳期の警告（Warn）はバッチ全体に影響しませんが、レスポンスのテキストに付加されて AI へ返されます。

### 7.1 翻訳期の診断コード

翻訳期の診断コードは `FM1xxx`（フレームワーク / バッチ組み立て層）と `FM11xx`（メンバーと呼び出しの検証層）に分かれます。レベルが **Error** の場合はバッチ全体を中断し、IR は Bridge に送信されません。**Warning** は記録のみで中断しません（`OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs` 参照）。

| エラーコード | レベル | 意味 | 発生箇所 |
|--------|------|------|----------|
| `FM1000` | Error | DSL コードが空です | `BatchIRAssembler` |
| `FM1001` | Error | 未認識のドメイン：ブロック内の属性がいずれも `DomainMap` に存在しない、またはブロック内にドメイン属性がありません | `ParserFactory.DetectAssetType` → `UnrecognizedDomainException` |
| `FM1002` | Error | ドメイン翻訳の失敗（トランスレータが例外をスローした場合の汎用フォールバックコード） | `BatchIRAssembler` / 各ドメイントランスレータ |
| `FM1003` | Warning | ブロック内にドメインマークが付与されていないメンバーが出現した場合（例：AnimBlueprint ブロック内で `[Variable]` / `[NativeOverride]` / `[BlueprintEvent]` / `[LinkLayer]` が欠落）、当該メンバーはスキップされます | 各ドメイントランスレータ |
| `FM1004` | Error | 不正な Mode 値、または真偽値リテラルの位置に `true` / `false` 以外の内容が与えられた場合 | `DomainTranslatorBase.ResolveMode` / `ParseBoolLiteral` |
| `FM1005` | Error | 必須パラメータの欠落：`Mode`（`Create` / `Update` / `Delete`）または `Path` | `DomainTranslatorBase.ResolveMode` / `ResolvePath` |
| `FM1006` | Error | DSL 内にトップレベルの宣言ブロック（class / struct / enum）が 1 つもありません | `BatchIRAssembler` |
| `FM1007` | Error | ブロックが生成した IR が正当な JSON ではない、またはトップレベルが JSON オブジェクトではありません | `BatchIRAssembler` |
| `FM1101` | Warning | トランスレータが未知 / 未対応のメンバーや構文に遭遇した場合、当該メンバーをスキップして処理を継続します | `BlueprintTranslator` / `BlueprintInterfaceTranslator` / `UserDefinedEnumTranslator` / `UserDefinedStructTranslator` |
| `FM1102` | Error | 呼び出した関数がスキャンインデックスに存在しない、または宣言はあるが呼び出し箇所に一致するオーバーロードがありません | `DslValidator` |
| `FM1103` | Error | 位置引数の個数が関数の仮引数の個数を超えています | `DslValidator` |
| `FM1104` | Error | 名前付き引数が関数の仮引数に存在しません | `DslValidator` |

> 上表は `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`、`OpenSource\ForgeMindServer\DSL\ParserFactory.cs` と `Commercial\ForgeMind.Dsl\`（`BatchIRAssembler.cs`、`DomainTranslatorBase.cs`、`Validation\DslValidator.cs`、`Translators\`）に基づいて集約したものです；`FM11xx` の区分は商用プラグイン内のメンバー検証実装に属します。

### 7.2 主なアセットレベルのエラーコード（適用期）

| エラーコード | 意味 |
|--------|------|
| `ASSET_NOT_FOUND` | アセットパスが存在しません（update / delete の場合） |
| `ASSET_ALREADY_EXISTS` | パスが既に存在します（create の場合、既定では上書きしません） |
| `ASSET_TYPE_MISMATCH` | 型が一致しません |
| `ASSET_LOCKED` | アセットがエディタ内でロックされています |

---

## 8. DSL ドメインの拡張

### 8.1 ドメインの構成

完全な DSL ドメインは次の要素で構成されます：

1. **Attribute マーク** — `[Blueprint]`、`[Material]` など、ルーティング識別に用います
2. **ドメイントランスレータの実装** — 当該ドメインの DSL 宣言を IR JSON へ翻訳する責務を担います
3. **DSL 構文ドキュメント** — 当該ドメインの宣言規則と Attribute パラメータを定義します
4. **IR schema の取り決め** — 当該ドメインの `definition` / `patches` の JSON 構造を定義します
5. **Companion ドメインハンドラ** — エンジン側の対応実装であり、IR に従ってエディタ内でアセットを適用します

### 8.2 新しいドメインを追加する基本手順

1. ドメインのルート Attribute 名を定義します（例 `[NewDomain]`）
2. ドメイントランスレータを実装します（トランスレータの基底クラスを継承し、構文木の訪問メソッドを override してドメインの意味を抽出し、IR JSON を生成します）
3. フレームワークへ登録し、パーサーが `assetType` から当該トランスレータを見つけられるようにします
4. DSL 構文ドキュメントと IR schema の取り決めを作成します
5. エンジンの Companion 側に対応するドメインハンドラを実装します

新しいドメインの追加に**ホスト側のコード変更は不要**です——フレームワークは登録メカニズムによって新しいドメイントランスレータを発見します。

### 8.3 トランスレータの実装原則

トランスレータは次の動作契約に従います。DSL ドメインを拡張する際はこれに従ってください：

- **純粋関数**：トランスレータの入力は DSL 文字列、出力は IR JSON であり、副作用も状態の残留もありません。同じ DSL が常に同じ IR を生成することを保証します。
- **構文解析のみ**：トランスレータは C# のコンパイルを実行せず、ディスクにもアクセスせず、外部アセットも解析せず、DSL の構文形状を IR へ翻訳するだけです。意味の検証はエンジン側が担います。
- **エラーからの回復**：DSL 内の非標準的な記述（文字列を using エイリアスへ代入するなど）を許容し、それによって翻訳を中断しません。
- **未知の構文の縮退**：正確に翻訳できない構文に遭遇した場合は、エラーではなく警告を報告し、エンジンの適用段階での処理に委ねます。

---

## 9. オープンソースと商用の境界

ForgeMind の DSL 能力は 2 つの部分に分かれます：

### 9.1 OpenSource（公開コア）

オープンソースコアは DSL のホストフレームワークを提供し、コードは `OpenSource\ForgeMindServer\DSL\` にあります：

- **解析フレームワーク**：`ParserFactory.cs`（Roslyn の単一 `ParseText` → トップレベル宣言によるブロック分割 → ヘッダ属性による `assetType` の識別、`DomainMap` の 28 項目マッピングを含む）、`UnrecognizedDomainException.cs`
- **拡張契約とレジストリ**：`ITranslator.cs` / `TranslatorRegistry.cs`（ドメイントランスレータの登録と検索）、`IIrConverter.cs` / `IrConverterRegistry.cs`（各ドメインの IR コンバータの登録）
- **診断チャネル**：`DiagnosticReporter.cs`（`DiagnosticEntry` / `DiagnosticSeverity`。診断と IR は 2 つのチャネルに分かれ、診断は Bridge のペイロードに入りません）
- **メンバーカタログ**：`Catalog\ParentAssetMemberIndex.cs`（親アセットのメンバーインデックス）
- **オープンソースにはドメイントランスレータが含まれません**：具体的なドメインの翻訳ロジック（ブループリント、マテリアル、ビヘイビアツリーなど）はオープンソースコアには含まれません

### 9.2 Commercial（商用拡張）

商用拡張モジュール `Commercial\ForgeMind.Dsl\` は、オープンソースフレームワークの上に次を提供します：

- **すべての具体的ドメイントランスレータ**：`Translators\`（Blueprint、WidgetBlueprint、AnimBlueprint、BlueprintFunctionLibrary、BlueprintInterface、MacroLibrary、LevelBlueprint、Material、MaterialInstance、MaterialFunction、BehaviorTree、Blackboard、InputAction、InputMappingContext、NiagaraEmitter、NiagaraSystem、MetaSoundSource、ChaosSolver、GroomBinding、Landscape、FoliageType、PhysicsAsset、PaperFlipbook、PaperTileMap、PaperSprite、LevelSequence、UserDefinedEnum、UserDefinedStruct。ほかに共有の `TranslatorKit.cs` と `GraphCallLowering.cs`）
- **バッチ組み立てと基底クラス**：`BatchIRAssembler.cs`（ブロック分割 → 翻訳 → Batch IR の組み立て、`FM1000`–`FM1007` の診断を生成）、`DomainTranslatorBase.cs`（Path / Mode の解析と検証の基線）
- **メンバー / 呼び出しの検証**：`Validation\DslValidator.cs`（`FM1102`–`FM1104`）
- **MCP `dsl` ツールのエントリ**：`DslTool.cs` + プラグイン組み立て `DslPlugin.cs` / `DslRegistrar.cs` / `ForgeMind.Dsl.manifest.json`
- **IR コンバータ**：`PluginIrConverter.cs`（ドメイン専用の IR 処理）、`ParentAssetPrefetcher.cs`（親アセットのプリフェッチ）と連携

> オープンソースコアはフレームワークと拡張メカニズムを定義します；具体的なドメイン能力（ブループリント、マテリアル、ビヘイビアツリーなどの DSL 構文とトランスレータ）は商用拡張モジュールが提供します。オープンソースのユーザーはフレームワークに基づいて独自のドメイントランスレータを登録し、自らの DSL 能力を拡張できます。

---

## 10. 振る舞いの制約と設計原則

| タグ | DSL の振る舞い | 意味 |
|------|----------|------|
| 構文スタイル | C# を模倣 | AI の学習データでは C# が最も多いため、認知的負担を軽減できます |
| ノード座標 | DSL では表現しない | 「何があり、どう接続されるか」というトポロジーの意味のみを扱います；レイアウトはエンジンが自動生成します |
| Path 必須 | はい | 命名規約とモジュールの帰属は AI が明示的に決定します |
| バージョン一致 | メジャーバージョンの厳密一致 | IR の `version` はエンジンのメジャーバージョンと一致する必要があります |
| トランザクション戦略 | ロールバックなし | 同一バッチ内で一部のアセットが失敗しても、他のアセットには影響しません |
| 試実行 | 存在しない | IR はエンジンへ送信されるのみで、呼び出し元へ返されることはありません |
| 未認識の Attribute | バッチ全体を中断 | 暗黙のフォールバックは、AI が気づかないうちに誤った種別のアセットを作成する原因になります |
| Update patch | 目標状態を表現 | patch は op フィールドを持たず、操作はメンバーの存在性に基づいて Companion が推論します |

---

## 11. クイックリファレンス

### DSL 宣言ブロックのテンプレート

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

### IR 単一アセットのテンプレート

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

### パイプラインの概観

```
AI 客户端
  → DSL（含一个或多个域的声明块文本）
  → MCP dsl 工具（翻译期）
    → 解析器按 Attribute 路由到域翻译器
    → 各翻译器产出 IR JSON
  → Batch IR（{ version, batch, assets })
  → Bridge（本地 TCP）
  → Companion（应用期）
    → 逐资产 Create / Update / Delete / Compile / Save
  → Engine Asset
```
