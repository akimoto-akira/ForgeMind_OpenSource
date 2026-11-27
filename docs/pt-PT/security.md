# Segurança do ForgeMind

Este documento descreve o design de segurança e as recomendações de utilização no recorte público.

## 1. Fronteira de comunicação local

- **O modo HTTP escuta apenas em loopback**: o `McpHttpServer` regista fixamente `http://127.0.0.1:{port}/` (por omissão `8765`, substituível por `--port` / `FORGEMIND_PORT`), com apenas os pontos finais `POST /mcp`, `DELETE /mcp`, `GET /sse`, `GET /mcp` (SSE), `POST /messages`. **Este canal não tem qualquer validação de token / API Key**, e a sua fronteira depende inteiramente de «ligar apenas ao loopback»; se for exposto ao exterior através de proxy inverso ou reencaminhamento de portas, equivale a publicar o controlo do motor desta máquina.
- **A bridge é TCP local**: o `ForgeMindServerBridgeServer` do anfitrião liga-se apenas a `127.0.0.1`, com porta atribuída dinamicamente pelo sistema (não constante), e a informação de deteção é escrita em `%USERPROFILE%\.forgemind\bridge.json`, de onde é lida e usada pelo adaptador de motor para o handshake.
- **Credenciais de acesso à bridge**: em `bridge.json`, `token` é usado no handshake da primeira trama e `reserve2` é o conjunto cifrado de 20 tokens de pedido (transportados no campo `rt` em cada pedido, sendo rejeitado o que não conste do conjunto); `reserve1`/`reserve2` são cifrados com AES-128-CBC/PKCS7, com a chave derivada dos primeiros 16 bytes do SHA-256 do identificador da máquina e **escrita no mesmo ficheiro em texto simples no campo `reserve3`** — por isso este ficheiro não pode ser considerado confidencial, e eliminá-lo não reinicia qualquer estado (na mesma máquina é possível voltar a derivar a chave e decifrar a hora do primeiro arranque registada em `reserve1`).
- **A bridge é exclusiva de um anfitrião**: antes de arrancar a bridge, o anfitrião verifica o `pid` de `bridge.json`; se já existir um anfitrião ativo, apenas emite um aviso e salta o arranque da bridge (`[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup`), evitando que dois anfitriões disputem a ligação ao mesmo adaptador.
- **Limites de tramas e sessões**: o limite `MaxFrameBytes` da bridge é 16 MB, e acima disso a trama é rejeitada; uma sessão sem atividade durante 90 s é descartada (`[Bridge] Dropping silent session`). O conteúdo da trama **não é cifrado**, tendo apenas prefixo de comprimento + JSON.
- Não exponha a porta do servidor à Internet; se precisar de utilização remota, coloque-o numa rede de confiança e encaminhe através de um canal seguro (por exemplo, túnel SSH).

## 2. Integridade dos plugins

- Ao carregar cada DLL, o `PluginLoader` do anfitrião chama `PluginIntegrityVerifier.Verify(manifest, dllBytes)`, com quatro estados possíveis:

| Estado | Condição de ativação | Comportamento do anfitrião |
|---|---|---|
| `Trusted` | Tem manifest, o `PayloadHash` coincide com o SHA-256 da DLL e a `Signature` é validada por alguma chave pública de confiança | Carrega, log `integrity verified (Trusted)` |
| `Development` | Sem manifest, ou o manifest não declara `Signature` | Carrega (confiança aberta, apenas registo em log) |
| `IntegrityMismatch` | O `PayloadHash` não corresponde ao conteúdo real da DLL | **Recusa o carregamento**: `PayloadHash does not match the DLL content` |
| `SignatureInvalid` | Declara `Signature`, mas nenhuma chave pública de confiança a consegue validar | **Recusa o carregamento**: `signature could not be verified by any trusted public key` |

