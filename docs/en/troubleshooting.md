# ForgeMind Troubleshooting

Common problems and solutions (based on the real mechanisms in the public slice).

## 1. Build Failures

**Building the whole `ForgeMind.sln` fails**
The current `ForgeMind.sln` only registers the projects under `OpenSource\` (host, Speedy, the Scan trio, EngineScanner, Candela, Candela.Core), `tests\` (ForgeMindServerTest, PublicTests, SpkTool) and `Tools\` (Website, the VideoCut series, Wick, EngineSource), and **contains no Commercial project references**, so "commercial project not found" is no longer a cause of failure. If you only want to verify the host and toolchain, building project by project as described in §3 of `contributing.md` is faster and localizes compile errors to a single project.
> Note: the statement in `contributing.md` that "the sln contains commercial project references, do not build the whole sln directly" no longer matches the current sln content (this verification only corrected this file and did not modify `contributing.md`).

**Compiling the UE-side C++ adapter fails**
`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE` is a UE C++ module and is **not included in the sln**; it must be compiled with UE 5.x's UBT / editor. Handling it with `dotnet build` will inevitably fail.

**The host still cannot see tools after building a plugin**
- Artifacts must land in `plugins\` under the host process directory: `plugins\<package name>\<package name>.dll` + the same-named `.manifest.json` + dependencies (staging standard), or drop the DLL and the same-named manifest together into the root of `plugins\`;
- Loading **only scans one level**: loose DLLs in the root of `plugins\` are loaded, and each direct subdirectory of `plugins\` is loaded as one plugin package, but **DLLs in deeper subdirectories inside a package are not discovered**;
- Look at the `[Plugins]` prefix in the log: `Plugin directory not found, skipping scan` / `contains no DLLs` are normal directory skips; `Refusing to load ... manifest corrupt` / `PayloadHash does not match` / `signature could not be verified` are integrity-check rejections; `Failed to load ...` is a type or dependency load failure. Each scan prints `[Plugins] Scan complete: ... — N DLL(s), M plugin(s) loaded` at the end, which you can use to reconcile the actual loaded count; a single package failing is only skipped and does not interrupt the host;
- Plugins are loaded once by `EnsurePluginsLoaded()` when the process starts and **hot reloading is not supported**; the host must be restarted after changing a plugin.

## 2. Server Startup Problems

**Port already in use**
The default listen address is `127.0.0.1:8765`; when the port is occupied it reports `[ForgeMindServer] Cannot listen on port {port}: {message} (already in use?)` and exits with code 1.
Solution: change the port, with precedence `--port N` > environment variable `FORGEMIND_PORT` > default 8765; update the client address accordingly.

**Client cannot connect / tools/list is empty or contains only built-in tools**
- A successful startup logs this pair: `[ForgeMindServer] Listening on http://127.0.0.1:<port>/mcp` and `[ForgeMindServer] Server is ready and waiting for connections.`; if you do not see these two lines, the process did not start (or started in stdio mode);
- The client URL must be `http://127.0.0.1:<port>/mcp` (JSON-RPC over `POST /mcp`, SSE over `GET /sse`, upstream messages over `POST /messages`);
- **Only 4 tools (`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`) = plugins were not loaded**, see the previous section;
- Clients that only speak stdio must start the host with `--stdio` (the default has changed to an HTTP resident service; a process is no longer started per client).

**Logs leaking into the protocol channel break client parsing**
All host logs are written to **stderr** (stdout is reserved for MCP JSON-RPC), which is by design. Redirecting logs into stdout directly corrupts the protocol frames.

## 3. Engine / Bridge Connection Problems

