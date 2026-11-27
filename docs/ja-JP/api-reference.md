# ForgeMind API リファレンス

本ドキュメントは ForgeMind が公開している外部インターフェースのうち公開部分を説明します：MCP プロトコル接続、ブリッジプロトコル、ツール契約、長時間タスク機構。商用機能（DSL）は §6 で概説のみを示します。

## 1. MCP 接続

- **HTTP モード**（既定）：`http://127.0.0.1:8765/mcp`、Streamable HTTP（`POST /mcp` がリクエスト、`DELETE /mcp` がセッション終了）で、旧版の HTTP+SSE 互換パス（`GET /sse`、`GET /mcp` は SSE のフォールバック）も維持しています。ホストプロセスは常駐し、1 回の接続で複数のクライアントセッションを跨げます。
- **stdio モード**：`ForgeMindServer.exe --stdio`、改行区切りの JSON-RPC 2.0、spawn-per-client（`Mcp\McpStdioServer.cs`）。
- ポートの優先順位：`--port N` > 環境変数 `FORGEMIND_PORT` > 既定 `8765`（`Program.cs`）。待ち受けアドレスは `127.0.0.1` に固定されます。
- プロトコルバージョン：`2025-06-18`（クライアントが `protocolVersion` を渡した場合はその値をエコーし、指定がなければこの定数にフォールバックします）。

実装済みの JSON-RPC メソッド（`Mcp\McpRequestHandler.cs`）：

| メソッド | 動作 |
|---|---|
| `initialize` | `protocolVersion`、`capabilities.tools.listChanged=false`、`serverInfo`（名前は `ForgeMindServer`、バージョンはアセンブリのバージョン）を返す |
| `ping` | 空の結果を返す |
| `tools/list` | `name` / `description` / `inputSchema` を個別に返す。`inputSchema` は `ITool.GetParameterSchema()` が提供する |
| `tools/call` | `params.name` でツールを特定して実行する |

- `id` のない**通知（notification）**は実行のみで結果を返しません。`id` 付きの未知のメソッドは `-32601 Method not found` を返します。ツール実行時の例外は `-32603 Internal error` を返します。

## 2. ツール契約

サーバー側のツール実装は共通インターフェース（`OpenSource\ForgeMindServer\Compat\ITool.cs`）に従います：

- `Name`：ツールの一意な名前（AI リクエストの関数名として使用）；
- `Description`：AI クライアント向けの説明テキスト；
- `GetDisplayName()`：言語ごとのローカライズされた表示名を返す；
- `GetParameterSchema()`：パラメータ宣言。`Dictionary<string, object>` を返し、最上位は必ず `"type": "object"` である必要があります；
- `Execute(Guid callerId, Dictionary<string, object> parameters)`：同期的に実行して `ToolResult`（成功結果または失敗メッセージ。`Compat\ToolResult.cs` を参照）を返す。

呼び出しの流れ：クライアントの `tools/call` → ホストが `ITool` を特定 → パラメータ検証 → `Execute` → 結果を返却。ホストは `tools/call` 時に非同期化するのではなく、タイムアウト閾値に基づいて遅い呼び出しを長時間タスクへ昇格させます（§4 を参照）。エンジン側の機能を扱うツールは、内部的に TCP ブリッジ経由でコマンドを送出します。

## 3. ブリッジプロトコル（ホスト ↔ エンジンアダプタ）

- 伝送：ローカル TCP（`127.0.0.1` で待ち受け、ポートはシステムが動的に割り当て）；フレーム形式 = 4 バイトの長さプレフィックス + JSON エンベロープ（`BridgeMessage`、`Bridge\BridgeMessage.cs` / `FrameCodec.cs` を参照）。
- 検出と認証：ホストは `port` / `token` / `reserve1` / `reserve2` / `reserve3`（AES 鍵）/ `pid` / `hostVersion` を `%USERPROFILE%\.forgemind\bridge.json` に書き出します。エンジン側の伴生プラグイン（`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE`、`ForgeMindBridgeClient.cpp`）はこのファイルを読み取って接続 → ハンドシェイク → メッセージループを実行します。サービス停止時にこの検出ファイルを削除します。
- コマンドの意味論：リクエストにはコマンド名とパラメータが含まれ、サーバーはコマンドに応じてアダプタ実装へルーティングします。レスポンスにはステータスコード、メッセージ、データが含まれます。エンジン側のコマンドはエンジンのメインスレッド（UE ゲームスレッド）で実行されます。
- ライフサイクル：ホストは起動と同時にブリッジを待ち受けます。伴生プラグインは切断後に指数バックオフで再接続します（1 秒から倍増、上限 60 秒）。セッションとプロジェクトパスが関連付けられ（`GetSessionByProject`）、プロジェクトごとにエディタプロセスを特定できます。
## 4. 長時間タスク機構

- 同期呼び出しは `McpSettingsManager` の `CommandTimeoutMs`（既定 30000 ms。DSL のバッチ適用ではより長い閾値を使用）の範囲で結果を待ちます。**タイムアウトすると自動的に長時間タスクへ昇格**し、`taskId` を直ちに AI へ返し、ホストはバックグラウンドで待機を続けて結果状態を記録します。
- 関連する内蔵ツール：
  - `get_task_result`：`taskId` でタスク結果を照会する；
  - `list_executing_tasks`：進行中のタスクを一覧表示する；
  - `cleanup_tasks`：終了済みのタスク記録を削除する。
- 長時間タスクの記録は `LongTaskManager` が管理します（`LongTaskManager.cs` / `LongTaskTools.cs`）。同時実行数の上限、プロジェクトごとのエンジン PID の関連付け、失敗フラグなどのロジックを含みます。
- AI 側はプロジェクトパスのみを渡し、PID は渡しません。ホストはブリッジセッションからエディタの PID を逆引きします。

## 5. 内蔵ツール（ホスト標準、プラグイン不要）

| ツール | 説明 |
|---|---|
| `settings` | サーバー設定の読み書き（`McpSettingsManager`、変更は即時永続化） |
| `get_task_result` | 長時間タスクの結果を照会 |
| `list_executing_tasks` | 進行中のタスクを表示 |
| `cleanup_tasks` | タスク記録を削除 |

プラグインが注入する完全なツール一覧は `tools-reference.md` を参照してください。

## 6. 商用機能（DSL、概説）

- OpenSource は **DSL 拡張の基礎契約**（`ParserFactory` / `ITranslator` / `TranslatorRegistry` / `IIrConverter` / `IrConverterRegistry` / `DiagnosticReporter` などの抽象インターフェース。引き続き公開利用できます）を提供します。具体的な DSL 構文の実装、Parser、Translator、IR 規則、アセット生成ロジックは Commercial に属し、OpenSource としては公開されません。
- DSL ツールは商用プラグインから注入されます。具体的なツール名と API は商用版のドキュメントに準拠します。OpenSource のツール一覧に DSL ツールは含まれません。

| 能力 | 帰属 |
|---|---|
| DSL 拡張インターフェース | OpenSource ✅ |
| DSL Parser | Commercial 🔒 |
| DSL Translator | Commercial 🔒 |
| IR 規則 | Commercial 🔒 |
| アセット生成ロジック | Commercial 🔒 |

## 7. 互換性について

- ブリッジプロトコルのフレーム形式とツール Schema は本ドキュメントに準拠します。破壊的変更を行う場合は、先に移行説明を公開します。
