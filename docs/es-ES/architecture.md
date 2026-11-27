# Arquitectura de ForgeMind

ForgeMind es una **plataforma de control de motores de juego con MCP como interfaz**: el servidor (host) expone herramientas a los clientes de IA mediante el protocolo MCP, y las capacidades de esas herramientas las inyectan principalmente plugins; en el lado del motor, un plugin adaptador asume las operaciones a través de un puente TCP local. UE es la implementación actual y las capacidades de la plataforma pueden extenderse a otros motores. Este documento describe el comportamiento visible en el **fragmento público**; las capacidades comerciales solo se resumen en §7.

## 1. Vista general

```
┌─────────────┐   MCP(HTTP/stdio)   ┌──────────────────────┐
│ AI 客户端     │ ◄────────────────► │ ForgeMindServer(宿主)  │
└─────────────┘                     │  • 内置工具 ×4         │
                                    │  • PluginLoader       │
                                    │  • TCP 桥服务器         │
                                    │  • 引擎注册表           │
                                    └──────────┬───────────┘
                                               │ 本地 TCP 桥（4 字节长度 + JSON 信封）
                                    ┌──────────▼───────────┐
                                    │ UE 适配器插件          │
                                    │ (ForgeMindForUE)      │
                                    └──────────────────────┘
```

