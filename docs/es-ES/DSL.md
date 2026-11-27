# ForgeMind DSL (lenguaje específico de dominio)

> Este documento presenta qué es el DSL de ForgeMind, cómo funciona y qué papel desempeña en el sistema completo. Está dirigido a desarrolladores que deseen conocer o utilizar el DSL de ForgeMind.

---

## 1. Qué es el DSL

El **DSL (Domain-Specific Language, lenguaje específico de dominio)** es en ForgeMind el **canal de código declarativo** con el que la IA crea y modifica assets del motor de juego de forma masiva.

Permite a la IA describir con texto legible, cercano a la sintaxis de C#, los assets del motor que se van a crear o modificar (como Blueprints, materiales o Behavior Trees); después un traductor los convierte en una representación intermedia estructurada (IR, Intermediate Representation) que se envía al editor del motor para aplicarla.

### 1.1 Modelo central

Entender el núcleo del DSL de ForgeMind es entender esta canalización:

```
AI
  ↓  输出 DSL 字符串
DSL
  ↓  翻译器翻译
IR（中间表示）
  ↓  Bridge 传输
Companion（引擎适配器）
  ↓  应用
Engine Asset（引擎资产）
```

La canalización tiene dos fases:

- **Fase de traducción** (lado del servidor MCP): el texto DSL lo convierte el analizador en IR JSON. El traductor solo hace análisis sintáctico; no compila, no resuelve referencias externas ni accede al disco. Cualquier error de traducción detiene el lote completo y la IR no se envía al motor.
- **Fase de aplicación** (lado del motor): el Companion recibe la IR JSON y aplica creación/actualización/eliminación asset por asset. El fallo de un asset no afecta a los demás del mismo lote.

### 1.2 Relación entre DSL y MCP Action

Las capacidades de control de la IA en ForgeMind provienen de dos tipos de herramientas:

| Dimensión | MCP Action | DSL |
|------|-----------|-----|
| Granularidad | control preciso de una entidad | creación/modificación declarativa masiva |
| Ejemplo | añadir una variable, conectar un cable | crear todo un asset de Blueprint con un texto |
| Canal | se envía directamente al motor por el Bridge | primero se traduce a IR y luego se envía por el Bridge |
| Enfoque | ajuste de detalle | construcción de la arquitectura global |

Ambos son **complementarios**: el DSL se encarga de la construcción masiva «desde cero», y Action del ajuste preciso «de lo existente a lo óptimo».

---

## 2. Posición del DSL en el sistema

```
┌─────────────┐   MCP   ┌──────────────────────────┐
│  AI 客户端    │ ◄────► │  ForgeMindServer（宿主）   │
└─────────────┘         │  • 接收 DSL 字符串           │
                        │  • 调用翻译器产出 IR          │
                        │  • 通过 Bridge 发送 IR       │
                        └────────────┬─────────────┘
                                     │ 本地 TCP 桥
                        ┌────────────▼─────────────┐
                        │  Companion（引擎适配器）    │
                        │  • 接收 IR                │
                        │  • 逐资产应用              │
                        │  • 编译 / 保存             │
                        └──────────────────────────┘
```

Posición del DSL en ForgeMind:
- La IA emite texto de declaración DSL
- La herramienta MCP `dsl` recibe el texto y llama al traductor para producir la IR JSON
- La IR JSON se envía por el TCP Bridge al editor del motor en ejecución
- El Companion (adaptador del motor) la aplica en el editor y completa la generación de assets

---

## 3. Estilo sintáctico básico del DSL

El DSL toma la forma sintáctica de C#, pero **no pasa por el compilador de C#**. Imita las costumbres de escritura de C#, aunque el análisis semántico interno del compilador (comprobación de tipos, resolución de sobrecargas, etc.) lo asume el propio traductor.

### 3.1 Estructura de un bloque de declaración

Cada bloque de declaración del DSL es una declaración de nivel superior de una clase (o struct/enum) con `[Attribute]`:

