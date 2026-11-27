# Promoción externa de ForgeMind

## Presentación en una frase

ForgeMind es una plataforma de control de motores de juego con MCP como interfaz: abre a los clientes de IA la gestión de proyectos, la lectura de assets y las operaciones de arranque / compilación / editor de Unreal Engine, para que la IA maneje el motor como si fuera una herramienta.

## Puntos destacados

- **Acceso nativo a MCP**: protocolo MCP estándar; `POST /mcp` usa JSON-RPC, `GET /sse` + `POST /messages` usan una sesión SSE, y además hay un modo `--stdio` para clientes que no admiten HTTP. Por defecto `127.0.0.1:8765`; los principales clientes de IA se conectan cambiando una línea de configuración.
- **El fragmento de código abierto se puede compilar por cuenta propia**: el repositorio público contiene el código fuente completo del host, de los 5 plugins de código abierto (`OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`), de las bibliotecas compartidas (`Candela.Core`, la serie `Scan`, `Speedy`), del plugin adaptador de UE y del proyecto de pruebas, para compilar, depurar en local y ampliar; las cabeceras del código llevan uniformemente `LicenseRef-Proprietary`, el capítulo License del README del repositorio dice `Proprietary — See LICENSE`, **no es Apache-2.0**, y la redistribución y el uso comercial se rigen por los términos de licencia del publicador.
- **Arquitectura de adaptador de motor**: el host y el motor están desacoplados mediante un puente TCP local; una trama del puente es un protocolo genérico de «4 bytes de longitud + JSON», y el lado del host no depende de ningún tipo de motor. En el lado UE hay un plugin independiente (`Plugins/ForgeMindForUE`, un único módulo Editor, donde también se implementa la extracción de IR de Blueprint).
- **Conjunto de herramientas contenido y recortable**: el host solo integra 4 herramientas de control en ejecución (`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`); las otras 10 (`engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` / `asset` / `knowledge` / `candela`) las inyectan íntegramente los plugins: basta colocarlas en el directorio para que funcionen, y al quitarlas quedan fuera de servicio.
- **Lectura offline de assets**: se puede analizar `.uasset` sin abrir el editor (`ForgeMind.Assets` incluye su propia implementación de lectura/escritura), y con `read_ir` de la herramienta `asset` se lee directamente la IR de Blueprint; los resultados del escaneo se guardan como paquetes SPK en disco para reutilizarlos en la búsqueda de conocimiento.
- **Traducción local en CPU** (herramienta `candela`): las tres acciones `inspect` / `tokenize` / `translate` se ejecutan en la CPU local; el directorio del modelo se busca en el orden `DirOverride` → `CANDELA_MODEL_DIR` → directorio del plugin, y no se descarga ningún modelo de la red.

## Versión comercial (una frase)

La versión comercial ofrece, sobre la base de OpenSource, generación de assets con DSL (generar assets del motor a partir de texto legible por humanos), capacidades de licenciamiento comercial y soporte enterprise; para detalles de la sintaxis DSL y del licenciamiento, contacte con el publicador.

## Disciplina de comunicación externa

- No se prometen funciones no publicadas; la referencia es el roadmap de `roadmap.md`.
- No se descalifican herramientas similares; no se revela la implementación interna de los módulos comerciales (algoritmos de licenciamiento, reglas IR internas del DSL, etc.).
- En todo lo relativo al comportamiento del código rige el fragmento público; los puntos inciertos se marcan como «pendiente de confirmación».
