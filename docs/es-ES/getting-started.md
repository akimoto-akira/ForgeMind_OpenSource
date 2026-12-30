# Inicio rápido de ForgeMind

ForgeMind es una **plataforma de control de motores de juego con MCP como interfaz**: mediante el protocolo MCP expone a los clientes de IA la gestión de proyectos de Unreal Engine, la lectura de assets y las operaciones de arranque/compilación/editor; la implementación actual es UE y la plataforma es ampliable. La versión OpenSource cubre el conjunto de herramientas del motor y las capacidades del puente; la versión comercial añade, entre otras cosas, la generación de assets DSL (véase §5).

Todos los pasos de esta guía pueden realizarse sobre el **fragmento de código abierto** (`OpenSource\` + `UEProject\` + `tests\`).

## 1. Requisitos del entorno

- .NET SDK (para compilar el host y los plugins).
- Unreal Engine 5.0–5.9 (con editor); el proyecto de ejemplo es `UEProject\ForgeMind_5_0\ForgeMind_5_0\ForgeMind_5_0.uproject`.
- Un cliente compatible con MCP (Claude Desktop / Cursor / un cliente propio son válidos).

## 2. Compilar el servidor y los plugins

```powershell
# Host
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# Plugins (tras la compilación, copiar la DLL + el .manifest.json del mismo nombre al directorio plugins del host)
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
```

> No compilar directamente toda la solución `ForgeMind.sln` (contiene referencias a proyectos comerciales y el directorio comercial no se publica con el fragmento). Los plugins también pueden entregarse como artefactos precompilados por el distribuidor.
>
> `ForgeMind.Candela.Core` es una biblioteca de clases compartida (tokenizador BPE, almacenamiento de corpus, formato de paquete de modelo, detección de características de CPU), referenciada por el plugin `ForgeMind.Candela` y por el entrenador `Tools/Wick`; **no requiere despliegue independiente**. La herramienta `candela` solo lee el directorio de paquetes de modelo desplegado junto al plugin (`Candela/`, `Models/Candela/`, o el indicado mediante la variable de entorno `CANDELA_MODEL_DIR` / el parámetro `packageDir`) y **no descarga modelos de la red**; si no hay un paquete de modelo desplegado, la herramienta devuelve un error e indica las ubicaciones que ha buscado.

## 3. Arranque

1. **Arrancar el servidor** (por defecto HTTP residente, puerto 8765):

   ```powershell
   dotnet run --project OpenSource\ForgeMindServer\ForgeMindServer.csproj
   # o ejecutar el ForgeMindServer.exe compilado; ajustable con --port N / --stdio / FORGEMIND_PORT
   ```

2. **Abrir el editor de UE y el proyecto de ejemplo**: iniciar `ForgeMind_5_0.uproject` con UE; el plugin `ForgeMindForUE` arranca automáticamente el cliente de puente dentro del editor y se conecta al host.

3. **Configurar el cliente**: añadir el servidor en el cliente MCP:

   ```json
   { "mcpServers": { "forgemind": { "url": "http://127.0.0.1:8765/mcp" } } }
   ```

   Una vez conectado se ve la lista de herramientas (4 integradas en el host + 10 inyectadas por plugins, 14 en total; el número de plugins depende del despliegue real en el directorio `plugins\`).

## 4. Primer uso

- Con la herramienta `engine`, consultar la información actual del motor;
- con `project` / `project_files`, consultar el proyecto de ejemplo y sus archivos;
- con `launch`, arrancar el editor; con `editor`, realizar operaciones de editor;
- con `asset`, leer la estructura de assets del proyecto;
- con `knowledge`, buscar en el conocimiento del proyecto.

> Las tareas largas (launch/build, etc.) se ejecutan de forma asíncrona: consultar el resultado con `get_task_result`, ver las tareas en curso con `list_executing_tasks` y limpiarlas con `cleanup_tasks`.

## 5. Versión comercial (DSL)

El módulo Commercial es contenido de distribución comercial independiente y no está incluido en el repositorio OpenSource. La versión comercial ofrece la **generación de assets DSL**: describe en texto legible por humanos contenidos como blueprints y materiales y los convierte en assets del motor; las herramientas DSL concretas, las capacidades de conversión de texto y los detalles de sintaxis se rigen por la documentación de la versión comercial. La capacidad de licenciamiento comercial también pertenece a Commercial. OpenSource no incluye herramientas DSL.

## 6. Siguientes pasos

- Arquitectura y mecanismos: `architecture.md`
- Lista de herramientas y parámetros: `tools-reference.md`
- Desarrollo y contribución: `development-guide.md` / `contributing.md`
- Preguntas frecuentes: `troubleshooting.md`
