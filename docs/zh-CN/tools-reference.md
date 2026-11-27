# ForgeMind 工具参考

全部工具按「宿主内置」与「插件注入」划分。当前 OpenSource 发布切片包含 **14 个 MCP 工具**：4 个宿主内置工具 + 10 个插件注入工具（OfflineEngineKit 7、Assets 1、Knowledge 1、Candela 1）；商业插件可以在此基础上提供额外工具（如 DSL 资产生成，见 §3，不在开源列表）。

## 1. 宿主内置工具

宿主（`OpenSource\ForgeMindServer`）自带以下工具，无需插件：

| 工具 | 说明 |
|---|---|
| `settings` | 读写服务端设置（`McpSettingsManager`，改动即时持久化） |
| `get_task_result` | 查询长任务（launch / build 等）的执行结果 |
| `list_executing_tasks` | 列出当前进行中的长任务 |
| `cleanup_tasks` | 清理已结束的任务记录 |

## 2. 插件注入工具

插件在 `OnLoad` 时经 `PluginContext.RegisterTool` 注入；客户端连接后即可看到。插件目录默认是宿主程序集所在目录下的 `plugins\`（可用环境变量 `FORGEMIND_PLUGINS_DIR` 覆盖，见 `ForgeMindServerHost.cs`）。每个插件包 = 主 DLL + 同名 `.manifest.json`（+ 依赖），加载前做 SHA-256 与签名校验（`PluginIntegrityVerifier` / `PluginSigningKeys`）及授权检查；同名工具后注册者被忽略（`PluginContext.cs`）。

### ForgeMind.OfflineEngineKit（7 个）

| 工具 | 说明 |
|---|---|
| `engine` | 检测本机引擎安装并解析「工程 → 引擎」关联。`action`：`list`（列出已安装引擎的安装位置、版本与标识）、`is_installed`（本机是否存在引擎）、`match`（把 `.uproject` 的 `EngineAssociation` 解析到匹配的已安装引擎） |
| `project` | 检测与校验工程。`action`：`check`（是否为目标引擎的合法工程并定位 `.uproject`）、`analyze`（分析工程结构：类型、模块、插件、伴生插件、代码/资产情况）、`validate`（完整性校验并给出 0–100 分及缺失项） |
| `project_files` | **重新生成**工程的 IDE 解决方案与工程文件（经引擎脚本），耗时数十秒至数分钟 |
| `switch_version` | 打开官方 Unreal 版本切换对话框切换工程的引擎版本，并对比切换前后的 `EngineAssociation` 报告变化 |
| `launch` | 启动工程。`configuration`：`development` / `debug` / `shipping`；`mode`：`editor` / `game`。`shipping` 不支持 editor 模式；game 模式要求 `Binaries\Win64` 下已存在对应可执行文件（缺失时提示先构建/打包）；启动前会检查工程是否已在编辑器中打开并拒绝重复打开；引擎版本由 `EngineAssociation` 解析 |
| `build` | 经引擎 `Build.bat` 编译工程（`target` 为 `editor` 时使用「工程名 + Editor」后缀，或 `game`；默认 `editor`） |
| `editor` | 经伴生插件桥接运行中的编辑器；不依赖在线编辑器的内置动作：`status`（是否有编辑器在线）、`list`（已连接编辑器及其支持的动作） |

以上工具的参数均在 `path` / `action` 等字段上，Schema 见各工具源码 `GetParameterSchema()`（`OpenSource\ForgeMind.OfflineEngineKit\*Tool.cs`）。带风险的动作受 `ServerPermissionChecker` 权限约束。

### ForgeMind.Assets（1 个）

| 工具 | 说明 |
|---|---|
| `asset` | 离线读取 `.uasset` 结构（名称、对象、属性、蓝图图，支持按图/属性查询） |

实现基于 `UAsset\UAssetSerializer` / `BlueprintGraphReader` 等（`OpenSource\ForgeMind.Assets\`）。

### ForgeMind.Knowledge（1 个）

| 工具 | 说明 |
|---|---|
| `knowledge` | 知识检索：查询工程 / 引擎知识条目（来源：文件夹源 `FolderKnowledgeSource`、SPK 索引包源 `IndexPackSource`） |

实现见 `OpenSource\ForgeMind.Knowledge\Knowledge\`。

### ForgeMind.Candela（1 个）

| 工具 | 说明 |
|---|---|
| `candela` | Candela 本地翻译模型（仅 CPU）入口：`inspect` 报告已部署模型包、分词器规模与选中的 CPU 内核；`tokenize` 用模型包分词器编码文本并校验往返一致（需 `text`）；`translate` 将 `text` 从 `sourceLang` 译为 `targetLang`（需已部署生成内核） |

参数：`action`（必填，`inspect` / `tokenize` / `translate`）、`text`、`sourceLang`、`targetLang`、`packageDir`（可选，覆盖模型包目录）。工具只读取插件旁部署的模型包目录，**不联网下载模型**。实现见 `OpenSource\ForgeMind.Candela\CandelaTool.cs`；插件清单 `ForgeMind.Candela.manifest.json` 声明 `capabilities: ["translate"]`、版本 `0.1.0`。

## 3. 商业版工具（概述）

商业版可追加 DSL 资产生成及相关查询工具，由商业插件注入；具体工具名称、API 与 DSL 能力以商业版文档为准。OpenSource 不包含 DSL 工具。

## 4. 工具调用约定

- 工具调用同步等待超出 `commandTimeoutMs`（缺省 30000 ms）时，宿主自动升级为长任务并返回任务 ID；用 `get_task_result` 按 ID 取结果，`list_executing_tasks` 查看在跑任务，`cleanup_tasks` 清理记录（`Mcp\McpRequestHandler.cs`、`LongTaskManager.cs`）。
- 工具失败返回 `ToolResult` 失败消息（可直接展示给客户端）。
- 工具描述与参数 Schema 即 MCP `tools/list` 所见内容，保持与源码一致。
