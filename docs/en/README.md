# ForgeMind Documentation

ForgeMind — a **game engine control platform with MCP as its interface**: through the MCP protocol it opens Unreal Engine capabilities such as project management, asset reading, and launch/build/editor operations to AI clients. The current implementation is UE (5.0–5.9); the platform design is extensible to other engines.

> This documentation targets the **public open-source slice**: `OpenSource\` (host and plugins), `UEProject\` (sample project), `tests\` (tests). Commercial capabilities (DSL asset generation, commercial licensing implementation) are only outlined here and are not part of the OpenSource deliverables; OpenSource retains the necessary licensing abstractions and the open implementation.

## Documentation Index

| Document | Content |
|---|---|
| [Getting Started](getting-started.md) | Requirements, build, launch, first use |
| [Architecture](architecture.md) | Host / plugins / bridge protocol / scanning and SPK |
| [API Reference](api-reference.md) | MCP protocol, bridge protocol, tool contract |
| [Tools Reference](tools-reference.md) | All MCP tools and their parameters |
| [Development Guide](development-guide.md) | Build, debug, add tools / adapters, testing |
| [Contributing](contributing.md) | Open-source boundary, PR flow, test requirements |
| [Troubleshooting](troubleshooting.md) | Common problems and solutions |
| [Roadmap](roadmap.md) | Planned direction |
| [Promotion](promo.md) | Project introduction and external communication discipline |
| [Security](security.md) | Security design and best practices |

## Open-Source Scope at a Glance

```
OpenSource\
  ForgeMindServer               MCP host (4 built-in tools + plugin loading + TCP bridge)
  ForgeMind.OfflineEngineKit    Engine/project/launch/build/editor tools (plugin)
  ForgeMind.Assets              Offline .uasset reading (plugin)
  ForgeMind.Knowledge           Knowledge retrieval (plugin)
  ForgeMind.Candela             Candela local translation model entry point (plugin, CPU only)
  ForgeMind.Candela.Core        Candela shared core (BPE tokenizer, corpus storage, model package format, CPU feature detection)
  ForgeMind.Scan.Abstractions   Scan data and provider abstractions
  ForgeMind.Scan               SPK reading and packaging
  ForgeMind.Scan.Unreal        Unreal Engine scanning implementation
  ForgeMind.EngineScanner       Standalone scanning CLI, writes .spk directly
  ForgeMind.Speedy             SPK low-level infrastructure
UEProject\ForgeMind_5_0         Sample UE project (5.0–5.9)
tests\                          Public unit tests + server integration tests
```

## License

Content published as OpenSource uses Apache-2.0. The Commercial modules are not included in the OpenSource deliverables and are licensed under a separate commercial license.
