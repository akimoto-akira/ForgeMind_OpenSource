# Guia de desenvolvimento do ForgeMind

Para programadores que pretendem estender o ForgeMind: como compilar, depurar, acrescentar ferramentas MCP, acrescentar adaptadores de motor e executar testes. Este documento baseia-se no código real do **recorte público** (`OpenSource\`, `UEProject\`, `tests\`).

## 1. Visão geral do projeto

| Projeto | Responsabilidade |
|---|---|
| `OpenSource\ForgeMindServer` | Anfitrião do servidor MCP: 4 ferramentas incorporadas, arranque da bridge TCP, carregamento de plugins |
| `OpenSource\ForgeMind.OfflineEngineKit` | Plugin: ferramentas engine / project / project_files / switch_version / launch / build / editor |
| `OpenSource\ForgeMind.Assets` | Plugin: ferramenta asset (leitura offline de `.uasset`) |
| `OpenSource\ForgeMind.Knowledge` | Plugin: ferramenta knowledge (recuperação de conhecimento) |
| `OpenSource\ForgeMind.Candela` | Plugin: ferramenta candela (modelo de tradução local Candela, apenas CPU; inspect / tokenize / translate) |
| `OpenSource\ForgeMind.Candela.Core` | Biblioteca partilhada: tokenizador BPE, armazenamento de corpus, formato do pacote de modelo, deteção de características da CPU (referenciada pelo plugin Candela e pelo treinador `Tools/Wick`) |
| `OpenSource\ForgeMind.EngineScanner` | Varrimento por linha de comandos: enumerar motores e empacotar `.spk` |
| `OpenSource\ForgeMind.Scan` / `.Scan.Abstractions` / `.Scan.Unreal` | Índice de varrimento: abstrações, empacotamento, implementação UE (DocumentEngine) |
| `OpenSource\ForgeMind.Speedy` | Formato de empacotamento SPK (ficheiro de pacote de alto desempenho) |
| `tests\ForgeMind.PublicTests` | Testes unitários públicos (sem dependência do motor) |
| `tests\ForgeMind.SpkTool` | Linha de comandos de leitura SPK / consulta de classes e funções / arbitragem de resolução de nomes / dump offline DSL→IR (referencia `Commercial\ForgeMind.Dsl`, projeto comercial ausente no recorte público, pelo que não pode ser compilado de forma autónoma) |
| `tests\ForgeMindServerTest` | Testes de integração do servidor (requer o editor UE) |
| `UEProject\ForgeMind_5_0` | Projeto UE de exemplo (5.0–5.9) |

## 2. Compilação

```powershell
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# 插件与库项目：见 contributing.md §3（不要直接构建整个 ForgeMind.sln，其含商业项目引用）
```

- Ponto de entrada do anfitrião: `OpenSource\ForgeMindServer\Program.cs` (HTTP residente por omissão em `127.0.0.1:8765`, alternado por `--stdio`, porta substituível por `--port` / `FORGEMIND_PORT`).
- Log: `LogManager`; as ferramentas devolvem `ToolResult` (sucesso / falha com mensagem).

## 3. Mecanismo de plugins e novas ferramentas MCP

O anfitrião incorpora apenas 4 ferramentas: `settings`, `get_task_result`, `list_executing_tasks`, `cleanup_tasks`. As restantes ferramentas são injetadas por **plugins no diretório plugins**:

- Diretório de plugins: `<diretório do anfitrião>\plugins\` (substituível pela variável de ambiente `FORGEMIND_PLUGINS_DIR`).
- Organização do pacote de plugin: `plugins\<nome do plugin>\` com a DLL principal + `.manifest.json` com o mesmo nome + dependências; também se suportam DLL soltas no diretório raiz (drop-in manual).
- O `PluginLoader` do anfitrião varre os plugins → injeta através de `PluginContext` (tabela de ferramentas, registo de motores, bridge) → o `OnLoad` do plugin chama `RegisterTool` para registar ferramentas.
- Integridade dos plugins: `PluginIntegrityVerifier` / `PluginSigningKeys` são responsáveis pela verificação do manifesto e da assinatura dos plugins; os plugins de confiança podem estender serviços através de ServiceOverride (ver §7).

Acrescentar uma ferramenta MCP:

1. Implementar o contrato `ITool` (`OpenSource\ForgeMindServer\Compat\ITool.cs`):
   - `Name` / `DisplayName`: nome e nome de apresentação da ferramenta;
   - `Description`: descrição destinada ao cliente de IA;
   - `GetParameterSchema()`: declaração de parâmetros ao estilo JSON Schema;
   - `Execute(Guid callerId, Dictionary<string, object> parameters)`: devolve `ToolResult`.
2. Criar um novo projeto de plugin (ou juntar-se a um plugin existente, como o OfflineEngineKit), escrever a implementação de `IPlugin` e chamar `RegisterTool` no `OnLoad`.
3. Colocar no mesmo diretório um `.manifest.json` com o mesmo nome (descrição do plugin / declaração de dependências).
4. Quando forem necessárias capacidades do lado do motor, enviar por comando de bridge e implementar o processador de comandos no adaptador (ver §5).
5. Escrever os casos de teste (§6) e atualizar `tools-reference.md`.

## 4. Como acrescentar um adaptador de motor

O ForgeMind assume a lógica específica de cada motor através de «adaptadores»; um novo motor segue o mesmo protocolo de bridge (prefixo de 4 bytes com o comprimento + envelope JSON, ver `api-reference.md`):

1. Implementar o cliente da bridge: ler `%USERPROFILE%\.forgemind\bridge.json` para deteção e autenticação, ligar → handshake → ciclo de mensagens.
2. Registar processadores em lista branca por nome de comando; todos os comandos são executados na thread principal do motor (a game thread no UE).
3. Implementar as capacidades do lado do motor (leitura/escrita de assets, operações de projeto, etc.), mapeando-as para os retornos das ferramentas do servidor.
4. Acrescentar casos de teste e documentação para esse motor.

A primeira implementação atual é o adaptador UE `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\` (plugin de módulo Editor, cliente de bridge + aplicador de IR).

## 5. Comandos de bridge do lado do motor (implementação UE atual)

- No lado do adaptador, o plugin `ForgeMindForUE` contém o cliente de bridge; os processadores de comandos executam-se na game thread.
- As operações ao nível do asset podem reutilizar os processadores de domínio IR do plugin, evitando reimplementar a lógica do editor.
- Depuração: categoria `LogForgeMindBridge` no log do editor UE; reconexão com backoff exponencial após quebra.

## 6. Execução de testes

### Testes unitários públicos (sem editor)

```powershell
dotnet run --project tests\ForgeMind.PublicTests\ForgeMind.PublicTests.csproj
```

Cobrem o ciclo de empacotamento SPK, SPK multi-versão, fornecedores de dados de varrimento, etc. (`EmbeddedSpkTests` / `ScanPackRoundTripTests` / `SpkMultiVersionTests` / `SpkScanDataProviderTests`).

### Testes de integração do servidor (requer editor UE + projeto de exemplo)

```powershell
# 默认：预构建宿主与插件并 staging 到 plugins 目录，然后启动宿主加载插件，反射执行全部 ITestCase
ForgeMindServerTest.exe

# 过滤：按组 + 顺序
ForgeMindServerTest.exe [group] [order]          # 或 --Test [group] [order]
# 跳过预构建
ForgeMindServerTest.exe --NoBuild
```

Mecanismo:

- Pré-compilação: compila primeiro `ForgeMindServer.csproj`, descobre depois os projetos de plugin nos diretórios `ForgeMind.*` com `.manifest.json` do mesmo nome, compila-os um a um e faz staging para `<diretório de entrada>\plugins\<nome do plugin>\`.
- Execução: descobre por reflexão os `ITestCase`, ordena por `Group` / `Order` e aplica **fail-fast**; «iniciar editor / fechar editor» também são casos normais (`Order=0` para iniciar, `Order=int.MaxValue` para fechar) e o grupo partilha a sessão.
- Os casos chamam as ferramentas diretamente através de `ITool.Execute` (sem o protocolo MCP); internamente, a ferramenta comunica com o UE através da bridge.
- Saída: no fim da execução é emitido um relatório JSON e um resumo legível (o diretório de saída é indicado no resultado da execução).
- Assets de teste: mais de 30 ficheiros `Blueprint_*_Tests.cs` em `Task\UE5_0\` (vários domínios de blueprint: variáveis / funções / eventos / materiais / macros / interfaces, etc.) + `Task\Base\Engine_List_Tests.cs`; o `BlueprintTestHelper` encapsula comandos de bridge, distribuição de texto e comparação de instantâneos de IR (para evitar alterações acidentais).

> Nota: os casos de teste que envolvem «caminho de texto (DSL)» dependem da capacidade comercial de DSL; os testes de integração do recorte público baseiam-se sobretudo no caminho de comandos da bridge, prevalecendo os casos reais em `Task\` dentro do recorte.

## 7. Licenciamento e capacidades comerciais (resumo)

- Por omissão, `OpenAuthorizationService` (`ForgeMindServer\Authorization\Open\`): capacidade fixa de comunidade, que não interpreta qualquer ficheiro de licença.
- O licenciamento comercial substitui a implementação de `IAuthorizationService` através do ServiceOverride do Manifest do plugin (`ApplyServiceOverride` no anfitrião). O recorte público não inclui esse plugin comercial, mantendo apenas o mecanismo de substituição (o anfitrião não conhece o conceito de «comercial», substituindo apenas por tipo abstrato).

## 8. Normas de codificação

- O comentário de cabeçalho inclui o identificador de licença SPDX e a declaração de direitos de autor (Apache-2.0).
- Não referenciar módulos comerciais; os novos plugins respeitam a fronteira do recorte descrita em `contributing.md`.
