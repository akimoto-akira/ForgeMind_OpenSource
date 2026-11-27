# ForgeMind DSL (Domain-Specific Language)

> Este documento apresenta o que é o ForgeMind DSL, como funciona e o papel que desempenha em todo o sistema. Destina-se a programadores que pretendem conhecer ou utilizar o ForgeMind DSL.

---

## 1. O que é o DSL

**DSL (Domain-Specific Language, linguagem específica de domínio)** é o **canal de código declarativo** do ForgeMind para a criação/modificação em lote de assets de motores de jogo por IA.

Permite que a IA descreva, em texto legível próximo do estilo sintático de C#, os assets do motor a criar ou modificar (como blueprints, materiais, árvores de comportamento, etc.) e, em seguida, os converta através de tradutores numa representação intermédia estruturada (IR, Intermediate Representation), que é depois enviada ao editor do motor para aplicação.

### 1.1 Modelo central

Compreender o ForgeMind DSL significa compreender a seguinte cadeia:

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

Esta cadeia divide-se em duas fases:

- **Fase de tradução** (lado do servidor MCP): o texto DSL é traduzido em IR JSON pelo parser. O tradutor apenas faz análise sintática: não compila, não resolve referências externas e não acede ao disco. Qualquer erro de tradução termina todo o lote e o IR não é enviado ao motor.
- **Fase de aplicação** (lado do motor): o Companion recebe o IR JSON e aplica, asset a asset, as operações de criação/atualização/eliminação. A falha de um asset não afeta os restantes do mesmo lote.

### 1.2 Relação entre DSL e MCP Action

A capacidade de controlo por IA do ForgeMind vem de dois tipos de ferramentas:

| Dimensão | MCP Action | DSL |
|------|-----------|-----|
| Granularidade | Controlo preciso de uma entidade | Criação/modificação declarativa em lote |
| Exemplo | Adicionar uma variável, ligar um fio | Criar todo um asset de blueprint com um trecho de texto |
| Canal | Enviado diretamente ao motor pela Bridge | Traduzido primeiro em IR e depois enviado pela Bridge |
| Posicionamento | Ajuste de detalhe | Construção da arquitetura global |

Os dois são **complementares** — o DSL encarrega-se da construção em lote «do nada ao todo», e a Action encarrega-se do ajuste preciso «do existente ao ótimo».

---

## 2. Posição do DSL no sistema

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

Posição do DSL no ForgeMind:
- a IA produz o texto de declaração DSL
- a ferramenta MCP `dsl` recebe o texto e chama o tradutor, que produz IR JSON
- o IR JSON é enviado pela TCP Bridge ao editor do motor em execução
- o Companion (adaptador do motor) aplica-o no editor e conclui a geração do asset

---

## 3. Estilo sintático básico do DSL

O DSL toma emprestada a forma sintática de C#, mas **não passa pelo compilador de C#**. Imita os hábitos de escrita de C#, mas a análise semântica interna do compilador (verificação de tipos, resolução de sobrecargas, etc.) é assumida pelo próprio tradutor.

### 3.1 Estrutura do bloco de declaração

Cada bloco de declaração DSL é uma declaração de classe (ou struct/enum) de nível superior com um `[Attribute]`:

```csharp
[DomainAttr(Path = "/Game/Path/AssetName", Mode = Create)]
[AdditionalAttributes]
public class AssetName
{
    // 变量、组件、函数等成员声明
}
```

### 3.2 Modos Create / Update / Delete

Todos os domínios suportam de forma unificada três modos de operação:

| Valor de Mode | Significado | Carga |
|---------|------|------|
| `Create` | Criar um novo asset | `definition` (definição completa do asset) |
| `Update` | Modificar um asset existente | `patches` (matriz de estados-alvo ao nível do membro) |
| `Delete` | Eliminar todo o asset | `patches` vazio |

**Exemplo de Create:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Create)]
[Extends(typeof(Actor))]
public class BP_Chest
{
    [Variable] float Health = 100f;
}
```

**Exemplo de Update:**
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

O tipo de operação efetiva do Update (add / replace / delete) é inferido pelo Companion com base na existência do membro no asset de destino e na presença da marca `[Delete]`, e não é declarado pelo DSL.

**Exemplo de Delete:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_OBSOLETE", Delete = true)]
public class BP_OBSOLETE { }
```

### 3.3 Referenciar outros assets — alias using

O DSL suporta a sintaxe de alias using, que simplifica as referências entre assets:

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

