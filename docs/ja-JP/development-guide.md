# ForgeMind 開発ガイド

ForgeMind の拡張を希望する開発者向け：ビルド、デバッグ、MCP ツールの追加、エンジンアダプタの追加、テストの実行方法を説明します。本書は**公開スライス**（`OpenSource\`、`UEProject\`、`tests\`）内の実際のコードに基づいて作成されています。

## 1. プロジェクト概要

| プロジェクト | 役割 |
|---|---|
| `OpenSource\ForgeMindServer` | MCP サーバーホスト：内蔵ツール 4 個、TCP ブリッジの起動、プラグインの読み込み |
| `OpenSource\ForgeMind.OfflineEngineKit` | プラグイン：engine / project / project_files / switch_version / launch / build / editor ツール |
| `OpenSource\ForgeMind.Assets` | プラグイン：asset ツール（`.uasset` のオフライン読み取り） |
| `OpenSource\ForgeMind.Knowledge` | プラグイン：knowledge ツール（ナレッジ検索） |
| `OpenSource\ForgeMind.Candela` | プラグイン：candela ツール（Candela ローカル翻訳モデル、CPU のみ；inspect / tokenize / translate） |
| `OpenSource\ForgeMind.Candela.Core` | 共有クラスライブラリ：BPE トークナイザ、コーパスストレージ、モデルパッケージ形式、CPU 機能検出（Candela プラグインと `Tools/Wick` トレーナーから参照されます） |
| `OpenSource\ForgeMind.EngineScanner` | コマンドラインスキャナ：エンジンを列挙して `.spk` をパッケージング |
| `OpenSource\ForgeMind.Scan` / `.Scan.Abstractions` / `.Scan.Unreal` | スキャンインデックス：抽象、パッケージング、UE 実装（DocumentEngine） |
| `OpenSource\ForgeMind.Speedy` | SPK パッケージ形式（高性能パッケージファイル） |
| `tests\ForgeMind.PublicTests` | 公開ユニットテスト（エンジン依存なし） |
| `tests\ForgeMind.SpkTool` | SPK 読み取り / クラス・関数照会 / 名前解決仲裁 / オフライン DSL→IR dump コマンドライン（`Commercial\ForgeMind.Dsl` を参照。公開スライスには当該の商用プロジェクトが無いため独立ビルド不可） |
| `tests\ForgeMindServerTest` | サーバー側統合テスト（UE エディタが必要） |
| `UEProject\ForgeMind_5_0` | サンプル UE プロジェクト（5.0–5.8） |

## 2. ビルド

```powershell
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# 插件与库项目：见 contributing.md §3（不要直接构建整个 ForgeMind.sln，其含商业项目引用）
```

- ホストのエントリポイント：`OpenSource\ForgeMindServer\Program.cs`（HTTP 常駐の既定は `127.0.0.1:8765`、`--stdio` で切り替え、`--port` / `FORGEMIND_PORT` でポートを上書き）。
- ログ：`LogManager`。ツールは `ToolResult`（成功、または失敗とメッセージ）を返します。
## 3. プラグイン機構と MCP ツールの追加

ホストが内蔵するツールは 4 個のみです：`settings`、`get_task_result`、`list_executing_tasks`、`cleanup_tasks`。その他のツールは **plugins ディレクトリ内のプラグイン**から注入されます：

- プラグインディレクトリ：`<ホストディレクトリ>\plugins\`（環境変数 `FORGEMIND_PLUGINS_DIR` で上書き）。
- プラグインパッケージの配置：`plugins\<プラグイン名>\` にメイン DLL + 同名の `.manifest.json` + 依存関係を置きます。ルートディレクトリに DLL を直接置く形式（手動 drop-in）にも対応します。
- ホストの `PluginLoader` がプラグインをスキャン → `PluginContext` を注入（ツールテーブル、エンジンレジストリ、ブリッジ）→ プラグインの `OnLoad` が `RegisterTool` を呼び出してツールを登録します。
- プラグインの完全性：`PluginIntegrityVerifier` / `PluginSigningKeys` がプラグインマニフェストと署名の検証を担当します。信頼済みプラグインは ServiceOverride によりサービスを拡張できます（§7 を参照）。

MCP ツールを 1 つ追加する手順：

1. `ITool` 契約（`OpenSource\ForgeMindServer\Compat\ITool.cs`）を実装します：
   - `Name` / `DisplayName`：ツール名と表示名；
   - `Description`：AI クライアント向けの説明；
   - `GetParameterSchema()`：JSON Schema 形式のパラメータ宣言；
   - `Execute(Guid callerId, Dictionary<string, object> parameters)`：`ToolResult` を返す。
2. 新しいプラグインプロジェクトを作成するか（あるいは既存プラグイン、例えば OfflineEngineKit に追加して）、`IPlugin` 実装を書き、`OnLoad` 内で `RegisterTool` を呼びます。
3. 同じディレクトリに同名の `.manifest.json`（プラグイン記述 / 依存関係宣言）を置きます。
4. エンジン側の機能が必要な場合は、ブリッジコマンドで送出し、アダプタ側でコマンドハンドラを実装します（§5 を参照）。
5. テストケースを作成し（§6）、`tools-reference.md` を更新します。

## 4. エンジンアダプタの追加方法

ForgeMind は「アダプタ」でエンジン固有のロジックを担います。新しいエンジンの追加も同じブリッジプロトコル（4 バイトの長さプレフィックス + JSON エンベロープ、`api-reference.md` を参照）に従います：

1. ブリッジクライアントを実装します：`%USERPROFILE%\.forgemind\bridge.json` を読み取って検出と認証を行い、接続 → ハンドシェイク → メッセージループを実行します。
2. コマンド名ごとにホワイトリスト形式のハンドラを登録します。すべてのコマンドはエンジンのメインスレッド（UE ではゲームスレッド）で実行されます。
3. エンジン側の機能（アセットの読み書き、プロジェクト操作など）を実装し、サーバー側ツールの戻り値へマッピングします。
4. そのエンジンのテストケースとドキュメントを追加します。

現在の最初の実装は UE アダプタ `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\`（Editor モジュールプラグイン、ブリッジクライアント + IR アプライヤ）です。

## 5. エンジン側ブリッジコマンド（現在の UE 実装）

- アダプタ側の `ForgeMindForUE` プラグインにブリッジクライアントが含まれ、コマンドハンドラはゲームスレッドで実行されます。
- アセット単位の操作はプラグイン内の IR ドメインハンドラを再利用でき、エディタロジックの重複実装を避けられます。
- デバッグ：UE エディタのログでは `LogForgeMindBridge` カテゴリを参照します。切断時は指数バックオフで再接続します。
## 6. テストの実行

### 公開ユニットテスト（エディタ不要）

```powershell
dotnet run --project tests\ForgeMind.PublicTests\ForgeMind.PublicTests.csproj
```

SPK パッケージのラウンドトリップ、複数バージョンの SPK、スキャンデータプロバイダなどをカバーします（`EmbeddedSpkTests` / `ScanPackRoundTripTests` / `SpkMultiVersionTests` / `SpkScanDataProviderTests`）。

### サーバー側統合テスト（UE エディタ + サンプルプロジェクトが必要）

```powershell
# 默认：预构建宿主与插件并 staging 到 plugins 目录，然后启动宿主加载插件，反射执行全部 ITestCase
ForgeMindServerTest.exe

