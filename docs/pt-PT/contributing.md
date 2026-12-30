# Guia de contribuição do ForgeMind

Obrigado pelo interesse no ForgeMind. O repositório público corresponde ao recorte de lançamento OpenSource do ForgeMind e contém apenas os projetos open source publicados, os testes e o projeto de exemplo. Os módulos comerciais (tradutores de domínio DSL, sistema de licenciamento, etc.) não estão no repositório público, pelo que convém conhecer a divisão de âmbitos antes de contribuir.

## 1. Estrutura do repositório público

A estrutura de nível superior do recorte open source (o repositório que clonou) é a seguinte:

```
ForgeMind.sln                          # 解决方案（含对商业项目的引用，见下）
OpenSource\                            # 开源项目
  ForgeMindServer\                     # MCP 服务端（宿主）
  ForgeMind.OfflineEngineKit\          # 引擎离线工具插件（engine/project/launch/build/editor 等）
  ForgeMind.Assets\                    # 资产读取插件（asset）
  ForgeMind.Knowledge\                 # 知识检索插件（knowledge）
  ForgeMind.Candela\                   # Candela 本地翻译模型插件（candela，仅 CPU）
  ForgeMind.Candela.Core\              # Candela 共享类库（BPE 分词器 / 语料存储 / 模型包格式 / CPU 特性探测）
  ForgeMind.EngineScanner\             # 引擎扫描器（命令行）
  ForgeMind.Scan\                      # 扫描打包
  ForgeMind.Scan.Abstractions\         # 扫描抽象
  ForgeMind.Scan.Unreal\               # UE 扫描实现（DocumentEngine）
  ForgeMind.Speedy\                    # SPK 打包格式
UEProject\
  ForgeMind_5_0\                       # 示例 UE 工程（5.0–5.9 兼容）
tests\
  ForgeMind.PublicTests\               # 公共单元测试（SPK / 扫描数据）
  ForgeMind.SpkTool\                   # SPK 读取 / 名称解析仲裁命令行（引用 Commercial\ForgeMind.Dsl，公开切片中无法独立构建）
  ForgeMindServerTest\                 # 服务端集成测试（需 UE 编辑器）
```

> Nota: o ficheiro de solução do repositório de desenvolvimento atual (`ForgeMind.sln`) contém referências a projetos Commercial (como `Commercial\ForgeMindLicenseGenerator`, `Commercial\ForgeMindLicenseServer`); a distribuição pública **não inclui o diretório `Commercial/`**, pelo que os utilizadores OpenSource devem compilar projeto a projeto (ver §3) e não executar `dotnet build ForgeMind.sln` diretamente.

## 2. Fronteira open source

- **OpenSource\**: totalmente open source (Apache-2.0), é a área principal de contribuição.
- **UEProject\**: o projeto de exemplo é open source, mas na exportação do recorte são excluídos os assets binários `*.uasset` (em Content ficam apenas assets de texto, como mapas, e o esqueleto de diretórios).
- **tests\**: open source, e as contribuições devem incluir testes.
- **Commercial não está no repositório público**: os tradutores de domínio DSL e o licenciamento comercial não aparecem no recorte; o código open source não pode referenciar tipos de módulos comerciais.
- Na exportação são excluídos automaticamente artefactos de compilação e diretórios temporários como `bin` / `obj` / `Binaries` / `Intermediate` / `Saved` / `DerivedDataCache`; a identificação de licença no cabeçalho dos ficheiros é uniformemente substituída por Apache-2.0 durante a exportação.

## 3. Compilação

```powershell
# 逐个构建（不要直接构建整个 sln，见上）
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
dotnet build OpenSource\ForgeMind.Scan.Abstractions\ForgeMind.Scan.Abstractions.csproj
dotnet build OpenSource\ForgeMind.Scan\ForgeMind.Scan.csproj
dotnet build OpenSource\ForgeMind.Scan.Unreal\ForgeMind.Scan.Unreal.csproj
dotnet build OpenSource\ForgeMind.Speedy\ForgeMind.Speedy.csproj
# 插件项目（构建后需将产物 + 同名 .manifest.json 放入宿主 plugins 目录）
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
# 命令行工具（非插件，不放入 plugins 目录）
dotnet build OpenSource\ForgeMind.EngineScanner\ForgeMind.EngineScanner.csproj
```

