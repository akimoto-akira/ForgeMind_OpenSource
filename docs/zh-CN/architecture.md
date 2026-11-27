# ForgeMind 架构

ForgeMind 是一个**以 MCP 为界面的游戏引擎控制平台**：服务端（宿主）通过 MCP 协议对 AI 客户端暴露工具，工具能力主要由插件注入；引擎侧由适配器插件通过本地 TCP 桥承接操作。UE 是当前实现，平台能力可扩展至其他引擎。本文基于**公开切片**可见代码描述，商业能力仅在 §7 概述。

## 1. 总体视图

```
┌─────────────┐   MCP(HTTP/stdio)   ┌──────────────────────┐
│ AI 客户端     │ ◄────────────────► │ ForgeMindServer(宿主)  │
└─────────────┘                     │  • 内置工具 ×4         │
                                    │  • PluginLoader       │
                                    │  • TCP 桥服务器         │
                                    │  • 引擎注册表           │
                                    └──────────┬───────────┘
                                               │ 本地 TCP 桥（4 字节长度 + JSON 信封）
                                    ┌──────────▼───────────┐
                                    │ UE 适配器插件          │
                                    │ (ForgeMindForUE)      │
                                    └──────────────────────┘
```

- **宿主**（`OpenSource\ForgeMindServer`）：MCP 服务端本体，内置 4 个工具 + 插件加载 + 本地 TCP 桥 + 引擎注册表。
- **插件**（`OpenSource\ForgeMind.OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`）：各自实现 `IPlugin`（入口类分别为 `OfflineEngineKitPlugin`、`AssetsPlugin`、`KnowledgePlugin`、`CandelaPlugin`、`EngineScannerPlugin`），通过 `RegisterTool` 注入工具；宿主只内置最小工具集。**不是所有插件都注册工具**——`EngineScanner` 注册的是扫描数据提供者（见 §4）。
- **共享库**（`OpenSource\ForgeMind.Candela.Core` / `Scan.Abstractions` / `Scan` / `Scan.Unreal` / `Speedy`）：被插件引用的公共类库，随插件部署，不单独作为插件加载。
- **引擎适配器**（`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE`）：编辑器内 C++ 插件，作为桥客户端实现引擎侧能力。
- **扫描 / 打包**（`ForgeMind.Scan.Abstractions`、`ForgeMind.Scan`、`ForgeMind.Scan.Unreal`、`ForgeMind.Speedy`、`ForgeMind.EngineScanner`）：为引擎离线能力提供索引与 SPK 打包。
- **示例工程**（`UEProject\ForgeMind_5_0\ForgeMind_5_0`）：供测试与联调。
- **工具链**（`Tools\`）：`EngineSource`（引擎源码索引）、`Website`（官网生成器）、`Wick`（Candela 模型训练器，无命令行参数，路径与超参全部固化在 `WickConfig`）、`VideoCut`（独立的视频处理工具，自带 `VideoCut.sln`、FFmpeg 与 MCP 服务端，不属于本仓库的宿主运行时），均不参与宿主运行时。

## 2. 宿主（ForgeMindServer）

- **入口**：`Program.cs` 默认以 HTTP 常驻服务运行于 `127.0.0.1:8765`（Streamable HTTP + 兼容 SSE），`--stdio` 切换 spawn-per-client 模式；端口由 `--port` / `FORGEMIND_PORT` 覆盖。
- **内置工具**（`ForgeMindServerHost` 的工具表，仅 4 个）：
  - `settings`（`SettingsTool`，读/写设置，持久化到 `%USERPROFILE%\.forgemind\settings.json`）；
  - `get_task_result` / `list_executing_tasks` / `cleanup_tasks`（`LongTaskManager` 提供的长任务查询与清理）。
- **插件加载**：`PluginLoader` 扫描 `plugins\`（默认 `<宿主目录>\plugins\`，`FORGEMIND_PLUGINS_DIR` 覆盖），经 `PluginContext` 注入工具表、引擎注册表与桥，插件 `OnLoad` 调 `RegisterTool` 注入工具。**布局由 `EnsurePluginsLoaded()` 决定，`PluginLoader` 本身只认单个目录的顶层**：先扫 `plugins\` 根目录（松散 DLL 直接拖入即可），随后把 `plugins\` 下的**每个子目录当作一个插件包**（主 DLL + 同名 manifest + 依赖）逐个加载；包内不再向下递归。加载**不是**首次访问工具表时触发：`Program.cs` 在开始服务前显式调用 `ForgeMindServerHost.EnsurePluginsLoaded()`（注释明确"漏掉这步客户端会只看到内置工具"），单包失败仅跳过（日志前缀 `[Plugins]`），不影响宿主。
- **引擎注册表**：`EngineRegistry` 在启动时枚举本机引擎（`UnrealEngineLocator` 优先读 Epic Launcher 的 `LauncherInstalled.dat`，再回退源码构建），只读快照注入插件。
- **TCP 桥服务器**：`ForgeMindServerBridgeServer`，动态分配回环端口并把发现信息写入 `%USERPROFILE%\.forgemind\bridge.json`；已有其他宿主持有桥时仅告警并跳过桥启动（见 §5）。

## 3. 插件与工具注入

| 插件 | 提供工具 | 职责 |
|---|---|---|
| `ForgeMind.OfflineEngineKit` | `engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` | 引擎与工程管理、启动/构建/编辑器操作 |
| `ForgeMind.Assets` | `asset` | 离线读取 `.uasset`：`UAssetSerializer` → `UAssetPackage`，底层流读写为 `UAssetReader` / `UAssetWriter`（`UAsset\UAssetArchive.cs`），蓝图图为 `BlueprintGraphReader`；动作含 `info` / `imports` / `exports` / `properties` / `graph` / `read_ir` |
| `ForgeMind.Knowledge` | `knowledge` | 知识检索：`IKnowledgeSource` 的两种实现 `FolderKnowledgeSource`（文件夹源）与 `IndexPackSource`（索引包源），统一由 `KnowledgeStore` 检索 |
| `ForgeMind.Candela` | `candela` | 本地 CPU 翻译模型入口：`inspect`（报告已部署模型包、词表规模与选中的 CPU 内核）/ `tokenize` / `translate`；模型包需本地部署，**不联网下载**（`Candela.Core` 提供 BPE 分词器、语料存储、模型包格式与 CPU 特性探测） |
| `ForgeMind.EngineScanner` | （不注册任何工具） | 以命令行（`Program`）为主界面：枚举引擎 → `UnrealScanner` 扫描 → 写 `.spk`；作为插件时只注册扫描数据提供者 `ScanIndexDataProvider`，扫描实现封闭在该程序集内 |

开放切片合计 **14 个 MCP 工具**：宿主内置 4 个 + 插件注入 10 个（OfflineEngineKit 7、Assets 1、Knowledge 1、Candela 1）。插件数量取决于 `plugins\` 实际部署。

宿主与插件通过 `ITool` 契约交互（`Compat\ITool.cs`）：名称 / 描述 / 参数 Schema / `Execute` 返回 `ToolResult`。`ForgeMindServerTest` 也基于同一 `ITool` 直调工具（不经 MCP 协议）验证行为。

## 4. 扫描与 SPK（离线能力底座）

- `ForgeMind.Scan.Abstractions`：`IScanner` / `IScanDataProvider` / `ScanEntry` / `ScanManifest` / `ScanSignatures` / `ScanData` 等抽象，以及调度层 `ScanDataProviderRegistry`（注册表）与 `ChainScanDataProvider`（提供者链：按注册顺序**逆序**询问，先注册的最后被问；只有当前提供者无答案时才问下一个，命中即停，不合并、不去重；`EnqueueScan` 是写操作，广播给所有提供者）。
- `ForgeMind.Scan.Unreal`：`UnrealScanner` + `DocumentEngine`（`Ue5DocumentEngine`、`HeaderScanner`、`RulesCompiler`、`UAssetScanner`、`ScanIndexStore` 等）——把 UE 头文件、规则文件与蓝图资产解析为扫描索引。`ScanIndexStore`（`Current`，进程内唯一）**只存在于内存、不落盘**：查询与建立会话只把工程路径加入扫描队列（幂等），由专用线程消费，索引未就绪时查询走宽松模式；重扫以「一个根路径 = 一个作用域」整体丢弃重建，非增量。它**不等同于旧版 ScanCache**——当前流程已不再使用 ScanCache 预加载 / 散落缓存。
- `ForgeMind.Scan`：`ScanPackLoader`（`FromFile` / `FromStream` / `*VersionScoped`）、`ScanPackReader`、`SpkScanDataProvider`、`SimpleScanTarget`——读取扫描包并按版本作用域暴露给统一契约。
- `ForgeMind.Speedy`：`SpeedyPack` 提供高性能打包格式（`FilePackReader` / `IPackReader` / `IPackWriter` / `IPackTransaction`，内部含 CRC（`Internal\Crc32`）、目录映射、写前日志 `WriteAheadLog` 等实现）。
- **扫描数据的三种来源**：`ScanDataProviderRegistry` 上依次注册 `BridgeScanDataProvider`（宿主侧，向已连接的引擎适配器要数据，`ForgeMindServer\Abstractions\`）、`ScanIndexDataProvider`（`EngineScanner` 插件加载时注册，读进程内 `ScanIndexStore`），以及按需装配的 `SpkScanDataProvider`（读 `.spk`）。工具（如 `knowledge`、DSL 查询）只依赖契约，不直接触碰扫描模块。
- 使用方式：`ForgeMind.EngineScanner` **不接受命令行参数**——它从自身目录向上找 `*.sln` 定位仓库根，再在仓库内查找标记文件 `engine.spk.log`，并在标记文件所在目录写出（覆盖）`engine.spk`；找不到标记就报错退出。标记文件是目录锚点（bundle 本身可删可重生成），因此不能移动或删除标记。打包由 `Program.ScanToSpk` 直接用 `SpeedyPack` 写入（写入前先删除同名旧文件），**不再有独立的 `ScanResultPacker` 类**（`csproj` 中的注释为历史遗留）。

## 5. 桥协议与引擎适配

- 桥：本地 TCP，消息为 4 字节长度前缀 + JSON 信封（`BridgeMessage` / `BridgeSession` / `FrameCodec`）。适配器先读 `%USERPROFILE%\.forgemind\bridge.json` 完成发现与鉴权，再连接 → 握手 → 消息循环。
- **传输**：仅绑定 `127.0.0.1`，端口由系统动态分配（**不是**固定端口，HTTP MCP 的 `8765` 与桥无关）。发现文件 `bridge.json` 字段为 `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`。
- **单宿主守卫**：启动桥前先读 `bridge.json` 的 `pid`，若已有其他宿主存活，仅告警 `[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup` 并跳过桥启动（HTTP MCP 服务照常可用）。
- **鉴权**：TCP 首帧必须是握手帧并携带 `token`；之后每个请求须带 `rt`（请求 token），取自 `reserve2` 解出的 20 个 token 池，不在池内即拒绝（`[Bridge] Rejecting connection: bad or missing auth` / `handshake expected`）。
- **加密与混淆**：`reserve1` = 首次启动时间（`yyyyMMddHHmmss`）经 AES-128-CBC/PKCS7 加密后 Base64；`reserve2` = 20 个请求 token 的 JSON，同样加密；`reserve3` 以**明文**保存 AES 密钥本身（由机器码 SHA-256 前 16 字节派生，同机恒定，删除发现文件后仍可重新推导 `reserve1`）。因此该文件不是保密通道，安全边界依赖回环绑定与文件系统权限。
- **帧与会话**：`FrameCodec` 上限 `MaxFrameBytes` = 16MB，全帧不加密；会话 90s 无活动即被丢弃（`SessionTimeout`，日志 `[Bridge] Dropping silent session`）。
- 服务端侧按命令名调用适配器实现；UE 侧由桥客户端线程收包，插件用 `FTSTicker` 驱动轮询（`ForgeMindForUE.cpp`、`ForgeMindScreenCapture.cpp`）。
- 引擎适配器（UE 侧）位于 `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\Source\ForgeMindForUE\`：**单一 `Type: Editor` 模块**（`LoadingPhase: Default`）。核心客户端为 `ForgeMindBridgeClient`，按能力拆成 `ForgeMindBridgeClient_AssetIR` / `_BlueprintGraph` / `_BlueprintVars` / `_BlueprintComponent` / `_BlueprintFunctionGraph` / `_BlueprintComment` / `_BlueprintAsset` / `_WidgetChildren` / `_EventDispatcher` / `_ScreenOutput` / `_Screenshot`，另有 `IR\`（蓝图 IR 构建）、`ForgeMindGraphLayout`、`ForgeMindGraphCommands`、`ForgeMindWireStyleRendering`、`ForgeMindMaterialCompareExpressions`、`ForgeMindLogCapture`、`ForgeMindScreenCapture`、`ForgeMindAboutWindow`。日志类别 `LogForgeMindBridge`，断线后指数退避重连（1s 起翻倍，上限 60s）。UE 示例工程为 `ForgeMind_5_0`。
- 新增引擎只需实现同构桥客户端与命令处理器（见 `development-guide.md` §4），宿主与插件无需改动。

## 6. 授权与安全（公开可见部分）

- 默认授权：`OpenAuthorizationService`（`Authorization\Open\`）——社区通配能力，对任意 capability 一律放行，**不解析 license 文件**；`ForgeMindServerHost.Authorization` 是宿主唯一授权入口，可被 Manifest 的 ServiceOverride 替换为商业实现。
- 插件完整性：`PluginIntegrityVerifier.Verify` 是两层链——DLL 字节 → SHA-256（比对 `PayloadHash`）→ 签名（`Signature`，签名数据覆盖 manifest 身份字段 + PayloadHash，因此 ModuleId / PublisherId / Version / Capabilities 不能各自被篡改）。结果四态：`Trusted` / `Development` / `IntegrityMismatch` / `SignatureInvalid`。
  - 放行：`Trusted`（签名已验证）、`Development`（无 Manifest 或无签名，开放信任，仅记日志）；
  - 拒绝：`IntegrityMismatch`（官方包被改动）、`SignatureInvalid`（无任何可信公钥能验证签名），日志 `[Plugins] Refusing to load ...`。
- 信任公钥：`plugin-signing-trusted.keys`（宿主可执行文件旁），每行一个 Base64 编码的 DER RSA 公钥，`#` 起始行与空行忽略；该文件不入库，由正式分发流程投放。**文件缺失或为空时，全部插件按 `Development` 放行，签名校验实际被跳过**（签名算法为 RSA PKCS#1 v1.5 + SHA-256）。
- ServiceOverride：仅 manifest 声明且通过完整性校验才会应用；替换 `IAuthorizationService` 需同时满足「命中 `SecurityOverrideAllowlist`（当前仅 `ForgeMind.Authorization.Commercial`）」与「完整性为 `Trusted`」——仅伪造 ModuleId 的未签名插件会被拒绝；应用后若 `OnLoad` 失败则回滚已生效的替换。
- 工具侧权限：开源切片内各插件的 `ServerPermissionChecker.RequirePermission` 一律返回 `null`（不做拦截），实际边界由 `ITool` 自身的参数/路径校验与「宿主 + 插件同进程、桥仅在回环」的部署形态决定；商业部署时由 `IAuthorizationService` 承接判别。
- 桥鉴权：适配器需读取本机 `bridge.json` 凭据完成握手（详见 §5 与 `security.md`）。

## 7. 商业能力（概述）

- **DSL 语言与领域翻译器**（闭源）：以人类可读文本生成引擎资产的商业能力。公开切片仅含 DSL 框架层（`ForgeMindServer\DSL\` 下的 `ParserFactory`、`ITranslator`、`TranslatorRegistry`、`IIrConverter`、`IrConverterRegistry`、`DiagnosticReporter` 等接口与注册表）；具体语法、领域翻译器与 IR 规则由商业模块提供，不在切片内。开源侧只提供 IR 的**读取**入口：`asset` 工具的 `read_ir` 动作（层级 `summary` / `graph` / `full`）与 UE 适配器 `IR\` 目录负责产出蓝图 IR。
- **商业授权体系**（闭源）：包括授权签发、授权验证、授权服务及可选的环境绑定能力。具体实现、签名算法、授权文件格式和服务端逻辑不属于公开切片；对外只呈现「提供额外能力」。

> OpenSource 版本提供全部开源工具集与桥能力；Commercial 版本基于相同的宿主、插件机制与桥协议扩展商业能力（DSL 资产生成、商业授权与企业支持）。

## 8. 能力边界表

| 能力 | 归属 |
|---|---|
| MCP / ForgeMindServer | OpenSource ✅ |
| OfflineEngineKit | OpenSource ✅ |
| Assets | OpenSource ✅ |
| Knowledge | OpenSource ✅ |
| Candela（本地 CPU 翻译模型，模型包需自行部署） | OpenSource ✅ |
| Candela.Core（分词器 / 语料 / 模型包格式 / CPU 探测） | OpenSource ✅ |
| Scan / SPK | OpenSource ✅ |
| EngineScanner | OpenSource ✅ |
| Speedy | OpenSource ✅ |
| DSL 扩展接口 | OpenSource ✅ |
| DSL Parser | Commercial 🔒 |
| DSL Translator | Commercial 🔒 |
| IR 规则 | Commercial 🔒 |
| DSL Asset Generator | Commercial 🔒 |
| IAuthorizationService | OpenSource ✅ |
| 商业授权实现 | Commercial 🔒 |
| License Generator | Commercial 🔒 |
| License Server | Commercial 🔒 |
| 私钥 / 签发系统 | Commercial 🔒 |
| 授权协议内部细节 | Commercial 🔒 |
