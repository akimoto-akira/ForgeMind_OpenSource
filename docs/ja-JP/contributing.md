# ForgeMind コントリビューションガイド

ForgeMind に関心をお寄せいただきありがとうございます。公開リポジトリは ForgeMind の OpenSource リリーススライスに対応し、対外的に公開しているオープンソースプロジェクト、テスト、サンプルプロジェクトのみを含みます。商用モジュール（DSL ドメイントランスレータ、ライセンス体系など）は公開リポジトリには含まれません。コントリビューションの前に、まず範囲の区分を確認してください。

## 1. 公開リポジトリの構成

オープンソーススライス（clone したリポジトリ）の最上位構成は以下のとおりです：

```
ForgeMind.sln                          # 解决方案（含对商业项目的引用，见下）
OpenSource\                            # 开源项目
  ForgeMindServer\                     # MCP 服务端（宿主）
  ForgeMind.OfflineEngineKit\          # 引擎离线工具插件（engine/project/launch/build/editor 等）
  ForgeMind.Assets\                    # 资产读取插件（asset）
  ForgeMind.Knowledge\                 # 知识检索插件（knowledge）
  ForgeMind.Candela\                   # Candela 本地翻译模型插件（candela，仅 CPU）
  ForgeMind.Candela.Core\              # Candela 共享类库（BPE 分词器 / 语料存储 / 模型包格式 / CPU 特性探测）
  ForgeMind.EngineScanner\             # 引擎扫描器（命令行）
  ForgeMind.Scan\                      # 扫描打包
  ForgeMind.Scan.Abstractions\         # 扫描抽象
  ForgeMind.Scan.Unreal\               # UE 扫描实现（DocumentEngine）
  ForgeMind.Speedy\                    # SPK 打包格式
UEProject\
  ForgeMind_5_0\                       # 示例 UE 工程（5.0–5.9 兼容）
tests\
  ForgeMind.PublicTests\               # 公共单元测试（SPK / 扫描数据）
  ForgeMind.SpkTool\                   # SPK 读取 / 名称解析仲裁命令行（引用 Commercial\ForgeMind.Dsl，公开切片中无法独立构建）
  ForgeMindServerTest\                 # 服务端集成测试（需 UE 编辑器）
```

> 注意：現在の開発リポジトリのソリューションファイル（`ForgeMind.sln`）には Commercial プロジェクトへの参照（`Commercial\ForgeMindLicenseGenerator`、`Commercial\ForgeMindLicenseServer` など）が含まれています。公開リリース物には **`Commercial/` ディレクトリが含まれない**ため、OpenSource の利用者は公開プロジェクトを個別にビルドしてください（§3 を参照）。`dotnet build ForgeMind.sln` を直接実行しないでください。

## 2. オープンソースの境界

- **OpenSource\**：すべてオープンソース（Apache-2.0）で、コントリビューションの主要領域です。
- **UEProject\**：サンプルプロジェクトはオープンソースですが、スライス出力時に `*.uasset` バイナリ資産は除外されます（Content 配下はマップなどのテキスト資産とディレクトリ骨格のみを保持）。
- **tests\**：オープンソースです。コントリビューションにはテストの添付が必要です。
- **Commercial は公開リポジトリに含まれません**：DSL ドメイントランスレータや商用ライセンスなどはスライスに含まれません。オープンソースコードから商用モジュールの型を参照することは禁止です。
- 出力時には `bin` / `obj` / `Binaries` / `Intermediate` / `Saved` / `DerivedDataCache` などのビルド成果物と一時ディレクトリが自動的に除外されます。ファイル先頭のライセンス表記は出力時に Apache-2.0 へ統一して置き換えられます。
## 3. ビルド

```powershell
# 逐个构建（不要直接构建整个 sln，见上）
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
dotnet build OpenSource\ForgeMind.Scan.Abstractions\ForgeMind.Scan.Abstractions.csproj
dotnet build OpenSource\ForgeMind.Scan\ForgeMind.Scan.csproj
dotnet build OpenSource\ForgeMind.Scan.Unreal\ForgeMind.Scan.Unreal.csproj
dotnet build OpenSource\ForgeMind.Speedy\ForgeMind.Speedy.csproj
# 插件项目（构建后需将产物 + 同名 .manifest.json 放入宿主 plugins 目录）
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
# 命令行工具（非插件，不放入 plugins 目录）
dotnet build OpenSource\ForgeMind.EngineScanner\ForgeMind.EngineScanner.csproj
```

