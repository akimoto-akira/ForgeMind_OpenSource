# Referencia de API de ForgeMind

Este documento describe la parte pública de las interfaces externas de ForgeMind: acceso mediante protocolo MCP, protocolo de puente, contratos de herramientas y el mecanismo de tareas largas. Las capacidades comerciales (DSL) solo se resumen en §6.

## 1. Acceso MCP

- **Modo HTTP** (por defecto): `http://127.0.0.1:8765/mcp`, Streamable HTTP (`POST /mcp` para peticiones, `DELETE /mcp` para cerrar la sesión), conservando además la ruta compatible con el antiguo HTTP+SSE (`GET /sse`, `GET /mcp` como retroceso SSE). El proceso del host es residente y una conexión puede abarcar varias sesiones de cliente.
- **Modo stdio**: `ForgeMindServer.exe --stdio`, JSON-RPC 2.0 delimitado por saltos de línea, spawn-per-client (`Mcp\McpStdioServer.cs`).
- Prioridad de puerto: `--port N` > variable de entorno `FORGEMIND_PORT` > valor por defecto `8765` (`Program.cs`). La dirección de escucha es fija, `127.0.0.1`.
- Versión del protocolo: `2025-06-18` (si el cliente envía `protocolVersion`, se devuelve su valor; en caso contrario se usa esta constante).

Métodos JSON-RPC implementados (`Mcp\McpRequestHandler.cs`):

| Método | Comportamiento |
|---|---|
| `initialize` | Devuelve `protocolVersion`, `capabilities.tools.listChanged=false` y `serverInfo` (nombre `ForgeMindServer`, versión tomada de la versión del ensamblado) |
| `ping` | Devuelve un resultado vacío |
| `tools/list` | Devuelve por herramienta `name` / `description` / `inputSchema`; `inputSchema` proviene de `ITool.GetParameterSchema()` |
| `tools/call` | Localiza la herramienta por `params.name` y la ejecuta |

- Las **notificaciones (notification)** sin `id` solo se ejecutan y no devuelven resultado; los métodos desconocidos con `id` devuelven `-32601 Method not found`; una excepción durante la ejecución de la herramienta devuelve `-32603 Internal error`.

## 2. Contratos de herramientas

Las herramientas del servidor implementan una interfaz común (`OpenSource\ForgeMindServer\Compat\ITool.cs`):

- `Name`: nombre único de la herramienta (se usa como nombre de función en las peticiones de la IA);
- `Description`: texto descriptivo destinado a los clientes de IA;
- `GetDisplayName()`: devuelve el nombre visible localizado según el idioma;
- `GetParameterSchema()`: declaración de parámetros como `Dictionary<string, object>`; el nivel superior debe ser `"type": "object"`;
- `Execute(Guid callerId, Dictionary<string, object> parameters)`: ejecuta de forma síncrona y devuelve `ToolResult` (resultado correcto o mensaje de error, véase `Compat\ToolResult.cs`).

Flujo de invocación: cliente `tools/call` → el host localiza el `ITool` → validación de parámetros → `Execute` → devolución del resultado. El host no convierte `tools/call` en asíncrono, sino que eleva las llamadas lentas a tarea larga según un umbral de tiempo de espera (véase §4). Las herramientas que requieren capacidades del lado del motor envían comandos internamente a través del puente TCP.

## 3. Protocolo de puente (host ↔ adaptador de motor)

- Transporte: TCP local (escucha en `127.0.0.1`, puerto asignado dinámicamente por el sistema); formato de trama = prefijo de longitud de 4 bytes + sobre JSON (`BridgeMessage`, véase `Bridge\BridgeMessage.cs` / `FrameCodec.cs`).
- Descubrimiento y autenticación: el host escribe `port` / `token` / `reserve1` / `reserve2` / `reserve3` (clave AES) / `pid` / `hostVersion` en `%USERPROFILE%\.forgemind\bridge.json`; el plugin acompañante del lado del motor (`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE`, `ForgeMindBridgeClient.cpp`) lee ese archivo y se conecta → handshake → bucle de mensajes. Al detener el servicio se elimina dicho archivo de descubrimiento.
- Semántica de comandos: las peticiones contienen el nombre del comando y sus parámetros; el servidor enruta por comando a la implementación del adaptador; las respuestas contienen código de estado, mensaje y datos. Los comandos del lado del motor se ejecutan en el hilo principal del motor (en UE, el hilo de juego).
- Ciclo de vida: el host escucha en el puente desde su arranque; tras una desconexión, el plugin acompañante se reconecta con retroceso exponencial (desde 1 s, duplicando, máximo 60 s); las sesiones se asocian a rutas de proyecto (`GetSessionByProject`), de modo que el proceso del editor puede localizarse por proyecto.

## 4. Mecanismo de tareas largas

- Las llamadas síncronas esperan el resultado dentro de `CommandTimeoutMs` del `McpSettingsManager` (30000 ms por defecto; la aplicación masiva de DSL usa un umbral mayor); **al agotarse el tiempo, la llamada se eleva automáticamente a tarea larga**: se devuelve de inmediato un `taskId` a la IA y el host sigue esperando en segundo plano y registra el estado del resultado.
- Herramientas integradas relacionadas:
  - `get_task_result`: consulta el resultado de una tarea por `taskId`;
  - `list_executing_tasks`: enumera las tareas en curso;
  - `cleanup_tasks`: limpia los registros de tareas ya finalizadas.
- El registro de tareas largas lo gestiona el `LongTaskManager` (`LongTaskManager.cs` / `LongTaskTools.cs`), que incluye límite de concurrencia, asociación de la PID del motor por proyecto y marcado de fallos.
- La IA solo pasa la ruta del proyecto, nunca la PID; el host consulta la PID del editor a través de la sesión del puente.

## 5. Herramientas integradas (propias del host, sin plugin)

| Herramienta | Descripción |
|---|---|
| `settings` | Lee y escribe la configuración del servidor (`McpSettingsManager`; los cambios se persisten de inmediato) |
| `get_task_result` | Consulta el resultado de una tarea larga |
| `list_executing_tasks` | Muestra las tareas en curso |
| `cleanup_tasks` | Limpia los registros de tareas |

La lista completa de herramientas inyectadas por plugins está en `tools-reference.md`.

## 6. Capacidades comerciales (DSL, resumen)

- OpenSource proporciona los **contratos base de extensión DSL** (`ParserFactory` / `ITranslator` / `TranslatorRegistry` / `IIrConverter` / `IrConverterRegistry` / `DiagnosticReporter` y otras abstracciones que siguen siendo de uso público); la implementación concreta de la sintaxis DSL, el Parser, el Translator, las reglas IR y la lógica de generación de assets pertenecen a Commercial y no se publican con OpenSource.
- Las herramientas DSL las inyecta un plugin comercial; los nombres concretos y las API se rigen por la documentación de la versión comercial. La lista de herramientas de OpenSource no incluye herramientas DSL.

| Capacidad | Pertenencia |
|---|---|
| Interfaces de extensión DSL | OpenSource ✅ |
| Parser DSL | Commercial 🔒 |
| Translator DSL | Commercial 🔒 |
| Reglas IR | Commercial 🔒 |
| Lógica de generación de assets | Commercial 🔒 |

## 7. Notas de compatibilidad

- El formato de trama del protocolo de puente y los esquemas de las herramientas se rigen por este documento; ante cambios incompatibles se publicará primero una guía de migración.