```csharp
[DomainAttr(Path = "/Game/Path/AssetName", Mode = Create)]
[AdditionalAttributes]
public class AssetName
{
    // 变量、组件、函数等成员声明
}
```

### 3.2 Modos Create / Update / Delete

Todos los dominios admiten de forma unificada tres modos de operación:

| Valor de Mode | Significado | Carga útil |
|---------|------|------|
| `Create` | crear un asset nuevo | `definition` (definición completa del asset) |
| `Update` | modificar un asset existente | `patches` (array de estados objetivo a nivel de miembro) |
| `Delete` | eliminar el asset completo | `patches` vacío |

**Ejemplo de Create:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Create)]
[Extends(typeof(Actor))]
public class BP_Chest
{
    [Variable] float Health = 100f;
}
```

**Ejemplo de Update:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Update)]
public class BP_Chest
{
    [Variable] float MaxHealth = 200f;     // 资产中不存在 → 添加
    [Variable(Category = "Stats")]
    float Health = 90f;                    // 资产已存在 → 替换
    [Delete]                              // 标注删除
    float LegacyVariable;                  // → 删除已有成员
}
```

El tipo de operación real en Delete (add / replace / delete) lo infiere el Companion según si el miembro existe en el asset de destino y si lleva la marca `[Delete]`, no la declaración del DSL.

**Ejemplo de Delete:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_OBSOLETE", Delete = true)]
public class BP_OBSOLETE { }
```

### 3.3 Referenciar otros assets — alias con using

El DSL admite la sintaxis de alias con using para simplificar las referencias entre assets:

```csharp
// 文件级 using（对所有块生效）
using WoodTex = "/Game/Textures/T_Wood.uasset";

// 块内 using（仅该块有效）
[Blueprint(Path = "/Game/Chest/BP_GoldenChest", Mode = Create)]
public class BP_GoldenChest
{
    using GoldMat = "/Game/Materials/M_Gold.uasset";
    [Variable] MaterialInstance Mat = MaterialInstance(GoldMat);
}
```

Es una convención sintáctica del DSL: con `using` se puede asociar un identificador a una cadena de ruta de asset, lo que facilita las referencias en las declaraciones.

### 3.4 Referencias de tipo entre bloques

Además del using explícito, el DSL admite referencias de tipo implícitas entre bloques:

Si una declaración de nivel superior es `[Blueprint(Path="/Game/AI/BP_Hunter")] public class BP_Hunter { ... }`, en los bloques posteriores se puede usar directamente el identificador `BP_Hunter`, que se resolverá automáticamente a la ruta de asset `"/Game/AI/BP_Hunter"`.

### 3.5 Comentarios

El DSL admite comentarios al estilo de C#:
- `//` comentario de una línea
- `/* */` comentario de bloque

Los comentarios no generan salida IR.

---

## 4. IR (representación intermedia)

La IR es el producto intermedio de traducción entre el traductor y el Companion: una descripción estructurada del asset en formato JSON. Es el «lenguaje puente» entre el DSL y el motor.

### 4.1 Batch IR e IR de un solo asset

**Batch IR** (varios assets en un lote):
```json
{
  "version": "5.6",
  "batch": true,
  "assets": [
    { "assetType": "blueprint", "path": "/Game/BP_A", "mode": "create", ... },
    { "assetType": "material",  "path": "/Game/M_Wood", "mode": "create", ... }
  ]
}
```

**IR de un solo asset**:
```json
{
  "version": "5.6",
  "assetType": "blueprint",
  "path": "/Game/Blueprints/BP_Chest",
  "mode": "create",
  "compile": true,
  "save": false,
  "definition": { ... }
}
```

### 4.2 Campos de la IR de un solo asset

