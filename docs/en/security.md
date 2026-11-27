# ForgeMind Security

This document describes the security design and usage recommendations in the public slice.

## 1. Local Communication Boundaries

- **HTTP mode listens on loopback only**: `McpHttpServer` always registers `http://127.0.0.1:{port}/` (default `8765`, overridable via `--port` / `FORGEMIND_PORT`); the endpoints are only `POST /mcp`, `DELETE /mcp`, `GET /sse`, `GET /mcp` (SSE), `POST /messages`. **This channel performs no token / API key validation whatsoever**; its boundary relies entirely on "binding to loopback only". As soon as it is exposed through a reverse proxy or port forwarding, it is equivalent to publishing control of the local engine.
- **The bridge is local TCP**: the host's `ForgeMindServerBridgeServer` binds `127.0.0.1` only, with a system-assigned dynamic port (not a constant); the discovery information is written to `%USERPROFILE%\.forgemind\bridge.json`, from which the engine adapter reads it and performs the handshake.
- **Bridge access credentials**: `token` in `bridge.json` is used for the first-frame handshake, `reserve2` is an encrypted set of 20 request tokens (carried as the `rt` field on requests and rejected when not in the pool); `reserve1`/`reserve2` are encrypted with AES-128-CBC/PKCS7, the key is derived from the first 16 bytes of the machine code's SHA-256, and it is **written in plaintext in the `reserve3` field of the same file** — the file therefore cannot be regarded as confidential, and deleting it resets no state (on the same machine the key can be re-derived to decrypt the first-start time recorded in `reserve1`).
- **The bridge is exclusive to a single host**: before starting the bridge the host checks the `pid` in `bridge.json`; when another live host exists it only warns and skips bridge startup (`[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup`), preventing two hosts from competing for the same adapter connection.
- **Frame and session limits**: the bridge frame limit `MaxFrameBytes` = 16MB, and oversized frames are rejected outright; a session is dropped after 90s of inactivity (`[Bridge] Dropping silent session`). The frame content itself is **not encrypted**, only length-prefixed + JSON.
- Do not expose the server port to the public internet; for remote use, place it in a trusted network and forward it over a secure channel (such as an SSH tunnel).

## 2. Plugin Integrity

- When loading each DLL, the host's `PluginLoader` calls `PluginIntegrityVerifier.Verify(manifest, dllBytes)`; the result is one of four states:

| State | Trigger condition | Host behavior |
|---|---|---|
| `Trusted` | A manifest exists, `PayloadHash` matches the DLL's SHA-256, and `Signature` is verified by some trusted public key | Load, log `integrity verified (Trusted)` |
| `Development` | No manifest, or the manifest declares no `Signature` | Load (open trust, only logged) |
| `IntegrityMismatch` | `PayloadHash` does not match the DLL's actual content | **Refuse to load**: `PayloadHash does not match the DLL content` |
| `SignatureInvalid` | A `Signature` is declared but no trusted public key can verify it | **Refuse to load**: `signature could not be verified by any trusted public key` |

