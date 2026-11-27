# ForgeMind — Comunicação externa

## Apresentação numa frase

ForgeMind é uma plataforma de controlo de motores de jogo com o MCP como interface: abre às aplicações cliente de IA a gestão de projetos, a leitura de assets e as operações de arranque / compilação / editor do Unreal Engine, permitindo que a IA opere o motor como se utilizasse uma ferramenta.

## Destaques principais

- **Integração MCP nativa**: protocolo MCP padrão, `POST /mcp` sobre JSON-RPC, `GET /sse` + `POST /messages` sobre sessões SSE e ainda o modo `--stdio` para clientes que não suportam HTTP se ligarem diretamente. Por omissão `127.0.0.1:8765`; as principais aplicações cliente de IA ligam-se alterando uma linha de configuração.
- **Recorte open source autoconstruível**: o repositório público contém o código-fonte completo do anfitrião, de 5 plugins open source (`OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`), das bibliotecas partilhadas (`Candela.Core`, a série `Scan`, `Speedy`), do plugin adaptador de UE e do projeto de testes, podendo ser compilado, depurado localmente e ampliado; o cabeçalho do código-fonte indica uniformemente `LicenseRef-Proprietary` e a secção License do README do repositório indica `Proprietary — See LICENSE`, **não sendo Apache-2.0**; a redistribuição e o licenciamento comercial regem-se pelos termos da entidade publicadora.
- **Arquitetura de adaptador de motor**: o anfitrião e o motor são desacoplados por uma bridge TCP local, com tramas no formato genérico «4 bytes de comprimento + JSON», sem qualquer dependência de tipos de motor do lado do anfitrião; do lado de UE existe um plugin independente (`Plugins/ForgeMindForUE`, um único módulo Editor, onde também está implementada a extração de IR de blueprints).
- **Conjunto de ferramentas contido e recortável**: o anfitrião incorpora apenas 4 ferramentas de controlo de execução (`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`); as restantes 10 (`engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` / `asset` / `knowledge` / `candela`) são todas injetadas por plugins, entrando em vigor ao serem colocadas no diretório e saindo ao serem removidas.
- **Leitura offline de assets**: é possível analisar `.uasset` sem abrir o editor (`ForgeMind.Assets` inclui a implementação de leitura/escrita) e ler diretamente o IR de blueprints através de `read_ir` da ferramenta `asset`; os resultados de varrimento são gravados em disco em pacotes SPK, para reutilização pela recuperação de conhecimento.
- **Tradução local em CPU** (ferramenta `candela`): as três ações `inspect` / `tokenize` / `translate` executam na CPU da máquina local; o diretório do modelo é detetado pela ordem `DirOverride` → `CANDELA_MODEL_DIR` → diretório do plugin, sem descarregar qualquer modelo da rede.

## Versão comercial (numa frase)

A versão comercial acrescenta ao OpenSource a geração de assets por DSL (gerar assets do motor a partir de texto legível por humanos), capacidades de licenciamento comercial e suporte empresarial; os detalhes de sintaxe do DSL e as modalidades de licenciamento devem ser solicitados à entidade publicadora.

## Disciplina de comunicação

- Não prometer funcionalidades não publicadas; o roteiro é o definido em `roadmap.md`.
- Não depreciar ferramentas equivalentes; não divulgar externamente a implementação interna dos módulos comerciais (algoritmos de licenciamento, regras internas de IR do DSL, etc.).
- Em matéria de comportamento do código-fonte, vale sempre o recorte público; os pontos incertos são assinalados como «a confirmar».
