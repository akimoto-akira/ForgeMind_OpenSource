# Dokumentace ForgeMind (čeština)

ForgeMind — platforma pro řízení herních engine s rozhraním MCP: prostřednictvím protokolu MCP zpřístupňuje AI klientům možnosti Unreal Engine, jako je správa projektů, čtení assetů, spouštění/sestavování a operace v editoru. Současná implementace je UE (5.0–5.8), návrh platformy lze rozšířit i na další enginy.

> Tento dokument se vztahuje k **veřejně dostupnému open-source řezu**: `OpenSource\` (hostitel a pluginy), `UEProject\` (ukázkový projekt), `tests\` (testy). Komerční možnosti (generování assetů pomocí DSL, implementace komerční autorizace) jsou pouze shrnuty, nejsou součástí distribučního balíčku OpenSource; OpenSource si zachovává nezbytné autorizační abstrakce a otevřenou implementaci.

## Index dokumentace

| Dokument | Obsah |
|---|---|
| [Rychlý start](getting-started.md) | Požadavky na prostředí, sestavení, spuštění, první použití |
| [Architektura](architecture.md) | Hostitel / pluginy / protokol bridge / skenování a SPK |
| [Reference API](api-reference.md) | Protokol MCP, protokol bridge, kontrakty nástrojů |
| [Reference nástrojů](tools-reference.md) | Všechny nástroje MCP a jejich parametry |
| [Průvodce vývojem](development-guide.md) | Sestavení, ladění, přidávání nástrojů / adaptérů, testování |
| [Průvodce přispíváním](contributing.md) | Hranice open-source, proces PR, požadavky na testy |
| [Řešení problémů](troubleshooting.md) | Časté problémy a jejich řešení |
| [Plán vývoje](roadmap.md) | Plánované směry |
| [Prezentace projektu](promo.md) | Představení projektu a pravidla pro vnější komunikaci |
| [Bezpečnost](security.md) | Bezpečnostní návrh a osvědčené postupy |

## Přehled rozsahu open-source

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
UEProject\ForgeMind_5_0         示例 UE 工程（5.0–5.8）
tests\                          公共单元测试 + 服务端集成测试
```

## Licence

Obsah distribuovaný v OpenSource je licencován pod Apache-2.0. Moduly Commercial nejsou součástí distribučního balíčku OpenSource a jsou licencovány na základě samostatné komerční licence.
