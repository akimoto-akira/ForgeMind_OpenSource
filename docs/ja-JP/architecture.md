# ForgeMind アーキテクチャ

ForgeMind は**MCP をインターフェースとするゲームエンジン制御プラットフォーム**です：サーバー（ホスト）が MCP プロトコルを通じて AI クライアントへツールを公開し、ツールの機能は主にプラグインから注入されます。エンジン側はアダプタプラグインがローカル TCP ブリッジ経由で操作を担います。UE は現在の実装であり、プラットフォームの機能は他のエンジンへ拡張できます。本書は**公開スライス**で参照可能なコードに基づいて記述し、商用機能は §7 でのみ概説します。

## 1. 全体像

```
┌─────────────┐   MCP(HTTP/stdio)   ┌──────────────────────┐
│ AI 客户端     │ ◄────────────────► │ ForgeMindServer(宿主)  │
└─────────────┘                     │  • 内置工具 ×4         │
                                    │  • PluginLoader       │
                                    │  • TCP 桥服务器         │
                                    │  • 引擎注册表           │
                                    └──────────┬───────────┘
                                               │ 本地 TCP 桥（4 字节长度 + JSON 信封）
                                    ┌──────────▼───────────┐
                                    │ UE 适配器插件          │
                                    │ (ForgeMindForUE)      │
                                    └──────────────────────┘
```

