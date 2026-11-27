# ForgeMind 安全

本文描述公开切片中的安全设计与使用建议。

## 1. 本地通信边界

- **HTTP 模式仅监听回环**：`McpHttpServer` 固定注册 `http://127.0.0.1:{port}/`（默认 `8765`，可由 `--port` / `FORGEMIND_PORT` 覆盖），端点只有 `POST /mcp`、`DELETE /mcp`、`GET /sse`、`GET /mcp`（SSE）、`POST /messages`。**该通道没有任何 token / API Key 校验**，其边界完全依赖「只绑定回环」；一旦被反向代理或端口转发到外部，等价于把本机引擎控制权公开。
- **桥为本机 TCP**：宿主 `ForgeMindServerBridgeServer` 只绑定 `127.0.0.1`，端口由系统动态分配（非常量），发现信息写入 `%USERPROFILE%\.forgemind\bridge.json` 后由引擎适配器读取并握手。
- **桥访问凭据**：`bridge.json` 中 `token` 用于首帧握手，`reserve2` 是 20 个请求 token 的加密集合（请求时以 `rt` 字段携带，不在池内即拒绝）；`reserve1`/`reserve2` 用 AES-128-CBC/PKCS7 加密，密钥由机器码 SHA-256 前 16 字节派生，并且**以明文 `reserve3` 字段写在同一文件里**——因此该文件不能视为机密，删除它也不会重置任何状态（同机可重新派生密钥并解出 `reserve1` 记录的首次启动时间）。
- **桥为单宿主独占**：宿主启动桥前会检查 `bridge.json` 的 `pid`，已有存活宿主时仅告警并跳过桥启动（`[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup`），避免两个宿主争抢同一适配器连接。
- **帧与会话上限**：桥帧上限 `MaxFrameBytes` = 16MB，超限直接拒绝；会话 90s 无活动被丢弃（`[Bridge] Dropping silent session`）。帧内容本身**不加密**，只做长度前缀 + JSON。
- 请勿将服务端端口暴露到公网；若需远程使用，请置于受信网络并通过安全通道（如 SSH 隧道）转发。

## 2. 插件完整性

- 宿主 `PluginLoader` 在加载每个 DLL 时调用 `PluginIntegrityVerifier.Verify(manifest, dllBytes)`，结果分四态：

| 状态 | 触发条件 | 宿主行为 |
|---|---|---|
| `Trusted` | 有 manifest、`PayloadHash` 与 DLL 的 SHA-256 一致、`Signature` 被某个可信公钥验证通过 | 加载，日志 `integrity verified (Trusted)` |
| `Development` | 无 manifest，或 manifest 未声明 `Signature` | 加载（开放信任，仅记日志） |
| `IntegrityMismatch` | `PayloadHash` 与 DLL 实际内容不符 | **拒绝加载**：`PayloadHash does not match the DLL content` |
| `SignatureInvalid` | 声明了 `Signature`，但没有任何可信公钥能验证通过 | **拒绝加载**：`signature could not be verified by any trusted public key` |