`ForgeMind.Candela` は `ForgeMind.Candela.Core` に依存します（ビルド時にプロジェクト参照として自動的に一緒にコンパイルされます）。`tests\ForgeMind.SpkTool` は `Commercial\ForgeMind.Dsl` を参照しており、公開スライスには当該の商用プロジェクトが存在しないため、公開コントリビューションのビルド対象として**使用できません**。

ホストは `<ホストディレクトリ>\plugins\` からプラグインを読み込みます（環境変数 `FORGEMIND_PLUGINS_DIR` で上書き可能）。プラグインパッケージ = メイン DLL + 同名の `.manifest.json` + 依存関係です（`development-guide.md` §3 を参照）。

## 4. コード規約

- すべてのソースファイルの先頭に SPDX ライセンス表記と著作権表示を保持します（現在は Apache-2.0）。
- 名前空間はモジュール単位で構成します（`ForgeMindServer.*` / `ForgeMind.*`）。公開契約は `ITool` / `IPlugin` などの抽象インターフェースを経由します。
- サーバー側のツールクラスは完全な `Description` とパラメータ Schema を提供しなければなりません（これらのテキストは AI クライアントに直接公開されます）。
- エンジンアダプタのコードは対応するエンジンのコーディング規約に従います（現在の UE 側：型プレフィックス F / U / T、`TEXT()` マクロ、ゲームスレッドの安全性制約）。
- 新規コードは商用モジュールを参照・依存してはなりません。
## 5. PR の流れ

1. `main` からブランチを作成します。命名は `feat/<説明>` または `fix/<説明>` を推奨します。
2. コミットメッセージ：`<種別>: <一文の説明>`。
3. コミット前のセルフチェック：
   - §3 に従って個別にビルドし、すべて成功すること；
   - ブリッジコマンド / ツールの挙動変更を伴う場合、`ForgeMindServerTest` の該当 Group が成功すること（実行方法は `development-guide.md` §6 を参照）；
   - SPK / スキャンデータの変更を伴う場合、`ForgeMind.PublicTests` が成功すること；
   - 商用モジュールへの参照を持ち込んでいないこと；
   - `docs\zh-CN\` の該当項目を同時に更新していること。
4. PR 作成時に記入する内容：変更内容、テスト結果の要約、特定モジュールのレビューをメンテナに依頼する必要があるか。
5. メンテナのレビュー観点：オープンソースの境界、API 互換性、テストカバレッジ。

## 6. テスト要件

- ブリッジコマンド / ツールの挙動 / アダプタロジックの変更には、必ず対応するテストケースを添付します（`tests\ForgeMindServerTest\Task\` 配下に `*_Tests.cs` を追加）。
- サーバー側の統合テストには UE エディタ環境が必要です。純粋なデータ処理（SPK、スキャン）のテストは `tests\ForgeMind.PublicTests\` に置き、エンジン依存を持たせません。
- テストケースは既定の順序で安定して成功すること（fail-fast、最初の失敗で停止）。

## 7. ドキュメントへのコントリビューション

- 中国語ドキュメントは `docs\zh-CN\` にあります。内容はソースコードの事実と一致させる必要があり、不確実な点には「要確認」と明記します。
- 対外的なツール一覧を変更する場合は `tools-reference.md` を同時に更新します。
- 商用機能（DSL 構文、ライセンス機構）はドキュメントでは概要のみを示し、内部の詳細には立ち入りません。

## 8. 行動規範

- 既存の設計判断（ブリッジプロトコル、ツール契約、SPK 形式）を尊重し、重大な変更はまず議論を提起します。
- 対外的に競合製品を貶める発言は行いません。宣伝的な内容については `promo.md` の対外規律を参照してください。
