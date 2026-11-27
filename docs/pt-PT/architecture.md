# Arquitetura do ForgeMind

O ForgeMind é uma **plataforma de controlo de motores de jogo com o MCP como interface**: o servidor (anfitrião) expõe ferramentas aos clientes de IA através do protocolo MCP, e as capacidades das ferramentas são maioritariamente injetadas por plugins; do lado do motor, um plugin adaptador assume as operações através de uma bridge TCP local. O UE é a implementação atual e a capacidade da plataforma é extensível a outros motores. Este documento descreve o código visível no **recorte público**; as capacidades comerciais são apenas resumidas no §7.

## 1. Visão geral

```
┌─────────────┐   MCP(HTTP/stdio)   ┌──────────────────────┐
│ AI 客户端     │ ◄────────────────► │ ForgeMindServer(宿主)  │
└─────────────┘                     │  • 内置工具 ×4         │
                                    │  • PluginLoader       │
                                    │  • TCP 桥服务器         │
                                    │  • 引擎注册表           │
                                    └──────────┬───────────┘
                                               │ 本地 TCP 桥（4 字节长度 + JSON 信封）
                                    ┌──────────▼───────────┐
                                    │ UE 适配器插件          │
                                    │ (ForgeMindForUE)      │
                                    └──────────────────────┘
```