Esta é uma convenção sintática do DSL — é possível usar `using` para mapear identificadores em cadeias de caminho de asset, facilitando a referência nas declarações.

### 3.4 Referências de tipo entre blocos

Além do using explícito, o DSL também suporta referências de tipo implícitas entre blocos:

Se uma declaração de topo for `[Blueprint(Path="/Game/AI/BP_Hunter")] public class BP_Hunter { ... }`, os blocos seguintes podem usar diretamente o identificador `BP_Hunter`, que é automaticamente resolvido para o caminho de asset `"/Game/AI/BP_Hunter"`.

### 3.5 Comentários

O DSL suporta comentários ao estilo de C#:
- `//` comentário de linha única
- `/* */` comentário de bloco

Os comentários não produzem saída IR.

---

## 4. IR (representação intermédia)

O IR é o produto intermédio de tradução entre o tradutor e o Companion — uma descrição estruturada de assets em formato JSON. É a «linguagem-ponte» entre o DSL e o motor.

### 4.1 Batch IR e IR de asset único

**Batch IR** (vários assets em lote):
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

**IR de asset único**:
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

### 4.2 Campos do IR de asset único

| Campo | Tipo | Descrição |
|------|------|------|
| `version` | string | Versão do motor (por exemplo `"5.6"`), que tem de coincidir exatamente com a versão principal do motor |
| `assetType` | string | Tipo de domínio (determinado pelo Attribute do bloco) |
| `path` | string | Caminho do asset (obrigatório) |
| `mode` | string | `create` / `update` / `delete` |
| `compile` | bool | Se deve compilar após a aplicação (por omissão true) |
| `save` | bool | Se deve guardar em disco após a aplicação |
| `patches` | array | Obrigatório no modo update (estados-alvo ao nível do membro, sem campo op) |
| `definition` | object | Obrigatório no modo create (definição completa do asset) |

> **Restrição forte entre modo e carga**: `mode=create` tem de trazer `definition` e não pode apresentar `patches`; `mode=update` tem de trazer `patches` e não pode apresentar `definition`; `mode=delete` traz `patches` vazio. A inconsistência é uma carga inválida.

### 4.3 Simetria bidirecional

O IR do ForgeMind usa **a mesma estrutura de payload** na «direção de escrita» (`apply_asset_ir`) e na «direção de leitura» (`get_asset_ir`):

| Direção | Comando | Valor de `mode` |
|------|------|----------|
| Escrita | `apply_asset_ir` | `create` / `update` / `delete` |
| Leitura | `get_asset_ir` | `read` |

Isto permite que a IA «leia → altere o mode → escreva de volta» o mesmo IR, sem conversão de schema.

---

## 5. Reconhecimento de domínio e encaminhamento

### 5.1 O Attribute determina o domínio

Cada bloco de declaração na cadeia DSL determina automaticamente o tipo de asset pela marca `[Attribute]` que transporta:

```csharp
[Blueprint(Path = "...")]          // → 蓝图翻译器 → assetType = "blueprint"
[Material(Path = "...")]           // → 材质翻译器 → assetType = "material"
[BehaviorTree(Path = "...")]       // → 行为树翻译器 → assetType = "behavior_tree"
```

**Tabela de mapeamento Attribute → assetType** (corresponde ponto por ponto ao `DomainMap` de `OpenSource\ForgeMindServer\DSL\ParserFactory.cs`, num total de 28 entradas; a ordem da tabela é a ordem de declaração no código-fonte, com os atributos específicos primeiro e os genéricos depois):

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

> A tabela acima é a base de **reconhecimento de domínio** do lado do anfitrião (que determina o `assetType`); se um domínio tem realmente um tradutor disponível depende de estar registado o `ITranslator` correspondente (ver §9). `material_instance_constant` é declarado por `[MaterialInstance]` e não é inferido por `[Material]`.

### 5.2 Regras de encaminhamento

- O parser usa, para cada bloco de declaração, apenas o **texto do cabeçalho da declaração** (do início do bloco até ao primeiro `{` ou `;` sem aspas) para correspondência do nome de domínio, pelo que os Attributes ao nível do membro não participam no reconhecimento de domínio
- A correspondência é exata ao nível do token (a expressão regular `\[([A-Za-z_][A-Za-z0-9_]*)` captura o nome do atributo e faz uma pesquisa exata Ordinal na tabela de mapeamento), sem correspondência por substring
- Quando um bloco contém vários Attributes, **toma-se o primeiro atributo, pela ordem de escrita no código-fonte, que conste da tabela de mapeamento** (e não pela ordem da tabela):
  - `[WidgetBlueprint(Path="...")]` → `widget_blueprint`
  - Se for escrito como `[Serializable]`, `[Blueprint(Path="...")]`, `[WidgetBlueprint]`, com o `[Blueprint]` à frente, o que corresponde é `blueprint` — os atributos específicos têm de ser escritos antes dos genéricos
