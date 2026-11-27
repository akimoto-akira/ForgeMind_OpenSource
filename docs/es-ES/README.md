# Documentación de ForgeMind (Español)

ForgeMind — una plataforma de control de motores de juego con MCP como interfaz: mediante el protocolo MCP expone a los clientes de IA la gestión de proyectos de Unreal Engine, la lectura de assets y las operaciones de arranque/compilación/editor. La implementación actual es para UE (5.0–5.8); el diseño de la plataforma es ampliable a otros motores.

> Esta documentación está orientada al **fragmento público de código abierto**: `OpenSource\` (host y plugins), `UEProject\` (proyecto de ejemplo) y `tests\` (pruebas). Las capacidades comerciales (generación de assets DSL, implementación de licencias comerciales) solo se describen a grandes rasgos y no forman parte de la distribución de OpenSource; OpenSource conserva las abstracciones de licencia necesarias y una implementación abierta.

## Índice de documentación

| Documento | Contenido |
|---|---|
| [Inicio rápido](getting-started.md) | Requisitos del entorno, compilación, arranque, primer uso |
| [Arquitectura](architecture.md) | Host / plugins / protocolo de puente / escaneo y SPK |
| [Referencia de API](api-reference.md) | Protocolo MCP, protocolo de puente, contratos de herramientas |
| [Referencia de herramientas](tools-reference.md) | Todas las herramientas MCP y sus parámetros |
| [Guía de desarrollo](development-guide.md) | Compilación, depuración, nuevas herramientas / adaptadores, pruebas |
| [Guía de contribución](contributing.md) | Límites del código abierto, flujo de PR, requisitos de pruebas |
| [Solución de problemas](troubleshooting.md) | Problemas habituales y soluciones |
| [Hoja de ruta](roadmap.md) | Direcciones previstas |
| [Comunicación externa](promo.md) | Presentación del proyecto y disciplina de comunicación |
| [Seguridad](security.md) | Diseño de seguridad y buenas prácticas |

## Panorama del alcance de código abierto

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

## Licencia

El contenido publicado de OpenSource se distribuye bajo Apache-2.0. Los módulos Commercial no están incluidos en la distribución de OpenSource y se licencian bajo una licencia comercial independiente.