| Campo | Tipo | Descripción |
|------|------|------|
| `version` | string | versión del motor (por ejemplo `"5.6"`), debe coincidir exactamente con la versión principal del motor |
| `assetType` | string | tipo de dominio (lo determina el Attribute del bloque) |
| `path` | string | ruta del asset (obligatoria) |
| `mode` | string | `create` / `update` / `delete` |
| `compile` | bool | si se compila tras aplicar (por defecto true) |
| `save` | bool | si se guarda en disco tras aplicar |
| `patches` | array | obligatorio en el modo update (estados objetivo a nivel de miembro, sin campo op) |
| `definition` | object | obligatorio en el modo create (definición completa del asset) |

> **Restricción estricta entre modo y carga útil**: `mode=create` debe llevar `definition` y no puede incluir `patches`; `mode=update` debe llevar `patches` y no puede incluir `definition`; `mode=delete` lleva `patches` vacío. Una inconsistencia es una carga útil no válida.

### 4.3 Simetría bidireccional

La IR de ForgeMind usa **la misma estructura de payload** en la «dirección de escritura» (`apply_asset_ir`) y en la «dirección de lectura» (`get_asset_ir`):

| Dirección | Comando | Valor de `mode` |
|------|------|----------|
| Escritura | `apply_asset_ir` | `create` / `update` / `delete` |
| Lectura | `get_asset_ir` | `read` |

Así la IA puede «leer → cambiar mode → reescribir» la misma IR, sin conversión de esquema.

---

## 5. Identificación de dominio y enrutamiento

### 5.1 El Attribute determina el dominio

Cada bloque de declaración del texto DSL determina automáticamente su tipo de asset mediante el `[Attribute]` que lleva:

```csharp
[Blueprint(Path = "...")]          // → 蓝图翻译器 → assetType = "blueprint"
[Material(Path = "...")]           // → 材质翻译器 → assetType = "material"
[BehaviorTree(Path = "...")]       // → 行为树翻译器 → assetType = "behavior_tree"
```

**Tabla de correspondencia Attribute → assetType** (coincide uno a uno con el `DomainMap` de `OpenSource\ForgeMindServer\DSL\ParserFactory.cs`, 28 entradas en total; el orden de la tabla es el orden de declaración en el código fuente, primero los atributos específicos y después los generales):

| Attribute | assetType |
|-----------|-----------|
| `[WidgetBlueprint]` | `widget_blueprint` |
| `[AnimBlueprint]` | `anim_blueprint` |
| `[MaterialInstance]` | `material_instance_constant` |
| `[MaterialFunction]` | `material_function` |
| `[BehaviorTree]` | `behavior_tree` |
| `[Blackboard]` | `blackboard` |
| `[InputAction]` | `input_action` |
| `[InputMappingContext]` | `input_mapping_context` |
| `[NiagaraEmitter]` | `niagara_emitter` |
| `[NiagaraSystem]` | `niagara_system` |
| `[MetaSoundSource]` | `meta_sound_source` |
| `[ChaosSolver]` | `chaos_solver_actor` |
| `[GroomBinding]` | `groom_binding_asset` |
| `[Landscape]` | `landscape` |
| `[FoliageType]` | `foliage_type` |
| `[PhysicsAsset]` | `physics_asset` |
| `[PaperFlipbook]` | `paper_flipbook` |
| `[PaperTileMap]` | `paper_tile_map` |
| `[PaperSprite]` | `paper_sprite` |
| `[LevelSequence]` | `level_sequence` |
| `[Enum]` | `user_defined_enum` |
| `[Struct]` | `user_defined_struct` |
| `[Material]` | `material` |
| `[LevelBlueprint]` | `level_blueprint` |
| `[BlueprintFunctionLibrary]` | `blueprint_function_library` |
| `[MacroLibrary]` | `blueprint_macro_library` |
| `[BlueprintInterface]` | `blueprint_interface` |
| `[Blueprint]` | `blueprint` |

> La tabla anterior es la base de la **identificación de dominio** en el lado del host (determina `assetType`); que un dominio tenga realmente un traductor disponible depende de si se ha registrado el `ITranslator` correspondiente (véase §9). `material_instance_constant` se declara con `[MaterialInstance]` y no se infiere de `[Material]`.

### 5.2 Reglas de enrutamiento

