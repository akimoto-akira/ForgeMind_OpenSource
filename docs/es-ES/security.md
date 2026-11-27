# Seguridad de ForgeMind

Este documento describe el diseño de seguridad y las recomendaciones de uso en el fragmento público.

## 1. Límites de la comunicación local

- **El modo HTTP solo escucha en loopback**: `McpHttpServer` registra de forma fija `http://127.0.0.1:{port}/` (por defecto `8765`, sustituible con `--port` / `FORGEMIND_PORT`); los endpoints son únicamente `POST /mcp`, `DELETE /mcp`, `GET /sse`, `GET /mcp` (SSE) y `POST /messages`. **Este canal no tiene ninguna validación de token ni de API Key**; su frontera depende por completo de «vincularse solo al loopback»; en cuanto se exponga al exterior mediante un proxy inverso o una redirección de puertos, equivale a publicar el control del motor local.
- **El puente es TCP local**: El host `ForgeMindServerBridgeServer` se vincula solo a `127.0.0.1`, el puerto lo asigna el sistema de forma dinámica (no es una constante) y la información de descubrimiento se escribe en `%USERPROFILE%\.forgemind\bridge.json`, desde donde la lee el adaptador del motor para hacer el handshake.
- **Credenciales de acceso al puente**: El `token` de `bridge.json` sirve para el handshake de la primera trama; `reserve2` es el conjunto cifrado de 20 tokens de petición (se transportan en el campo `rt` al peticionar; si no están en el pool se rechaza); `reserve1`/`reserve2` se cifran con AES-128-CBC/PKCS7, la clave se deriva de los primeros 16 bytes del SHA-256 del código de máquina y **se escribe en claro en el campo `reserve3` del mismo archivo**; por tanto ese archivo no debe considerarse secreto, y borrarlo no reinicia ningún estado (en la misma máquina se puede volver a derivar la clave y descifrar la hora del primer arranque registrada en `reserve1`).
- **El puente es exclusivo de un solo host**: Antes de arrancar el puente, el host comprueba el `pid` de `bridge.json`; si ya hay un host vivo, solo avisa y omite el arranque del puente (`[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup`), evitando que dos hosts se disputen la misma conexión del adaptador.
- **Límites de trama y de sesión**: El límite de trama del puente `MaxFrameBytes` = 16 MB; si se supera se rechaza directamente. Una sesión sin actividad durante 90 s se descarta (`[Bridge] Dropping silent session`). El contenido de la trama **no está cifrado**, solo lleva prefijo de longitud + JSON.
- No exponga el puerto del servidor a la red pública; si necesita uso remoto, colóquelo en una red de confianza y reenvíelo por un canal seguro (por ejemplo, un túnel SSH).

## 2. Integridad de los plugins

- Al cargar cada DLL, el host `PluginLoader` llama a `PluginIntegrityVerifier.Verify(manifest, dllBytes)`; el resultado tiene cuatro estados:

| Estado | Condición de activación | Comportamiento del host |
|---|---|---|
| `Trusted` | hay manifest, `PayloadHash` coincide con el SHA-256 de la DLL y `Signature` se verifica con alguna clave pública de confianza | se carga, log `integrity verified (Trusted)` |
| `Development` | no hay manifest, o el manifest no declara `Signature` | se carga (confianza abierta, solo se registra en log) |
| `IntegrityMismatch` | `PayloadHash` no coincide con el contenido real de la DLL | **se rechaza la carga**: `PayloadHash does not match the DLL content` |
| `SignatureInvalid` | se declaró `Signature` pero ninguna clave pública de confianza la verifica | **se rechaza la carga**: `signature could not be verified by any trusted public key` |

