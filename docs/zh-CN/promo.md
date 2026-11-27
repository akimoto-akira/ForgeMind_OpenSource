# ForgeMind 对外宣传

## 一句话介绍

ForgeMind 是以 MCP 为界面的游戏引擎控制平台：把 Unreal Engine 的工程管理、资产读取、启动 / 构建 / 编辑器操作开放给 AI 客户端，让 AI 像操作工具一样操作引擎。

## 核心亮点

- **MCP 原生接入**：标准 MCP 协议，`POST /mcp` 走 JSON-RPC，`GET /sse` + `POST /messages` 走 SSE 会话，另有 `--stdio` 模式供不支持 HTTP 的客户端直连。默认 `127.0.0.1:8765`，主流 AI 客户端改一行配置即可连上。
- **开源切片可自建**：公开仓库含宿主、5 个开源插件（`OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`）、共享库（`Candela.Core`、`Scan` 系列、`Speedy`）、UE 适配器插件与测试工程的完整源码，可自行构建、本地调试与扩展；源码头部统一标注 `LicenseRef-Proprietary`，仓库 README 的 License 章节为 `Proprietary — See LICENSE`，**并非 Apache-2.0**，再分发与商用授权以发布方许可条款为准。
- **引擎适配器架构**：宿主与引擎通过本机 TCP 桥解耦，桥帧为「4 字节长度 + JSON」的通用协议，宿主侧不依赖任何引擎类型；UE 侧是一个独立插件（`Plugins/ForgeMindForUE`，单一 Editor 模块，蓝图 IR 抽取也在此实现）。
- **工具集克制且可裁剪**：宿主只内置 4 个运行控制工具（`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`），其余 10 个（`engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` / `asset` / `knowledge` / `candela`）全部由插件注入，按目录放置即生效、移除即下线。
- **离线资产读取**：无需打开编辑器即可解析 `.uasset`（`ForgeMind.Assets` 自带读取/写入实现），并可通过 `asset` 工具的 `read_ir` 直接读取蓝图 IR；扫描结果按 SPK 分包落盘，供知识检索复用。
- **本地 CPU 翻译**（`candela` 工具）：`inspect` / `tokenize` / `translate` 三个动作在本机 CPU 上跑，模型目录按 `DirOverride` → `CANDELA_MODEL_DIR` → 插件目录顺序探测，不联网下载任何模型。

## 商业版（一句话）

商业版在 OpenSource 基础上提供 DSL 资产生成（以人类可读文本生成引擎资产）、商业授权能力与企业支持；DSL 语法细节与授权方式请联系发布方。

## 对外纪律

- 不承诺未发布功能；路线图以 `roadmap.md` 为准。
- 不贬低同类工具；不对外披露商业模块内部实现（授权算法、DSL 内部 IR 规则等）。
- 涉及源码行为一律以公开切片为准，不确定事项标注「待确认」。
