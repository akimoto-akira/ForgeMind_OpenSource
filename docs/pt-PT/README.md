# Documentação ForgeMind (Português)

ForgeMind — plataforma de controlo de motores de jogo com o MCP como interface: expõe às aplicações cliente de IA, através do protocolo MCP, capacidades do Unreal Engine como gestão de projetos, leitura de assets, arranque/compilação e operações no editor. A implementação atual é para UE (5.0–5.8); o desenho da plataforma é extensível a outros motores.

> Esta documentação refere-se ao **recorte open source público**: `OpenSource\` (anfitrião e plugins), `UEProject\` (projeto de exemplo) e `tests\` (testes). As capacidades comerciais (geração de assets por DSL, implementação de licenciamento comercial) são apenas resumidas e não fazem parte da distribuição OpenSource; o OpenSource mantém as abstrações de licenciamento necessárias e as implementações abertas.

## Índice da documentação

| Documento | Conteúdo |
|---|---|
| [Primeiros passos](getting-started.md) | Requisitos de ambiente, compilação, arranque, primeira utilização |
| [Arquitetura](architecture.md) | Anfitrião / plugins / protocolo de bridge / varrimento e SPK |
| [Referência da API](api-reference.md) | Protocolo MCP, protocolo de bridge, contratos das ferramentas |
| [Referência das ferramentas](tools-reference.md) | Todas as ferramentas MCP e respetivos parâmetros |
| [Guia de desenvolvimento](development-guide.md) | Compilação, depuração, novas ferramentas / adaptadores, testes |
| [Guia de contribuição](contributing.md) | Fronteira open source, fluxo de PR, requisitos de teste |
| [Resolução de problemas](troubleshooting.md) | Problemas frequentes e soluções |
| [Roteiro](roadmap.md) | Direções planeadas |
| [Comunicação externa](promo.md) | Apresentação do projeto e disciplina de comunicação |
| [Segurança](security.md) | Desenho de segurança e boas práticas |

## Panorâmica do âmbito open source

```
OpenSource\
  ForgeMindServer               anfitrião MCP (4 ferramentas incorporadas + carregamento de plugins + bridge TCP)
  ForgeMind.OfflineEngineKit    ferramentas de motor/projeto/arranque/compilação/editor (plugin)
  ForgeMind.Assets              leitura offline de .uasset (plugin)
  ForgeMind.Knowledge           recuperação de conhecimento (plugin)
  ForgeMind.Candela             ponto de entrada do modelo de tradução local Candela (plugin, apenas CPU)
  ForgeMind.Candela.Core        núcleo partilhado Candela (tokenizador BPE, armazenamento de corpus, formato do pacote de modelo, deteção de características da CPU)
  ForgeMind.Scan.Abstractions   abstracções de dados de varrimento e de Provider
  ForgeMind.Scan               leitura e empacotamento de SPK
  ForgeMind.Scan.Unreal        implementação do varrimento de Unreal Engine
  ForgeMind.EngineScanner       CLI de varrimento autónoma, produz diretamente .spk
  ForgeMind.Speedy             infraestrutura de base do SPK
UEProject\ForgeMind_5_0         projeto UE de exemplo (5.0–5.8)
tests\                          testes unitários públicos + testes de integração do servidor
```

## Licença

O conteúdo publicado em OpenSource utiliza Apache-2.0. Os módulos Commercial não fazem parte da distribuição OpenSource e são licenciados ao abrigo de uma licença comercial independente.