- 信任公钥来自宿主可执行文件旁的 `plugin-signing-trusted.keys`（每行一个 Base64 DER RSA 公钥，`#` 注释与空行忽略），该文件不入库、由正式分发流程投放；**文件缺失或为空时列表为空，所有插件都会落到 `Development` 分支，签名校验事实上被跳过**——这是社区/自编译部署的正常形态，但意味着"签名校验通过"不能作为默认前提。
- 签名数据并非只覆盖哈希：`BuildSignPayload` 把 manifest 的身份字段（ModuleId / PublisherId / Version / Capabilities / 兼容性区间）与 `PayloadHash` 拼成规范串后签名，因此这些字段不能被单独篡改（算法为 RSA PKCS#1 v1.5 + SHA-256）。
- 插件部署形态：`plugins\` 根目录下的松散 DLL（手动拖入）与 `plugins\<包名>\` 子目录包（主 DLL + 同名 `.manifest.json` + 依赖，由测试宿主 staging 生成）都会被加载；`PluginLoader` 单次只扫描一个目录的顶层，`EnsurePluginsLoaded()` 负责遍历各包目录。`FORGEMIND_PLUGINS_DIR` 可覆盖根目录。manifest 解析失败、类型加载失败、依赖缺失都只跳过该包（`[Plugins]` 前缀日志），不会中断宿主。
- 插件注入的工具运行在**宿主同一进程**内，插件代码等价于宿主代码权限；请只安装可信来源的插件（构建自公开切片或官方发布）。

## 3. 授权模型

**可公开的安全机制**：
- `IAuthorizationService`：宿主授权入口抽象，默认实现为 `OpenAuthorizationService`（社区能力，**对任意 capability 直接返回允许**，不解析任何 license 文件，不生成试用授权）。入口暴露为 `ForgeMindServerHost.Authorization`，是宿主判断"是否允许某项能力"的唯一位置。
- 受信任的 ServiceOverride：插件可在 manifest 的 `serviceOverrides` 中按抽象类型替换宿主服务，宿主本身不感知「商业」概念，只按类型替换；`PluginLoader` 在应用后若 `OnLoad` 失败会回滚已生效的替换。
- **安全敏感服务的替换需双重条件**：替换 `IAuthorizationService` 必须同时满足 ① manifest 的 `ModuleId` 命中 `SecurityOverrideAllowlist`（当前仅 `ForgeMind.Authorization.Commercial`）与 ② 完整性状态为 `Trusted`（签名被可信公钥验证）。只伪造 ModuleId 的未签名插件会被拒绝（日志 `ServiceOverride denied`）。
- 插件身份验证与 manifest 校验：见 §2（`PluginIntegrityVerifier` / `PluginSigningKeys`）。
- 桥连接鉴权：适配器通过 `bridge.json` 完成本地发现与首帧 `token` 握手、后续请求携带 `rt` 请求 token（见 §1）。

**商业授权**：Core 提供 `IAuthorizationService` 抽象及受信任的 ServiceOverride 扩展机制。商业授权实现属于闭源插件；具体授权协议、签发、验证和绑定逻辑不属于公开切片。

## 4. 工具权限

- **开源切片内没有工具级权限闸门**：各插件里的 `ServerPermissionChecker.RequirePermission` 一律返回 `null`（即"不拦截"），工具的准入实际由 `ITool` 自身实现决定——是否校验参数、是否限制路径、是否要求已连接引擎。
- 端到端的隔离手段只有三条：回环绑定（§1）、插件完整性（§2）、`IAuthorizationService`（§3，开源默认放行）。因此**能给 MCP 客户端发请求的进程，事实上就能驱动本机引擎**。
- 工具异常在 MCP 层被捕获：HTTP 端点统一返回 `500 Internal server error`（纯文本，不含堆栈），细节写日志（`[MCP]` / `[Bridge]` / `[Plugins]` 前缀）；工具自身失败通过 `ToolResult` 返回结构化错误。

## 5. 使用建议

- 仅对受信客户端开放 MCP 端口：HTTP 通道无鉴权，客户端具备引擎操作能力，等同本机管理权限。
- `bridge.json` 内含 `token`、请求 token 集合与**明文 AES 密钥**（`reserve3`），应视为本机凭据：不要在共享机器上把它暴露给不受信进程，也不要复制到其他机器使用（密钥由本机机器码派生，换机即失效）。
- 多用户共享同一台 Windows 机器时，注意 `%USERPROFILE%\.forgemind\` 的访问权限，并留意任何进程都能读取其中的发现文件。
- 正式分发时通过 `plugin-signing-trusted.keys` 投放可信公钥，否则签名校验形同关闭；自编译环境务必只放置自己确认过的插件。
- 保持插件、宿主与示例工程更新，及时获取安全修复。
- 发现安全问题请按发布方渠道报告，避免公开披露未修复漏洞细节。