- As chaves públicas de confiança vêm de `plugin-signing-trusted.keys` junto ao executável do anfitrião (uma chave pública RSA em DER codificada em Base64 por linha, ignorando comentários `#` e linhas vazias); este ficheiro não é versionado e é colocado pelo processo de distribuição oficial; **quando o ficheiro não existe ou está vazio, a lista fica vazia e todos os plugins caem no ramo `Development`, ficando a verificação de assinatura efetivamente ignorada** — esta é a forma normal de implantação em comunidade / compilação própria, mas significa que «a assinatura foi validada» não pode ser assumido como premissa por omissão.
- Os dados assinados não abrangem apenas o hash: `BuildSignPayload` concatena os campos de identidade do manifest (ModuleId / PublisherId / Version / Capabilities / intervalo de compatibilidade) e o `PayloadHash` numa cadeia canónica e só depois assina, pelo que esses campos não podem ser alterados isoladamente (algoritmo RSA PKCS#1 v1.5 + SHA-256).
- Formas de implantação de plugins: tanto as DLL soltas na raiz de `plugins\` (arrastadas manualmente) como os pacotes em subdiretórios `plugins\<nome do pacote>\` (DLL principal + `.manifest.json` com o mesmo nome + dependências, gerados pelo staging do anfitrião de teste) são carregados; o `PluginLoader` varre apenas o nível superior de um diretório por vez, e o `EnsurePluginsLoaded()` percorre os diretórios dos pacotes. `FORGEMIND_PLUGINS_DIR` pode substituir o diretório raiz. Falhas de análise do manifest, de carregamento de tipos ou de dependências em falta apenas saltam esse pacote (log com prefixo `[Plugins]`), sem interromper o anfitrião.
- As ferramentas injetadas pelos plugins executam-se **no mesmo processo do anfitrião**, pelo que o código do plugin equivale às permissões do código do anfitrião; instale apenas plugins de origem fidedigna (compilados a partir do recorte público ou distribuídos oficialmente).

## 3. Modelo de autorização

**Mecanismos de segurança públicos**:
- `IAuthorizationService`: abstração do ponto de entrada de autorização do anfitrião, com implementação predefinida `OpenAuthorizationService` (capacidade de comunidade que **devolve sempre autorização para qualquer capability**, não interpreta qualquer ficheiro de licença e não gera licenças de avaliação). O ponto de entrada é exposto como `ForgeMindServerHost.Authorization` e é o único local onde o anfitrião decide «se uma capacidade é permitida».
- ServiceOverride de confiança: um plugin pode substituir serviços do anfitrião por tipo abstrato em `serviceOverrides` do manifest; o anfitrião não conhece o conceito de «comercial», substituindo apenas por tipo; se o `OnLoad` falhar após a aplicação, o `PluginLoader` reverte as substituições já efetivas.
- **A substituição de serviços sensíveis exige dupla condição**: substituir `IAuthorizationService` exige simultaneamente ① que o `ModuleId` do manifest conste de `SecurityOverrideAllowlist` (atualmente apenas `ForgeMind.Authorization.Commercial`) e ② que o estado de integridade seja `Trusted` (assinatura validada por chave pública de confiança). Um plugin não assinado que apenas falsifique o ModuleId é recusado (log `ServiceOverride denied`).
- Verificação de identidade de plugins e validação de manifest: ver §2 (`PluginIntegrityVerifier` / `PluginSigningKeys`).
- Autenticação da ligação à bridge: o adaptador faz a deteção local através de `bridge.json`, o handshake inicial com `token` e os pedidos seguintes com o token de pedido `rt` (ver §1).

**Licenciamento comercial**: o Core fornece a abstração `IAuthorizationService` e o mecanismo de extensão ServiceOverride de confiança. A implementação do licenciamento comercial é um plugin de código fechado; o protocolo concreto de licenciamento, a emissão, a verificação e a lógica de vinculação não fazem parte do recorte público.

## 4. Permissões das ferramentas

- **No recorte open source não existe barreira de permissão ao nível das ferramentas**: o `ServerPermissionChecker.RequirePermission` de cada plugin devolve sempre `null` (ou seja, «não intercede»), e a admissão das ferramentas depende na prática da implementação do próprio `ITool` — se valida parâmetros, se restringe caminhos, se exige um motor ligado.
- Existem apenas três meios de isolamento ponta a ponta: ligação ao loopback (§1), integridade dos plugins (§2) e `IAuthorizationService` (§3, com autorização aberta por omissão no open source). Por isso, **qualquer processo capaz de enviar pedidos ao cliente MCP é, na prática, capaz de controlar o motor desta máquina**.
- As exceções das ferramentas são capturadas na camada MCP: os pontos finais HTTP devolvem uniformemente `500 Internal server error` (texto simples, sem pilha), com os detalhes no log (prefixos `[MCP]` / `[Bridge]` / `[Plugins]`); as falhas da própria ferramenta são devolvidas de forma estruturada através de `ToolResult`.

## 5. Recomendações de utilização

- Abra a porta MCP apenas a clientes de confiança: o canal HTTP não tem autenticação e o cliente dispõe de capacidade de operação do motor, equivalente a privilégios administrativos da máquina.
- O `bridge.json` contém `token`, o conjunto de tokens de pedido e a **chave AES em texto simples** (`reserve3`), pelo que deve ser tratado como credencial local: não o exponha a processos não fidedignos em máquinas partilhadas nem o copie para outras máquinas (a chave é derivada do identificador da máquina local e deixa de ser válida noutra máquina).
- Ao partilhar a mesma máquina Windows entre vários utilizadores, tenha em atenção as permissões de acesso a `%USERPROFILE%\.forgemind\` e o facto de qualquer processo poder ler os ficheiros de deteção aí existentes.
- Na distribuição oficial, coloque as chaves públicas de confiança através de `plugin-signing-trusted.keys`; caso contrário, a verificação de assinatura fica efetivamente desligada; em ambientes de compilação própria, coloque apenas plugins que tenha confirmado.
- Mantenha os plugins, o anfitrião e o projeto de exemplo atualizados, para obter atempadamente as correções de segurança.
- Para reportar problemas de segurança, utilize os canais do distribuidor e evite a divulgação pública de detalhes de vulnerabilidades não corrigidas.
