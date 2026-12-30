# ForgeMind Contributing Guide

Thank you for your interest in ForgeMind. The public repository corresponds to the OpenSource release slice of ForgeMind and contains only the open-source projects that are published externally, plus tests and the sample project. Commercial modules (DSL domain translators, the licensing system, etc.) are not in the public repository, so please understand the scope division before contributing.

## 1. Public Repository Structure

The top-level structure of the open-source slice (the repository you cloned) is as follows:

```
ForgeMind.sln                          # Solution (contains references to commercial projects, see below)
OpenSource\                            # Open-source projects
  ForgeMindServer\                     # MCP server (host)
  ForgeMind.OfflineEngineKit\          # Engine offline tool plugin (engine/project/launch/build/editor etc.)
  ForgeMind.Assets\                    # Asset reading plugin (asset)
  ForgeMind.Knowledge\                 # Knowledge retrieval plugin (knowledge)
  ForgeMind.Candela\                   # Candela local translation model plugin (candela, CPU only)
  ForgeMind.Candela.Core\              # Candela shared class library (BPE tokenizer / corpus storage / model package format / CPU feature detection)
  ForgeMind.EngineScanner\             # Engine scanner (command line)
  ForgeMind.Scan\                      # Scan packaging
  ForgeMind.Scan.Abstractions\         # Scan abstractions
  ForgeMind.Scan.Unreal\               # UE scan implementation (DocumentEngine)
  ForgeMind.Speedy\                    # SPK packing format
UEProject\
  ForgeMind_5_0\                       # Sample UE project (compatible with 5.0–5.9)
tests\
  ForgeMind.PublicTests\               # Public unit tests (SPK / scan data)
  ForgeMind.SpkTool\                   # SPK reading / name resolution arbitration command line (references Commercial\ForgeMind.Dsl; cannot be built standalone in the public slice)
  ForgeMindServerTest\                 # Server integration tests (require the UE editor)
```

> Note: the solution file of the current development repository (`ForgeMind.sln`) contains Commercial project references (such as `Commercial\ForgeMindLicenseGenerator`, `Commercial\ForgeMindLicenseServer`); the public release **does not include the `Commercial/` directory**, so OpenSource users should build the public projects one by one (see §3) and must not run `dotnet build ForgeMind.sln` directly.

## 2. Open-Source Boundaries

- **OpenSource\**: fully open source (Apache-2.0) and the main area for contributions.
- **UEProject\**: the sample project is open source, but binary `*.uasset` assets are excluded when the slice is exported (only text assets such as maps and the directory skeleton are kept under Content).
- **tests\**: open source; contributions must come with tests.
- **Commercial is not in the public repository**: DSL domain translators, commercial licensing and the like do not appear in the slice; open-source code must not reference commercial module types.
- When exporting, build artifacts and temporary directories such as `bin` / `obj` / `Binaries` / `Intermediate` / `Saved` / `DerivedDataCache` are excluded automatically, and the license identifier in file headers is replaced uniformly with Apache-2.0.

## 3. Building

```powershell
# Build one by one (do not build the whole sln directly, see above)
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
dotnet build OpenSource\ForgeMind.Scan.Abstractions\ForgeMind.Scan.Abstractions.csproj
dotnet build OpenSource\ForgeMind.Scan\ForgeMind.Scan.csproj
dotnet build OpenSource\ForgeMind.Scan.Unreal\ForgeMind.Scan.Unreal.csproj
dotnet build OpenSource\ForgeMind.Speedy\ForgeMind.Speedy.csproj
# Plugin projects (after building, place the output + same-named .manifest.json into the host's plugins directory)
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
# Command-line tools (not plugins; do not place them in the plugins directory)
dotnet build OpenSource\ForgeMind.EngineScanner\ForgeMind.EngineScanner.csproj
```

`ForgeMind.Candela` depends on `ForgeMind.Candela.Core` (compiled together automatically as a project reference during the build); `tests\ForgeMind.SpkTool` references `Commercial\ForgeMind.Dsl`, which is missing from the public slice, so it **cannot** be used as a build target for public contributions.

The host loads plugins from `<host directory>\plugins\` (overridable through the `FORGEMIND_PLUGINS_DIR` environment variable); a plugin package = main DLL + same-named `.manifest.json` + dependencies (see §3 of `development-guide.md`).

## 4. Code Conventions

- All source files keep the SPDX license identifier and copyright statement in the header (currently Apache-2.0).
- Namespaces are organized by module (`ForgeMindServer.*` / `ForgeMind.*`), and public contracts go through abstract interfaces such as `ITool` / `IPlugin`.
- Server tool classes must provide a complete `Description` and parameter schema (this text is exposed directly to AI clients).
- Engine adapter code follows the coding conventions of the corresponding engine (currently on the UE side: the type prefixes F / U / T, the `TEXT()` macro, and game-thread safety constraints).
- New code must not reference or depend on any commercial module.

## 5. PR Process

1. Branch from `main`; naming suggestions are `feat/<description>` or `fix/<description>`.
2. Commit message: `<type>: <one-sentence description>`.
3. Self-check before submitting:
   - Build one by one per §3 and make sure everything passes;
   - When bridge commands / tool behavior change, the relevant Groups of `ForgeMindServerTest` pass (see §6 of `development-guide.md` for how to run it);
   - When SPK / scan data changes, `ForgeMind.PublicTests` passes;
   - No references to commercial modules are introduced;
   - The corresponding document under `docs\zh-CN\` is updated in sync.
4. When opening the PR, fill in: what changed, a summary of test results, and whether a maintainer needs to review a specific module.
5. Maintainer review focus: open-source boundaries, API compatibility, test coverage.

## 6. Testing Requirements

- Changes to bridge commands / tool behavior / adapter logic must come with test cases (add new `*_Tests.cs` under `tests\ForgeMindServerTest\Task\`).
- Server integration tests require a UE editor environment; pure data processing tests (SPK, scanning) go into `tests\ForgeMind.PublicTests\` with no engine dependency.
- Cases must pass reliably in the default order (fail-fast: stop at the first failure).

## 7. Documentation Contributions

- Chinese documentation lives in `docs\zh-CN\`; content must match the source-code facts, and anything uncertain should be marked "to be confirmed".
- When the list of exposed tools changes, update `tools-reference.md` in sync.
- Commercial capabilities (DSL syntax, licensing mechanisms) are only outlined in the documentation, without internal details.

## 8. Code of Conduct

- Respect existing design decisions (bridge protocol, tool contract, SPK format); raise a discussion first for major changes.
- Do not disparage competitors externally; for promotional content, see the external communication discipline in `promo.md`.
