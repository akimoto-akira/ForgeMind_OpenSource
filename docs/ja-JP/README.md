# ForgeMind ドキュメント（日本語）

ForgeMind —— MCP をインターフェースとするゲームエンジン制御プラットフォーム。MCP プロトコルを通じて、Unreal Engine のプロジェクト管理、アセット読み取り、起動／ビルド／エディタ操作などの機能を AI クライアントに公開します。現在の実装は UE（5.0–5.8）で、プラットフォーム設計は他のエンジンにも拡張できます。

> 本ドキュメントは**公開オープンソーススライス**を対象とします：`OpenSource\`（ホストとプラグイン）、`UEProject\`（サンプルプロジェクト）、`tests\`（テスト）。商用機能（DSL アセット生成、商用ライセンス実装）は概要のみを記載し、OpenSource 配布物には含まれません。OpenSource には必要なライセンス抽象化と公開実装のみが残されています。

## ドキュメント索引

| ドキュメント | 内容 |
|---|---|
| [クイックスタート](getting-started.md) | 環境要件、ビルド、起動、初回利用 |
| [アーキテクチャ](architecture.md) | ホスト / プラグイン / ブリッジプロトコル / スキャンと SPK |
| [API リファレンス](api-reference.md) | MCP プロトコル、ブリッジプロトコル、ツール契約 |
| [ツールリファレンス](tools-reference.md) | すべての MCP ツールとパラメータ |
| [開発ガイド](development-guide.md) | ビルド、デバッグ、ツール／アダプタの追加、テスト |
| [コントリビューションガイド](contributing.md) | オープンソースの境界、PR フロー、テスト要件 |
| [トラブルシューティング](troubleshooting.md) | よくある問題と対処方法 |
| [ロードマップ](roadmap.md) | 計画中の方向性 |
| [対外広報](promo.md) | プロジェクト紹介と対外規律 |
| [セキュリティ](security.md) | セキュリティ設計とベストプラクティス |

## オープンソース範囲の概要

```
OpenSource\
  ForgeMindServer               MCP ホスト（内蔵 4 ツール + プラグイン読み込み + TCP ブリッジ）
  ForgeMind.OfflineEngineKit    エンジン／プロジェクト／起動／ビルド／エディタツール（プラグイン）
  ForgeMind.Assets              .uasset のオフライン読み取り（プラグイン）
  ForgeMind.Knowledge           ナレッジ検索（プラグイン）
  ForgeMind.Candela             Candela ローカル翻訳モデル入口（プラグイン、CPU のみ）
  ForgeMind.Candela.Core        Candela 共有コア（BPE トークナイザ、コーパス保存、モデルパッケージ形式、CPU 機能検出）
  ForgeMind.Scan.Abstractions   スキャンデータと Provider の抽象化
  ForgeMind.Scan               SPK の読み取りとパッケージング
  ForgeMind.Scan.Unreal        Unreal Engine スキャン実装
  ForgeMind.EngineScanner      独立スキャン CLI、.spk を直接出力
  ForgeMind.Speedy             SPK の低レベル基盤
UEProject\ForgeMind_5_0         サンプル UE プロジェクト（5.0–5.8）
tests\                          公開ユニットテスト + サーバー統合テスト
```

## ライセンス

OpenSource の配布内容は Apache-2.0 を採用しています。Commercial モジュールは OpenSource 配布物に含まれず、独立した商用ライセンスで提供されます。
