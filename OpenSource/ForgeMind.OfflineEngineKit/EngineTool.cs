// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji


using ForgeMindServer;
using ForgeMindServer.Compat;
using ForgeMindServer.Engine;

namespace ForgeMind.OfflineEngineKit;

/// <summary>
/// Unreal Engine installation detection and configuration tool.
/// Engine discovery (launcher records, registry source builds and the EGL v2
/// installation journal) is delegated to the host single point
/// <see cref="UnrealEngineLocator"/>; this tool surfaces it as actions.
/// </summary>
public class EngineTool : ITool
{
    private readonly ServerPermissionChecker _permChecker;

    internal EngineTool(ServerPermissionChecker permChecker)
    {
        _permChecker = permChecker;
    }

    /// <summary>Engine-agnostic tool name.</summary>
    public string Name => "engine";

    public string Description =>
        "Detect engine installations and resolve project-engine associations. " +
        "Actions: 'list' (all installed engines, with install location, version and identifiers), " +
        "'is_installed' (whether any engine is present on this machine), " +
        "'match' (resolve a project's engine association — a version string or a source-build GUID — " +
        "to the matching installed engine).";

    public string GetDisplayName() => "Engine Detection";

    public Dictionary<string, object> GetParameterSchema()
    {
        return new Dictionary<string, object>
        {
            ["type"] = "object",
            ["properties"] = new Dictionary<string, object>
            {
                ["action"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "The action to perform: list, is_installed, match",
                    ["enum"] = new[] { "list", "is_installed", "match" }
                },
                ["association"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "Engine association from a .uproject file (for 'match' action): " +
                                     "a launcher version like '5.4' or a source-build GUID"
                }
            },
            ["required"] = new[] { "action" }
        };
    }

    public ToolResult Execute(Guid callerId, Dictionary<string, object> parameters)
    {
        string? permError = _permChecker.RequirePermission(Name);
        if (permError != null)
            return ToolResult.Failed(permError);

        if (!parameters.TryGetValue("action", out object? actionObj))
            return ToolResult.Failed("Missing 'action' parameter");

        string action = actionObj?.ToString()?.ToLowerInvariant() ?? "";

        // Route by engine version: one branch per supported version. Currently all versions
        // fall through to RunByAction; if a version diverges later, modify its case directly.
        // 'match' routes by its association when present; list / is_installed have no specific version,
        // and null (GUID / unlisted version) falls through to default.
        EngineVersion? engineVersion = parameters.TryGetValue("association", out object? assocObj)
            ? EngineVersions.FromAssociation(assocObj?.ToString())
            : null;

        return engineVersion switch
        {
            EngineVersion.UE_5_0 => RunByAction(action, parameters),
            EngineVersion.UE_5_1 => RunByAction(action, parameters),
            EngineVersion.UE_5_2 => RunByAction(action, parameters),
            EngineVersion.UE_5_3 => RunByAction(action, parameters),
            EngineVersion.UE_5_4 => RunByAction(action, parameters),
            EngineVersion.UE_5_5 => RunByAction(action, parameters),
            EngineVersion.UE_5_6 => RunByAction(action, parameters),
            EngineVersion.UE_5_7 => RunByAction(action, parameters),
            EngineVersion.UE_5_8 => RunByAction(action, parameters),
            _ => RunByAction(action, parameters)
        };
    }

    /// <summary>
    /// Action dispatch shared across all versions (list / is_installed / match).
    /// If a version diverges later, modify the corresponding case in <see cref="Execute"/> to branch differently.
    /// </summary>
    private static ToolResult RunByAction(string action, Dictionary<string, object> parameters) =>
        action switch
        {
            "list" => ExecuteList(),
            "is_installed" => ExecuteIsInstalled(),
            "match" => ExecuteMatch(parameters),
            _ => ToolResult.Failed($"Unknown action: {action}")
        };

    // ===== action: list =====

    private static ToolResult ExecuteList()
    {
        UnrealEngineInstallInfo[] engines = GetAllUnrealApplications();

        if (engines.Length == 0)
        {
            return ToolResult.Successful("No Unreal Engine installation found on this machine",
                new { engines = Array.Empty<object>() });
        }

        return ToolResult.Successful($"Found {engines.Length} Unreal Engine installation(s)",
            new
            {
                engines = engines.Select(e => new
                {
                    appName = e.AppName,
                    appVersion = e.AppVersion,
                    installLocation = e.InstallLocation,
                    namespaceId = e.NamespaceId,
                    itemId = e.ItemId
                }).ToArray()
            });
    }

    // ===== action: is_installed =====

    private static ToolResult ExecuteIsInstalled()
    {
        bool installed = IsUnrealEngineInstalled();
        return ToolResult.Successful(
            installed
                ? "Unreal Engine is installed on this machine"
                : "Unreal Engine is NOT installed on this machine",
            new { isInstalled = installed });
    }

    // ===== action: match =====

    private static ToolResult ExecuteMatch(Dictionary<string, object> parameters)
    {
        if (!parameters.TryGetValue("association", out object? assocObj) ||
            string.IsNullOrWhiteSpace(assocObj?.ToString()))
        {
            return ToolResult.Failed("Missing 'association' parameter (e.g. '5.4' or a source-build GUID)");
        }

        string association = assocObj.ToString()!;
        UnrealEngineInstallInfo? engine = FindUnrealEngine(association);

        if (engine == null)
        {
            return ToolResult.Failed(
                $"No installed Unreal Engine matches association '{association}'");
        }

        UnrealEngineInstallInfo found = engine.Value;
        return ToolResult.Successful(
            $"Association '{association}' resolved to engine '{found.AppName}' at '{found.InstallLocation}'",
            new
            {
                appName = found.AppName,
                appVersion = found.AppVersion,
                installLocation = found.InstallLocation,
                namespaceId = found.NamespaceId,
                itemId = found.ItemId
            });
    }

    // ===== Engine discovery helpers =====
    //
    // Merged into the host single point ForgeMindServer.Engine.UnrealEngineLocator
    // (① LauncherInstalled.dat, ② registry source builds, ③ EGL v2 journal + dedup).
    // The kit previously carried a full copy of this logic, which drifted: only the
    // kit's copy knew about the new EGL v2 installation journal. Delegate instead.

    /// <summary>
    /// Collects all Unreal Engine installations (deduplicated) through the host locator.
    /// </summary>
    internal static UnrealEngineInstallInfo[] GetAllUnrealApplications()
        => UnrealEngineLocator.GetAllUnrealApplications();

    /// <summary>
    /// Whether any Unreal Engine (launcher or source build) is installed.
    /// </summary>
    private static bool IsUnrealEngineInstalled()
        => UnrealEngineLocator.IsUnrealEngineInstalled();

    /// <summary>
    /// Resolves a .uproject EngineAssociation to an installed engine.
    /// Returns <see langword="null"/> when nothing matches.
    /// </summary>
    internal static UnrealEngineInstallInfo? FindUnrealEngine(string association)
        => UnrealEngineLocator.FindUnrealEngine(association);
}
