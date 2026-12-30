# Guía de contribución de ForgeMind

Gracias por su interés en ForgeMind. El repositorio público corresponde al fragmento de distribución OpenSource de ForgeMind e incluye únicamente los proyectos de código abierto publicados, las pruebas y el proyecto de ejemplo. Los módulos comerciales (traductor de dominio DSL, sistema de licencias, etc.) no están en el repositorio público; antes de contribuir, familiarícese con la delimitación del alcance.

## 1. Estructura del repositorio público

El fragmento de código abierto (el repositorio que ha clonado) tiene la siguiente estructura de nivel superior:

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

> Nota: el archivo de solución del repositorio de desarrollo actual (`ForgeMind.sln`) contiene referencias a proyectos Commercial (por ejemplo `Commercial\ForgeMindLicenseGenerator`, `Commercial\ForgeMindLicenseServer`); la distribución pública **no incluye el directorio `Commercial/`**, por lo que los usuarios de OpenSource deben compilar los proyectos públicos uno a uno (véase §3) y no ejecutar directamente `dotnet build ForgeMind.sln`.

## 2. Límites del código abierto

- **OpenSource\**: totalmente abierto (Apache-2.0); es la zona principal de contribución.
- **UEProject\**: el proyecto de ejemplo es abierto, pero al exportar el fragmento se excluyen los assets binarios `*.uasset` (bajo Content solo se conservan los assets de texto, como los mapas, y el esqueleto de directorios).
- **tests\**: abierto; toda contribución debe incluir pruebas.
- **Commercial no está en el repositorio público**: el traductor de dominio DSL, la licencia comercial, etc. no aparecen en el fragmento; el código abierto no puede referenciar tipos de módulos comerciales.
- Al exportar se excluyen automáticamente artefactos de compilación y directorios temporales como `bin` / `obj` / `Binaries` / `Intermediate` / `Saved` / `DerivedDataCache`; las identificaciones de licencia de las cabeceras se sustituyen de forma unificada por Apache-2.0 durante la exportación.

## 3. Compilación

```powershell
# Compilar uno a uno (no compilar toda la sln directamente, véase arriba)
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
dotnet build OpenSource\ForgeMind.Scan.Abstractions\ForgeMind.Scan.Abstractions.csproj
dotnet build OpenSource\ForgeMind.Scan\ForgeMind.Scan.csproj
dotnet build OpenSource\ForgeMind.Scan.Unreal\ForgeMind.Scan.Unreal.csproj
dotnet build OpenSource\ForgeMind.Speedy\ForgeMind.Speedy.csproj
# Proyectos de plugin (tras la compilación, copiar los artefactos + el .manifest.json del mismo nombre al directorio plugins del host)
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
# Herramientas de línea de comandos (no son plugins, no se copian al directorio plugins)
dotnet build OpenSource\ForgeMind.EngineScanner\ForgeMind.EngineScanner.csproj
```

`ForgeMind.Candela` depende de `ForgeMind.Candela.Core` (se compila automáticamente como referencia de proyecto al compilar); `tests\ForgeMind.SpkTool` referencia `Commercial\ForgeMind.Dsl` y, al faltar ese proyecto comercial en el fragmento público, **no puede** utilizarse como destino de compilación para contribuciones públicas.

El host carga plugins desde `<directorio del host>\plugins\` (se puede sobrescribir con la variable de entorno `FORGEMIND_PLUGINS_DIR`); un paquete de plugin = DLL principal + `.manifest.json` del mismo nombre + dependencias (véase `development-guide.md` §3).

## 4. Normas de código

- Todos los archivos de código conservan en la cabecera la identificación de licencia SPDX y el aviso de copyright (actualmente Apache-2.0).
- Los espacios de nombres se organizan por módulo (`ForgeMindServer.*` / `ForgeMind.*`); los contratos públicos pasan por abstracciones como `ITool` / `IPlugin`.
- Las clases de herramientas del servidor deben proporcionar una `Description` completa y un esquema de parámetros (estos textos se exponen directamente a los clientes de IA).
- El código de los adaptadores de motor respeta las normas de codificación del motor correspondiente (actualmente en UE: prefijos de tipo F / U / T, macro `TEXT()`, restricciones de seguridad del hilo de juego).
- El código nuevo no puede referenciar ni depender de ningún módulo comercial.

## 5. Flujo de PR

1. Crear una rama a partir de `main`; se sugiere el nombre `feat/<descripción>` o `fix/<descripción>`.
2. Mensaje de commit: `<tipo>: <descripción en una línea>`.
3. Autocomprobación antes del commit:
   - compilar uno a uno según §3 y que todo pase;
   - si se modifican comandos de puente / comportamiento de herramientas, que los Groups correspondientes de `ForgeMindServerTest` pasen (ejecución en `development-guide.md` §6);
   - si se modifican datos de SPK / escaneo, que `ForgeMind.PublicTests` pase;
   - no se han introducido referencias a módulos comerciales;
   - se han actualizado los documentos correspondientes de `docs\zh-CN\`.
4. Al abrir el PR, indicar: contenido del cambio, resumen de resultados de pruebas y si se requiere que los maintainers revisen módulos concretos.
5. Puntos de revisión de los maintainers: límites del código abierto, compatibilidad de API y cobertura de pruebas.

## 6. Requisitos de pruebas

- Los cambios en comandos de puente / comportamiento de herramientas / lógica de adaptadores deben ir acompañados de casos de prueba (nuevos `*_Tests.cs` en `tests\ForgeMindServerTest\Task\`).
- Las pruebas de integración del servidor requieren un entorno con editor de UE; las pruebas de procesamiento de datos puro (SPK, escaneo) se ubican en `tests\ForgeMind.PublicTests\` y no dependen del motor.
- Los casos deben pasar de forma estable en el orden predeterminado (fail-fast, se detiene en el primer fallo).

## 7. Contribuciones de documentación

- La documentación en chino está en `docs\zh-CN\`; el contenido debe ser coherente con los hechos del código fuente y lo que no esté claro debe marcarse como «por confirmar».
- Al modificar la lista de herramientas externas, actualizar también `tools-reference.md`.
- Las capacidades comerciales (sintaxis DSL, mecanismos de licencia) solo se describen a grandes rasgos en la documentación, sin entrar en detalles internos.

## 8. Código de conducta

- Respetar las decisiones de diseño existentes (protocolo de puente, contratos de herramientas, formato SPK); para cambios importantes, abrir primero un debate.
- No menospreciar a la competencia en el exterior; sobre contenidos promocionales, véase la disciplina de comunicación en `promo.md`.
