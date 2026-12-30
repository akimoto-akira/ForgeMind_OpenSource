# ForgeMind-Dokumentation (Deutsch)

ForgeMind — eine MCP-basierte Plattform zur Steuerung von Game-Engines: Über das MCP-Protokoll stellt sie KI-Clients die Verwaltung von Unreal-Engine-Projekten, das Lesen von Assets sowie Start-/Build-/Editor-Operationen bereit. Die aktuelle Implementierung zielt auf UE (5.0–5.9); das Plattformdesign ist auf weitere Engines erweiterbar.

> Diese Dokumentation richtet sich an den **öffentlichen Open-Source-Ausschnitt**: `OpenSource\` (Host und Plugins), `UEProject\` (Beispielprojekt) und `tests\` (Tests). Kommerzielle Funktionen (Generierung von DSL-Assets, Implementierung kommerzieller Lizenzen) werden nur überblicksartig beschrieben und sind nicht Teil der OpenSource-Auslieferung; OpenSource behält die erforderlichen Lizenzabstraktionen und eine offene Implementierung bei.

## Dokumentationsindex

| Dokument | Inhalt |
|---|---|
| [Erste Schritte](getting-started.md) | Systemanforderungen, Build, Start, erste Verwendung |
| [Architektur](architecture.md) | Host / Plugins / Bridge-Protokoll / Scan und SPK |
| [API-Referenz](api-reference.md) | MCP-Protokoll, Bridge-Protokoll, Tool-Verträge |
| [Tool-Referenz](tools-reference.md) | Alle MCP-Tools und Parameter |
| [Entwicklungsleitfaden](development-guide.md) | Build, Debugging, neue Tools / Adapter, Tests |
| [Beitragsleitfaden](contributing.md) | Open-Source-Grenzen, PR-Ablauf, Testanforderungen |
| [Fehlerbehebung](troubleshooting.md) | Häufige Probleme und Lösungen |
| [Roadmap](roadmap.md) | Geplante Richtungen |
| [Außendarstellung](promo.md) | Projektvorstellung und Kommunikationsregeln |
| [Sicherheit](security.md) | Sicherheitsdesign und Best Practices |

## Überblick über den Open-Source-Umfang

```
OpenSource\
  ForgeMindServer               MCP 宿主（内置 4 工具 + 插件加载 + TCP 桥）
  ForgeMind.OfflineEngineKit    引擎/工程/启动/构建/编辑器工具（插件）
  ForgeMind.Assets              .uasset 离线读取（插件）
  ForgeMind.Knowledge           知识检索（插件）
  ForgeMind.Candela             Candela 本地翻译模型入口（插件，仅 CPU）
  ForgeMind.Candela.Core        Candela 共享核心（BPE 分词器、语料存储、模型包格式、CPU 特性探测）
  ForgeMind.Scan.Abstractions   扫描数据与 Provider 抽象
  ForgeMind.Scan               SPK 读取与打包
  ForgeMind.Scan.Unreal        Unreal Engine 扫描实现
  ForgeMind.EngineScanner      独立扫描 CLI，直接输出 .spk
  ForgeMind.Speedy             SPK 底层基础设施
UEProject\ForgeMind_5_0         示例 UE 工程（5.0–5.9）
tests\                          公共单元测试 + 服务端集成测试
```

## Lizenz

Die OpenSource-Auslieferung steht unter Apache-2.0. Commercial-Module sind nicht Teil der OpenSource-Auslieferung und werden unter einer separaten kommerziellen Lizenz lizenziert.
