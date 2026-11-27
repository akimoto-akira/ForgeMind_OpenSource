# Referência das ferramentas ForgeMind

Todas as ferramentas dividem-se em «incorporadas no anfitrião» e «injetadas por plugins». O recorte atual da distribuição OpenSource inclui **14 ferramentas MCP**: 4 incorporadas no anfitrião + 10 injetadas por plugins (OfflineEngineKit 7, Assets 1, Knowledge 1, Candela 1); os plugins comerciais podem acrescentar ferramentas adicionais a esta base (por exemplo, geração de assets por DSL, ver §3, não incluída na lista open source).

## 1. Ferramentas incorporadas no anfitrião

O anfitrião (`OpenSource\ForgeMindServer`) traz as seguintes ferramentas, sem necessidade de plugins:

| Ferramenta | Descrição |
|---|---|
| `settings` | Ler e escrever as definições do servidor (`McpSettingsManager`, alterações persistidas de imediato) |
| `get_task_result` | Consultar o resultado de tarefas longas (launch / build, etc.) |
| `list_executing_tasks` | Listar as tarefas longas em curso |
| `cleanup_tasks` | Limpar os registos de tarefas terminadas |

## 2. Ferramentas injetadas por plugins

Os plugins são injetados em `OnLoad` através de `PluginContext.RegisterTool`; ficam visíveis assim que o cliente se liga. O diretório de plugins é, por omissão, a pasta `plugins\` sob o diretório da assemblagem do anfitrião (pode ser substituído pela variável de ambiente `FORGEMIND_PLUGINS_DIR`, ver `ForgeMindServerHost.cs`). Cada pacote de plugin = DLL principal + `.manifest.json` com o mesmo nome (+ dependências); antes do carregamento são feitas verificações SHA-256 e de assinatura (`PluginIntegrityVerifier` / `PluginSigningKeys`) e verificação de autorização; em caso de nomes iguais, o último registado é ignorado (`PluginContext.cs`).

### ForgeMind.OfflineEngineKit (7)

| Ferramenta | Descrição |
|---|---|
| `engine` | Deteta a instalação do motor na máquina local e resolve a associação «projeto → motor». `action`: `list` (lista a localização de instalação, versão e identificador dos motores instalados), `is_installed` (verifica se o motor existe na máquina), `match` (resolve o `EngineAssociation` do `.uproject` para o motor instalado correspondente) |
| `project` | Deteta e valida o projeto. `action`: `check` (verifica se é um projeto válido do motor pretendido e localiza o `.uproject`), `analyze` (analisa a estrutura do projeto: tipo, módulos, plugins, plugins companheiros, código/assets), `validate` (verificação de integridade com pontuação de 0–100 e itens em falta) |
| `project_files` | **Regenera** a solução IDE e os ficheiros de projeto (através dos scripts do motor); demora de dezenas de segundos a alguns minutos |
| `switch_version` | Abre a caixa de diálogo oficial de comutação de versão do Unreal para alterar a versão de motor do projeto e reporta as alterações do `EngineAssociation` antes e depois |
| `launch` | Inicia o projeto. `configuration`: `development` / `debug` / `shipping`; `mode`: `editor` / `game`. `shipping` não suporta o modo editor; o modo game exige que o executável correspondente já exista em `Binaries\Win64` (se faltar, indica que é necessário compilar/empacotar primeiro); antes do arranque verifica se o projeto já está aberto no editor e recusa abrir de novo; a versão do motor é resolvida pelo `EngineAssociation` |
| `build` | Compila o projeto através do `Build.bat` do motor (`target` igual a `editor` usa o sufixo «nome do projeto + Editor», ou `game`; por omissão `editor`) |
| `editor` | Executa um editor em execução através da bridge do plugin companheiro; ações que não dependem de um editor online: `status` (se existe algum editor ligado), `list` (editores ligados e ações suportadas) |

Os parâmetros das ferramentas acima ficam em campos como `path` / `action`; o Schema consta de `GetParameterSchema()` no código-fonte de cada ferramenta (`OpenSource\ForgeMind.OfflineEngineKit\*Tool.cs`). As ações com risco estão sujeitas às permissões do `ServerPermissionChecker`.

### ForgeMind.Assets (1)

| Ferramenta | Descrição |
|---|---|
| `asset` | Leitura offline da estrutura de `.uasset` (nome, objetos, propriedades, grafos de blueprint, com suporte a consultas por grafo/propriedade) |

A implementação baseia-se em `UAsset\UAssetSerializer` / `BlueprintGraphReader`, etc. (`OpenSource\ForgeMind.Assets\`).

### ForgeMind.Knowledge (1)

| Ferramenta | Descrição |
|---|---|
| `knowledge` | Recuperação de conhecimento: consulta entradas de conhecimento do projeto / do motor (origens: fonte de pastas `FolderKnowledgeSource`, fonte de pacotes de índice SPK `IndexPackSource`) |

A implementação encontra-se em `OpenSource\ForgeMind.Knowledge\Knowledge\`.

### ForgeMind.Candela (1)

| Ferramenta | Descrição |
|---|---|
| `candela` | Ponto de entrada do modelo de tradução local Candela (apenas CPU): `inspect` reporta o pacote de modelo implantado, a dimensão do tokenizador e o kernel de CPU selecionado; `tokenize` codifica o texto com o tokenizador do pacote de modelo e valida a consistência do ciclo de ida e volta (requer `text`); `translate` traduz `text` de `sourceLang` para `targetLang` (requer um kernel de geração implantado) |

Parâmetros: `action` (obrigatório, `inspect` / `tokenize` / `translate`), `text`, `sourceLang`, `targetLang`, `packageDir` (opcional, substitui o diretório do pacote de modelo). A ferramenta lê apenas o diretório do pacote de modelo implantado junto ao plugin, **não descarrega modelos da rede**. A implementação consta de `OpenSource\ForgeMind.Candela\CandelaTool.cs`; o manifesto do plugin `ForgeMind.Candela.manifest.json` declara `capabilities: ["translate"]`, versão `0.1.0`.

## 3. Ferramentas da versão comercial (resumo)

A versão comercial pode acrescentar ferramentas de geração de assets por DSL e consultas associadas, injetadas por plugins comerciais; os nomes concretos das ferramentas, a API e as capacidades DSL regem-se pela documentação da versão comercial. O OpenSource não inclui ferramentas DSL.

## 4. Convenções de chamada das ferramentas

- Quando a chamada síncrona de uma ferramenta excede `commandTimeoutMs` (30000 ms por omissão), o anfitrião promove-a automaticamente a tarefa longa e devolve um ID de tarefa; usar `get_task_result` para obter o resultado por ID, `list_executing_tasks` para ver as tarefas em curso e `cleanup_tasks` para limpar registos (`Mcp\McpRequestHandler.cs`、`LongTaskManager.cs`).
- Em caso de falha, a ferramenta devolve a mensagem de falha de `ToolResult` (pode ser apresentada diretamente ao cliente).
- A descrição das ferramentas e o Schema dos parâmetros são exatamente o que se vê em `tools/list` do MCP, mantendo-se coerentes com o código-fonte.