- Trusted public keys come from `plugin-signing-trusted.keys` next to the host executable (one Base64 DER RSA public key per line, with `#` comments and empty lines ignored); the file is not checked into the repository and is delivered by the official distribution process. **When the file is missing or empty the list is empty, so every plugin falls into the `Development` branch and signature verification is effectively skipped** — this is the normal shape for community/self-built deployments, but it means "signature verification passed" cannot be taken as a default premise.
- The signed data does not cover only the hash: `BuildSignPayload` concatenates the manifest identity fields (ModuleId / PublisherId / Version / Capabilities / compatibility range) with `PayloadHash` into a canonical string before signing, so these fields cannot be tampered with individually (algorithm: RSA PKCS#1 v1.5 + SHA-256).
- Plugin deployment forms: loose DLLs in the `plugins\` root (dragged in manually) and subdirectory packages `plugins\<package-name>\` (main DLL + same-named `.manifest.json` + dependencies, produced by the test host's staging) are both loaded; `PluginLoader` scans only the top level of one directory at a time, and `EnsurePluginsLoaded()` takes care of walking the package directories. `FORGEMIND_PLUGINS_DIR` can override the root directory. Manifest parse failures, type load failures and missing dependencies only skip that package (`[Plugins]`-prefixed log) and never interrupt the host.
- Tools injected by plugins run in **the same process as the host**, so plugin code has privileges equivalent to host code; only install plugins from trusted sources (built from the public slice or officially released).

## 3. Authorization Model

**Publicly visible security mechanisms**:
- `IAuthorizationService`: the abstract host authorization entry point, whose default implementation is `OpenAuthorizationService` (community capabilities, **returning allow for any capability directly**, parsing no license file and generating no trial licenses). The entry point is exposed as `ForgeMindServerHost.Authorization`, the single place where the host decides "whether a capability is allowed".
- Trusted ServiceOverride: a plugin can replace host services by abstract type through `serviceOverrides` in its manifest; the host itself is unaware of the concept of "commercial" and only replaces by type; if `OnLoad` fails after application, `PluginLoader` rolls back the replacements that had taken effect.
- **Replacing security-sensitive services requires two conditions**: replacing `IAuthorizationService` requires both ① the manifest's `ModuleId` hitting `SecurityOverrideAllowlist` (currently only `ForgeMind.Authorization.Commercial`) and ② the integrity state being `Trusted` (signature verified by a trusted public key). An unsigned plugin that merely forges ModuleId is rejected (log `ServiceOverride denied`).
- Plugin identity verification and manifest validation: see §2 (`PluginIntegrityVerifier` / `PluginSigningKeys`).
- Bridge connection authentication: the adapter completes local discovery through `bridge.json`, the first-frame `token` handshake, and carries the `rt` request token on subsequent requests (see §1).

**Commercial licensing**: Core provides the `IAuthorizationService` abstraction and the trusted ServiceOverride extension mechanism. The commercial licensing implementation is a closed-source plugin; the concrete licensing protocol, issuance, verification and binding logic are not part of the public slice.

## 4. Tool Permissions

- **There is no tool-level permission gate in the open slice**: `ServerPermissionChecker.RequirePermission` in each plugin always returns `null` (that is, "no interception"), so a tool's admission is actually decided by each `ITool` implementation — whether it validates parameters, restricts paths, or requires a connected engine.
- End-to-end isolation relies on only three means: loopback binding (§1), plugin integrity (§2) and `IAuthorizationService` (§3, which allows everything by default in open source). Therefore **any process that can send requests to the MCP client can in fact drive the local engine**.
- Tool exceptions are caught at the MCP layer: the HTTP endpoint returns `500 Internal server error` uniformly (plain text, no stack trace), with details written to the log (`[MCP]` / `[Bridge]` / `[Plugins]` prefixes); a tool's own failures are returned as structured errors through `ToolResult`.

## 5. Recommendations

- Expose the MCP port only to trusted clients: the HTTP channel has no authentication, and clients hold engine-operating capabilities equivalent to local administrative rights.
- `bridge.json` contains `token`, the request token set and the **plaintext AES key** (`reserve3`), and must be treated as local credentials: do not expose it to untrusted processes on a shared machine, and do not copy it to other machines (the key is derived from the local machine code, so it becomes invalid on another machine).
- When several users share the same Windows machine, mind the access permissions of `%USERPROFILE%\.forgemind\` and note that any process can read the discovery file inside it.
- In official distributions, deliver trusted public keys through `plugin-signing-trusted.keys`; otherwise signature verification is effectively off. In self-built environments, only place plugins you have verified yourself.
- Keep plugins, the host and the sample project up to date to obtain security fixes promptly.
- If you find a security issue, report it through the publisher's channel, and avoid publicly disclosing details of unfixed vulnerabilities.
