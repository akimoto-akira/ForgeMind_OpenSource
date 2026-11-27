# Referencia de herramientas de ForgeMind

Todas las herramientas se dividen en «propias del host» e «inyectadas por plugins». El fragmento de publicación actual de OpenSource incluye **14 herramientas MCP**: 4 herramientas propias del host + 10 herramientas inyectadas por plugins (OfflineEngineKit 7, Assets 1, Knowledge 1, Candela 1); los plugins comerciales pueden ofrecer herramientas adicionales sobre esta base (por ejemplo, generación de assets DSL, véase §3, fuera de la lista de código abierto).

## 1. Herramientas propias del host

El host (`OpenSource\ForgeMindServer`) incorpora las siguientes herramientas, sin necesidad de plugins:

| Herramienta | Descripción |
|---|---|
| `settings` | Lee y escribe la configuración del servidor (`McpSettingsManager`; los cambios se persisten de inmediato) |
| `get_task_result` | Consulta el resultado de ejecución de tareas largas (launch / build, etc.) |
| `list_executing_tasks` | Enumera las tareas largas en curso |
| `cleanup_tasks` | Limpia los registros de tareas finalizadas |

## 2. Herramientas inyectadas por plugins

Los plugins inyectan sus herramientas en `OnLoad` mediante `PluginContext.RegisterTool`; quedan visibles en cuanto el cliente se conecta. El directorio de plugins es por defecto `plugins\` dentro del directorio del ensamblado del host (puede sobrescribirse con la variable de entorno `FORGEMIND_PLUGINS_DIR`, véase `ForgeMindServerHost.cs`). Cada paquete de plugin = DLL principal + `.manifest.json` del mismo nombre (+ dependencias); antes de cargar se verifica SHA-256 y la firma (`PluginIntegrityVerifier` / `PluginSigningKeys`) y se comprueba la autorización; ante herramientas con el mismo nombre, se ignora la registrada después (`PluginContext.cs`).

### ForgeMind.OfflineEngineKit (7)

| Herramienta | Descripción |
|---|---|
| `engine` | Detecta las instalaciones locales de motores y resuelve la asociación «proyecto → motor». `action`: `list` (enumera la ubicación de instalación, la versión y el identificador de los motores instalados), `is_installed` (si hay algún motor instalado localmente), `match` (resuelve el `EngineAssociation` del `.uproject` a un motor instalado compatible) |
| `project` | Detecta y valida el proyecto. `action`: `check` (si es un proyecto válido del motor objetivo y localiza el `.uproject`), `analyze` (analiza la estructura del proyecto: tipo, módulos, plugins, plugins acompañantes, situación de código/assets), `validate` (validación de integridad con una puntuación de 0–100 y los elementos faltantes) |
| `project_files` | **Regenera** la solución de IDE y los archivos de proyecto (mediante scripts del motor); tarda de decenas de segundos a varios minutos |
| `switch_version` | Abre el diálogo oficial de cambio de versión de Unreal para cambiar la versión de motor del proyecto e informa del cambio de `EngineAssociation` antes y después |
| `launch` | Inicia el proyecto. `configuration`: `development` / `debug` / `shipping`; `mode`: `editor` / `game`. `shipping` no admite el modo editor; el modo game requiere que ya exista el ejecutable correspondiente en `Binaries\Win64` (si falta, se indica compilar/empaquetar primero); antes de iniciar se comprueba si el proyecto ya está abierto en el editor y se rechaza abrirlo de nuevo; la versión de motor se resuelve desde el `EngineAssociation` |
| `build` | Compila el proyecto mediante el `Build.bat` del motor (si `target` es `editor` se usa el sufijo «nombre del proyecto + Editor», o `game`; por defecto `editor`) |
| `editor` | Interactúa con el editor en ejecución mediante el plugin acompañante; acciones integradas que no requieren un editor en línea: `status` (si hay un editor en línea), `list` (editores conectados y acciones que admiten) |

Los parámetros de las herramientas anteriores están en campos como `path` / `action`; el esquema figura en `GetParameterSchema()` del código fuente de cada herramienta (`OpenSource\ForgeMind.OfflineEngineKit\*Tool.cs`). Las acciones con riesgo están sujetas a los permisos de `ServerPermissionChecker`.

### ForgeMind.Assets (1)

| Herramienta | Descripción |
|---|---|
| `asset` | Lectura offline de la estructura `.uasset` (nombre, objetos, propiedades, grafos de Blueprint; admite consultas por grafo/propiedad) |

La implementación se basa en `UAsset\UAssetSerializer` / `BlueprintGraphReader`, etc. (`OpenSource\ForgeMind.Assets\`).

### ForgeMind.Knowledge (1)

| Herramienta | Descripción |
|---|---|
| `knowledge` | Búsqueda de conocimiento: consulta entradas de conocimiento de proyecto / motor (orígenes: fuente de carpeta `FolderKnowledgeSource`, fuente de paquete de índice SPK `IndexPackSource`) |

Implementación en `OpenSource\ForgeMind.Knowledge\Knowledge\`.

### ForgeMind.Candela (1)

| Herramienta | Descripción |
|---|---|
| `candela` | Entrada al modelo local de traducción Candela (solo CPU): `inspect` informa de los paquetes de modelo desplegados, el tamaño del tokenizador y el núcleo de CPU seleccionado; `tokenize` codifica texto con el tokenizador del paquete de modelo y verifica la consistencia del viaje de ida y vuelta (requiere `text`); `translate` traduce `text` de `sourceLang` a `targetLang` (requiere un núcleo de generación desplegado) |

Parámetros: `action` (obligatorio, `inspect` / `tokenize` / `translate`), `text`, `sourceLang`, `targetLang`, `packageDir` (opcional, sobrescribe el directorio del paquete de modelo). La herramienta solo lee el directorio del paquete de modelo desplegado junto al plugin y **no descarga modelos de la red**. Implementación en `OpenSource\ForgeMind.Candela\CandelaTool.cs`; el manifiesto `ForgeMind.Candela.manifest.json` declara `capabilities: ["translate"]`, versión `0.1.0`.

## 3. Herramientas de la versión comercial (resumen)

La versión comercial puede añadir herramientas de generación de assets DSL y de consulta relacionadas, inyectadas por un plugin comercial; los nombres concretos, las API y las capacidades DSL se rigen por la documentación de la versión comercial. OpenSource no incluye herramientas DSL.

## 4. Convenciones de invocación

- Si una llamada síncrona espera más allá de `commandTimeoutMs` (30000 ms por defecto), el host la eleva automáticamente a tarea larga y devuelve un ID de tarea; con `get_task_result` se obtiene el resultado por ID, con `list_executing_tasks` se ven las tareas en ejecución y con `cleanup_tasks` se limpian los registros (`Mcp\McpRequestHandler.cs`, `LongTaskManager.cs`).
- Si una herramienta falla, devuelve el mensaje de error de `ToolResult` (se puede mostrar directamente al cliente).
- La descripción de la herramienta y el esquema de parámetros son exactamente lo que devuelve MCP `tools/list` y se mantienen coherentes con el código fuente.
