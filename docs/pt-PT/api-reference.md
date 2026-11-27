# Referência da API do ForgeMind

Este documento descreve a parte pública das interfaces externas do ForgeMind: acesso pelo protocolo MCP, protocolo de bridge, contratos das ferramentas e mecanismo de tarefas longas. As capacidades comerciais (DSL) são apenas resumidas no §6.

## 1. Acesso MCP

- **Modo HTTP** (por omissão): `http://127.0.0.1:8765/mcp`, Streamable HTTP (pedidos `POST /mcp`, encerramento de sessão com `DELETE /mcp`), mantendo ainda o caminho de compatibilidade HTTP+SSE antigo (`GET /sse`, com `GET /mcp` como alternativa SSE). O processo anfitrião é residente e uma ligação pode abranger várias sessões de clientes.
- **Modo stdio**: `ForgeMindServer.exe --stdio`, JSON-RPC 2.0 delimitado por mudança de linha, spawn-per-client (`Mcp\McpStdioServer.cs`).
- Prioridade da porta: `--port N` > variável de ambiente `FORGEMIND_PORT` > predefinição `8765` (`Program.cs`). O endereço de escuta é fixo em `127.0.0.1`.
- Versão do protocolo: `2025-06-18` (se o cliente enviar `protocolVersion`, é devolvido o valor do cliente; na ausência, recorre-se a esta constante).

Métodos JSON-RPC implementados (`Mcp\McpRequestHandler.cs`):

| Método | Comportamento |
|---|---|
| `initialize` | Devolve `protocolVersion`, `capabilities.tools.listChanged=false` e `serverInfo` (nome `ForgeMindServer`, versão obtida da versão da assemblagem) |
| `ping` | Devolve resultado vazio |
| `tools/list` | Devolve, uma a uma, `name` / `description` / `inputSchema`; `inputSchema` é fornecido por `ITool.GetParameterSchema()` |
| `tools/call` | Localiza a ferramenta por `params.name` e executa-a |

- As **notificações (notification)** sem `id` são apenas executadas, sem devolver resultado; um método desconhecido com `id` devolve `-32601 Method not found`; uma exceção na execução de uma ferramenta devolve `-32603 Internal error`.

## 2. Contrato das ferramentas

As ferramentas do servidor implementam uma interface comum (`OpenSource\ForgeMindServer\Compat\ITool.cs`):

- `Name`: nome único da ferramenta (usado como nome da função nos pedidos da IA);
- `Description`: texto descritivo destinado às aplicações cliente de IA;
- `GetDisplayName()`: devolve o nome de apresentação localizado por idioma;
- `GetParameterSchema()`: declaração de parâmetros, devolve `Dictionary<string, object>` e o nível superior tem de ser `"type": "object"`;
- `Execute(Guid callerId, Dictionary<string, object> parameters)`: execução síncrona que devolve `ToolResult` (resultado de sucesso ou mensagem de falha, ver `Compat\ToolResult.cs`).

Fluxo de chamada: `tools/call` do cliente → localização do `ITool` no anfitrião → validação de parâmetros → `Execute` → devolução do resultado. O anfitrião não transforma `tools/call` de forma assíncrona; em vez disso, promove as chamadas lentas a tarefas longas segundo um limiar de tempo limite (ver §4). As ferramentas que envolvem capacidades do lado do motor enviam comandos internamente através da bridge TCP.

## 3. Protocolo de bridge (anfitrião ↔ adaptador do motor)

- Transporte: TCP local (escuta em `127.0.0.1`, porta atribuída dinamicamente pelo sistema); formato da trama = prefixo de 4 bytes com o comprimento + envelope JSON (`BridgeMessage`, ver `Bridge\BridgeMessage.cs` / `FrameCodec.cs`).
- Deteção e autenticação: o anfitrião escreve `port` / `token` / `reserve1` / `reserve2` / `reserve3` (chave AES) / `pid` / `hostVersion` em `%USERPROFILE%\.forgemind\bridge.json`; o plugin companheiro do lado do motor (`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE`, `ForgeMindBridgeClient.cpp`) lê esse ficheiro e liga-se → handshake → ciclo de mensagens. Ao parar o serviço, esse ficheiro de deteção é eliminado.
- Semântica dos comandos: o pedido contém o nome do comando e os parâmetros; o servidor encaminha por comando para a implementação do adaptador; a resposta contém código de estado, mensagem e dados. Os comandos do lado do motor são executados na thread principal do motor (thread de jogo do UE).
- Ciclo de vida: o anfitrião fica à escuta da bridge ao iniciar; o plugin companheiro reconecta-se com backoff exponencial após a quebra (a partir de 1 s, duplicando, com limite de 60 s); a sessão é associada ao caminho do projeto (`GetSessionByProject`), permitindo localizar o processo do editor por projeto.

## 4. Mecanismo de tarefas longas

- As chamadas síncronas aguardam o resultado dentro de `CommandTimeoutMs` de `McpSettingsManager` (predefinição 30000 ms; a aplicação de DSL em lote usa um limiar mais longo); **ao atingir o tempo limite são automaticamente promovidas a tarefas longas**: devolvem imediatamente um `taskId` à IA e o anfitrião continua a aguardar em segundo plano, registando o estado do resultado.
- Ferramentas incorporadas relevantes:
  - `get_task_result`: consulta o resultado da tarefa por `taskId`;
  - `list_executing_tasks`: lista as tarefas em curso;
  - `cleanup_tasks`: limpa os registos de tarefas terminadas.
- Os registos de tarefas longas são geridos por `LongTaskManager` (`LongTaskManager.cs` / `LongTaskTools.cs`), incluindo limites de concorrência, associação do PID do motor por projeto e marcação de falhas.
- Do lado da IA indica-se apenas o caminho do projeto, nunca o PID; o anfitrião determina o PID do editor por consulta inversa da sessão da bridge.

## 5. Ferramentas incorporadas (do anfitrião, sem plugin)

| Ferramenta | Descrição |
|---|---|
| `settings` | Ler e escrever as definições do servidor (`McpSettingsManager`, alterações persistidas de imediato) |
| `get_task_result` | Consultar o resultado de tarefas longas |
| `list_executing_tasks` | Ver as tarefas em curso |
| `cleanup_tasks` | Limpar registos de tarefas |

A lista completa das ferramentas injetadas por plugins consta de `tools-reference.md`.

## 6. Capacidades comerciais (DSL, resumo)

- O OpenSource fornece os **contratos base de extensão do DSL** (`ParserFactory` / `ITranslator` / `TranslatorRegistry` / `IIrConverter` / `IrConverterRegistry` / `DiagnosticReporter` e outras interfaces abstratas, que continuam a poder ser usadas publicamente); a implementação concreta da sintaxe DSL, o Parser, o Translator, as regras de IR e a lógica de geração de assets pertencem ao Commercial e não são distribuídos com o OpenSource.
- As ferramentas DSL são injetadas por plugins comerciais; os nomes concretos das ferramentas e a API regem-se pela documentação da versão comercial; a lista de ferramentas do OpenSource não inclui ferramentas DSL.

| Capacidade | Titularidade |
|---|---|
| Interfaces de extensão DSL | OpenSource ✅ |
| DSL Parser | Commercial 🔒 |
| DSL Translator | Commercial 🔒 |
| Regras de IR | Commercial 🔒 |
| Lógica de geração de assets | Commercial 🔒 |

## 7. Notas de compatibilidade

- O formato das tramas do protocolo de bridge e os esquemas das ferramentas são os definidos neste documento; alterações disruptivas serão precedidas da publicação de notas de migração.