- El analizador toma de cada bloque de declaración solo **el texto de la cabecera de la declaración** (desde el inicio del bloque hasta el primer `{` o `;` sin comillas) para la identificación de dominio; por tanto los atributos a nivel de miembro no participan en ella
- La coincidencia es exacta a nivel de token (una expresión regular `\[([A-Za-z_][A-Za-z0-9_]*)` captura el nombre del atributo y después se hace una búsqueda Ordinal exacta en la tabla), sin coincidencia de subcadenas
- Si en un bloque aparecen varios Attribute, se usa **el primero en el orden del código fuente que esté en la tabla** (no el orden de la tabla):
  - `[WidgetBlueprint(Path="...")]` → `widget_blueprint`
  - Si se escribe `[Serializable]`, `[Blueprint(Path="...")]`, `[WidgetBlueprint]` con `[Blueprint]` delante, el resultado es `blueprint`; los atributos específicos deben ir antes que los generales
- **Los Attribute no reconocidos no producen un retroceso silencioso**: si ningún atributo del bloque está en la tabla se lanza `UnrecognizedDomainException` (`FM1001`) y se detiene el lote completo

### 5.3 Varios dominios en un mismo DSL

Una misma cadena DSL puede contener bloques de declaración de **cualquier número y cualquier dominio**:

```csharp
using WoodTex = "/Game/Textures/T_Wood.uasset";

// ── 块 1：蓝图域 ──
[Blueprint(Path = "/Game/AI/BP_Hunter", Mode = Create)]
[Extends(typeof(Actor))]
public class BP_Hunter
{
    [Variable(Category = "Stats")]
    float Health = 100f;
}

// ── 块 2：行为树域 ──
[BehaviorTree(Path = "/Game/AI/BT_Hunter", Mode = Create)]
public class BT_Hunter { }

// ── 块 3：材质域 ──
[Material(Path = "/Game/Materials/M_Wood", Mode = Create)]
public function M_Wood
{
    BaseColor = Texture2D(WoodTex);
    Roughness = 0.7f;
}
```

Todos los bloques de declaración del mismo DSL se traducen de forma independiente y producen su propia IR; se ensamblan en una Batch IR y se envían juntos al motor por el Bridge.

---

## 6. Bridge y Companion

### 6.1 Transporte por el Bridge

La IR se envía al editor del motor a través de un puente TCP local:
- La capa de puente se encarga de entregar de forma fiable la IR al lado del motor
- El Bridge es la infraestructura de comunicación local entre procesos de ForgeMind; el lado del host mantiene el servidor de puente y el lado del adaptador del motor mantiene el cliente de puente

### 6.2 Responsabilidades del Companion

El Companion es el plugin adaptador dentro del motor (por ejemplo ForgeMindForUE). Sus responsabilidades son:

1. **Recibir la IR JSON** → despacharla al manejador de dominio del motor según `assetType`
2. **Create**: construir el asset completo según `definition` → registrarlo en el registro de assets → compilación opcional → guardado opcional en disco
3. **Update**: aplicar los cambios a nivel de miembro según `patches` (add / replace / delete los infiere el Companion)
4. **Delete**: descargar el paquete del asset → eliminarlo del registro de assets → borrar el archivo del disco
5. **Informe de resultados**: devolver success / error asset por asset; en la dirección de escritura devuelve `patchResults[].actualOp`

> El fallo de un asset no afecta a los demás del mismo lote (sin rollback transaccional); es una decisión de diseño explícita de ForgeMind: el espacio de estados de los assets del editor es grande y las transacciones son caras, por lo que un éxito parcial es preferible a renunciar a todo.

---

## 7. Diagnóstico y tratamiento de errores

El tratamiento de errores del DSL se divide en dos fases:

| Fase | Tipo de error | Tratamiento |
|------|----------|----------|
| Fase de traducción (lado MCP) | errores de sintaxis, Attribute no reconocido, falta de parámetros obligatorios, etc. | cualquier Error → se detiene el lote completo, la IR no sube al Bridge |
| Fase de aplicación (lado del Companion) | asset inexistente, tipo no coincidente, fallo de compilación, etc. | falla un asset individual, sin afectar a los demás del lote |

