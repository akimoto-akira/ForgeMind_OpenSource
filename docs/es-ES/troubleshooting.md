# Solución de problemas de ForgeMind

Problemas frecuentes y sus soluciones (basadas en los mecanismos reales del fragmento público).

## 1. Fallo de compilación

**Falla la compilación de todo `ForgeMind.sln`**
La `ForgeMind.sln` actual solo registra proyectos de `OpenSource\` (host, Speedy, la trilogía Scan, EngineScanner, Candela, Candela.Core), `tests\` (ForgeMindServerTest, PublicTests, SpkTool) y `Tools\` (Website, serie VideoCut, Wick, EngineSource), y **no contiene referencias a proyectos Commercial**; por tanto «no se encuentra el proyecto comercial» ya no es una causa de fallo. Si solo se desea validar el host y la cadena de herramientas, compilar proyecto por proyecto según `contributing.md` §3 es más rápido y permite localizar los errores de compilación en un único proyecto.
> Nota: La indicación de `contributing.md` de que «la sln contiene referencias a proyectos comerciales, no compilar directamente toda la sln» ya no concuerda con el contenido actual de la sln (esta revisión solo corrigió este archivo, no se modificó `contributing.md`).

**Falla la compilación del adaptador C++ del lado UE**
`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE` es un módulo C++ de UE y **no está dentro de la sln**; debe compilarse con UBT / el editor de UE 5.x. Tratarlo con `dotnet build` falla necesariamente.

**Tras compilar el plugin, el host sigue sin ver herramientas**
- Los artefactos deben quedar en `plugins\` dentro del directorio del proceso host: `plugins\<nombreDelPaquete>\<nombreDelPaquete>.dll` + `.manifest.json` del mismo nombre + dependencias (estándar de staging), o bien arrastrar la DLL y el manifest del mismo nombre directamente al directorio raíz `plugins\`;
- La carga **solo examina un nivel**: se cargan las DLL sueltas del directorio raíz `plugins\`, cada subdirectorio directo de `plugins\` se carga completo como un paquete de plugin, pero **las DLL en subdirectorios más profundos dentro de un paquete no se descubren**;
- Observe el prefijo `[Plugins]` en los logs: `Plugin directory not found, skipping scan` / `contains no DLLs` es un salto normal de directorio; `Refusing to load ... manifest corrupt` / `PayloadHash does not match` / `signature could not be verified` es un rechazo de la validación de integridad; `Failed to load ...` es un fallo de carga de tipos o dependencias. Al final de cada escaneo se imprime `[Plugins] Scan complete: ... — N DLL(s), M plugin(s) loaded`, con lo que se puede contrastar el número real cargado; el fallo de un solo paquete solo hace que se omita y no interrumpe el host;
- Los plugins se cargan una sola vez al arrancar el proceso mediante `EnsurePluginsLoaded()`; **no se admite recarga en caliente**, por lo que tras modificar un plugin hay que reiniciar el host.

## 2. Problemas de arranque del servidor

**El puerto está ocupado**
Por defecto se escucha en `127.0.0.1:8765`; si está ocupado se informa `[ForgeMindServer] Cannot listen on port {port}: {message} (already in use?)` y el proceso termina con código de salida 1.
Solución: cambiar el puerto, con prioridad `--port N` > variable de entorno `FORGEMIND_PORT` > por defecto 8765; actualizar la dirección del cliente en consecuencia.

**El cliente no puede conectarse / tools/list está vacío o solo muestra las herramientas integradas**
- Un arranque correcto produce este par: `[ForgeMindServer] Listening on http://127.0.0.1:<port>/mcp` y `[ForgeMindServer] Server is ready and waiting for connections.`; si faltan esas dos líneas, el proceso no arrancó (o arrancó en modo stdio);
- La URL del cliente debe ser `http://127.0.0.1:<port>/mcp` (JSON-RPC por `POST /mcp`, SSE por `GET /sse`, mensajes ascendentes por `POST /messages`);
- **Solo 4 herramientas (`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`) = los plugins no se cargaron**, véase la sección anterior;
- Los clientes que solo entienden semántica stdio deben arrancar el host con `--stdio` (por defecto ahora es HTTP permanente y ya no se inicia un proceso por cliente).

**Los logs se mezclan en el canal del protocolo y el cliente no puede analizar**
Todos los logs del host se escriben en **stderr** (stdout está reservado exclusivamente para MCP JSON-RPC); es un diseño deliberado. Redirigir los logs a stdout rompe directamente las tramas del protocolo.

## 3. Problemas de conexión con la engine / el puente

