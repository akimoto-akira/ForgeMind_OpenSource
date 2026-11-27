# ForgeMind ツールリファレンス

すべてのツールは「ホスト内蔵」と「プラグイン注入」に分かれます。現在の OpenSource 配布スライスには **14 個の MCP ツール**が含まれます：ホスト内蔵ツール 4 個 + プラグイン注入ツール 10 個（OfflineEngineKit 7、Assets 1、Knowledge 1、Candela 1）。商用プラグインはこれを基に追加のツール（DSL アセット生成など、§3 を参照。オープンソースの一覧には含まれません）を提供できます。

## 1. ホスト内蔵ツール

ホスト（`OpenSource\ForgeMindServer`）は以下のツールを標準で備えており、プラグインは不要です：

| ツール | 説明 |
|---|---|
| `settings` | サーバー設定の読み書き（`McpSettingsManager`、変更は即時永続化） |
| `get_task_result` | 長時間タスク（launch / build など）の実行結果を照会 |
| `list_executing_tasks` | 現在進行中の長時間タスクを一覧表示 |
| `cleanup_tasks` | 終了済みタスクの記録を削除 |

## 2. プラグイン注入ツール

プラグインは `OnLoad` 時に `PluginContext.RegisterTool` を通じて注入し、クライアントが接続すると参照できるようになります。プラグインディレクトリの既定はホストアセンブリのあるディレクトリ配下の `plugins\` です（環境変数 `FORGEMIND_PLUGINS_DIR` で上書き可能。`ForgeMindServerHost.cs` を参照）。各プラグインパッケージ = メイン DLL + 同名の `.manifest.json`（+ 依存関係）で、読み込み前に SHA-256 と署名の検証（`PluginIntegrityVerifier` / `PluginSigningKeys`）およびライセンスチェックを行います。同名ツールは後から登録したものが無視されます（`PluginContext.cs`）。

### ForgeMind.OfflineEngineKit（7 個）

| ツール | 説明 |
|---|---|
| `engine` | ローカルのエンジンインストールを検出し、「プロジェクト → エンジン」の関連付けを解析します。`action`：`list`（インストール済みエンジンの場所、バージョン、識別子を一覧表示）、`is_installed`（ローカルにエンジンが存在するか）、`match`（`.uproject` の `EngineAssociation` を一致するインストール済みエンジンに解決） |
| `project` | プロジェクトの検出と検証。`action`：`check`（対象エンジンの正当なプロジェクトかどうかを判定し `.uproject` を特定）、`analyze`（プロジェクト構造を分析：種類、モジュール、プラグイン、伴生プラグイン、コード／アセットの状況）、`validate`（完全性を検証し 0〜100 のスコアと不足項目を提示） |
| `project_files` | プロジェクトの IDE ソリューションとプロジェクトファイルを**再生成**します（エンジンのスクリプト経由）。数十秒から数分を要します |
| `switch_version` | 公式 Unreal のバージョン切り替えダイアログを開いてプロジェクトのエンジンバージョンを切り替え、切り替え前後の `EngineAssociation` の変化を報告します |
| `launch` | プロジェクトを起動します。`configuration`：`development` / `debug` / `shipping`；`mode`：`editor` / `game`。`shipping` は editor モードをサポートしません。game モードでは `Binaries\Win64` に対応する実行ファイルが既に存在する必要があります（存在しない場合は先にビルド／パッケージングするよう案内します）。起動前にプロジェクトが既にエディタで開かれていないかを確認し、二重起動を拒否します。エンジンバージョンは `EngineAssociation` から解決します |
| `build` | エンジンの `Build.bat` でプロジェクトをコンパイルします（`target` が `editor` の場合は「プロジェクト名 + Editor」のサフィックスを使用、または `game`。既定は `editor`） |
| `editor` | 伴生プラグイン経由で実行中のエディタをブリッジします。オンラインのエディタに依存しない内蔵アクション：`status`（エディタがオンラインか）、`list`（接続済みのエディタとそのサポートアクション） |

上記ツールのパラメータは `path` / `action` などのフィールドに置かれ、Schema は各ツールのソース `GetParameterSchema()`（`OpenSource\ForgeMind.OfflineEngineKit\*Tool.cs`）を参照してください。リスクを伴うアクションは `ServerPermissionChecker` の権限制約を受けます。

### ForgeMind.Assets（1 個）

| ツール | 説明 |
|---|---|
| `asset` | `.uasset` の構造（名前、オブジェクト、プロパティ、ブループリントグラフ）をオフラインで読み取ります（グラフ／プロパティ単位の照会に対応） |

実装は `UAsset\UAssetSerializer` / `BlueprintGraphReader` などに基づきます（`OpenSource\ForgeMind.Assets\`）。

### ForgeMind.Knowledge（1 個）

| ツール | 説明 |
|---|---|
| `knowledge` | ナレッジ検索：プロジェクト／エンジンのナレッジ項目を照会します（ソース：フォルダソース `FolderKnowledgeSource`、SPK インデックスパッケージソース `IndexPackSource`） |

実装は `OpenSource\ForgeMind.Knowledge\Knowledge\` を参照してください。

### ForgeMind.Candela（1 個）

| ツール | 説明 |
|---|---|
| `candela` | Candela ローカル翻訳モデル（CPU のみ）の入口：`inspect` は配置済みのモデルパッケージ、トークナイザの規模、選択された CPU カーネルを報告します。`tokenize` はモデルパッケージのトークナイザでテキストを符号化し、往復の一貫性を検証します（`text` が必要）。`translate` は `text` を `sourceLang` から `targetLang` へ翻訳します（生成カーネルの配置が必要） |

パラメータ：`action`（必須、`inspect` / `tokenize` / `translate`）、`text`、`sourceLang`、`targetLang`、`packageDir`（任意、モデルパッケージのディレクトリを上書き）。ツールはプラグインの隣に配置されたモデルパッケージのディレクトリのみを読み取り、**モデルのダウンロードは行いません**。実装は `OpenSource\ForgeMind.Candela\CandelaTool.cs` を参照してください。プラグインマニフェスト `ForgeMind.Candela.manifest.json` は `capabilities: ["translate"]`、バージョン `0.1.0` を宣言しています。

## 3. 商用版ツール（概要）

商用版では DSL アセット生成と関連する照会ツールを追加でき、それらは商用プラグインから注入されます。具体的なツール名、API、DSL の機能は商用版のドキュメントに準拠します。OpenSource に DSL ツールは含まれません。

## 4. ツール呼び出しの規約

- ツール呼び出しが同期的に `commandTimeoutMs`（既定 30000 ms）を超えた場合、ホストは自動的に長時間タスクへ昇格させてタスク ID を返します。`get_task_result` で ID ごとに結果を取得し、`list_executing_tasks` で実行中のタスクを確認し、`cleanup_tasks` で記録を削除します（`Mcp\McpRequestHandler.cs`、`LongTaskManager.cs`）。
- ツールの失敗は `ToolResult` の失敗メッセージとして返されます（クライアントにそのまま表示できます）。
- ツールの説明とパラメータ Schema は MCP の `tools/list` で見える内容そのものであり、ソースコードと一致を保ちます。