- Las claves públicas de confianza provienen de `plugin-signing-trusted.keys`, junto al ejecutable del host (una clave pública RSA en DER codificada en Base64 por línea; los comentarios con `#` y las líneas vacías se ignoran); ese archivo no se versiona y lo coloca el proceso oficial de distribución; **si el archivo falta o está vacío, la lista queda vacía, todos los plugins caen en la rama `Development` y la validación de firma se omite de hecho**; es la forma normal de un despliegue comunitario o autocompilado, pero implica que «la validación de firma pasó» no puede tomarse como premisa por defecto.
- Los datos firmados no cubren solo el hash: `BuildSignPayload` concatena los campos de identidad del manifest (ModuleId / PublisherId / Version / Capabilities / intervalos de compatibilidad) con `PayloadHash` en una cadena canónica y la firma, de modo que esos campos no pueden alterarse por separado (algoritmo RSA PKCS#1 v1.5 + SHA-256).
- Formas de despliegue de plugins: se cargan tanto las DLL sueltas en el directorio raíz `plugins\` (arrastradas a mano) como los paquetes en subdirectorios `plugins\<nombreDelPaquete>\` (DLL principal + `.manifest.json` del mismo nombre + dependencias, generados por el staging del host de pruebas); `PluginLoader` recorre en una sola pasada solo el nivel superior de un directorio, y `EnsurePluginsLoaded()` recorre los directorios de cada paquete. `FORGEMIND_PLUGINS_DIR` puede sobrescribir el directorio raíz. Un fallo de análisis del manifest, de carga de tipos o de dependencias faltantes solo hace que se omita ese paquete (log con prefijo `[Plugins]`) y no interrumpe el host.
- Las herramientas inyectadas por plugins se ejecutan **en el mismo proceso que el host**; el código del plugin equivale a los permisos del código del host. Instale solo plugins de fuentes de confianza (compilados a partir del fragmento público o publicados oficialmente).

## 3. Modelo de autorización

**Mecanismos de seguridad publicables**:
- `IAuthorizationService`: abstracción del punto de entrada de autorización del host; la implementación por defecto es `OpenAuthorizationService` (capacidad comunitaria, **devuelve directamente «permitido» para cualquier capability**, no analiza ningún archivo de licencia ni genera licencias de prueba). El punto de entrada se expone como `ForgeMindServerHost.Authorization` y es el único lugar donde el host decide «si se permite cierta capacidad».
- ServiceOverride de confianza: los plugins pueden, mediante `serviceOverrides` del manifest, sustituir servicios del host por tipo abstracto; el host en sí no conoce el concepto «comercial» y sustituye solo por tipo; si tras aplicar la sustitución `OnLoad` falla, `PluginLoader` revierte las sustituciones ya efectivas.
- **La sustitución de servicios sensibles a la seguridad exige dos condiciones**: sustituir `IAuthorizationService` requiere a la vez ① que la `ModuleId` del manifest esté en la `SecurityOverrideAllowlist` (actualmente solo `ForgeMind.Authorization.Commercial`) y ② que el estado de integridad sea `Trusted` (firma verificada por clave pública de confianza). Un plugin sin firma que solo falsifique la ModuleId se rechaza (log `ServiceOverride denied`).
- Validación de identidad del plugin y del manifest: véase §2 (`PluginIntegrityVerifier` / `PluginSigningKeys`).
- Autenticación de la conexión del puente: el adaptador completa el descubrimiento local y el handshake de `token` de la primera trama mediante `bridge.json`, y las peticiones posteriores llevan el token de petición `rt` (véase §1).

**Licenciamiento comercial**: El Core ofrece la abstracción `IAuthorizationService` y el mecanismo de extensión ServiceOverride de confianza. La implementación del licenciamiento comercial es un plugin de código cerrado; el protocolo concreto de licenciamiento, la emisión, la verificación y la lógica de vinculación no forman parte del fragmento público.

## 4. Permisos de las herramientas

- **En el fragmento de código abierto no hay puerta de permisos a nivel de herramienta**: `ServerPermissionChecker.RequirePermission` en los plugins devuelve siempre `null` (es decir, «no intercepta»); la admisión de una herramienta la decide de hecho la propia implementación de `ITool`: si valida parámetros, si restringe rutas, si exige una conexión con el motor.
- Solo hay tres medios de aislamiento de extremo a extremo: la vinculación a loopback (§1), la integridad de plugins (§2) y `IAuthorizationService` (§3, permisivo por defecto en código abierto). Por tanto, **un proceso capaz de enviar peticiones al cliente MCP puede de hecho manejar el motor local**.
- Las excepciones de las herramientas se capturan en la capa MCP: los endpoints HTTP responden de forma uniforme `500 Internal server error` (texto plano, sin traza), los detalles van al log (prefijos `[MCP]` / `[Bridge]` / `[Plugins]`); los fallos de la propia herramienta se devuelven de forma estructurada mediante `ToolResult`.

## 5. Recomendaciones de uso

- Abra el puerto MCP solo a clientes de confianza: el canal HTTP no tiene autenticación y el cliente posee capacidad de operar el motor, lo que equivale a permisos de administración local.
- `bridge.json` contiene el `token`, el conjunto de tokens de petición y la **clave AES en claro** (`reserve3`); debe tratarse como una credencial local: no la exponga a procesos no confiables en máquinas compartidas ni la copie a otras máquinas (la clave se deriva del código de máquina local y deja de valer al cambiar de equipo).
- Si varios usuarios comparten la misma máquina Windows, cuide los permisos de acceso de `%USERPROFILE%\.forgemind\` y tenga en cuenta que cualquier proceso puede leer los archivos de descubrimiento que contiene.
- En la distribución oficial, coloque las claves públicas de confianza mediante `plugin-signing-trusted.keys`; de lo contrario la validación de firma queda prácticamente desactivada; en entornos autocompilados, coloque únicamente plugins que haya verificado usted mismo.
- Mantenga actualizados los plugins, el host y el proyecto de ejemplo para recibir a tiempo las correcciones de seguridad.
- Comunique los problemas de seguridad por el canal del publicador y evite divulgar públicamente detalles de vulnerabilidades no corregidas.