- **Host** (`OpenSource\ForgeMindServer`): el propio servidor MCP, con 4 herramientas integradas + carga de plugins + puente TCP local + registro de motores.
- **Plugins** (`OpenSource\ForgeMind.OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`): cada uno implementa `IPlugin` (clases de entrada `OfflineEngineKitPlugin`, `AssetsPlugin`, `KnowledgePlugin`, `CandelaPlugin`, `EngineScannerPlugin`) e inyecta herramientas mediante `RegisterTool`; el host solo incluye un conjunto mínimo de herramientas. **No todos los plugins registran herramientas**: `EngineScanner` registra proveedores de datos de escaneo (véase §4).
- **Bibliotecas compartidas** (`OpenSource\ForgeMind.Candela.Core` / `Scan.Abstractions` / `Scan` / `Scan.Unreal` / `Speedy`): bibliotecas de clases referenciadas por los plugins, se despliegan con ellos y no se cargan de forma independiente como plugin.
- **Adaptador de motor** (`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE`): plugin C++ dentro del editor, implementa las capacidades del lado del motor como cliente del puente.
- **Escaneo / empaquetado** (`ForgeMind.Scan.Abstractions`, `ForgeMind.Scan`, `ForgeMind.Scan.Unreal`, `ForgeMind.Speedy`, `ForgeMind.EngineScanner`): aportan índices y empaquetado SPK para las capacidades offline del motor.
- **Proyecto de ejemplo** (`UEProject\ForgeMind_5_0\ForgeMind_5_0`): para pruebas e integración.
- **Cadenas de herramientas** (`Tools\`): `EngineSource` (índice del código fuente del motor), `Website` (generador del sitio web oficial), `Wick` (entrenador de modelos Candela, sin parámetros de línea de comandos, con rutas e hiperparámetros fijados en `WickConfig`), `VideoCut` (herramienta independiente de procesamiento de vídeo, con su propio `VideoCut.sln`, FFmpeg y servidor MCP; no forma parte del tiempo de ejecución del host de este repositorio); ninguna participa en el tiempo de ejecución del host.

## 2. Host (ForgeMindServer)

- **Entrada**: `Program.cs` se ejecuta por defecto como servicio residente HTTP en `127.0.0.1:8765` (Streamable HTTP + SSE compatible); `--stdio` cambia al modo spawn-per-client; el puerto se sobrescribe con `--port` / `FORGEMIND_PORT`.
- **Herramientas integradas** (tabla de herramientas de `ForgeMindServerHost`, solo 4):
  - `settings` (`SettingsTool`, lee/escribe ajustes y los persiste en `%USERPROFILE%\.forgemind\settings.json`);
  - `get_task_result` / `list_executing_tasks` / `cleanup_tasks` (consulta y limpieza de tareas largas que aporta el `LongTaskManager`).
- **Carga de plugins**: el `PluginLoader` recorre `plugins\` (por defecto `<directorio del host>\plugins\`, sobrescrito por `FORGEMIND_PLUGINS_DIR`) e inyecta mediante `PluginContext` la tabla de herramientas, el registro de motores y el puente; el `OnLoad` del plugin llama a `RegisterTool` para inyectar herramientas. **La disposición la determina `EnsurePluginsLoaded()`; el `PluginLoader` en sí solo reconoce el nivel superior de un único directorio**: primero recorre el directorio raíz `plugins\` (basta con arrastrar DLL sueltas), después carga **cada subdirectorio de `plugins\` como un paquete de plugin** (DLL principal + manifiesto del mismo nombre + dependencias) uno a uno; dentro de un paquete no se desciende más. La carga **no** se dispara en el primer acceso a la tabla de herramientas: `Program.cs` llama explícitamente a `ForgeMindServerHost.EnsurePluginsLoaded()` antes de iniciar el servicio (el comentario indica claramente que «si se omite este paso el cliente solo verá las herramientas integradas»); un fallo en un paquete concreto solo se omite (prefijo de log `[Plugins]`) sin afectar al host.
- **Registro de motores**: `EngineRegistry` enumera al arrancar los motores locales (`UnrealEngineLocator` lee primero `LauncherInstalled.dat` del Epic Launcher y luego recurre a compilaciones desde código fuente) e inyecta a los plugins una instantánea de solo lectura.
- **Servidor de puente TCP**: `ForgeMindServerBridgeServer`, asigna dinámicamente un puerto de loopback y escribe la información de descubrimiento en `%USERPROFILE%\.forgemind\bridge.json`; si otro host ya tiene el puente, solo avisa y omite el arranque del puente (véase §5).

## 3. Plugins e inyección de herramientas

| Plugin | Herramientas que aporta | Responsabilidad |
|---|---|---|
| `ForgeMind.OfflineEngineKit` | `engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` | Gestión de motores y proyectos, operaciones de arranque/compilación/editor |
| `ForgeMind.Assets` | `asset` | Lectura offline de `.uasset`: `UAssetSerializer` → `UAssetPackage`, con lectura/escritura de flujos en `UAssetReader` / `UAssetWriter` (`UAsset\UAssetArchive.cs`) y grafos de Blueprint en `BlueprintGraphReader`; acciones: `info` / `imports` / `exports` / `properties` / `graph` / `read_ir` |
| `ForgeMind.Knowledge` | `knowledge` | Búsqueda de conocimiento: dos implementaciones de `IKnowledgeSource`, `FolderKnowledgeSource` (fuente de carpeta) e `IndexPackSource` (fuente de paquete de índice), consultadas de forma unificada por `KnowledgeStore` |
| `ForgeMind.Candela` | `candela` | Entrada al modelo local de traducción en CPU: `inspect` (informa de los paquetes de modelo desplegados, el tamaño del vocabulario y el núcleo de CPU seleccionado) / `tokenize` / `translate`; los paquetes de modelo deben desplegarse localmente, **sin descarga desde la red** (`Candela.Core` aporta el tokenizador BPE, el almacenamiento de corpus, el formato de paquete de modelo y la detección de características de CPU) |
| `ForgeMind.EngineScanner` | (no registra ninguna herramienta) | Interfaz principal por línea de comandos (`Program`): enumerar motores → escaneo con `UnrealScanner` → escribir `.spk`; como plugin solo registra el proveedor de datos de escaneo `ScanIndexDataProvider`, y la implementación del escaneo queda encerrada en ese ensamblado |

El fragmento abierto suma **14 herramientas MCP** en total: 4 propias del host + 10 inyectadas por plugins (OfflineEngineKit 7, Assets 1, Knowledge 1, Candela 1). El número de plugins depende del despliegue real en `plugins\`.

Host y plugins interactúan mediante el contrato `ITool` (`Compat\ITool.cs`): nombre / descripción / esquema de parámetros / `Execute` devuelve `ToolResult`. `ForgeMindServerTest` también invoca las herramientas directamente sobre el mismo `ITool` (sin pasar por el protocolo MCP) para validar el comportamiento.

## 4. Escaneo y SPK (base de las capacidades offline)

- `ForgeMind.Scan.Abstractions`: abstracciones como `IScanner` / `IScanDataProvider` / `ScanEntry` / `ScanManifest` / `ScanSignatures` / `ScanData`, además de la capa de coordinación `ScanDataProviderRegistry` (registro) y `ChainScanDataProvider` (cadena de proveedores: se pregunta en orden **inverso** al de registro, el registrado primero se pregunta al final; solo se pregunta al siguiente proveedor si el actual no tiene respuesta, y al acertar se detiene, sin fusionar ni deduplicar; `EnqueueScan` es una operación de escritura que se difunde a todos los proveedores).
- `ForgeMind.Scan.Unreal`: `UnrealScanner` + `DocumentEngine` (`Ue5DocumentEngine`, `HeaderScanner`, `RulesCompiler`, `UAssetScanner`, `ScanIndexStore`, etc.), que analizan cabeceras de UE, archivos de reglas y assets de Blueprint para producir un índice de escaneo. El `ScanIndexStore` (`Current`, único en el proceso) **solo existe en memoria, sin persistencia**: las consultas y el establecimiento de sesión solo añaden la ruta del proyecto a la cola de escaneo (idempotente), que consume un hilo dedicado; si el índice aún no está listo, las consultas funcionan en modo tolerante; un reescaneo descarta y reconstruye todo el ámbito «una ruta raíz = un ámbito», sin ser incremental. **No equivale al antiguo ScanCache**: el flujo actual ya no usa la precarga ni los cachés dispersos de ScanCache.
- `ForgeMind.Scan`: `ScanPackLoader` (`FromFile` / `FromStream` / `*VersionScoped`), `ScanPackReader`, `SpkScanDataProvider`, `SimpleScanTarget`, que leen los paquetes de escaneo y los exponen por ámbito de versión mediante el contrato unificado.
- `ForgeMind.Speedy`: `SpeedyPack` ofrece un formato de empaquetado de alto rendimiento (`FilePackReader` / `IPackReader` / `IPackWriter` / `IPackTransaction`, con CRC interno (`Internal\Crc32`), mapeo de directorios, registro de escritura anticipada `WriteAheadLog`, etc.).
- **Tres orígenes de datos de escaneo**: en el `ScanDataProviderRegistry` se registran sucesivamente `BridgeScanDataProvider` (lado del host, solicita datos a los adaptadores de motor conectados, `ForgeMindServer\Abstractions\`), `ScanIndexDataProvider` (se registra al cargar el plugin `EngineScanner` y lee el `ScanIndexStore` del proceso) y el `SpkScanDataProvider` montado según necesidad (lee `.spk`). Las herramientas (como `knowledge` o las consultas DSL) dependen solo del contrato y no tocan directamente el módulo de escaneo.
- Modo de uso: `ForgeMind.EngineScanner` **no acepta parámetros de línea de comandos**; busca desde su propio directorio hacia arriba un `*.sln` para localizar la raíz del repositorio, después busca en el repositorio el archivo marcador `engine.spk.log` y escribe (sobrescribe) `engine.spk` en el directorio donde está el marcador; si no encuentra el marcador, termina con error. El archivo marcador es un ancla de directorio (el bundle puede borrarse y regenerarse), por lo que no debe moverse ni eliminarse. El empaquetado lo escribe `Program.ScanToSpk` directamente con `SpeedyPack` (antes borra un archivo antiguo del mismo nombre); **ya no existe una clase independiente `ScanResultPacker`** (el comentario en el `csproj` es histórico).

## 5. Protocolo de puente y adaptación del motor

- Puente: TCP local, mensajes con prefijo de longitud de 4 bytes + sobre JSON (`BridgeMessage` / `BridgeSession` / `FrameCodec`). El adaptador lee primero `%USERPROFILE%\.forgemind\bridge.json` para el descubrimiento y la autenticación, y después se conecta → handshake → bucle de mensajes.
- **Transporte**: se enlaza solo a `127.0.0.1`, el puerto lo asigna dinámicamente el sistema (**no** es un puerto fijo; el `8765` del MCP HTTP no tiene relación con el puente). Los campos del archivo de descubrimiento `bridge.json` son `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`.
- **Protección de host único**: antes de arrancar el puente se lee el `pid` de `bridge.json`; si ya hay otro host vivo, solo se avisa `[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup` y se omite el arranque del puente (el servicio MCP HTTP sigue disponible).
- **Autenticación**: la primera trama TCP debe ser una trama de handshake con `token`; después, cada petición debe llevar `rt` (token de petición), tomado del grupo de 20 tokens descifrados de `reserve2`; si no está en el grupo, se rechaza (`[Bridge] Rejecting connection: bad or missing auth` / `handshake expected`).
- **Cifrado y ofuscación**: `reserve1` = hora del primer arranque (`yyyyMMddHHmmss`) cifrada con AES-128-CBC/PKCS7 y codificada en Base64; `reserve2` = JSON de los 20 tokens de petición, igualmente cifrado; `reserve3` guarda la propia clave AES en **texto claro** (derivada de los primeros 16 bytes del SHA-256 del código de máquina, constante en la misma máquina; tras borrar el archivo de descubrimiento aún puede volver a derivarse `reserve1`). Por ello ese archivo no es un canal secreto; el límite de seguridad depende del enlace a loopback y de los permisos del sistema de archivos.
- **Tramas y sesiones**: `FrameCodec` limita a `MaxFrameBytes` = 16MB, y las tramas completas no van cifradas; una sesión se descarta tras 90 s sin actividad (`SessionTimeout`, log `[Bridge] Dropping silent session`).
- En el servidor se invoca la implementación del adaptador por nombre de comando; en el lado UE el hilo del cliente del puente recibe los paquetes y el plugin impulsa el sondeo con `FTSTicker` (`ForgeMindForUE.cpp`, `ForgeMindScreenCapture.cpp`).
- El adaptador de motor (lado UE) está en `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\Source\ForgeMindForUE\`: **un único módulo `Type: Editor`** (`LoadingPhase: Default`). El cliente central es `ForgeMindBridgeClient`, dividido por capacidades en `ForgeMindBridgeClient_AssetIR` / `_BlueprintGraph` / `_BlueprintVars` / `_BlueprintComponent` / `_BlueprintFunctionGraph` / `_BlueprintComment` / `_BlueprintAsset` / `_WidgetChildren` / `_EventDispatcher` / `_ScreenOutput` / `_Screenshot`, además de `IR\` (construcción de la IR de Blueprint), `ForgeMindGraphLayout`, `ForgeMindGraphCommands`, `ForgeMindWireStyleRendering`, `ForgeMindMaterialCompareExpressions`, `ForgeMindLogCapture`, `ForgeMindScreenCapture`, `ForgeMindAboutWindow`. Categoría de log `LogForgeMindBridge`, reconexión con retroceso exponencial tras la desconexión (desde 1 s duplicando, máximo 60 s). El proyecto de ejemplo de UE es `ForgeMind_5_0`.
- Para añadir un motor solo hay que implementar un cliente de puente isomorfo y los gestores de comandos (véase `development-guide.md` §4); el host y los plugins no requieren cambios.

## 6. Autorización y seguridad (parte visible públicamente)

- Autorización por defecto: `OpenAuthorizationService` (`Authorization\Open\`), capacidad comodín de comunidad que deja pasar cualquier capability y **no analiza archivos de licencia**; `ForgeMindServerHost.Authorization` es el único punto de autorización del host y puede sustituirse por una implementación comercial mediante ServiceOverride del manifiesto.
- Integridad de plugins: `PluginIntegrityVerifier.Verify` es una cadena de dos niveles: bytes de la DLL → SHA-256 (comparación con `PayloadHash`) → firma (`Signature`; los datos firmados cubren los campos de identidad del manifiesto + PayloadHash, de modo que ModuleId / PublisherId / Version / Capabilities no pueden alterarse por separado). Cuatro resultados: `Trusted` / `Development` / `IntegrityMismatch` / `SignatureInvalid`.
  - Se permiten: `Trusted` (firma verificada) y `Development` (sin manifiesto o sin firma, confianza abierta, solo se registra en el log);
  - Se rechazan: `IntegrityMismatch` (paquete oficial modificado) y `SignatureInvalid` (ninguna clave pública de confianza puede verificar la firma), con el log `[Plugins] Refusing to load ...`.
- Claves públicas de confianza: `plugin-signing-trusted.keys` (junto al ejecutable del host), una clave pública RSA DER codificada en Base64 por línea, ignorando líneas que empiezan por `#` y líneas vacías; el archivo no se versiona, lo publica el proceso oficial de distribución. **Si el archivo falta o está vacío, todos los plugins se permiten como `Development` y la verificación de firma se omite en la práctica** (algoritmo de firma RSA PKCS#1 v1.5 + SHA-256).
- ServiceOverride: solo se aplica si el manifiesto lo declara y se supera la verificación de integridad; sustituir `IAuthorizationService` exige cumplir a la vez «coincidir con la `SecurityOverrideAllowlist` (actualmente solo `ForgeMind.Authorization.Commercial`)» y «integridad `Trusted`», por lo que un plugin sin firma que solo falsifique el ModuleId será rechazado; si tras aplicarse falla `OnLoad`, se revierte la sustitución ya efectiva.
- Permisos del lado de las herramientas: en el fragmento de código abierto, `ServerPermissionChecker.RequirePermission` de cada plugin siempre devuelve `null` (sin bloqueo); el límite real lo determinan la validación de parámetros/rutas del propio `ITool` y la forma de despliegue «host + plugin en el mismo proceso, puente solo en loopback»; en despliegues comerciales la discriminación la asume `IAuthorizationService`.
- Autenticación del puente: el adaptador debe leer las credenciales locales de `bridge.json` para completar el handshake (detalles en §5 y `security.md`).

## 7. Capacidades comerciales (resumen)

- **Lenguaje DSL y traductores de dominio** (código cerrado): capacidad comercial que genera assets de motor a partir de texto legible por humanos. El fragmento público solo contiene la capa de marco DSL (bajo `ForgeMindServer\DSL\` las interfaces y registros `ParserFactory`, `ITranslator`, `TranslatorRegistry`, `IIrConverter`, `IrConverterRegistry`, `DiagnosticReporter`, etc.); la sintaxis concreta, los traductores de dominio y las reglas IR los aporta un módulo comercial y no están en el fragmento. El lado de código abierto solo ofrece la **entrada de lectura** de la IR: la acción `read_ir` de la herramienta `asset` (niveles `summary` / `graph` / `full`) y el directorio `IR\` del adaptador UE producen la IR de Blueprint.
- **Sistema de autorización comercial** (código cerrado): incluye emisión, verificación, servicio de autorización y capacidad opcional de vinculación al entorno. La implementación concreta, el algoritmo de firma, el formato del archivo de licencia y la lógica del servidor no forman parte del fragmento público; hacia el exterior solo se presenta «capacidades adicionales».

> La versión OpenSource ofrece el conjunto completo de herramientas de código abierto y las capacidades del puente; la versión Commercial amplía, sobre el mismo host, mecanismo de plugins y protocolo de puente, las capacidades comerciales (generación de assets DSL, autorización comercial y soporte enterprise).

## 8. Tabla de límites de capacidades

| Capacidad | Pertenencia |
|---|---|
| MCP / ForgeMindServer | OpenSource ✅ |
| OfflineEngineKit | OpenSource ✅ |
| Assets | OpenSource ✅ |
| Knowledge | OpenSource ✅ |
| Candela (modelo local de traducción en CPU; el paquete de modelo debe desplegarse por cuenta propia) | OpenSource ✅ |
| Candela.Core (tokenizador / corpus / formato de paquete de modelo / detección de CPU) | OpenSource ✅ |
| Scan / SPK | OpenSource ✅ |
| EngineScanner | OpenSource ✅ |
| Speedy | OpenSource ✅ |
| Interfaces de extensión DSL | OpenSource ✅ |
| Parser DSL | Commercial 🔒 |
| Translator DSL | Commercial 🔒 |
| Reglas IR | Commercial 🔒 |
| DSL Asset Generator | Commercial 🔒 |
| IAuthorizationService | OpenSource ✅ |
| Implementación de autorización comercial | Commercial 🔒 |
| License Generator | Commercial 🔒 |
| License Server | Commercial 🔒 |
| Clave privada / sistema de emisión | Commercial 🔒 |
| Detalles internos del protocolo de autorización | Commercial 🔒 |
