# ForgeMind 故障排查

常见问题与解决办法（基于公开切片的真实机制）。

## 1. 构建失败

**构建整个 `ForgeMind.sln` 失败**
当前 `ForgeMind.sln` 只登记 `OpenSource\`（宿主、Speedy、Scan 三件套、EngineScanner、Candela、Candela.Core）、`tests\`（ForgeMindServerTest、PublicTests、SpkTool）与 `Tools\`（Website、VideoCut 系列、Wick、EngineSource）中的项目，**不含 Commercial 项目引用**，因此"找不到商业项目"已不再是失败原因。若只想验证宿主与工具链，按 `contributing.md` §3 逐项目构建更快，也能把编译错误定位到单一项目。
> 注：`contributing.md` 中「sln 含商业项目引用、不要直接构建整个 sln」的说明与当前 sln 内容已不一致（本次核查仅修正本文件，未改 `contributing.md`）。

**UE 侧 C++ 适配器编译失败**
`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE` 是 UE C++ 模块，**不在 sln 内**，必须用 UE 5.x 的 UBT / 编辑器编译；用 `dotnet build` 处理它必然失败。

**插件构建后宿主仍看不到工具**
- 产物需落到宿主进程目录下的 `plugins\`：`plugins\<包名>\<包名>.dll` + 同名 `.manifest.json` + 依赖（staging 标准），或直接把 DLL 与同名 manifest 一起拖进 `plugins\` 根目录；
- 加载**只扫一层**：`plugins\` 根目录的松散 DLL 会被加载，`plugins\` 的每个直接子目录被当作一个插件包整体加载，但**包内更深层子目录里的 DLL 不会被发现**；
- 看日志里的 `[Plugins]` 前缀：`Plugin directory not found, skipping scan` / `contains no DLLs` 是正常跳目录；`Refusing to load ... manifest corrupt` / `PayloadHash does not match` / `signature could not be verified` 是完整性校验拒绝；`Failed to load ...` 是类型或依赖加载失败。每次扫描结束会打印 `[Plugins] Scan complete: ... — N DLL(s), M plugin(s) loaded`，可据此对账实际加载数量；单包失败仅跳过，不会中断宿主；
- 插件在进程启动时由 `EnsurePluginsLoaded()` 一次性加载，**不支持热加载**，改完插件必须重启宿主。

## 2. 服务端启动问题

**端口被占用**
默认监听 `127.0.0.1:8765`，占用时报 `[ForgeMindServer] Cannot listen on port {port}: {message} (already in use?)` 并以退出码 1 结束。
解决：换端口，优先级为 `--port N` > 环境变量 `FORGEMIND_PORT` > 默认 8765；客户端地址同步更新。

**客户端连不上 / tools/list 为空或只有内置工具**
- 启动成功的日志是这对：`[ForgeMindServer] Listening on http://127.0.0.1:<port>/mcp` 与 `[ForgeMindServer] Server is ready and waiting for connections.`；没有这两行说明进程没起来（或起在 stdio 模式）；
- 客户端 URL 必须是 `http://127.0.0.1:<port>/mcp`（JSON-RPC 走 `POST /mcp`，SSE 走 `GET /sse`，上行消息 `POST /messages`）；
- **只有 4 个工具（`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`）= 插件没加载**，见上一节；
- 只有 stdio 语义的客户端启动宿主时加 `--stdio`（默认已改为 HTTP 常驻，不再每个客户端起一个进程）。

**日志混进协议通道导致客户端解析失败**
宿主所有日志都写 **stderr**（stdout 专供 MCP JSON-RPC），这是刻意设计。把日志重定向进 stdout 会直接破坏协议帧。

## 3. 引擎 / 桥连接问题

