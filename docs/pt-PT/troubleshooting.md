# Resolução de problemas do ForgeMind

Problemas comuns e respetivas soluções (com base nos mecanismos reais do recorte público).

## 1. Falha de compilação

**Falha ao compilar todo o `ForgeMind.sln`**
O `ForgeMind.sln` atual apenas regista projetos de `OpenSource\` (anfitrião, Speedy, o trio Scan, EngineScanner, Candela, Candela.Core), de `tests\` (ForgeMindServerTest, PublicTests, SpkTool) e de `Tools\` (Website, série VideoCut, Wick, EngineSource), **sem referências a projetos Commercial**, pelo que «projeto comercial não encontrado» já não é motivo de falha. Se pretender apenas validar o anfitrião e a cadeia de ferramentas, compilar projeto a projeto conforme `contributing.md` §3 é mais rápido e permite isolar os erros de compilação num único projeto.
> Nota: a explicação em `contributing.md` de que «o sln contém referências a projetos comerciais e não deve ser compilado por inteiro» já não corresponde ao conteúdo atual do sln (esta verificação só corrigiu este ficheiro, sem alterar `contributing.md`).

**Falha de compilação do adaptador C++ do lado UE**
`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE` é um módulo C++ do UE, **não está no sln** e tem de ser compilado com o UBT / editor do UE 5.x; tratá-lo com `dotnet build` falhará inevitavelmente.

**O anfitrião continua sem ver as ferramentas depois de compilar o plugin**
- Os artefactos têm de ficar em `plugins\` dentro do diretório do processo do anfitrião: `plugins\<nome do pacote>\<nome do pacote>.dll` + `.manifest.json` com o mesmo nome + dependências (padrão de staging), ou então arrastar a DLL e o manifest com o mesmo nome diretamente para a raiz de `plugins\`;
- O carregamento **só varre um nível**: as DLL soltas na raiz de `plugins\` são carregadas e cada subdiretório direto de `plugins\` é carregado como um pacote de plugin completo, mas **as DLL em subdiretórios mais profundos dentro do pacote não são descobertas**;
- Ver o prefixo `[Plugins]` no log: `Plugin directory not found, skipping scan` / `contains no DLLs` são saltos normais de diretório; `Refusing to load ... manifest corrupt` / `PayloadHash does not match` / `signature could not be verified` são recusas da verificação de integridade; `Failed to load ...` é falha de carregamento de tipo ou dependência. No fim de cada varrimento é impresso `[Plugins] Scan complete: ... — N DLL(s), M plugin(s) loaded`, o que permite conferir o número efetivamente carregado; a falha de um pacote é apenas ignorada e não interrompe o anfitrião;
- Os plugins são carregados uma única vez no arranque do processo por `EnsurePluginsLoaded()`, **sem suporte a carregamento a quente**, pelo que o anfitrião tem de ser reiniciado após alterar um plugin.

## 2. Problemas de arranque do servidor

**Porta ocupada**
A escuta predefinida é `127.0.0.1:8765`; se estiver ocupada, surge `[ForgeMindServer] Cannot listen on port {port}: {message} (already in use?)` e o processo termina com código de saída 1.
Solução: mudar de porta, com prioridade `--port N` > variável de ambiente `FORGEMIND_PORT` > predefinição 8765; atualizar também o endereço no cliente.

**O cliente não liga / tools/list vazio ou apenas com ferramentas incorporadas**
- O log de arranque bem-sucedido é este par: `[ForgeMindServer] Listening on http://127.0.0.1:<port>/mcp` e `[ForgeMindServer] Server is ready and waiting for connections.`; sem estas duas linhas, o processo não arrancou (ou arrancou em modo stdio);
- O URL do cliente tem de ser `http://127.0.0.1:<port>/mcp` (JSON-RPC via `POST /mcp`, SSE via `GET /sse`, mensagens ascendentes via `POST /messages`);
- **Apenas 4 ferramentas (`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`) = plugins não carregados**, ver a secção anterior;
- Os clientes que só suportam semântica stdio devem arrancar o anfitrião com `--stdio` (por omissão passou a HTTP residente, deixando de arrancar um processo por cliente).

**Logs a contaminar o canal do protocolo e a impedir a análise pelo cliente**
Todos os logs do anfitrião são escritos em **stderr** (o stdout é dedicado ao JSON-RPC do MCP), o que é uma decisão de design intencional. Redirecionar os logs para stdout quebra diretamente as tramas do protocolo.

## 3. Problemas de ligação ao motor / bridge