**The editor is open, but tools report "engine not connected / bridge unavailable"**
- Confirm the `ForgeMindForUE` plugin is enabled in the project (`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\`, a single Editor module);
- The discovery file is written by the **host** to `%USERPROFILE%\.forgemind\bridge.json` (fields: `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`). The adapter always reads from this path (`ForgeMindBridgeClient.cpp` uses `FPaths::Combine(UserProfile, ".forgemind", "bridge.json")`); if the host has never run, or the file was deleted, the adapter keeps waiting;
- On startup the adapter only prints `Bridge client started - will connect to the ForgeMind host when it publishes bridge.json`, and connects only after the host starts; after a disconnect it reconnects with exponential backoff (starting at 1s, doubling, capped at 60s), in the log category `LogForgeMindBridge`;
- Common log lines and their meanings:
  - `Connect to 127.0.0.1:<port> failed - error <code>`: the host is not running, or `bridge.json` points to an old host that has already exited;
  - `Handshake failed - could not send auth frame` / `could not send handshake frame`: the connection was established but the first authentication frame was not sent, usually because the port is occupied by another process;
  - `Handshake failed - no reply from host within 10s`: the token does not match `bridge.json` (or stale file leftovers); delete `bridge.json`, let the host rewrite it, and restart both sides;
- Two hosts running on the same machine at the same time: the later one detects that the `pid` in `bridge.json` is still alive and **skips bridge startup**, so only the first one can connect to the editor.

**`launch` / `build` hangs**
These two tools submit long tasks and return a task handle rather than an execution result: use `get_task_result` to fetch the result, `list_executing_tasks` to inspect the queue, and `cleanup_tasks` to clean records. Editor compilation can take several minutes; confirm the task is still in the queue before treating it as a failure.

## 4. Test Problems

**`ForgeMindServerTest` pre-build fails**
At startup it first builds the **host**, then builds each plugin project in turn and stages them to `<host output directory>\plugins\<plugin name>\` (the target directory is emptied first so old DLLs are not loaded twice); any failing step exits with 1 and not a single test case runs. The plugin detection criterion is "the directory contains `*.manifest.json`". In CI, when artifacts are guaranteed fresh, `--NoBuild` can skip the whole pre-build.

**Test run logs / output cannot be found**
The run directory is hard-coded to `d:\ForgeMind\TestRuns\<yyyyMMdd_HHmm>\` (the log `test.log` and each test case's dumped IR also live there). **On a machine without a D drive, or where the D drive is not writable, this step fails outright**; you need to change the run directory constant in the source code or adjust the drive letter.

**Tests interrupted by fail-fast**
Test cases are grouped by Group and executed by ascending Order within a group, stopping that group at the first failure. `launch editor` (Order=0) and `close editor` (Order=int.MaxValue) carry the `MustRun` flag and are executed even under single-case filtering, ensuring the editor is correctly opened and closed. After a fix, rerun that group with `ForgeMindServerTest.exe --Test <group>`.

**Tests depend on the editor / sample project**
The test cases under `Task\UE5_0\` require a UE editor and a session; pure data-processing cases (SPK / scanning) run under `ForgeMind.PublicTests` with no editor dependency.

## 5. Data / Asset Problems

**`asset` reading fails**
The version table for offline reading of `.uasset` is in `ForgeMind.Assets\UAsset\UAssetVersions.cs`; parsing fails when a version is not in the table, so you need to upgrade the tool or use assets exported by a matching engine version. On the open-source side, `read_ir` of `asset` can only read existing IR.

**`.spk` cannot be loaded**
- `ForgeMind.EngineScanner` **does not accept command-line arguments**: it searches upwards from its own directory for `*.sln` to locate the repository root, then looks for the marker file `engine.spk.log` inside the repository, and writes (or overwrites) `engine.spk` in the **directory containing the marker file**; if the marker is not found it reports `no 'engine.spk.log' found under ...` and returns 1. Therefore "manually specifying the output path" is not possible, and moving the directory tree around will cause failures;
- Before writing it first deletes an existing file with the same name, to avoid mixing new and old entries;
- CRC is guaranteed by Crc32 in `Speedy`, so a truncated or tampered pack fails verification.

## 6. Others

**How to enable logging**
All output of `LogManager` (`OpenSource\ForgeMindServer\Compat\Log.cs`) goes to stderr; the category name defaults to the caller's type name (`GetLogger<T>()`), and the message text itself carries prefixes such as `[ForgeMindServer]` / `[Bridge]` / `[Plugins]` to distinguish modules; to persist logs, attach a custom sink with `LogManager.Instance.AddSink(...)` (the test host uses a file logger to write `test.log`). For bridge-side logs, look at the UE editor's `LogForgeMindBridge` output.

**The `candela` tool reports a missing model**
The message looks like `No Candela model package is deployed - expected <manifest> in one of: Candela/, Models/Candela/ next to the plugin, or the CANDELA_MODEL_DIR directory`. Models are **never downloaded from the network**; you must place a model package manually, or point `CANDELA_MODEL_DIR` at the model directory (precedence: tool parameter `DirOverride` > `CANDELA_MODEL_DIR` > the directory next to the plugin).

**Questions about commercial capabilities**
For DSL syntax, licensing and license questions, contact the publisher; the OpenSource version does not parse licenses and has no permission gate, and its capabilities are fixed and open (see `security.md`).