Las advertencias (Warn) de la fase de traducción no afectan al lote, pero se devuelven a la IA en el texto de respuesta.

### 7.1 Códigos de diagnóstico de la fase de traducción

Los códigos de diagnóstico de la fase de traducción se dividen en `FM1xxx` (capa de framework / ensamblado por lotes) y `FM11xx` (capa de validación de miembros y llamadas). Con nivel **Error** se detiene el lote completo y la IR no sube al Bridge; **Warning** solo se registra sin interrumpir (véase `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`).

| Código de error | Nivel | Significado | Punto de activación |
|--------|------|------|----------|
| `FM1000` | Error | el código DSL está vacío | `BatchIRAssembler` |
| `FM1001` | Error | dominio no reconocido: ningún atributo del bloque está en el `DomainMap`, o el bloque no tiene atributo de dominio | `ParserFactory.DetectAssetType` → `UnrecognizedDomainException` |
| `FM1002` | Error | fallo de traducción del dominio (código genérico de respaldo cuando el traductor lanza una excepción) | `BatchIRAssembler` / traductores de cada dominio |
| `FM1003` | Warning | en el bloque aparece un miembro sin marca de dominio (por ejemplo, en un bloque AnimBlueprint falta `[Variable]` / `[NativeOverride]` / `[BlueprintEvent]` / `[LinkLayer]`); ese miembro se omite | traductores de cada dominio |
| `FM1004` | Error | valor de Mode no válido, o en una posición de literal booleano hay algo distinto de `true` / `false` | `DomainTranslatorBase.ResolveMode` / `ParseBoolLiteral` |
| `FM1005` | Error | falta un parámetro obligatorio: `Mode` (`Create` / `Update` / `Delete`) o `Path` | `DomainTranslatorBase.ResolveMode` / `ResolvePath` |
| `FM1006` | Error | el DSL no contiene ningún bloque de declaración de nivel superior (class / struct / enum) | `BatchIRAssembler` |
| `FM1007` | Error | la IR producida por el bloque no es JSON válido, o el nivel superior no es un objeto JSON | `BatchIRAssembler` |
| `FM1101` | Warning | el traductor encuentra un miembro o una sintaxis desconocidos / no soportados, omite ese miembro y continúa | `BlueprintTranslator` / `BlueprintInterfaceTranslator` / `UserDefinedEnumTranslator` / `UserDefinedStructTranslator` |
| `FM1102` | Error | la función llamada no existe en el índice de escaneo, o existe la declaración pero ninguna sobrecarga coincide con el punto de llamada | `DslValidator` |
| `FM1103` | Error | el número de argumentos posicionales supera el número de parámetros de la función | `DslValidator` |
| `FM1104` | Error | un argumento con nombre no existe en los parámetros de la función | `DslValidator` |

