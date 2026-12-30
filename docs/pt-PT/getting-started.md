# Primeiros passos com ForgeMind

ForgeMind é uma **plataforma de controlo de motores de jogo com o MCP como interface**: expõe às aplicações cliente de IA, através do protocolo MCP, capacidades do Unreal Engine como gestão de projetos, leitura de assets, arranque/compilação e operações no editor; a implementação atual é para UE e a plataforma é extensível. A versão OpenSource cobre o conjunto de ferramentas do motor e as capacidades de bridge; a versão comercial acrescenta a geração de assets por DSL, entre outros (ver §5).

Todos os passos deste guia podem ser concluídos com base no **recorte open source** (`OpenSource\` + `UEProject\` + `tests\`).

## 1. Requisitos de ambiente

- .NET SDK (compilação do anfitrião e dos plugins).
- Unreal Engine 5.0–5.9 (com editor); o projeto de exemplo é `UEProject\ForgeMind_5_0\ForgeMind_5_0\ForgeMind_5_0.uproject`.
- Um cliente com suporte de MCP (Claude Desktop / Cursor / cliente personalizado).

## 2. Compilar o servidor e os plugins

```powershell
# anfitrião
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# plugins (após a compilação, colocar a DLL + o .manifest.json com o mesmo nome no diretório plugins do anfitrião)
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
```

> Não compile diretamente a solução completa `ForgeMind.sln` (contém referências a projetos comerciais e o diretório comercial não é distribuído com o recorte). Os plugins também podem ser fornecidos já compilados pela entidade publicadora.
>
> `ForgeMind.Candela.Core` é uma biblioteca de classes partilhada (tokenizador BPE, armazenamento de corpus, formato do pacote de modelo, deteção de características da CPU), referenciada pelo plugin `ForgeMind.Candela` e pelo treinador `Tools/Wick`, **não necessitando de implantação separada**. A ferramenta `candela` lê apenas o diretório do pacote de modelo implantado junto ao plugin (`Candela/`, `Models/Candela/`, ou indicado pela variável de ambiente `CANDELA_MODEL_DIR` / parâmetro `packageDir`), **não descarrega modelos da rede**; se o pacote de modelo não estiver implantado, a ferramenta devolve falha e indica os locais pesquisados.

## 3. Arranque

1. **Iniciar o servidor** (por omissão HTTP residente, porta 8765):

   ```powershell
   dotnet run --project OpenSource\ForgeMindServer\ForgeMindServer.csproj
   # ou executar o artefacto compilado ForgeMindServer.exe; ajustável com --port N / --stdio / FORGEMIND_PORT
   ```

2. **Abrir o editor de UE e o projeto de exemplo**: iniciar `ForgeMind_5_0.uproject` com UE; o plugin `ForgeMindForUE` dentro do editor inicia automaticamente o cliente de bridge e liga-se ao anfitrião.

3. **Configurar o cliente**: adicionar o servidor na aplicação cliente MCP:

   ```json
   { "mcpServers": { "forgemind": { "url": "http://127.0.0.1:8765/mcp" } } }
   ```

   Após a ligação fica visível a lista de ferramentas (4 incorporadas no anfitrião + 10 injetadas por plugins, 14 no total; o número de plugins depende da implantação efetiva no diretório `plugins\`).

## 4. Primeira utilização

- Usar a ferramenta `engine` para consultar a informação do motor atual;
- Usar `project` / `project_files` para consultar o projeto de exemplo e os seus ficheiros;
- Usar `launch` para iniciar o editor e `editor` para operar o editor;
- Usar `asset` para ler a estrutura de assets do projeto;
- Usar `knowledge` para pesquisar conhecimento do projeto.

> As tarefas longas (launch/build, etc.) são executadas de forma assíncrona: consultar resultados com `get_task_result`, ver tarefas em curso com `list_executing_tasks` e limpar com `cleanup_tasks`.

## 5. Versão comercial (DSL)

Os módulos Commercial são conteúdo de distribuição comercial independente e não estão incluídos no repositório OpenSource. A versão comercial oferece a **geração de assets por DSL**: descrever em texto legível por humanos conteúdos como blueprints e materiais e convertê-los em assets do motor; as ferramentas DSL concretas, as capacidades de conversão de texto e os detalhes de sintaxe regem-se pela documentação da versão comercial. As capacidades de licenciamento comercial pertencem igualmente ao Commercial. O OpenSource não inclui ferramentas DSL.

## 6. Passos seguintes

- Arquitetura e mecanismos: `architecture.md`
- Lista de ferramentas e parâmetros: `tools-reference.md`
- Desenvolvimento e contribuição: `development-guide.md` / `contributing.md`
- Problemas frequentes: `troubleshooting.md`