- **Um Attribute não reconhecido não faz fallback silencioso**: quando nenhum atributo do bloco consta da tabela de mapeamento, é lançada `UnrecognizedDomainException` (`FM1001`) e todo o lote é terminado

### 5.3 Misturar vários domínios num só DSL

Uma cadeia DSL pode conter **qualquer número de blocos de declaração, de qualquer domínio**:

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

Todos os blocos de declaração da mesma cadeia DSL são traduzidos de forma independente e produzem o seu próprio IR, que é montado num único Batch IR e enviado ao motor pela Bridge.

---

## 6. Bridge e Companion

### 6.1 Transmissão pela Bridge

O IR é enviado ao editor do motor através de uma bridge TCP local:
- A camada de bridge é responsável por entregar o IR de forma fiável ao lado do motor
- A Bridge é a infraestrutura de comunicação entre processos locais do ForgeMind: o lado do anfitrião mantém o servidor de bridge e o lado do adaptador do motor mantém o cliente de bridge

### 6.2 Responsabilidades do Companion

O Companion é o plugin adaptador dentro do motor (por exemplo, ForgeMindForUE). As suas responsabilidades incluem:

1. **Receber o IR JSON** → encaminhar para o processador de domínio do motor de acordo com o `assetType`
2. **Create**: construir o asset completo a partir de `definition` → registar no registo de assets → compilação opcional → gravação opcional em disco
3. **Update**: aplicar as modificações ao nível do membro a partir de `patches` (add / replace / delete inferidos pelo Companion)
4. **Delete**: descarregar o pacote do asset → remover do registo de assets → eliminar o ficheiro do disco
5. **Devolução de resultados**: devolver success / error por asset; na direção de escrita é devolvido `patchResults[].actualOp`

> A falha de um asset não afeta os restantes do mesmo lote (sem rollback transacional); esta é uma escolha de design assumida do ForgeMind — o espaço de estados dos assets do editor é grande e o custo transacional é elevado, pelo que o sucesso parcial é preferível ao abandono total.

---

## 7. Diagnóstico e tratamento de erros

O tratamento de erros do DSL divide-se em duas fases:

| Fase | Tipo de erro | Tratamento |
|------|----------|----------|
| Período de tradução (lado MCP) | Erros de sintaxe, Attribute não reconhecido, falta de parâmetros obrigatórios, etc. | Qualquer Error → termina todo o lote, o IR não vai para a Bridge |
| Período de aplicação (lado Companion) | Asset inexistente, tipo incompatível, falha de compilação, etc. | Falha de um asset individual, sem afetar os restantes do mesmo lote |

Os avisos (Warn) do período de tradução não afetam o lote como um todo, mas são anexados ao texto da resposta devolvida à IA.

### 7.1 Códigos de diagnóstico do período de tradução

Os códigos de diagnóstico do período de tradução dividem-se em `FM1xxx` (camada de framework / montagem em lote) e `FM11xx` (camada de validação de membros e chamadas). Quando o nível é **Error**, todo o lote é terminado e o IR não vai para a Bridge; **Warning** apenas registra sem interromper (ver `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`).