> La tabla anterior se basa en `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`, `OpenSource\ForgeMindServer\DSL\ParserFactory.cs` y `Commercial\ForgeMind.Dsl\` (`BatchIRAssembler.cs`, `DomainTranslatorBase.cs`, `Validation\DslValidator.cs`, `Translators\`); el tramo `FM11xx` pertenece a la implementación de validación de miembros del plugin comercial.

### 7.2 Principales códigos de error a nivel de asset (fase de aplicación)

| Código de error | Significado |
|--------|------|
| `ASSET_NOT_FOUND` | la ruta del asset no existe (escenario update / delete) |
| `ASSET_ALREADY_EXISTS` | la ruta ya existe (escenario create, por defecto no se sobrescribe) |
| `ASSET_TYPE_MISMATCH` | el tipo no coincide |
| `ASSET_LOCKED` | el asset está bloqueado en el editor |

---

## 8. Extensión de dominios del DSL

### 8.1 Composición de un dominio

Un dominio DSL completo se compone de:

1. **Marca de Attribute** — como `[Blueprint]`, `[Material]`, para la identificación de enrutamiento
2. **Implementación del traductor del dominio** — se encarga de traducir las declaraciones DSL de ese dominio a IR JSON
3. **Documentación de sintaxis del DSL** — define las reglas de declaración y los parámetros del Attribute de ese dominio
4. **Convención de esquema de IR** — define la estructura JSON de `definition` / `patches` de ese dominio
5. **Manejador de dominio del Companion** — la implementación correspondiente en el lado del motor, que aplica los assets en el editor según la IR

### 8.2 Pasos básicos para añadir un dominio

1. Definir el nombre del Attribute raíz del dominio (por ejemplo `[NewDomain]`)
2. Implementar el traductor del dominio (heredar de la clase base de traductor, sobrescribir los métodos de visita del árbol sintáctico para extraer la semántica del dominio y producir la IR JSON)
3. Registrarlo en el framework para que el analizador encuentre ese traductor mediante `assetType`
4. Redactar la documentación de sintaxis del DSL y la convención de esquema de IR
5. Implementar el manejador de dominio correspondiente en el lado del Companion del motor

Añadir un dominio nuevo **no requiere modificar el código del host**: el framework descubre los nuevos traductores de dominio mediante el mecanismo de registro.

### 8.3 Principios de implementación de los traductores

Los traductores cumplen el siguiente contrato de comportamiento, que debe respetarse al extender dominios del DSL:

- **Función pura**: la entrada del traductor es la cadena DSL y la salida la IR JSON, sin efectos secundarios ni estado residual. El mismo fragmento DSL produce siempre la misma IR.
- **Solo análisis sintáctico**: el traductor no ejecuta la compilación de C#, no accede al disco ni resuelve assets externos; solo traduce la forma sintáctica del DSL a IR. La validación semántica corresponde al lado del motor.
- **Tolerancia a errores**: tolera formas no estándar en el DSL (por ejemplo asignar una cadena a un alias using) sin interrumpir la traducción por ello.
- **Degradación ante sintaxis desconocida**: ante sintaxis que no se puede traducir con precisión, se emite una advertencia en lugar de un error y se deja para la fase de aplicación en el motor.

---

## 9. Frontera entre código abierto y comercial

Las capacidades DSL de ForgeMind se dividen en dos partes:

### 9.1 OpenSource (núcleo público)

El núcleo de código abierto aporta el framework host del DSL, con el código en `OpenSource\ForgeMindServer\DSL\`:

- **Framework de análisis**: `ParserFactory.cs` (`ParseText` único de Roslyn → división por declaraciones de nivel superior → identificación del `assetType` por los atributos de cabecera, con las 28 entradas del `DomainMap`), `UnrecognizedDomainException.cs`
- **Contratos de extensión y registros**: `ITranslator.cs` / `TranslatorRegistry.cs` (registro y búsqueda de traductores de dominio), `IIrConverter.cs` / `IrConverterRegistry.cs` (registro de convertidores IR de cada dominio)
- **Canal de diagnóstico**: `DiagnosticReporter.cs` (`DiagnosticEntry` / `DiagnosticSeverity`; diagnósticos e IR son dos canales separados, los diagnósticos no entran en el payload del Bridge)
- **Catálogo de miembros**: `Catalog\ParentAssetMemberIndex.cs` (índice de miembros del asset padre)
- **El código abierto no incluye traductores de dominio**: la lógica de traducción de dominios concretos (Blueprint, materiales, Behavior Trees, etc.) no está en el núcleo abierto

### 9.2 Commercial (extensión comercial)

El módulo de extensión comercial `Commercial\ForgeMind.Dsl\` ofrece sobre el framework abierto:

- **todos los traductores de dominio concretos**: `Translators\` (Blueprint, WidgetBlueprint, AnimBlueprint, BlueprintFunctionLibrary, BlueprintInterface, MacroLibrary, LevelBlueprint, Material, MaterialInstance, MaterialFunction, BehaviorTree, Blackboard, InputAction, InputMappingContext, NiagaraEmitter, NiagaraSystem, MetaSoundSource, ChaosSolver, GroomBinding, Landscape, FoliageType, PhysicsAsset, PaperFlipbook, PaperTileMap, PaperSprite, LevelSequence, UserDefinedEnum, UserDefinedStruct, además de los compartidos `TranslatorKit.cs` y `GraphCallLowering.cs`)
- **ensamblado por lotes y clases base**: `BatchIRAssembler.cs` (dividir → traducir → ensamblar la Batch IR, produce los diagnósticos `FM1000`–`FM1007`), `DomainTranslatorBase.cs` (línea base de resolución y validación de Path / Mode)
- **validación de miembros / llamadas**: `Validation\DslValidator.cs` (`FM1102`–`FM1104`)
- **entrada de la herramienta MCP `dsl`**: `DslTool.cs` + ensamblado del plugin `DslPlugin.cs` / `DslRegistrar.cs` / `ForgeMind.Dsl.manifest.json`
- **convertidores IR**: `PluginIrConverter.cs` (tratamiento IR específico del dominio), junto con `ParentAssetPrefetcher.cs` (precarga del asset padre)

> El núcleo abierto define el framework y el mecanismo de extensión; las capacidades de dominio concretas (sintaxis DSL y traductores de Blueprint, materiales, Behavior Trees, etc.) las aporta el módulo de extensión comercial. Los usuarios de código abierto pueden registrar traductores de dominio propios sobre el framework y ampliar sus capacidades DSL.

---

## 10. Restricciones de comportamiento y principios de diseño

| Etiqueta | Comportamiento del DSL | Significado |
|------|----------|------|
| Estilo sintáctico | imita C# | C# es lo más abundante en los datos de entrenamiento de la IA, lo que reduce la carga cognitiva |
| Coordenadas de nodo | el DSL no las expresa | solo interesa la semántica topológica de «qué existe y cómo se conecta»; el diseño lo genera el motor automáticamente |
| Path obligatorio | sí | la convención de nombres y la pertenencia al módulo las decide explícitamente la IA |
| Coincidencia de versión | versión principal exacta | la `version` de la IR debe coincidir con la versión principal del motor |
| Estrategia transaccional | sin rollback | el fallo parcial dentro de un lote no afecta a otros assets |
| Ejecución de prueba | no existe | la IR solo se envía al motor, no se devuelve al llamador |
| Attribute no reconocido | detener el lote completo | un retroceso silencioso haría que la IA creara sin darse cuenta assets de tipo erróneo |
| Patch de Update | expresa el estado objetivo | el patch no lleva campo op; el Companion infiere la operación según la existencia del miembro |

---

## 11. Referencia rápida

### Plantilla de bloque de declaración DSL

```csharp
using SomeAsset = "/Game/Path/SomeAsset.uasset";

[DomainAttr(Path = "/Game/Path/YourAsset", Mode = Create)]
[AdditionalAttribute]
public class YourAsset
{
    using BlockAlias = "/Game/Path/AnotherAsset.uasset";
    [Variable] float YourVariable = 1f;
    [Function(Pure = true)]
    bool YourFunction() => YourVariable > 0;
}
```

### Plantilla de IR de un solo asset

```json
{
  "version": "<major.minor>",
  "assetType": "<snake_case_type>",
  "path": "/Game/Path/Asset",
  "mode": "create",
  "compile": true,
  "save": false,
  "definition": { }
}
```

### Resumen de la canalización

```
AI 客户端
  → DSL（含一个或多个域的声明块文本）
  → MCP dsl 工具（翻译期）
    → 解析器按 Attribute 路由到域翻译器
    → 各翻译器产出 IR JSON
  → Batch IR（{ version, batch, assets })
  → Bridge（本地 TCP）
  → Companion（应用期）
    → 逐资产 Create / Update / Delete / Compile / Save
  → Engine Asset
```
