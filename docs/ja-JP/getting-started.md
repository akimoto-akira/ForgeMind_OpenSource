# ForgeMind クイックスタート

ForgeMind は**MCP をインターフェースとするゲームエンジン制御プラットフォーム**です。MCP プロトコルを通じて、Unreal Engine のプロジェクト管理、アセット読み取り、起動／ビルド／エディタ操作などの機能を AI クライアントに公開します。現在の実装は UE で、プラットフォームは拡張可能です。OpenSource 版はエンジンツールセットとブリッジ機能を対象とし、商用版では DSL アセット生成などが追加されます（§5 参照）。

本ガイドのすべての手順は**オープンソーススライス**（`OpenSource\` + `UEProject\` + `tests\`）で実行できます。

## 1. 環境要件

- .NET SDK（ホストとプラグインのビルド用）。
- Unreal Engine 5.0–5.8（エディタを含む）。サンプルプロジェクトは `UEProject\ForgeMind_5_0\ForgeMind_5_0\ForgeMind_5_0.uproject` です。
- MCP 対応クライアント（Claude Desktop / Cursor / 独自クライアントのいずれでも可）。

## 2. サーバーとプラグインのビルド

```powershell
# ホスト
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# プラグイン（ビルド後、DLL + 同名の .manifest.json をホストの plugins ディレクトリへ配置）
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
```

> `ForgeMind.sln` 全体を直接ビルドしないでください（商用プロジェクトの参照を含み、商用ディレクトリはスライスに含まれません）。プラグインは配布元が提供するビルド済み成果物を利用することもできます。
>
> `ForgeMind.Candela.Core` は共有クラスライブラリ（BPE トークナイザ、コーパス保存、モデルパッケージ形式、CPU 機能検出）で、`ForgeMind.Candela` プラグインと `Tools/Wick` トレーナーから参照されます。**単独での配置は不要**です。`candela` ツールはプラグインの隣に配置されたモデルパッケージディレクトリ（`Candela/`、`Models/Candela/`、または `CANDELA_MODEL_DIR` 環境変数／`packageDir` パラメータで指定）のみを読み取り、**ネットワークからモデルをダウンロードしません**。モデルパッケージが配置されていない場合、このツールは失敗を返し、検索した場所を説明します。

## 3. 起動

1. **サーバーを起動**（既定では HTTP 常駐、ポート 8765）：

   ```powershell
   dotnet run --project OpenSource\ForgeMindServer\ForgeMindServer.csproj
   # またはビルド成果物 ForgeMindServer.exe を実行。--port N / --stdio / FORGEMIND_PORT で調整可能
   ```

2. **UE エディタとサンプルプロジェクトを開く**：UE で `ForgeMind_5_0.uproject` を起動すると、エディタ内の `ForgeMindForUE` プラグインが自動的にブリッジクライアントを起動し、ホストへ接続します。

3. **クライアントを設定**：MCP クライアントにサーバーを追加します：

   ```json
   { "mcpServers": { "forgemind": { "url": "http://127.0.0.1:8765/mcp" } } }
   ```

   接続後、ツール一覧が表示されます（ホスト内蔵 4 個 + プラグイン注入 10 個、合計 14 個。プラグイン数は `plugins\` ディレクトリの実際の配置に依存します）。

## 4. 初回利用

- `engine` ツールで現在のエンジン情報を確認する。
- `project` / `project_files` でサンプルプロジェクトとファイルを確認する。
- `launch` でエディタを起動し、`editor` でエディタを操作する。
- `asset` でプロジェクトのアセット構造を読み取る。
- `knowledge` でプロジェクトのナレッジを検索する。

> 長時間タスク（launch/build など）は非同期で実行され、`get_task_result` で結果を照会し、`list_executing_tasks` で実行中のタスクを確認し、`cleanup_tasks` で整理します。

## 5. 商用版（DSL）

Commercial モジュールは独立した商用リリース内容であり、OpenSource リポジトリには含まれません。商用版は **DSL アセット生成**を提供します。ブループリントやマテリアルなどを人間が読めるテキストで記述し、それをエンジンアセットへ変換します。具体的な DSL ツール、テキスト変換機能、構文の詳細は商用版ドキュメントに準じます。商用ライセンス機能も同様に Commercial に属します。OpenSource には DSL ツールは含まれません。

## 6. 次のステップ

- アーキテクチャと仕組み：`architecture.md`
- ツール一覧とパラメータ：`tools-reference.md`
- 開発とコントリビューション：`development-guide.md` / `contributing.md`
- よくある問題：`troubleshooting.md`