O `ForgeMind.Candela` depende de `ForgeMind.Candela.Core` (compilado automaticamente como referência de projeto); o `tests\ForgeMind.SpkTool` referencia `Commercial\ForgeMind.Dsl`, projeto comercial ausente no recorte público, pelo que **não** pode ser um alvo de compilação para contribuições públicas.

O anfitrião carrega plugins a partir de `<diretório do anfitrião>\plugins\` (substituível pela variável de ambiente `FORGEMIND_PLUGINS_DIR`); um pacote de plugin = DLL principal + `.manifest.json` com o mesmo nome + dependências (ver `development-guide.md` §3).

## 4. Normas de código

- Todos os ficheiros de código-fonte mantêm no cabeçalho a identificação de licença SPDX e a declaração de direitos de autor (atualmente Apache-2.0).
- Os namespaces são organizados por módulo (`ForgeMindServer.*` / `ForgeMind.*`), e os contratos públicos assentam em interfaces abstratas como `ITool` / `IPlugin`.
- As classes de ferramentas do servidor têm de fornecer `Description` completa e Schema de parâmetros (estes textos são expostos diretamente ao cliente de IA).
- O código do adaptador de motor respeita as normas de codificação do motor correspondente (no lado UE atual: prefixos de tipo F / U / T, macro `TEXT()`, restrições de segurança da game thread).
- O código novo não pode referenciar nem depender de qualquer módulo comercial.

## 5. Processo de PR

1. Criar um ramo a partir de `main`, com nomes sugeridos `feat/<descrição>` ou `fix/<descrição>`.
2. Mensagem de commit: `<tipo>: <descrição numa frase>`.
3. Verificação antes do commit:
   - compilar projeto a projeto conforme §3, com sucesso em todos;
   - quando há alterações a comandos de bridge / comportamento de ferramentas, o Group correspondente de `ForgeMindServerTest` passa (forma de execução em `development-guide.md` §6);
   - quando há alterações a SPK / dados de varrimento, o `ForgeMind.PublicTests` passa;
   - não foram introduzidas referências a módulos comerciais;
   - atualização sincronizada do artigo correspondente em `docs\zh-CN\`.
4. Ao abrir o PR, indicar: conteúdo das alterações, resumo dos resultados dos testes e se é necessária revisão do mantenedor em algum módulo específico.
5. Pontos de revisão do mantenedor: fronteira open source, compatibilidade da API, cobertura de testes.

## 6. Requisitos de teste

- Alterações a comandos de bridge / comportamento de ferramentas / lógica do adaptador têm de vir acompanhadas de casos de teste (novos `*_Tests.cs` em `tests\ForgeMindServerTest\Task\`).
- Os testes de integração do servidor exigem ambiente de editor UE; os testes de puro processamento de dados (SPK, varrimento) ficam em `tests\ForgeMind.PublicTests\`, sem dependência do motor.
- Os casos têm de passar de forma estável na ordem predefinida (fail-fast, parando no primeiro erro).

## 7. Contribuição de documentação

- A documentação chinesa está em `docs\zh-CN\`; o conteúdo tem de ser coerente com os factos do código-fonte e o que for incerto deve ser marcado como «a confirmar».
- Ao alterar a lista de ferramentas externas, atualizar em sincronia `tools-reference.md`.
- As capacidades comerciais (sintaxe DSL, mecanismo de licenciamento) são apenas resumidas na documentação, sem detalhar aspetos internos.

## 8. Código de conduta

- Respeitar as decisões de design existentes (protocolo de bridge, contrato de ferramentas, formato SPK) e discutir previamente alterações significativas.
- Não desvalorizar produtos concorrentes; os conteúdos promocionais seguem a disciplina externa descrita em `promo.md`.