| Código | Nível | Significado | Local de ativação |
|--------|------|------|----------|
| `FM1000` | Error | O código DSL está vazio | `BatchIRAssembler` |
| `FM1001` | Error | Domínio não reconhecido: nenhum atributo do bloco consta de `DomainMap`, ou o bloco não tem atributo de domínio | `ParserFactory.DetectAssetType` → `UnrecognizedDomainException` |
| `FM1002` | Error | Falha de tradução do domínio (código genérico de fallback para exceções lançadas pelo tradutor) | `BatchIRAssembler` / tradutores de cada domínio |
| `FM1003` | Warning | O bloco contém membros sem marca de domínio (por exemplo, num bloco AnimBlueprint falta `[Variable]` / `[NativeOverride]` / `[BlueprintEvent]` / `[LinkLayer]`), e esse membro é ignorado | Tradutores de cada domínio |
| `FM1004` | Error | Valor de Mode inválido, ou conteúdo diferente de `true` / `false` numa posição de literal booleano | `DomainTranslatorBase.ResolveMode` / `ParseBoolLiteral` |
| `FM1005` | Error | Falta de parâmetro obrigatório: `Mode` (`Create` / `Update` / `Delete`) ou `Path` | `DomainTranslatorBase.ResolveMode` / `ResolvePath` |
| `FM1006` | Error | O DSL não contém qualquer bloco de declaração de topo (class / struct / enum) | `BatchIRAssembler` |
| `FM1007` | Error | O IR produzido pelo bloco não é JSON válido, ou o nível de topo não é um objeto JSON | `BatchIRAssembler` |
| `FM1101` | Warning | O tradutor encontrou um membro ou sintaxe desconhecido / não suportado, ignora esse membro e continua | `BlueprintTranslator` / `BlueprintInterfaceTranslator` / `UserDefinedEnumTranslator` / `UserDefinedStructTranslator` |
| `FM1102` | Error | A função chamada não existe no índice de varrimento, ou existe a declaração mas nenhuma sobrecarga corresponde ao ponto de chamada | `DslValidator` |
| `FM1103` | Error | O número de argumentos posicionais excede o número de parâmetros da função | `DslValidator` |
| `FM1104` | Error | O argumento nomeado não existe nos parâmetros da função | `DslValidator` |