- **ホスト**（`OpenSource\ForgeMindServer`）：MCP サーバー本体であり、内蔵ツール 4 個 + プラグイン読み込み + ローカル TCP ブリッジ + エンジンレジストリを備えます。
- **プラグイン**（`OpenSource\ForgeMind.OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`）：それぞれが `IPlugin` を実装し（エントリクラスは `OfflineEngineKitPlugin`、`AssetsPlugin`、`KnowledgePlugin`、`CandelaPlugin`、`EngineScannerPlugin`）、`RegisterTool` によりツールを注入します。ホストは最小限のツールセットのみを内蔵します。**すべてのプラグインがツールを登録するわけではありません**——`EngineScanner` が登録するのはスキャンデータプロバイダです（§4 を参照）。
- **共有ライブラリ**（`OpenSource\ForgeMind.Candela.Core` / `Scan.Abstractions` / `Scan` / `Scan.Unreal` / `Speedy`）：プラグインから参照される共通クラスライブラリで、プラグインと一緒に配置され、単独でプラグインとして読み込まれることはありません。
- **エンジンアダプタ**（`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE`）：エディタ内の C++ プラグインであり、ブリッジクライアントとしてエンジン側の機能を実装します。
- **スキャン / パッケージング**（`ForgeMind.Scan.Abstractions`、`ForgeMind.Scan`、`ForgeMind.Scan.Unreal`、`ForgeMind.Speedy`、`ForgeMind.EngineScanner`）：エンジンのオフライン機能にインデックスと SPK パッケージングを提供します。
- **サンプルプロジェクト**（`UEProject\ForgeMind_5_0\ForgeMind_5_0`）：テストと結合調整用です。
- **ツールチェーン**（`Tools\`）：`EngineSource`（エンジンソースインデックス）、`Website`（公式サイトジェネレータ）、`Wick`（Candela モデルトレーナー。コマンドライン引数を持たず、パスとハイパーパラメータはすべて `WickConfig` に固定）、`VideoCut`（独立した動画処理ツールで、独自の `VideoCut.sln`、FFmpeg、MCP サーバーを備え、本リポジトリのホスト実行時には属しません）。いずれもホストの実行時には関与しません。

## 2. ホスト（ForgeMindServer）

- **エントリポイント**：`Program.cs` は既定で `127.0.0.1:8765` の HTTP 常駐サービスとして動作し（Streamable HTTP + SSE 互換）、`--stdio` で spawn-per-client モードに切り替えます。ポートは `--port` / `FORGEMIND_PORT` で上書きできます。
- **内蔵ツール**（`ForgeMindServerHost` のツールテーブル、4 個のみ）：
  - `settings`（`SettingsTool`、設定の読み書き。`%USERPROFILE%\.forgemind\settings.json` に永続化）；
  - `get_task_result` / `list_executing_tasks` / `cleanup_tasks`（`LongTaskManager` が提供する長時間タスクの照会とクリーンアップ）。
- **プラグイン読み込み**：`PluginLoader` が `plugins\`（既定は `<ホストディレクトリ>\plugins\`、`FORGEMIND_PLUGINS_DIR` で上書き）をスキャンし、`PluginContext` を通じてツールテーブル・エンジンレジストリ・ブリッジを注入します。プラグインは `OnLoad` で `RegisterTool` を呼びツールを注入します。**配置は `EnsurePluginsLoaded()` が決定し、`PluginLoader` 自体は単一ディレクトリの最上位のみを認識します**：まず `plugins\` のルートディレクトリをスキャンし（緩い DLL をそのまま置くだけでも可）、続いて `plugins\` 配下の**各サブディレクトリを 1 つのプラグインパッケージ**（メイン DLL + 同名 manifest + 依存関係）として 1 つずつ読み込みます。パッケージ内をさらに再帰的に走査することはありません。読み込みはツールテーブルへの初回アクセス時に**行われません**：`Program.cs` はサービス開始前に明示的に `ForgeMindServerHost.EnsurePluginsLoaded()` を呼び出します（コメントには「この手順を省くとクライアントには内蔵ツールしか見えない」と明記）。単一パッケージの失敗はスキップされるだけで（ログ接頭辞 `[Plugins]`）、ホストには影響しません。
- **エンジンレジストリ**：`EngineRegistry` は起動時に本機のエンジンを列挙し（`UnrealEngineLocator` は Epic Launcher の `LauncherInstalled.dat` を優先して読み、次にソースビルドへフォールバック）、読み取り専用のスナップショットをプラグインへ注入します。
- **TCP ブリッジサーバー**：`ForgeMindServerBridgeServer` で、ループバックポートを動的に割り当て、検出情報を `%USERPROFILE%\.forgemind\bridge.json` に書き出します。既に他のホストがブリッジを保持している場合は警告のみを出してブリッジ起動をスキップします（§5 を参照）。

## 3. プラグインとツール注入

| プラグイン | 提供ツール | 役割 |
|---|---|---|
| `ForgeMind.OfflineEngineKit` | `engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` | エンジンとプロジェクトの管理、起動 / ビルド / エディタ操作 |
| `ForgeMind.Assets` | `asset` | `.uasset` のオフライン読み取り：`UAssetSerializer` → `UAssetPackage`、下位のストリーム読み書きは `UAssetReader` / `UAssetWriter`（`UAsset\UAssetArchive.cs`）、ブループリントグラフは `BlueprintGraphReader`。アクションは `info` / `imports` / `exports` / `properties` / `graph` / `read_ir` |
| `ForgeMind.Knowledge` | `knowledge` | ナレッジ検索：`IKnowledgeSource` の 2 つの実装 `FolderKnowledgeSource`（フォルダソース）と `IndexPackSource`（インデックスパッケージソース）を、`KnowledgeStore` が統一的に検索 |
| `ForgeMind.Candela` | `candela` | ローカル CPU 翻訳モデルのエントリ：`inspect`（配置済みモデルパッケージ、語彙規模、選択された CPU カーネルを報告）/ `tokenize` / `translate`。モデルパッケージはローカル配置が必要で、**ネットワークからダウンロードしません**（`Candela.Core` が BPE トークナイザ、コーパスストレージ、モデルパッケージ形式、CPU 機能検出を提供） |
| `ForgeMind.EngineScanner` | （ツールを一切登録しない） | コマンドライン（`Program`）を主インターフェースとする：エンジン列挙 → `UnrealScanner` でスキャン → `.spk` を書き出し。プラグインとしてはスキャンデータプロバイダ `ScanIndexDataProvider` のみを登録し、スキャン実装は当該アセンブリ内に閉じています |

公開スライスの合計は **14 個の MCP ツール**：ホスト内蔵 4 個 + プラグイン注入 10 個（OfflineEngineKit 7、Assets 1、Knowledge 1、Candela 1）。プラグイン数は `plugins\` の実際の配置に依存します。

ホストとプラグインは `ITool` 契約（`Compat\ITool.cs`）を通じて連携します：名前 / 説明 / パラメータ Schema / `Execute` が `ToolResult` を返す。`ForgeMindServerTest` も同じ `ITool` を通じてツールを直接呼び出し（MCP プロトコルを経由せず）、挙動を検証します。

## 4. スキャンと SPK（オフライン機能の基盤）

- `ForgeMind.Scan.Abstractions`：`IScanner` / `IScanDataProvider` / `ScanEntry` / `ScanManifest` / `ScanSignatures` / `ScanData` などの抽象、およびスケジューリング層 `ScanDataProviderRegistry`（レジストリ）と `ChainScanDataProvider`（プロバイダチェーン：登録順の**逆順**に問い合わせ、先に登録されたものが最後に問われます。現在のプロバイダが答えを持たない場合にのみ次へ問い合わせ、一致した時点で停止し、マージも重複除去も行いません。`EnqueueScan` は書き込み操作であり、すべてのプロバイダへブロードキャストされます）。
- `ForgeMind.Scan.Unreal`：`UnrealScanner` + `DocumentEngine`（`Ue5DocumentEngine`、`HeaderScanner`、`RulesCompiler`、`UAssetScanner`、`ScanIndexStore` など）——UE のヘッダファイル、ルールファイル、ブループリント資産をスキャンインデックスへ解析します。`ScanIndexStore`（`Current`、プロセス内で唯一）は**メモリ上にのみ存在し、ディスクへ書き出しません**：照会とセッション確立はプロジェクトパスをスキャンキューへ追加するだけで（冪等）、専用スレッドが消費し、インデックス未準備時の照会は緩和モードで処理されます。再スキャンは「1 つのルートパス = 1 つのスコープ」単位で全体を破棄して再構築する方式で、増分ではありません。これは**旧版の ScanCache とは同一ではありません**——現在のフローでは ScanCache によるプリロード / 散在キャッシュはすでに使用していません。
- `ForgeMind.Scan`：`ScanPackLoader`（`FromFile` / `FromStream` / `*VersionScoped`）、`ScanPackReader`、`SpkScanDataProvider`、`SimpleScanTarget`——スキャンパッケージを読み取り、バージョンスコープ単位で統一契約へ公開します。
- `ForgeMind.Speedy`：`SpeedyPack` が高性能パッケージ形式を提供します（`FilePackReader` / `IPackReader` / `IPackWriter` / `IPackTransaction`、内部に CRC（`Internal\Crc32`）、ディレクトリマッピング、書き込み前ログ `WriteAheadLog` などの実装を含む）。
- **スキャンデータの 3 つの供給元**：`ScanDataProviderRegistry` に順次 `BridgeScanDataProvider`（ホスト側で、接続済みのエンジンアダプタへデータを要求、`ForgeMindServer\Abstractions\`）、`ScanIndexDataProvider`（`EngineScanner` プラグインの読み込み時に登録され、プロセス内の `ScanIndexStore` を読む）、および必要に応じて組み込まれる `SpkScanDataProvider`（`.spk` を読む）を登録します。ツール（`knowledge`、DSL 照会など）は契約にのみ依存し、スキャンモジュールへ直接触れません。
- 使用方法：`ForgeMind.EngineScanner` は**コマンドライン引数を受け付けません**——自身のディレクトリから上方へ `*.sln` を探してリポジトリルートを特定し、次にリポジトリ内でマーカーファイル `engine.spk.log` を探し、マーカーファイルのあるディレクトリへ `engine.spk` を書き出します（同名ファイルは上書き）。マーカーが見つからない場合はエラーで終了します。マーカーファイルはディレクトリアンカーであり（bundle 自体は削除・再生成可能）、したがってマーカーを移動・削除してはなりません。パッケージングは `Program.ScanToSpk` が `SpeedyPack` を用いて直接書き込みます（書き込み前に同名の旧ファイルを削除）。**独立した `ScanResultPacker` クラスはすでに存在しません**（`csproj` 内のコメントは歴史的な名残です）。

## 5. ブリッジプロトコルとエンジンアダプテーション

- ブリッジ：ローカル TCP。メッセージは 4 バイトの長さプレフィックス + JSON エンベロープ（`BridgeMessage` / `BridgeSession` / `FrameCodec`）。アダプタはまず `%USERPROFILE%\.forgemind\bridge.json` を読み取って検出と認証を完了し、その後 接続 → ハンドシェイク → メッセージループを実行します。
- **伝送**：`127.0.0.1` にのみバインドし、ポートはシステムが動的に割り当てます（固定ポートでは**ありません**。HTTP MCP の `8765` はブリッジとは無関係です）。検出ファイル `bridge.json` のフィールドは `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion` です。
- **単一ホストガード**：ブリッジ起動前に `bridge.json` の `pid` を読み、既に他のホストが稼働している場合は警告 `[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup` のみを出してブリッジ起動をスキップします（HTTP MCP サービスは通常どおり利用可能です）。
- **認証**：TCP の最初のフレームはハンドシェイクフレームであり `token` を伴う必要があります。以降の各リクエストには `rt`（リクエストトークン）が必要で、`reserve2` から復号した 20 個のトークンプールから取得します。プール内に無い場合は拒否されます（`[Bridge] Rejecting connection: bad or missing auth` / `handshake expected`）。
- **暗号化と難読化**：`reserve1` = 初回起動時刻（`yyyyMMddHHmmss`）を AES-128-CBC/PKCS7 で暗号化し Base64 化したもの；`reserve2` = 20 個のリクエストトークンの JSON を同様に暗号化したもの；`reserve3` は AES 鍵そのものを**平文**で保存します（マシンコードの SHA-256 先頭 16 バイトから導出され、同一マシンでは不変であり、検出ファイルを削除しても `reserve1` を再導出できます）。したがってこのファイルは秘匿チャネルではなく、セキュリティ境界はループバックバインドとファイルシステムの権限に依存します。
- **フレームとセッション**：`FrameCodec` の上限 `MaxFrameBytes` = 16MB で、フレーム全体は暗号化されません。セッションは 90 秒間無活動で破棄されます（`SessionTimeout`、ログ `[Bridge] Dropping silent session`）。
- サーバー側はコマンド名に応じてアダプタ実装を呼び出します。UE 側はブリッジクライアントのスレッドが受信し、プラグインは `FTSTicker` でポーリングを駆動します（`ForgeMindForUE.cpp`、`ForgeMindScreenCapture.cpp`）。
- エンジンアダプタ（UE 側）は `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\Source\ForgeMindForUE\` にあります：**単一の `Type: Editor` モジュール**（`LoadingPhase: Default`）。中核クライアントは `ForgeMindBridgeClient` で、機能別に `ForgeMindBridgeClient_AssetIR` / `_BlueprintGraph` / `_BlueprintVars` / `_BlueprintComponent` / `_BlueprintFunctionGraph` / `_BlueprintComment` / `_BlueprintAsset` / `_WidgetChildren` / `_EventDispatcher` / `_ScreenOutput` / `_Screenshot` に分割されています。ほかに `IR\`（ブループリント IR 構築）、`ForgeMindGraphLayout`、`ForgeMindGraphCommands`、`ForgeMindWireStyleRendering`、`ForgeMindMaterialCompareExpressions`、`ForgeMindLogCapture`、`ForgeMindScreenCapture`、`ForgeMindAboutWindow` があります。ログカテゴリは `LogForgeMindBridge` で、切断後は指数バックオフ（1 秒から倍増、上限 60 秒）で再接続します。UE サンプルプロジェクトは `ForgeMind_5_0` です。
- 新しいエンジンの追加は、同構成のブリッジクライアントとコマンドハンドラを実装するだけで済みます（`development-guide.md` §4 を参照）。ホストとプラグインの変更は不要です。

## 6. ライセンス認可とセキュリティ（公開範囲）

- 既定の認可：`OpenAuthorizationService`（`Authorization\Open\`）——コミュニティ向けのワイルドカード能力で、任意の capability を一律に許可し、**license ファイルを解析しません**。`ForgeMindServerHost.Authorization` はホスト唯一の認可エントリポイントであり、Manifest の ServiceOverride により商用実装へ差し替えられます。
- プラグインの完全性：`PluginIntegrityVerifier.Verify` は 2 段階のチェーンです——DLL のバイト列 → SHA-256（`PayloadHash` と比較）→ 署名（`Signature`。署名対象データは manifest の識別フィールド + PayloadHash を覆うため、ModuleId / PublisherId / Version / Capabilities を個別に改ざんすることはできません）。結果は 4 状態：`Trusted` / `Development` / `IntegrityMismatch` / `SignatureInvalid`。
  - 通過：`Trusted`（署名検証済み）、`Development`（Manifest なし、または署名なし。信頼を開放し、ログのみ記録）；
  - 拒否：`IntegrityMismatch`（公式パッケージが改変されている）、`SignatureInvalid`（いずれの信頼できる公開鍵でも署名を検証できない）。ログは `[Plugins] Refusing to load ...`。
- 信頼公開鍵：`plugin-signing-trusted.keys`（ホスト実行ファイルの隣）に、1 行につき 1 個の Base64 エンコードされた DER RSA 公開鍵を記述します。`#` で始まる行と空行は無視されます。このファイルはリポジトリに含めず、正式な配布フローで配置されます。**ファイルが欠落しているか空の場合、すべてのプラグインは `Development` として通過し、署名検証は実質的にスキップされます**（署名アルゴリズムは RSA PKCS#1 v1.5 + SHA-256）。
- ServiceOverride：manifest で宣言され、かつ完全性検証を通過した場合にのみ適用されます。`IAuthorizationService` の置換には「`SecurityOverrideAllowlist` に一致する（現在は `ForgeMind.Authorization.Commercial` のみ）」と「完全性が `Trusted` である」の両方が必要です——ModuleId のみを偽装した未署名プラグインは拒否されます。適用後に `OnLoad` が失敗した場合は、既に有効化された置換がロールバックされます。
- ツール側の権限：オープンソーススライス内の各プラグインの `ServerPermissionChecker.RequirePermission` は一律 `null` を返し（インターセプトしません）、実際の境界は `ITool` 自身の引数／パス検証と、「ホストとプラグインが同一プロセス、ブリッジはループバックのみ」というデプロイ形態によって決まります。商用デプロイ時は `IAuthorizationService` が判定を担います。
- ブリッジ認証：アダプタは本機の `bridge.json` 資格情報を読み取ってハンドシェイクを完了する必要があります（詳細は §5 と `security.md` を参照）。

## 7. 商用機能（概要）

- **DSL 言語とドメイントランスレータ**（クローズドソース）：人間が読めるテキストからエンジンアセットを生成する商用機能です。公開スライスには DSL フレームワーク層のみが含まれます（`ForgeMindServer\DSL\` 配下の `ParserFactory`、`ITranslator`、`TranslatorRegistry`、`IIrConverter`、`IrConverterRegistry`、`DiagnosticReporter` などのインターフェースとレジストリ）。具体的な文法、ドメイントランスレータ、IR ルールは商用モジュールが提供するもので、スライスには含まれません。オープンソース側が提供するのは IR の**読み取り**入口のみです：`asset` ツールの `read_ir` アクション（階層 `summary` / `graph` / `full`）と、UE アダプタの `IR\` ディレクトリがブループリント IR の生成を担当します。
- **商用ライセンス体系**（クローズドソース）：ライセンスの発行、ライセンスの検証、ライセンスサービス、およびオプションの環境バインディング機能を含みます。具体的な実装、署名アルゴリズム、ライセンスファイル形式、サーバー側ロジックは公開スライスには含まれません。外部には「追加機能を提供する」ことのみを示します。

> OpenSource 版はすべてのオープンソースツールセットとブリッジ機能を提供します。Commercial 版は同一のホスト、プラグイン機構、ブリッジプロトコルを基盤として商用機能（DSL アセット生成、商用ライセンス、エンタープライズサポート）を拡張します。

## 8. 能力境界表

| 能力 | 帰属 |
|---|---|
| MCP / ForgeMindServer | OpenSource ✅ |
| OfflineEngineKit | OpenSource ✅ |
| Assets | OpenSource ✅ |
| Knowledge | OpenSource ✅ |
| Candela（ローカル CPU 翻訳モデル、モデルパッケージは各自でデプロイが必要） | OpenSource ✅ |
| Candela.Core（トークナイザ / コーパス / モデルパッケージ形式 / CPU 検出） | OpenSource ✅ |
| Scan / SPK | OpenSource ✅ |
| EngineScanner | OpenSource ✅ |
| Speedy | OpenSource ✅ |
| DSL 拡張インターフェース | OpenSource ✅ |
| DSL Parser | Commercial 🔒 |
| DSL Translator | Commercial 🔒 |
| IR ルール | Commercial 🔒 |
| DSL Asset Generator | Commercial 🔒 |
| IAuthorizationService | OpenSource ✅ |
| 商用ライセンス実装 | Commercial 🔒 |
| License Generator | Commercial 🔒 |
| License Server | Commercial 🔒 |
| 秘密鍵 / 発行システム | Commercial 🔒 |
| ライセンス契約の内部詳細 | Commercial 🔒 |