# 过滤：按组 + 顺序
ForgeMindServerTest.exe [group] [order]          # 或 --Test [group] [order]
# 跳过预构建
ForgeMindServerTest.exe --NoBuild
```

仕組み：

- 事前ビルド：まず `ForgeMindServer.csproj` をビルドし、続いて `ForgeMind.*` ディレクトリ配下で同名の `.manifest.json` を持つプラグインプロジェクトを検出して個別にビルドし、`<エントリディレクトリ>\plugins\<プラグイン名>\` へ staging します。
- 実行：リフレクションで `ITestCase` を検出し、`Group` / `Order` で並べ替えて **fail-fast** で実行します。「エディタ起動 / エディタ終了」も通常のテストケースであり（`Order=0` で起動、`Order=int.MaxValue` で終了）、同じグループ内でセッションを共有します。
- テストケースは `ITool.Execute` を直接呼び出してツールを実行します（MCP プロトコルは経由しません）。ツール内部はブリッジを通じて UE と通信します。
- 出力：実行終了後に JSON レポートと可読な summary を出力します（出力先は実行結果の案内を参照）。
- テスト資産：`Task\UE5_0\` 配下に 30 以上の `Blueprint_*_Tests.cs`（ブループリントの各領域：変数 / 関数 / イベント / マテリアル / マクロ / インターフェースなど）と `Task\Base\Engine_List_Tests.cs`；`BlueprintTestHelper` がブリッジコマンド、テキスト分配、IR スナップショット比較（誤変更の防止）をカプセル化します。

> 補足：テストのうち「テキストパス（DSL）」に関するケースは商用 DSL 機能に依存します。公開スライスの統合テストはブリッジコマンド経路が中心であり、詳細はスライス内 `Task\` の実際のケースに準拠します。

## 7. ライセンスと商用機能（概要）

- 既定は `OpenAuthorizationService`（`ForgeMindServer\Authorization\Open\`）：コミュニティ向けの固定機能で、license ファイルは一切解析しません。
- 商用ライセンスはプラグイン Manifest の ServiceOverride により `IAuthorizationService` の実装を差し替えます（ホストの `ApplyServiceOverride`）。公開スライスには当該の商用プラグインが含まれず、差し替え機構のみが残されています（ホストは「商用」という概念を認識せず、抽象型に基づいて差し替えるだけです）。

## 8. コーディング規約

- 先頭コメントに SPDX ライセンス表記と著作権表示を含めます（Apache-2.0）。
- 商用モジュールを参照しません。新規プラグインは `contributing.md` のスライス境界に従います。