**O editor está aberto, mas a ferramenta reporta «motor não ligado / bridge indisponível»**
- Confirmar que o plugin `ForgeMindForUE` está ativado no projeto (`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\`, módulo único Editor);
- O ficheiro de deteção é escrito pelo **anfitrião** em `%USERPROFILE%\.forgemind\bridge.json` (campos: `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`). O adaptador lê sempre deste caminho (o `ForgeMindBridgeClient.cpp` usa `FPaths::Combine(UserProfile, ".forgemind", "bridge.json")`); se o anfitrião nunca arrancou ou o ficheiro foi eliminado, o adaptador fica à espera indefinidamente;
- No arranque, o adaptador só imprime `Bridge client started - will connect to the ForgeMind host when it publishes bridge.json` e apenas se liga depois de o anfitrião arrancar; após quebra, reconecta com backoff exponencial (a partir de 1 s, duplicando, com limite de 60 s), na categoria de log `LogForgeMindBridge`;
- Logs comuns e respetivo significado:
  - `Connect to 127.0.0.1:<port> failed - error <code>`: o anfitrião não arrancou, ou o `bridge.json` aponta para um anfitrião antigo já terminado;
  - `Handshake failed - could not send auth frame` / `could not send handshake frame`: a ligação foi estabelecida mas a trama de autenticação inicial não foi enviada, normalmente por a porta estar ocupada por outro processo;
  - `Handshake failed - no reply from host within 10s`: o token não corresponde ao de `bridge.json` (ou há um ficheiro antigo residual); eliminar `bridge.json` para que o anfitrião o reescreva e reiniciar ambos os lados;
- Com dois anfitriões na mesma máquina: o que arranca depois deteta que o `pid` em `bridge.json` ainda está ativo e **salta o arranque da bridge**, pelo que só o primeiro consegue ligar-se ao editor.

**`launch` / `build` ficam bloqueados**
Estas duas ferramentas submetem tarefas longas e devolvem um identificador de tarefa em vez do resultado: usar `get_task_result` para obter o resultado, `list_executing_tasks` para ver a fila e `cleanup_tasks` para limpar registos. A compilação no editor pode demorar vários minutos, pelo que é preciso confirmar que a tarefa continua na fila antes de a considerar avariada.

## 4. Problemas de teste

**Falha da pré-compilação do `ForgeMindServerTest`**
No arranque compila primeiro o **anfitrião** e depois cada projeto de plugin, fazendo staging para `<diretório de saída do anfitrião>\plugins\<nome do plugin>\` (o diretório de destino é limpo primeiro para evitar o carregamento repetido de DLL antigas); qualquer passo que falhe termina de imediato com retorno 1, sem executar um único caso. O critério de identificação de plugins é «o diretório contém `*.manifest.json`». Se a CI garantir artefactos recentes, pode acrescentar-se `--NoBuild` para saltar toda a pré-compilação.

**Logs / saída dos testes não encontrados**
O diretório de execução está fixado em `d:\ForgeMind\TestRuns\<yyyyMMdd_HHmm>\` (o log `test.log` e a gravação do IR de cada caso ficam aí). **Numa máquina sem unidade D ou com a unidade D não gravável, este passo falha diretamente**, sendo necessário alterar a constante do diretório de execução no código-fonte ou ajustar a letra da unidade.

**Interrupção por fail-fast dos testes**
Os casos são agrupados por Group e executados por ordem crescente de Order dentro do grupo, parando o grupo no primeiro erro. `launch editor` (Order=0) e `close editor` (Order=int.MaxValue) têm a marca `MustRun` e são executados mesmo com filtro por caso único, garantindo que o editor é aberto e fechado corretamente. Após a correção, voltar a executar o grupo com `ForgeMindServerTest.exe --Test <group>`.

**Os testes dependem do editor / projeto de exemplo**
Os casos em `Task\UE5_0\` requerem o editor UE e a sessão; os casos de puro processamento de dados (SPK / varrimento) correm em `ForgeMind.PublicTests`, sem dependência do editor.

## 5. Problemas de dados / assets

**Falha de leitura com `asset`**
A tabela de versões para leitura offline de `.uasset` está em `ForgeMind.Assets\UAsset\UAssetVersions.cs`; se a versão não constar da tabela, a análise falha, sendo necessário atualizar a ferramenta ou usar assets exportados por uma versão de motor compatível. No lado open source, o `read_ir` da ferramenta `asset` só consegue ler IR já existente.

**`.spk` não carrega**
- O `ForgeMind.EngineScanner` **não aceita argumentos de linha de comandos**: procura `*.sln` a partir do seu próprio diretório para localizar a raiz do repositório, procura depois no repositório o ficheiro marcador `engine.spk.log` e escreve (ou sobrepõe) `engine.spk` no **diretório onde está o marcador**; se não encontrar o marcador, escreve `no 'engine.spk.log' found under ...` e devolve 1. Por isso «indicar manualmente o caminho de saída» não é viável, e mover a árvore de diretórios provoca falha;
- Antes de escrever, o ficheiro antigo com o mesmo nome é eliminado, evitando a mistura de entradas antigas e novas;
- O CRC é garantido pelo Crc32 do `Speedy`; um pacote truncado ou adulterado falha a verificação.

## 6. Outros

**Como ativar os logs**
O `LogManager` (`OpenSource\ForgeMindServer\Compat\Log.cs`) escreve todas as saídas em stderr; o nome de categoria assume por omissão o nome do tipo do chamador (`GetLogger<T>()`), e o texto da mensagem já incorpora prefixos como `[ForgeMindServer]` / `[Bridge]` / `[Plugins]` para distinguir módulos; quando é necessário gravar em disco, usa-se `LogManager.Instance.AddSink(...)` para ligar um sink personalizado (o anfitrião de teste usa precisamente um logger de ficheiro para escrever `test.log`). Os logs do lado da bridge aparecem na saída `LogForgeMindBridge` do editor UE.

**A ferramenta `candela` reporta modelo em falta**
A mensagem tem a forma `No Candela model package is deployed - expected <manifest> in one of: Candela/, Models/Candela/ next to the plugin, or the CANDELA_MODEL_DIR directory`. O modelo **não é descarregado pela rede**: o pacote tem de ser colocado manualmente, ou `CANDELA_MODEL_DIR` apontado ao diretório do modelo (prioridade: parâmetro da ferramenta `DirOverride` > `CANDELA_MODEL_DIR` > diretório junto ao plugin).

**Questões sobre capacidades comerciais**
Para questões de sintaxe DSL, licenciamento e License, contactar o distribuidor; a versão OpenSource não interpreta licenças e não tem barreiras de permissão, com capacidades fixas e abertas (ver `security.md`).
