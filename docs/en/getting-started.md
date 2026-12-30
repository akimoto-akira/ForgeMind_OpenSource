# ForgeMind Getting Started

ForgeMind is a **game engine control platform with MCP as its interface**: through the MCP protocol it opens Unreal Engine project management, asset reading, launch/build/editor operations and other capabilities to AI clients; the current implementation is UE, and the platform is extensible. The OpenSource version covers the engine toolset and bridge capabilities; the commercial version adds DSL asset generation and more (see §5).

Every step in this guide can be completed against the **open-source slice** (`OpenSource\` + `UEProject\` + `tests\`).

## 1. Requirements

- .NET SDK (for building the host and the plugins).
- Unreal Engine 5.0–5.9 (including the editor); the sample project is `UEProject\ForgeMind_5_0\ForgeMind_5_0\ForgeMind_5_0.uproject`.
- An MCP-capable client (Claude Desktop / Cursor / a custom client all work).

## 2. Building the Server and Plugins

```powershell
# Host
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# Plugins (after building, put the DLL + the same-named .manifest.json into the host plugins directory)
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
```

> Do not build the whole `ForgeMind.sln` directly (it contains references to commercial projects, and the commercial directories are not shipped with the slice). Prebuilt plugin artifacts may also be provided by the publisher.
>
> `ForgeMind.Candela.Core` is a shared class library (BPE tokenizer, corpus storage, model package format, CPU feature detection) referenced by the `ForgeMind.Candela` plugin and the `Tools/Wick` trainer; it **does not need to be deployed separately**. The `candela` tool only reads a model package directory deployed next to the plugin (`Candela/`, `Models/Candela/`, or the one specified by the `CANDELA_MODEL_DIR` environment variable / the `packageDir` parameter) and **never downloads models from the network**; when no model package is deployed, the tool fails and lists the locations it searched.

## 3. Launching

1. **Start the server** (HTTP resident by default, port 8765):

   ```powershell
   dotnet run --project OpenSource\ForgeMindServer\ForgeMindServer.csproj
   # or run the compiled ForgeMindServer.exe; use --port N / --stdio / FORGEMIND_PORT to adjust
   ```

2. **Open the UE editor and the sample project**: launch `ForgeMind_5_0.uproject` with UE; inside the editor the `ForgeMindForUE` plugin automatically starts the bridge client and connects to the host.

3. **Configure the client**: add the server to your MCP client:

   ```json
   { "mcpServers": { "forgemind": { "url": "http://127.0.0.1:8765/mcp" } } }
   ```

   Once connected you can see the tool list (4 built into the host + 10 injected by plugins, 14 in total; the plugin count depends on what is actually deployed in the `plugins\` directory).

## 4. First Use

- Use the `engine` tool to inspect the current engine information;
- Use `project` / `project_files` to inspect the sample project and its files;
- Use `launch` to start the editor, `editor` to perform editor operations;
- Use `asset` to read the project asset structure;
- Use `knowledge` to search project knowledge.

> Long-running tasks (launch/build, etc.) execute asynchronously; query results with `get_task_result`, list running tasks with `list_executing_tasks`, and clean up with `cleanup_tasks`.

## 5. Commercial Version (DSL)

The Commercial module is a separate commercial release and is not included in the OpenSource repository. The commercial version provides **DSL asset generation**: describe Blueprints, Materials and other content in human-readable text and convert it into engine assets; the specific DSL tools, text conversion capabilities and syntax details are documented in the commercial documentation. Commercial licensing capabilities are likewise part of Commercial. OpenSource does not include DSL tools.

## 6. Next Steps

- Architecture and mechanisms: `architecture.md`
- Tool list and parameters: `tools-reference.md`
- Development and contribution: `development-guide.md` / `contributing.md`
- Common problems: `troubleshooting.md`