- **Anfitrião** (`OpenSource\ForgeMindServer`): o próprio servidor MCP, com 4 ferramentas incorporadas + carregamento de plugins + bridge TCP local + registo de motores.
- **Plugins** (`OpenSource\ForgeMind.OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`): cada um implementa `IPlugin` (as classes de entrada são, respetivamente, `OfflineEngineKitPlugin`, `AssetsPlugin`, `KnowledgePlugin`, `CandelaPlugin`, `EngineScannerPlugin`) e injeta ferramentas através de `RegisterTool`; o anfitrião incorpora apenas o conjunto mínimo de ferramentas. **Nem todos os plugins registam ferramentas** — o `EngineScanner` regista um fornecedor de dados de varrimento (ver §4).
- **Bibliotecas partilhadas** (`OpenSource\ForgeMind.Candela.Core` / `Scan.Abstractions` / `Scan` / `Scan.Unreal` / `Speedy`): bibliotecas públicas referenciadas pelos plugins, implantadas com eles e não carregadas como plugins independentes.
- **Adaptador de motor** (`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE`): plugin C++ dentro do editor que, como cliente da bridge, implementa as capacidades do lado do motor.
- **Varrimento / empacotamento** (`ForgeMind.Scan.Abstractions`, `ForgeMind.Scan`, `ForgeMind.Scan.Unreal`, `ForgeMind.Speedy`, `ForgeMind.EngineScanner`): fornecem indexação e empacotamento SPK para as capacidades offline do motor.
- **Projeto de exemplo** (`UEProject\ForgeMind_5_0\ForgeMind_5_0`): para testes e depuração conjunta.
- **Cadeia de ferramentas** (`Tools\`): `EngineSource` (índice do código-fonte do motor), `Website` (gerador do sítio oficial), `Wick` (treinador do modelo Candela, sem argumentos de linha de comandos, com caminhos e hiperparâmetros totalmente fixados em `WickConfig`), `VideoCut` (ferramenta de processamento de vídeo independente, com o seu próprio `VideoCut.sln`, FFmpeg e servidor MCP, que não faz parte do runtime do anfitrião deste repositório); nenhuma delas participa no runtime do anfitrião.

## 2. Anfitrião (ForgeMindServer)

- **Ponto de entrada**: o `Program.cs` é executado, por omissão, como serviço HTTP residente em `127.0.0.1:8765` (Streamable HTTP + SSE compatível); `--stdio` alterna para o modo spawn-per-client; a porta é substituída por `--port` / `FORGEMIND_PORT`.
- **Ferramentas incorporadas** (tabela de ferramentas de `ForgeMindServerHost`, apenas 4):
  - `settings` (`SettingsTool`, leitura/escrita de definições, persistidas em `%USERPROFILE%\.forgemind\settings.json`);
  - `get_task_result` / `list_executing_tasks` / `cleanup_tasks` (consulta e limpeza de tarefas longas fornecidas pelo `LongTaskManager`).
- **Carregamento de plugins**: o `PluginLoader` varre `plugins\` (por omissão `<diretório do anfitrião>\plugins\`, substituível por `FORGEMIND_PLUGINS_DIR`) e injeta, através de `PluginContext`, a tabela de ferramentas, o registo de motores e a bridge; o `OnLoad` do plugin chama `RegisterTool` para injetar ferramentas. **A organização é determinada por `EnsurePluginsLoaded()`, e o próprio `PluginLoader` só reconhece o nível superior de um único diretório**: primeiro varre o diretório raiz `plugins\` (DLL soltas podem ser simplesmente arrastadas para lá) e depois trata **cada subdiretório de `plugins\` como um pacote de plugin** (DLL principal + manifest com o mesmo nome + dependências), carregando-os um a um; dentro do pacote não há recursão adicional. O carregamento **não** é desencadeado no primeiro acesso à tabela de ferramentas: o `Program.cs` chama explicitamente `ForgeMindServerHost.EnsurePluginsLoaded()` antes de iniciar o serviço (o comentário é explícito: «faltando este passo, o cliente só verá as ferramentas incorporadas»); a falha de um pacote é apenas ignorada (prefixo de log `[Plugins]`) e não afeta o anfitrião.
- **Registo de motores**: o `EngineRegistry` enumera os motores da máquina no arranque (o `UnrealEngineLocator` lê primeiro o `LauncherInstalled.dat` do Epic Launcher e recorre depois às compilações a partir do código-fonte) e injeta o instantâneo apenas para leitura nos plugins.
- **Servidor de bridge TCP**: `ForgeMindServerBridgeServer`, que atribui dinamicamente uma porta de loopback e escreve a informação de deteção em `%USERPROFILE%\.forgemind\bridge.json`; se outro anfitrião já detiver a bridge, apenas emite um aviso e não inicia a bridge (ver §5).

## 3. Plugins e injeção de ferramentas

| Plugin | Ferramentas fornecidas | Responsabilidade |
|---|---|---|
| `ForgeMind.OfflineEngineKit` | `engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` | Gestão do motor e do projeto, arranque/compilação/operações no editor |
| `ForgeMind.Assets` | `asset` | Leitura offline de `.uasset`: `UAssetSerializer` → `UAssetPackage`, com leitura/escrita de baixo nível em `UAssetReader` / `UAssetWriter` (`UAsset\UAssetArchive.cs`) e grafos de blueprint em `BlueprintGraphReader`; as ações incluem `info` / `imports` / `exports` / `properties` / `graph` / `read_ir` |
| `ForgeMind.Knowledge` | `knowledge` | Recuperação de conhecimento: as duas implementações de `IKnowledgeSource`, `FolderKnowledgeSource` (fonte de pastas) e `IndexPackSource` (fonte de pacotes de índice), são consultadas de forma unificada pelo `KnowledgeStore` |
| `ForgeMind.Candela` | `candela` | Ponto de entrada do modelo de tradução local em CPU: `inspect` (reporta o pacote de modelo implantado, a dimensão do vocabulário e o kernel de CPU selecionado) / `tokenize` / `translate`; o pacote de modelo tem de ser implantado localmente, **sem descarregamento pela rede** (o `Candela.Core` fornece o tokenizador BPE, o armazenamento de corpus, o formato do pacote de modelo e a deteção de características da CPU) |
| `ForgeMind.EngineScanner` | (não regista qualquer ferramenta) | Tem como interface principal a linha de comandos (`Program`): enumerar motores → varrimento com `UnrealScanner` → escrever `.spk`; como plugin, regista apenas o fornecedor de dados de varrimento `ScanIndexDataProvider`, ficando a implementação do varrimento fechada nessa assemblagem |

O recorte open source totaliza **14 ferramentas MCP**: 4 incorporadas no anfitrião + 10 injetadas por plugins (OfflineEngineKit 7, Assets 1, Knowledge 1, Candela 1). O número de plugins depende da implantação efetiva em `plugins\`.

O anfitrião e os plugins interagem através do contrato `ITool` (`Compat\ITool.cs`): nome / descrição / Schema de parâmetros / `Execute` que devolve `ToolResult`. O `ForgeMindServerTest` também invoca as ferramentas diretamente com base no mesmo `ITool` (sem passar pelo protocolo MCP) para validar o comportamento.

## 4. Varrimento e SPK (base das capacidades offline)

- `ForgeMind.Scan.Abstractions`: abstrações `IScanner` / `IScanDataProvider` / `ScanEntry` / `ScanManifest` / `ScanSignatures` / `ScanData`, entre outras, e a camada de agendamento `ScanDataProviderRegistry` (registo) e `ChainScanDataProvider` (cadeia de fornecedores: perguntar por **ordem inversa** à de registo, ou seja, o primeiro registado é o último a ser questionado; só se pergunta ao seguinte quando o atual não tem resposta, parando no primeiro acerto, sem fusão nem deduplicação; `EnqueueScan` é uma operação de escrita, difundida a todos os fornecedores).
- `ForgeMind.Scan.Unreal`: `UnrealScanner` + `DocumentEngine` (`Ue5DocumentEngine`, `HeaderScanner`, `RulesCompiler`, `UAssetScanner`, `ScanIndexStore`, etc.) — convertem cabeçalhos do UE, ficheiros de regras e assets de blueprint em índices de varrimento. O `ScanIndexStore` (`Current`, único no processo) **existe apenas em memória e não é gravado em disco**: consultas e criação de sessões apenas adicionam o caminho do projeto à fila de varrimento (idempotente), consumida por uma thread dedicada, e as consultas em modo permissivo enquanto o índice não está pronto; um novo varrimento descarta e reconstrói tudo de acordo com «um caminho raiz = um âmbito», não sendo incremental. **Não é equivalente ao antigo ScanCache** — o fluxo atual já não utiliza o pré-carregamento nem as caches dispersas do ScanCache.
- `ForgeMind.Scan`: `ScanPackLoader` (`FromFile` / `FromStream` / `*VersionScoped`), `ScanPackReader`, `SpkScanDataProvider`, `SimpleScanTarget` — leem os pacotes de varrimento e expõem-nos ao contrato unificado por âmbito de versão.
- `ForgeMind.Speedy`: o `SpeedyPack` fornece um formato de empacotamento de alto desempenho (`FilePackReader` / `IPackReader` / `IPackWriter` / `IPackTransaction`, com implementações internas de CRC (`Internal\Crc32`), mapeamento de diretórios e diário de escrita prévia `WriteAheadLog`).
- **Três origens de dados de varrimento**: no `ScanDataProviderRegistry` registam-se, por ordem, `BridgeScanDataProvider` (do lado do anfitrião, pede dados ao adaptador de motor ligado, `ForgeMindServer\Abstractions\`), `ScanIndexDataProvider` (registado quando o plugin `EngineScanner` é carregado, lê o `ScanIndexStore` no processo) e, conforme necessário, `SpkScanDataProvider` (lê `.spk`). As ferramentas (como `knowledge` e as consultas DSL) dependem apenas do contrato e não tocam diretamente no módulo de varrimento.
- Forma de utilização: o `ForgeMind.EngineScanner` **não aceita argumentos de linha de comandos** — procura `*.sln` a partir do seu próprio diretório para localizar a raiz do repositório, procura depois no repositório o ficheiro marcador `engine.spk.log` e escreve (sobrepondo) `engine.spk` no diretório onde está o marcador; se não encontrar o marcador, termina com erro. O marcador é a âncora do diretório (o próprio bundle pode ser apagado e regenerado), pelo que não deve ser movido nem eliminado. O empacotamento é feito diretamente pelo `Program.ScanToSpk` com o `SpeedyPack` (apagando primeiro o ficheiro antigo com o mesmo nome), **deixando de existir a classe autónoma `ScanResultPacker`** (o comentário no `csproj` é um resquício histórico).

## 5. Protocolo de bridge e adaptação ao motor

- Bridge: TCP local, com mensagens compostas por prefixo de 4 bytes com o comprimento + envelope JSON (`BridgeMessage` / `BridgeSession` / `FrameCodec`). O adaptador lê primeiro `%USERPROFILE%\.forgemind\bridge.json` para deteção e autenticação e só depois liga → handshake → ciclo de mensagens.
- **Transporte**: liga-se apenas a `127.0.0.1`, com porta atribuída dinamicamente pelo sistema (**não** é uma porta fixa; a porta `8765` do MCP HTTP não tem relação com a bridge). Os campos do ficheiro de deteção `bridge.json` são `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`.
- **Proteção de anfitrião único**: antes de iniciar a bridge lê-se o `pid` de `bridge.json`; se já existir outro anfitrião ativo, apenas se emite o aviso `[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup` e não se inicia a bridge (o serviço MCP HTTP continua disponível).
- **Autenticação**: a primeira trama TCP tem de ser a trama de handshake com `token`; depois, cada pedido tem de levar `rt` (token do pedido), retirado do conjunto de 20 tokens obtido ao decifrar `reserve2`; fora desse conjunto, é rejeitado (`[Bridge] Rejecting connection: bad or missing auth` / `handshake expected`).
- **Cifra e ofuscação**: `reserve1` = hora do primeiro arranque (`yyyyMMddHHmmss`) cifrada com AES-128-CBC/PKCS7 e depois codificada em Base64; `reserve2` = JSON dos 20 tokens de pedido, igualmente cifrado; `reserve3` guarda a **própria chave AES em texto simples** (derivada dos primeiros 16 bytes do SHA-256 do identificador da máquina, constante nesta máquina, permitindo voltar a derivar `reserve1` mesmo depois de eliminar o ficheiro de deteção). Assim, este ficheiro não é um canal confidencial: a fronteira de segurança depende da ligação ao loopback e das permissões do sistema de ficheiros.
- **Tramas e sessões**: o limite `MaxFrameBytes` do `FrameCodec` é 16 MB e a trama completa não é cifrada; uma sessão sem atividade durante 90 s é descartada (`SessionTimeout`, log `[Bridge] Dropping silent session`).
- O lado do servidor invoca a implementação do adaptador pelo nome do comando; do lado do UE, a thread do cliente da bridge recebe os pacotes e o plugin usa `FTSTicker` para o polling (`ForgeMindForUE.cpp`, `ForgeMindScreenCapture.cpp`).
- O adaptador de motor (lado UE) encontra-se em `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\Source\ForgeMindForUE\`: **um único módulo `Type: Editor`** (`LoadingPhase: Default`). O cliente central é `ForgeMindBridgeClient`, dividido por capacidade em `ForgeMindBridgeClient_AssetIR` / `_BlueprintGraph` / `_BlueprintVars` / `_BlueprintComponent` / `_BlueprintFunctionGraph` / `_BlueprintComment` / `_BlueprintAsset` / `_WidgetChildren` / `_EventDispatcher` / `_ScreenOutput` / `_Screenshot`, além de `IR\` (construção de IR de blueprint), `ForgeMindGraphLayout`, `ForgeMindGraphCommands`, `ForgeMindWireStyleRendering`, `ForgeMindMaterialCompareExpressions`, `ForgeMindLogCapture`, `ForgeMindScreenCapture` e `ForgeMindAboutWindow`. A categoria de log é `LogForgeMindBridge` e, após quebra, a reconexão é feita com backoff exponencial (a partir de 1 s, duplicando, com limite de 60 s). O projeto UE de exemplo é `ForgeMind_5_0`.
- Para acrescentar um motor basta implementar um cliente de bridge e um processador de comandos isomorfos (ver `development-guide.md` §4), sem alterações no anfitrião nem nos plugins.

## 6. Autorização e segurança (parte pública)

- Autorização por omissão: `OpenAuthorizationService` (`Authorization\Open\`) — capacidade universal de comunidade, que autoriza qualquer capability, **sem interpretar ficheiros de licença**; `ForgeMindServerHost.Authorization` é o único ponto de autorização do anfitrião e pode ser substituído por uma implementação comercial através do ServiceOverride do Manifest.
- Integridade dos plugins: `PluginIntegrityVerifier.Verify` é uma cadeia de duas camadas — bytes da DLL → SHA-256 (comparação com `PayloadHash`) → assinatura (`Signature`, cujos dados abrangem os campos de identidade do manifest + PayloadHash, pelo que ModuleId / PublisherId / Version / Capabilities não podem ser alterados isoladamente). O resultado tem quatro estados: `Trusted` / `Development` / `IntegrityMismatch` / `SignatureInvalid`.
  - Autorizado: `Trusted` (assinatura validada), `Development` (sem Manifest ou sem assinatura, confiança aberta, apenas registo em log);
  - Recusado: `IntegrityMismatch` (pacote oficial alterado), `SignatureInvalid` (nenhuma chave pública de confiança valida a assinatura), log `[Plugins] Refusing to load ...`.
- Chaves públicas de confiança: `plugin-signing-trusted.keys` (junto ao executável do anfitrião), com uma chave pública RSA em DER codificada em Base64 por linha, ignorando linhas iniciadas por `#` e linhas vazias; este ficheiro não é versionado e é colocado pelo processo de distribuição oficial. **Quando o ficheiro não existe ou está vazio, todos os plugins passam como `Development` e a verificação de assinatura é efetivamente ignorada** (o algoritmo é RSA PKCS#1 v1.5 + SHA-256).
- ServiceOverride: só é aplicado se declarado no manifest e se passar a verificação de integridade; substituir `IAuthorizationService` exige simultaneamente «constar de `SecurityOverrideAllowlist` (atualmente apenas `ForgeMind.Authorization.Commercial`)» e «integridade `Trusted`» — um plugin não assinado que apenas falsifique o ModuleId é recusado; após a aplicação, se o `OnLoad` falhar, a substituição já efetiva é revertida.
- Permissões do lado das ferramentas: no recorte open source, o `ServerPermissionChecker.RequirePermission` de todos os plugins devolve sempre `null` (sem interceção), ficando o limite efetivo determinado pela validação de parâmetros/caminhos do próprio `ITool` e pela forma de implantação «anfitrião + plugins no mesmo processo, bridge apenas em loopback»; numa implantação comercial, a decisão é assumida pelo `IAuthorizationService`.
- Autenticação da bridge: o adaptador tem de ler as credenciais locais de `bridge.json` para concluir o handshake (ver §5 e `security.md`).

## 7. Capacidades comerciais (resumo)

- **Linguagem DSL e tradutores de domínio** (código fechado): capacidade comercial de gerar assets do motor a partir de texto legível por humanos. O recorte público contém apenas a camada de framework do DSL (as interfaces e registos `ParserFactory`, `ITranslator`, `TranslatorRegistry`, `IIrConverter`, `IrConverterRegistry`, `DiagnosticReporter`, etc. em `ForgeMindServer\DSL\`); a sintaxe concreta, os tradutores de domínio e as regras de IR são fornecidos pelo módulo comercial e não constam do recorte. O lado open source só oferece o ponto de entrada de **leitura** do IR: a ação `read_ir` da ferramenta `asset` (níveis `summary` / `graph` / `full`) e o diretório `IR\` do adaptador UE, responsáveis por produzir o IR de blueprint.
- **Sistema de licenciamento comercial** (código fechado): inclui emissão, verificação e serviço de licenças, além de capacidade opcional de vinculação ao ambiente. A implementação concreta, o algoritmo de assinatura, o formato dos ficheiros de licença e a lógica do servidor não fazem parte do recorte público; externamente apresenta-se apenas como «fornece capacidades adicionais».

> A versão OpenSource fornece todo o conjunto de ferramentas open source e as capacidades de bridge; a versão Commercial acrescenta capacidades comerciais sobre o mesmo anfitrião, mecanismo de plugins e protocolo de bridge (geração de assets por DSL, licenciamento comercial e suporte empresarial).

## 8. Tabela de fronteiras de capacidade

| Capacidade | Titularidade |
|---|---|
| MCP / ForgeMindServer | OpenSource ✅ |
| OfflineEngineKit | OpenSource ✅ |
| Assets | OpenSource ✅ |
| Knowledge | OpenSource ✅ |
| Candela (modelo de tradução local em CPU, pacote de modelo a implantar pelo utilizador) | OpenSource ✅ |
| Candela.Core (tokenizador / corpus / formato do pacote de modelo / deteção de CPU) | OpenSource ✅ |
| Scan / SPK | OpenSource ✅ |
| EngineScanner | OpenSource ✅ |
| Speedy | OpenSource ✅ |
| Interfaces de extensão DSL | OpenSource ✅ |
| DSL Parser | Commercial 🔒 |
| DSL Translator | Commercial 🔒 |
| Regras de IR | Commercial 🔒 |
| DSL Asset Generator | Commercial 🔒 |
| IAuthorizationService | OpenSource ✅ |
| Implementação do licenciamento comercial | Commercial 🔒 |
| License Generator | Commercial 🔒 |
| License Server | Commercial 🔒 |
| Chave privada / sistema de emissão | Commercial 🔒 |
| Detalhes internos do protocolo de licenciamento | Commercial 🔒 |