**编辑器打开了，但工具报「引擎未连接 / 桥不可用」**
- 确认 `ForgeMindForUE` 插件已在工程启用（`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\`，单一 Editor 模块）；
- 发现文件由**宿主**写到 `%USERPROFILE%\.forgemind\bridge.json`（字段：`port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`）。适配器固定从这个路径读取（`ForgeMindBridgeClient.cpp` 用 `FPaths::Combine(UserProfile, ".forgemind", "bridge.json")`）；宿主没启动过、或文件被删，适配器就一直等；
- 适配器启动只打印 `Bridge client started - will connect to the ForgeMind host when it publishes bridge.json`，宿主启动后才连上；断线按指数退避重连（1s 起翻倍，上限 60s），日志类别 `LogForgeMindBridge`；
- 常见日志与含义：
  - `Connect to 127.0.0.1:<port> failed - error <code>`：宿主没起，或 `bridge.json` 指向的是已退出的旧宿主；
  - `Handshake failed - could not send auth frame` / `could not send handshake frame`：连接建立了但首帧鉴权没发出去，通常是端口被别的进程占用；
  - `Handshake failed - no reply from host within 10s`：token 与 `bridge.json` 不一致（或旧文件残留），删掉 `bridge.json` 让宿主重写后重启两边；
- 同一台机器同时跑两个宿主：后启动的检测到 `bridge.json` 里的 `pid` 仍存活，会**跳过桥启动**，只有先启动的那个能连编辑器。

**`launch` / `build` 卡住**
这两个工具提交的是长任务，返回的是任务句柄而非执行结果：用 `get_task_result` 取结果、`list_executing_tasks` 看队列、`cleanup_tasks` 清记录。编辑器编译可能持续数分钟，先确认任务仍在队列中再判断为故障。

## 4. 测试问题

**`ForgeMindServerTest` 预构建失败**
启动时先构建**宿主**、再依次构建每个插件项目并 staging 到 `<宿主输出目录>\plugins\<插件名>\`（目标目录先清空，避免旧 DLL 被重复加载）；任何一步失败即退出返回 1，一个用例都不跑。插件识别标准是「目录内含 `*.manifest.json`」。CI 已保证产物新鲜时可加 `--NoBuild` 跳过整个预构建。

**测试运行日志 / 输出找不到**
运行目录被硬编码为 `d:\ForgeMind\TestRuns\<yyyyMMdd_HHmm>\`（日志 `test.log`、每个用例的 IR 落盘也在其下）。**机器上没有 D 盘、或 D 盘不可写时这一步会直接失败**，需改源码中的运行目录常量或调整盘符。

**测试 fail-fast 中断**
用例按 Group 分组、组内按 Order 升序执行，首个失败即停止该组。`launch editor`（Order=0）与 `close editor`（Order=int.MaxValue）带 `MustRun` 标记，单用例过滤时也会被执行，保证编辑器被正确开关。修复后用 `ForgeMindServerTest.exe --Test <group>` 重跑该组。

**测试依赖编辑器 / 示例工程**
`Task\UE5_0\` 用例需要 UE 编辑器与会话；纯数据处理用例（SPK / 扫描）在 `ForgeMind.PublicTests` 运行，无编辑器依赖。

## 5. 数据 / 资产问题

**`asset` 读取失败**
离线读取 `.uasset` 的版本表在 `ForgeMind.Assets\UAsset\UAssetVersions.cs`；版本不在表内即解析失败，需升级工具或换用匹配引擎版本导出的资产。开源侧 `asset` 的 `read_ir` 只能读已有 IR。

**`.spk` 无法加载**
- `ForgeMind.EngineScanner` **不接受命令行参数**：它从自身目录向上找 `*.sln` 定位仓库根，再在仓库内找标记文件 `engine.spk.log`，并在**标记文件所在目录**写出（或覆盖）`engine.spk`；找不到标记即报 `no 'engine.spk.log' found under ...` 并返回 1。因此"手动指定输出路径"是不可行的，移动过目录树就会失败；
- 写出前会先删除同名旧文件，避免新旧条目混杂；
- CRC 由 `Speedy` 的 Crc32 保证，被截断或篡改的包会校验失败。

## 6. 其他

**日志怎么开**
`LogManager`（`OpenSource\ForgeMindServer\Compat\Log.cs`）所有输出走 stderr，类别名默认取调用方类型名（`GetLogger<T>()`），消息文本本身带 `[ForgeMindServer]` / `[Bridge]` / `[Plugins]` 等前缀用于区分模块；需要落盘时用 `LogManager.Instance.AddSink(...)` 挂自定义 sink（测试宿主即用文件 logger 写 `test.log`）。桥侧日志看 UE 编辑器的 `LogForgeMindBridge` 输出。

**`candela` 工具报模型缺失**
提示形如 `No Candela model package is deployed - expected <manifest> in one of: Candela/, Models/Candela/ next to the plugin, or the CANDELA_MODEL_DIR directory`。模型**不会联网下载**，需手工放置模型包，或用 `CANDELA_MODEL_DIR` 指向模型目录（优先级：工具参数 `DirOverride` > `CANDELA_MODEL_DIR` > 插件旁目录）。

**商业能力相关问题**
DSL 语法、授权与 License 问题请联系发布方；OpenSource 版本不解析 license、无权限闸门，能力固定开放（见 `security.md`）。
