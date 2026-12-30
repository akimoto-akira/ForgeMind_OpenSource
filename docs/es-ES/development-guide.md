# Guía de desarrollo de ForgeMind

Para desarrolladores que desean ampliar ForgeMind: cómo compilar, depurar, añadir herramientas MCP, añadir adaptadores de motor y ejecutar las pruebas. Este documento se basa en el código real del **fragmento público** (`OpenSource\`, `UEProject\`, `tests\`).

## 1. Panorama de proyectos

| Proyecto | Responsabilidad |
|---|---|
| `OpenSource\ForgeMindServer` | Host del servidor MCP: 4 herramientas integradas, arranque del puente TCP, carga de plugins |
| `OpenSource\ForgeMind.OfflineEngineKit` | Plugin: herramientas engine / project / project_files / switch_version / launch / build / editor |
| `OpenSource\ForgeMind.Assets` | Plugin: herramienta asset (lectura offline de `.uasset`) |
| `OpenSource\ForgeMind.Knowledge` | Plugin: herramienta knowledge (búsqueda de conocimiento) |
| `OpenSource\ForgeMind.Candela` | Plugin: herramienta candela (modelo de traducción local Candela, solo CPU; inspect / tokenize / translate) |
| `OpenSource\ForgeMind.Candela.Core` | Biblioteca de clases compartida: tokenizador BPE, almacenamiento de corpus, formato de paquete de modelo, detección de características de CPU (referenciada por el plugin Candela y por el entrenador `Tools/Wick`) |
| `OpenSource\ForgeMind.EngineScanner` | Escáner de línea de comandos: enumera motores y empaqueta `.spk` |
| `OpenSource\ForgeMind.Scan` / `.Scan.Abstractions` / `.Scan.Unreal` | Índice de escaneo: abstracción, empaquetado, implementación para UE (DocumentEngine) |
| `OpenSource\ForgeMind.Speedy` | Formato de paquete SPK (archivo de paquete de alto rendimiento) |
| `tests\ForgeMind.PublicTests` | Pruebas unitarias públicas (sin dependencia del motor) |
| `tests\ForgeMind.SpkTool` | Línea de comandos para lectura de SPK / consulta de clases y funciones / arbitraje de resolución de nombres / volcado DSL→IR offline (referencia `Commercial\ForgeMind.Dsl`; como ese proyecto comercial falta en el fragmento público, no se puede compilar de forma independiente) |
| `tests\ForgeMindServerTest` | Pruebas de integración del servidor (requieren editor de UE) |
| `UEProject\ForgeMind_5_0` | Proyecto UE de ejemplo (5.0–5.9) |

## 2. Compilación

```powershell
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# Proyectos de plugin y biblioteca: véase contributing.md §3 (no compilar directamente toda ForgeMind.sln, contiene referencias a proyectos comerciales)
```

- Punto de entrada del host: `OpenSource\ForgeMindServer\Program.cs` (HTTP residente por defecto en `127.0.0.1:8765`, cambio con `--stdio`, puerto sobrescribible con `--port` / `FORGEMIND_PORT`).
- Registro: `LogManager`; las herramientas devuelven `ToolResult` (éxito / error con mensaje).

## 3. Mecanismo de plugins y nuevas herramientas MCP

El host solo integra 4 herramientas: `settings`, `get_task_result`, `list_executing_tasks`, `cleanup_tasks`. El resto se inyectan desde **los plugins del directorio plugins**:

- Directorio de plugins: `<directorio del host>\plugins\` (se sobrescribe con la variable de entorno `FORGEMIND_PLUGINS_DIR`).
- Estructura de un paquete de plugin: en `plugins\<nombre del plugin>\` se colocan la DLL principal, el `.manifest.json` del mismo nombre y las dependencias; también se admiten DLL sueltas en el directorio raíz (drop-in manual).
- El `PluginLoader` del host escanea los plugins → se inyecta `PluginContext` (tabla de herramientas, registro de motores, puente) → el `OnLoad` del plugin llama a `RegisterTool` para registrar herramientas.
- Integridad del plugin: `PluginIntegrityVerifier` / `PluginSigningKeys` verifican la lista y la firma del plugin; los plugins de confianza pueden ampliar servicios mediante ServiceOverride (véase §7).

Añadir una nueva herramienta MCP:

1. Implementar el contrato `ITool` (`OpenSource\ForgeMindServer\Compat\ITool.cs`):
   - `Name` / `DisplayName`: nombre de la herramienta y nombre visible;
   - `Description`: descripción destinada a los clientes de IA;
   - `GetParameterSchema()`: declaración de parámetros al estilo JSON Schema;
   - `Execute(Guid callerId, Dictionary<string, object> parameters)`: devuelve `ToolResult`.
2. Crear un proyecto de plugin nuevo (o añadirlo a un plugin existente, como OfflineEngineKit), implementar `IPlugin` y llamar a `RegisterTool` en `OnLoad`.
3. Colocar en el mismo directorio el `.manifest.json` del mismo nombre (descripción del plugin / declaración de dependencias).
4. Si se necesitan capacidades del lado del motor, enviar la petición mediante comandos del puente e implementar el gestor de comandos en el lado del adaptador (véase §5).
5. Escribir casos de prueba (§6) y actualizar `tools-reference.md`.

## 4. Cómo añadir un adaptador de motor

ForgeMind concentra la lógica específica de cada motor en «adaptadores»; un nuevo motor sigue el mismo protocolo de puente (prefijo de longitud de 4 bytes + sobre JSON, véase `api-reference.md`):

1. Implementar el cliente del puente: leer `%USERPROFILE%\.forgemind\bridge.json` para completar el descubrimiento y la autenticación, después conectar → handshake → bucle de mensajes.
2. Registrar gestores en lista blanca por nombre de comando; todos los comandos se ejecutan en el hilo principal del motor (en UE, el hilo de juego).
3. Implementar las capacidades del lado del motor (lectura/escritura de assets, operaciones de proyecto, etc.) y mapearlas a las respuestas de las herramientas del servidor.
4. Añadir casos de prueba y documentación para ese motor.

La primera implementación actual es el adaptador de UE `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\` (plugin de módulo de Editor, cliente del puente + aplicador de IR).

## 5. Comandos del puente en el lado del motor (implementación actual de UE)

- El plugin adaptador `ForgeMindForUE` incorpora el cliente del puente; los gestores de comandos se ejecutan en el hilo de juego.
- Las operaciones a nivel de asset pueden reutilizar los gestores de dominio IR del plugin para evitar duplicar la lógica del editor.
- Depuración: categoría `LogForgeMindBridge` en el registro del editor de UE; ante desconexión, reconexión con retroceso exponencial.

## 6. Ejecutar las pruebas

### Pruebas unitarias públicas (sin editor)

```powershell
dotnet run --project tests\ForgeMind.PublicTests\ForgeMind.PublicTests.csproj
```

Cubren el roundtrip de empaquetado SPK, SPK multiversión, proveedores de datos de escaneo, etc. (`EmbeddedSpkTests` / `ScanPackRoundTripTests` / `SpkMultiVersionTests` / `SpkScanDataProviderTests`).

### Pruebas de integración del servidor (requieren editor de UE + proyecto de ejemplo)

```powershell
# Por defecto: precompila el host y los plugins, los prepara (staging) en el directorio plugins, arranca el host, carga los plugins y ejecuta todos los ITestCase por reflexión
ForgeMindServerTest.exe

# Filtro: por grupo + orden
ForgeMindServerTest.exe [group] [order]          # o --Test [group] [order]
# Omitir la precompilación
ForgeMindServerTest.exe --NoBuild
```

Mecánica:

- Precompilación: primero se compila `ForgeMindServer.csproj`; después se detectan los proyectos de plugin con `.manifest.json` del mismo nombre bajo `ForgeMind.*`, se compilan uno a uno y se preparan en `<directorio de entrada>\plugins\<nombre del plugin>\`.
- Ejecución: se detectan los `ITestCase` por reflexión, se ordenan por `Group` / `Order` y se aplica **fail-fast**; «arrancar el editor / cerrar el editor» también son casos normales (`Order=0` arranca, `Order=int.MaxValue` cierra) y el mismo grupo comparte sesión.
- Los casos invocan las herramientas directamente mediante `ITool.Execute` (sin pasar por el protocolo MCP); internamente la herramienta se comunica con UE a través del puente.
- Salida: al terminar se emite un informe JSON y un resumen legible (el directorio de salida se indica en el resultado de la ejecución).
- Assets de prueba: más de 30 `Blueprint_*_Tests.cs` en `Task\UE5_0\` (áreas de Blueprint: variables / funciones / eventos / materiales / macros / interfaces, etc.) + `Task\Base\Engine_List_Tests.cs`; `BlueprintTestHelper` encapsula los comandos del puente, el reparto de texto y la comparación de instantáneas IR (para evitar cambios accidentales).

> Nota: los casos que implican «rutas de texto (DSL)» dependen de capacidades DSL comerciales; las pruebas de integración del fragmento público se centran en la ruta de comandos del puente y lo que rige son los casos reales bajo `Task\` dentro del fragmento.

## 7. Autorización y capacidades comerciales (resumen)

- Por defecto `OpenAuthorizationService` (`ForgeMindServer\Authorization\Open\`): capacidades fijas para la comunidad, no se analiza ningún archivo license.
- La autorización comercial sustituye la implementación de `IAuthorizationService` mediante ServiceOverride en el manifiesto del plugin (en el host, `ApplyServiceOverride`). El fragmento público no incluye ese plugin comercial y solo conserva el mecanismo de sustitución (el host desconoce el concepto «comercial» y sustituye únicamente por tipo abstracto).

## 8. Normas de codificación

- Los comentarios de cabecera incluyen la identificación de licencia SPDX y el aviso de copyright (Apache-2.0).
- No se referencian módulos comerciales; los plugins nuevos respetan los límites del fragmento descritos en `contributing.md`.