> A tabela acima resume `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`, `OpenSource\ForgeMindServer\DSL\ParserFactory.cs` e `Commercial\ForgeMind.Dsl\` (`BatchIRAssembler.cs`, `DomainTranslatorBase.cs`, `Validation\DslValidator.cs`, `Translators\`); o segmento `FM11xx` pertence à implementação de validação de membros no plugin comercial.

### 7.2 Principais códigos de erro ao nível do asset (período de aplicação)

| Código | Significado |
|--------|------|
| `ASSET_NOT_FOUND` | O caminho do asset não existe (cenários update / delete) |
| `ASSET_ALREADY_EXISTS` | O caminho já existe (cenário create, por omissão não sobrescreve) |
| `ASSET_TYPE_MISMATCH` | Tipo incompatível |
| `ASSET_LOCKED` | O asset está bloqueado no editor |

---

## 8. Extensão de domínios DSL

### 8.1 Composição de um domínio

Um domínio DSL completo é composto por:

1. **Marca de Attribute** — como `[Blueprint]`, `[Material]`, usada para encaminhamento e identificação
2. **Implementação do tradutor de domínio** — responsável por traduzir as declarações DSL desse domínio em IR JSON
3. **Documentação da sintaxe DSL** — define as regras de declaração e os parâmetros de Attribute desse domínio
4. **Convenção do schema IR** — define a estrutura JSON de `definition` / `patches` desse domínio
5. **Processador de domínio do Companion** — a implementação correspondente no lado do motor, que aplica o asset no editor de acordo com o IR

### 8.2 Passos básicos para acrescentar um novo domínio

1. Definir o nome do Attribute raiz do domínio (por exemplo `[NewDomain]`)
2. Implementar o tradutor de domínio (herdar da classe base de tradutor, override dos métodos de visita da árvore sintática para extrair a semântica do domínio e produzir o IR JSON)
3. Registar no framework, para que o parser consiga encontrar o tradutor através de `assetType`
4. Escrever a documentação da sintaxe DSL e a convenção do schema IR
5. Implementar o processador de domínio correspondente no lado do Companion do motor

A inclusão de um novo domínio **não exige alterações ao código do anfitrião** — o framework descobre os novos tradutores de domínio através do mecanismo de registo.

### 8.3 Princípios de implementação dos tradutores

Os tradutores seguem os seguintes contratos de comportamento, que devem ser respeitados ao estender domínios DSL:

- **Função pura**: a entrada do tradutor é a cadeia DSL e a saída é o IR JSON, sem efeitos secundários nem estado residual. Garante que o mesmo trecho de DSL produz sempre o mesmo IR.
- **Apenas análise sintática**: o tradutor não executa compilação de C#, não acede ao disco nem analisa assets externos, apenas traduz a forma sintática do DSL em IR. A validação semântica é responsabilidade do lado do motor.
- **Recuperação de erros**: tolera formas de escrita não padronizadas no DSL (como a atribuição de uma cadeia a um alias using), sem interromper a tradução por esse motivo.
- **Degradação de sintaxe desconhecida**: perante uma sintaxe que não pode ser traduzida com precisão, emite um aviso em vez de um erro, deixando o tratamento para a fase de aplicação no motor.

---

## 9. Fronteira entre open source e comercial

A capacidade DSL do ForgeMind divide-se em duas partes:

### 9.1 OpenSource (núcleo público)

O núcleo open source fornece o framework de anfitrião do DSL, com código em `OpenSource\ForgeMindServer\DSL\`:

- **Framework de análise**: `ParserFactory.cs` (Roslyn faz um único `ParseText` → divisão por declarações de topo → identificação do `assetType` pelos atributos do cabeçalho, com o mapa `DomainMap` de 28 entradas), `UnrecognizedDomainException.cs`
- **Contratos de extensão e registo**: `ITranslator.cs` / `TranslatorRegistry.cs` (registo e procura de tradutores de domínio), `IIrConverter.cs` / `IrConverterRegistry.cs` (registo dos conversores IR de cada domínio)
- **Canal de diagnóstico**: `DiagnosticReporter.cs` (`DiagnosticEntry` / `DiagnosticSeverity`; os diagnósticos e o IR pertencem a dois canais distintos, e os diagnósticos não entram na carga da Bridge)
- **Catálogo de membros**: `Catalog\ParentAssetMemberIndex.cs` (índice de membros do asset pai)
- **O open source não inclui tradutores de domínio**: a lógica de tradução de domínios concretos (blueprint, material, árvore de comportamento, etc.) não está no núcleo open source

### 9.2 Commercial (extensão comercial)

O módulo de extensão comercial `Commercial\ForgeMind.Dsl\` fornece, sobre o framework open source:

- **Todos os tradutores de domínio concretos**: `Translators\` (Blueprint, WidgetBlueprint, AnimBlueprint, BlueprintFunctionLibrary, BlueprintInterface, MacroLibrary, LevelBlueprint, Material, MaterialInstance, MaterialFunction, BehaviorTree, Blackboard, InputAction, InputMappingContext, NiagaraEmitter, NiagaraSystem, MetaSoundSource, ChaosSolver, GroomBinding, Landscape, FoliageType, PhysicsAsset, PaperFlipbook, PaperTileMap, PaperSprite, LevelSequence, UserDefinedEnum, UserDefinedStruct, além dos partilhados `TranslatorKit.cs` e `GraphCallLowering.cs`)
- **Montagem em lote e classes base**: `BatchIRAssembler.cs` (divisão em blocos → tradução → montagem do Batch IR, com produção dos diagnósticos `FM1000`–`FM1007`), `DomainTranslatorBase.cs` (linha de base de análise e validação de Path / Mode)
- **Validação de membros / chamadas**: `Validation\DslValidator.cs` (`FM1102`–`FM1104`)
- **Ponto de entrada da ferramenta MCP `dsl`**: `DslTool.cs` + montagem do plugin `DslPlugin.cs` / `DslRegistrar.cs` / `ForgeMind.Dsl.manifest.json`
- **Conversor IR**: `PluginIrConverter.cs` (tratamento IR específico do domínio), em conjunto com `ParentAssetPrefetcher.cs` (pré-carregamento do asset pai)

> O núcleo open source define o framework e o mecanismo de extensão; as capacidades de domínio concretas (sintaxe DSL e tradutores de blueprint, material, árvore de comportamento, etc.) são fornecidas pelo módulo de extensão comercial. Os utilizadores open source podem registar tradutores de domínio personalizados sobre o framework e estender as suas próprias capacidades DSL.

---

## 10. Restrições de comportamento e princípios de design

| Rótulo | Comportamento DSL | Significado |
|------|----------|------|
| Estilo sintático | Imita C# | C# é a linguagem mais presente nos dados de treino da IA, o que reduz a carga cognitiva |
| Coordenadas de nós | O DSL não as expressa | Apenas a semântica topológica de «o que existe, como se liga»; a disposição é gerada automaticamente pelo motor |
| Path obrigatório | Sim | A convenção de nomes e a atribuição de módulos são decididas explicitamente pela IA |
| Correspondência de versão | Versão principal exata | O `version` do IR tem de corresponder à versão principal do motor |
| Estratégia transacional | Sem rollback | A falha de parte dos assets do mesmo lote não afeta os restantes |
| Execução de teste | Não existe | O IR é apenas enviado ao motor e não é devolvido ao chamador |
| Attribute não reconhecido | Termina todo o lote | O fallback silencioso levaria a IA a criar, sem se aperceber, assets do tipo errado |
| Patch de Update | Expressa o estado-alvo | O patch não transporta campo op; a operação é inferida pelo Companion com base na existência do membro |

---

## 11. Referência rápida

### Modelo de bloco de declaração DSL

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

### Modelo de IR de asset único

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

### Visão geral da pipeline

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
