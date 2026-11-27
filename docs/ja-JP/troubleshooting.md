# ForgeMind トラブルシューティング

よくある問題と対処方法（公開スライスの実際の仕組みに基づく）。

## 1. ビルドの失敗

**`ForgeMind.sln` 全体のビルドが失敗する**
現在の `ForgeMind.sln` には `OpenSource\`（ホスト、Speedy、Scan の 3 点セット、EngineScanner、Candela、Candela.Core）、`tests\`（ForgeMindServerTest、PublicTests、SpkTool）、`Tools\`（Website、VideoCut シリーズ、Wick、EngineSource）の各プロジェクトのみが登録されており、**Commercial プロジェクトの参照は含まれていません**。そのため「商用プロジェクトが見つからない」ことは既に失敗の原因ではありません。ホストとツールチェーンだけを検証したい場合は、`contributing.md` §3 に従ってプロジェクト単位でビルドする方が速く、コンパイルエラーを単一プロジェクトに切り分けられます。
> 注：`contributing.md` にある「sln が商用プロジェクト参照を含むため sln 全体を直接ビルドしないこと」という説明は、現在の sln の内容と一致していません（今回の確認では本ファイルのみを修正し、`contributing.md` は変更していません）。

**UE 側の C++ アダプタのコンパイルが失敗する**
`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE` は UE C++ モジュールであり、**sln には含まれていません**。UE 5.x の UBT／エディタでコンパイルする必要があり、`dotnet build` で処理すると必ず失敗します。

**プラグインをビルドしてもホストにツールが現れない**
- 成果物はホストプロセスディレクトリ配下の `plugins\` に配置する必要があります：`plugins\<パッケージ名>\<パッケージ名>.dll` + 同名の `.manifest.json` + 依存関係（staging 標準）。または DLL と同名 manifest をそのまま `plugins\` のルートディレクトリへ入れる方法でも構いません。
- 読み込みは**1 階層のみ走査**します：`plugins\` ルートの単体 DLL は読み込まれ、`plugins\` の各直接サブディレクトリは 1 つのプラグインパッケージとしてまとめて読み込まれますが、**パッケージ内のさらに深いサブディレクトリにある DLL は検出されません**。
- ログの `[Plugins]` プレフィックスを確認してください：`Plugin directory not found, skipping scan` / `contains no DLLs` は正常なスキップ、`Refusing to load ... manifest corrupt` / `PayloadHash does not match` / `signature could not be verified` は完全性検証による拒否、`Failed to load ...` は型または依存関係の読み込み失敗です。各スキャンの終了時には `[Plugins] Scan complete: ... — N DLL(s), M plugin(s) loaded` が出力されるので、実際に読み込まれた数と照合できます。単一パッケージの失敗はスキップされるだけで、ホストは中断されません。
- プラグインはプロセス起動時に `EnsurePluginsLoaded()` によって一度だけ読み込まれ、**ホットリロードには対応していません**。プラグインを変更したらホストを再起動する必要があります。
## 2. サーバー起動の問題

**ポートが使用中**
既定では `127.0.0.1:8765` を待ち受け、使用中の場合は `[ForgeMindServer] Cannot listen on port {port}: {message} (already in use?)` を出力して終了コード 1 で終了します。
対処：ポートを変更します。優先順位は `--port N` > 環境変数 `FORGEMIND_PORT` > 既定 8765 です。クライアント側のアドレスも合わせて更新してください。

**クライアントが接続できない／tools/list が空、または内蔵ツールしか出ない**
- 起動成功時のログは次の 2 行です：`[ForgeMindServer] Listening on http://127.0.0.1:<port>/mcp` と `[ForgeMindServer] Server is ready and waiting for connections.`。この 2 行がなければプロセスが起動していません（または stdio モードで起動しています）。
- クライアントの URL は `http://127.0.0.1:<port>/mcp` である必要があります（JSON-RPC は `POST /mcp`、SSE は `GET /sse`、上りメッセージは `POST /messages`）。
- **ツールが 4 個だけ（`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`）の場合はプラグインが読み込まれていません**。前節を参照してください。
- stdio の意味論しか持たないクライアントでホストを起動する場合は `--stdio` を付けます（既定は HTTP 常駐に変更され、クライアントごとにプロセスを起動する方式ではなくなりました）。

**ログがプロトコルチャネルに混入してクライアントの解析が失敗する**
ホストのすべてのログは **stderr** に書き出されます（stdout は MCP JSON-RPC 専用）。これは意図的な設計です。ログを stdout へリダイレクトするとプロトコルのフレームを直接破壊します。

## 3. エンジン／ブリッジ接続の問題