**El editor está abierto, pero la herramienta informa «engine no conectada / puente no disponible»**
- Confirme que el plugin `ForgeMindForUE` está habilitado en el proyecto (`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\`, un único módulo Editor);
- El archivo de descubrimiento lo escribe el **host** en `%USERPROFILE%\.forgemind\bridge.json` (campos: `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`). El adaptador lee siempre de esa ruta (`ForgeMindBridgeClient.cpp` usa `FPaths::Combine(UserProfile, ".forgemind", "bridge.json")`); si el host nunca arrancó o el archivo se borró, el adaptador espera indefinidamente;
- Al arrancar, el adaptador solo imprime `Bridge client started - will connect to the ForgeMind host when it publishes bridge.json`; la conexión se produce después de que arranque el host. Tras una desconexión se reconecta con retroceso exponencial (desde 1 s duplicando, tope 60 s), categoría de log `LogForgeMindBridge`;
- Logs habituales y su significado:
  - `Connect to 127.0.0.1:<port> failed - error <code>`: el host no está en marcha, o `bridge.json` apunta a un host antiguo ya terminado;
  - `Handshake failed - could not send auth frame` / `could not send handshake frame`: la conexión se estableció pero la trama de autenticación inicial no salió, normalmente porque el puerto lo ocupa otro proceso;
  - `Handshake failed - no reply from host within 10s`: el token no coincide con `bridge.json` (o queda un archivo antiguo); borre `bridge.json`, deje que el host lo reescriba y reinicie ambos lados;
- Si en la misma máquina corren dos hosts a la vez: el que arranca después detecta que el `pid` de `bridge.json` sigue vivo y **omite el arranque del puente**; solo el primero puede conectarse al editor.

**`launch` / `build` se quedan bloqueados**
Estas dos herramientas envían tareas de larga duración y devuelven un identificador de tarea en lugar del resultado de ejecución: obtenga el resultado con `get_task_result`, consulte la cola con `list_executing_tasks` y limpie registros con `cleanup_tasks`. Una compilación desde el editor puede durar varios minutos; confirme primero que la tarea sigue en cola antes de considerar que hay un fallo.

## 4. Problemas con las pruebas

**Falla la precompilación de `ForgeMindServerTest`**
Al arrancar se compila primero el **host** y luego, uno a uno, cada proyecto de plugin, con staging a `<directorioDeSalidaDelHost>\plugins\<nombreDelPlugin>\` (el directorio de destino se vacía antes para evitar que se carguen DLL antiguas por duplicado); cualquier paso fallido termina con retorno 1 sin ejecutar ni un solo caso. El criterio de reconocimiento de plugin es «el directorio contiene `*.manifest.json`». Si el CI garantiza artefactos recientes, puede omitirse toda la precompilación con `--NoBuild`.

**No se encuentran los logs / la salida de la ejecución de pruebas**
El directorio de ejecución está fijado en el código a `d:\ForgeMind\TestRuns\<yyyyMMdd_HHmm>\` (log `test.log`; la IR de cada caso también se guarda allí). **Si la máquina no tiene unidad D o D no es escribible, este paso falla directamente**; hay que cambiar la constante del directorio de ejecución en el código fuente o ajustar la letra de unidad.

**La prueba se interrumpe por fail-fast**
Los casos se agrupan por Group y dentro de cada grupo se ejecutan en orden ascendente de Order; el primer fallo detiene el grupo. `launch editor` (Order=0) y `close editor` (Order=int.MaxValue) llevan la marca `MustRun` y se ejecutan también al filtrar casos individuales, garantizando que el editor se abra y cierre correctamente. Tras corregir, vuelva a ejecutar el grupo con `ForgeMindServerTest.exe --Test <group>`.

**Las pruebas dependen del editor / del proyecto de ejemplo**
Los casos de `Task\UE5_0\` requieren el editor de UE y una sesión; los casos de procesamiento puro de datos (SPK / escaneo) se ejecutan en `ForgeMind.PublicTests` sin dependencia del editor.

## 5. Problemas con datos / assets

**Falla la lectura con `asset`**
La tabla de versiones para leer `.uasset` en modo offline está en `ForgeMind.Assets\UAsset\UAssetVersions.cs`; si la versión no está en la tabla, el análisis falla y hay que actualizar la herramienta o usar un asset exportado con una versión de engine compatible. El `read_ir` de `asset` en el lado de código abierto solo puede leer IR ya existente.

**No se puede cargar el `.spk`**
- `ForgeMind.EngineScanner` **no acepta parámetros de línea de comandos**: busca desde su propio directorio hacia arriba un `*.sln` para localizar la raíz del repositorio, luego busca dentro del repositorio el archivo marcador `engine.spk.log` y escribe (o sobrescribe) `engine.spk` **en el directorio donde está el archivo marcador**; si no encuentra el marcador informa `no 'engine.spk.log' found under ...` y devuelve 1. Por tanto «especificar manualmente la ruta de salida» no es viable, y si se ha movido el árbol de directorios fallará;
- Antes de escribir se borra el archivo antiguo del mismo nombre para evitar mezclar entradas viejas y nuevas;
- La CRC la garantiza el Crc32 de `Speedy`; los paquetes truncados o manipulados fallan la validación.

## 6. Otros

**Cómo activar los logs**
Todas las salidas de `LogManager` (`OpenSource\ForgeMindServer\Compat\Log.cs`) van a stderr; el nombre de categoría toma por defecto el nombre del tipo del llamador (`GetLogger<T>()`), y el propio texto del mensaje lleva prefijos como `[ForgeMindServer]` / `[Bridge]` / `[Plugins]` para distinguir módulos; para escribir a disco, añada un sink propio con `LogManager.Instance.AddSink(...)` (el host de pruebas usa así un logger de archivo para `test.log`). Los logs del lado del puente se ven en la salida `LogForgeMindBridge` del editor de UE.

**La herramienta `candela` informa que falta el modelo**
El mensaje es similar a `No Candela model package is deployed - expected <manifest> in one of: Candela/, Models/Candela/ next to the plugin, or the CANDELA_MODEL_DIR directory`. Los modelos **no se descargan de la red**; hay que colocar el paquete de modelo manualmente o apuntar `CANDELA_MODEL_DIR` al directorio de modelos (prioridad: parámetro de la herramienta `DirOverride` > `CANDELA_MODEL_DIR` > directorio junto al plugin).

**Consultas sobre capacidades comerciales**
Para sintaxis DSL, licenciamiento y cuestiones de License, contacte con el publicador; la versión OpenSource no analiza licencias y no tiene puerta de permisos, sus capacidades están abiertas de forma fija (véase `security.md`).