**エディタは開いているのに、ツールが「エンジン未接続／ブリッジ利用不可」を返す**
- `ForgeMindForUE` プラグインがプロジェクトで有効になっているか確認してください（`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\`、単一の Editor モジュール）。
- 検出ファイルは**ホスト**が `%USERPROFILE%\.forgemind\bridge.json` に書き出します（フィールド：`port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`）。アダプタは必ずこのパスから読み取ります（`ForgeMindBridgeClient.cpp` は `FPaths::Combine(UserProfile, ".forgemind", "bridge.json")` を使用）。ホストが一度も起動していない、またはファイルが削除されている場合、アダプタは待ち続けます。
- アダプタの起動時には `Bridge client started - will connect to the ForgeMind host when it publishes bridge.json` のみが出力され、ホストの起動後に接続されます。切断時は指数バックオフで再接続します（1 秒から倍増、上限 60 秒）。ログカテゴリは `LogForgeMindBridge` です。
- よくあるログと意味：
  - `Connect to 127.0.0.1:<port> failed - error <code>`：ホストが起動していない、または `bridge.json` が既に終了した旧ホストを指している；
  - `Handshake failed - could not send auth frame` / `could not send handshake frame`：接続は確立したが最初のフレームの認証を送れなかった。通常はポートが他のプロセスに占有されている；
  - `Handshake failed - no reply from host within 10s`：token が `bridge.json` と一致しない（または古いファイルが残っている）。`bridge.json` を削除してホストに書き直させ、双方を再起動してください。
- 同一マシンで 2 つのホストを同時に実行する場合、後から起動したホストは `bridge.json` の `pid` が生存していることを検出して**ブリッジ起動をスキップ**します。エディタに接続できるのは先に起動したホストのみです。

**`launch` / `build` が止まったように見える**
この 2 つのツールは長時間タスクを投入し、実行結果ではなくタスクハンドルを返します。`get_task_result` で結果を取得し、`list_executing_tasks` でキューを確認し、`cleanup_tasks` で記録を削除してください。エディタのコンパイルは数分続くことがあるため、まずタスクがまだキューにあるかを確認してから故障と判断してください。

## 4. テストの問題

**`ForgeMindServerTest` の事前ビルドが失敗する**
起動時にまず**ホスト**をビルドし、次に各プラグインプロジェクトを順にビルドして `<ホスト出力ディレクトリ>\plugins\<プラグイン名>\` へ staging します（対象ディレクトリは事前に空にされ、古い DLL が重複して読み込まれるのを防ぎます）。いずれかの手順が失敗すると即座に終了して 1 を返し、テストケースは 1 つも実行されません。プラグインの識別基準は「ディレクトリ内に `*.manifest.json` が含まれること」です。CI で成果物が新しいことが保証されている場合は `--NoBuild` を付けて事前ビルド全体をスキップできます。

**テスト実行ログ／出力が見つからない**
実行ディレクトリは `d:\ForgeMind\TestRuns\<yyyyMMdd_HHmm>\` にハードコードされています（ログ `test.log`、各ケースの IR 出力もその配下）。**マシンに D ドライブがない、または D ドライブに書き込めない場合、この手順は直接失敗します**。ソース内の実行ディレクトリ定数を変更するか、ドライブレターを調整してください。

**テストが fail-fast で中断する**
ケースは Group でグループ化され、グループ内で Order の昇順に実行され、最初の失敗でそのグループは停止します。`launch editor`（Order=0）と `close editor`（Order=int.MaxValue）には `MustRun` マークが付いており、単一ケースのフィルタ時にも実行され、エディタが正しく開閉されることを保証します。修正後は `ForgeMindServerTest.exe --Test <group>` でそのグループを再実行してください。

**テストがエディタ／サンプルプロジェクトに依存する**
`Task\UE5_0\` のケースは UE エディタとセッションを必要とします。純粋なデータ処理のケース（SPK／スキャン）は `ForgeMind.PublicTests` で実行され、エディタ依存はありません。

## 5. データ／アセットの問題

**`asset` の読み取りが失敗する**
`.uasset` をオフラインで読むためのバージョン表は `ForgeMind.Assets\UAsset\UAssetVersions.cs` にあります。バージョンが表にない場合は解析に失敗するため、ツールを更新するか、対応するエンジンバージョンでエクスポートしたアセットに変更する必要があります。オープンソース側の `asset` の `read_ir` は既存の IR のみを読み取れます。

**`.spk` が読み込めない**
- `ForgeMind.EngineScanner` は**コマンドライン引数を受け付けません**。自身のディレクトリから上位へ `*.sln` を探してリポジトリルートを特定し、リポジトリ内でマーカーファイル `engine.spk.log` を探して、**マーカーファイルのあるディレクトリ**に `engine.spk` を書き出します（または上書きします）。マーカーが見つからない場合は `no 'engine.spk.log' found under ...` を出力して 1 を返します。したがって「出力パスを手動で指定する」ことはできず、ディレクトリツリーを移動すると失敗します。
- 書き出し前に同名の旧ファイルを削除し、新旧のエントリが混在しないようにします。
- CRC は `Speedy` の Crc32 で保証され、切り詰められたパッケージや改ざんされたパッケージは検証に失敗します。

## 6. その他

**ログの有効化方法**
`LogManager`（`OpenSource\ForgeMindServer\Compat\Log.cs`）のすべての出力は stderr に送られ、カテゴリ名は既定で呼び出し元の型名（`GetLogger<T>()`）になります。メッセージ本文には `[ForgeMindServer]` / `[Bridge]` / `[Plugins]` などのプレフィックスが付き、モジュールを区別できます。ファイルへ保存する必要がある場合は `LogManager.Instance.AddSink(...)` で独自の sink を登録します（テストホストはファイルロガーで `test.log` を書き出しています）。ブリッジ側のログは UE エディタの `LogForgeMindBridge` 出力を確認してください。

**`candela` ツールがモデル不在を報告する**
メッセージは `No Candela model package is deployed - expected <manifest> in one of: Candela/, Models/Candela/ next to the plugin, or the CANDELA_MODEL_DIR directory` のような形式です。モデルは**ネットワークからダウンロードされません**。モデルパッケージを手動で配置するか、`CANDELA_MODEL_DIR` でモデルディレクトリを指定してください（優先順位：ツールパラメータ `DirOverride` > `CANDELA_MODEL_DIR` > プラグイン隣接ディレクトリ）。

**商用機能に関する問題**
DSL の構文、ライセンス、License に関する問題は配布元にお問い合わせください。OpenSource 版は license を解析せず、権限ゲートもなく、機能は固定で開放されています（`security.md` を参照）。
