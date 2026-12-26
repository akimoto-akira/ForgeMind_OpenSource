// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace ForgeMindServer.Engine;

/// <summary>
/// Host-side public utility for detecting installed Unreal Engine builds and
/// resolving a <c>.uproject</c> EngineAssociation to a concrete installation.
/// Enumerates engines registered by the Epic Launcher (<c>LauncherInstalled.dat</c>)
/// and source builds registered in the Windows registry, and matches an
/// association (launcher version like "5.4" or a source-build GUID) to an install.
/// <para>Shared by the host (engine discovery at startup, S3) and the
/// OfflineEngineKit plugin (engine / project tools). The plugin reaches it only
/// through the host exe reference, never the other way around.</para>
/// </summary>
public static class UnrealEngineLocator
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>Epic Launcher installation record file.</summary>
    private const string LauncherInstallDatPath =
        @"C:\ProgramData\Epic\UnrealEngineLauncher\LauncherInstalled.dat";

    /// <summary>Registry path where source builds register their GUID → install path mapping.</summary>
    private const string BuildsRegistrySubKey =
        @"SOFTWARE\Epic Games\Unreal Engine\Builds";

    /// <summary>
    /// New Epic Games Launcher (EGL v2) installation journal, relative to
    /// %LOCALAPPDATA%. Replaces LauncherInstalled.dat on newer launcher builds.
    /// </summary>
    private const string EglInstallationsRelativePath =
        @"com.epicgames.eglv2\installations.jsonl";

    /// <summary>One installation record line from EGL v2 installations.jsonl.</summary>
    private sealed class EglInstallationEntry
    {
        public string InstallationId { get; set; } = "";
        public bool Complete { get; set; }
        public string Dir { get; set; } = "";
        public string Platform { get; set; } = "";
        public string Namespace { get; set; } = "";
        public string ItemId { get; set; } = "";
        public string ArtifactId { get; set; } = "";
        public string Version { get; set; } = "";
        public string WrittenAt { get; set; } = "";
    }

    /// <summary>
    /// Collects all Unreal Engine installations (deduplicated):
    /// ① Epic Launcher record file (LauncherInstalled.dat);
    /// ② source builds registered under HKCU\SOFTWARE\Epic Games\Unreal Engine\Builds
    ///    (Windows-only, requires Capability.Registry);
    /// ③ new Epic Games Launcher v2 journal (%LOCALAPPDATA%\com.epicgames.eglv2\installations.jsonl).
    /// </summary>
    public static UnrealEngineInstallInfo[] GetAllUnrealApplications()
    {
        var result = new List<UnrealEngineInstallInfo>();

        // ① Epic Launcher installed engines
        FileInfo installInfoFile = new(LauncherInstallDatPath);
        if (installInfoFile.Exists)
        {
            try
            {
                string? json = UnrealTextReader.LoadStringAuto(installInfoFile);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    LauncherInstallList? list = JsonSerializer.Deserialize<LauncherInstallList>(json, JsonOptions);
                    if (list?.InstallationList != null)
                        result.AddRange(list.InstallationList);
                }
            }
            catch
            {
                // Ignore malformed LauncherInstalled.dat
            }
        }

        // ② Source builds from the registry (Windows only)
        if (OperatingSystem.IsWindows())
        {
            try
            {
                using RegistryKey? unrealBuildKey = Registry.CurrentUser.OpenSubKey(BuildsRegistrySubKey);
                if (unrealBuildKey != null)
                {
                    foreach (string buildName in unrealBuildKey.GetValueNames())
                    {
                        try
                        {
                            if (!Guid.TryParse(buildName, out Guid guid))
                                continue;

                            if (unrealBuildKey.GetValue(buildName) is not string buildPath ||
                                string.IsNullOrWhiteSpace(buildPath))
                            {
                                continue;
                            }

                            DirectoryInfo buildLocation = new(buildPath);

                            // Load the per-build version descriptor
                            FileInfo buildVersionFile =
                                new(Path.Combine(buildLocation.FullName, "Engine", "Build", "Build.version"));
                            string? buildVersionString = UnrealTextReader.LoadString(buildVersionFile, Encoding.UTF8);
                            if (buildVersionString == null)
                                continue;

                            UnrealBuildInfo? buildInfo =
                                JsonSerializer.Deserialize<UnrealBuildInfo>(buildVersionString, JsonOptions);
                            if (buildInfo == null)
                                continue;

                            result.Add(new UnrealEngineInstallInfo
                            {
                                AppName = "Binary build at " + buildLocation.FullName,
                                InstallLocation = buildLocation.FullName,
                                NamespaceId = "regUe",
                                ArtifactId = "Build_" + buildLocation.FullName,
                                ItemId = guid.ToString("N"),
                                AppVersion = buildInfo.Value.ToString()
                            });
                        }
                        catch
                        {
                            // Skip malformed registry entries
                        }
                    }
                }
            }
            catch
            {
                // Registry unavailable — launcher results still apply
            }
        }

        // ③ New Epic Games Launcher v2 installation journal
        result.AddRange(ReadEglInstallations());

        // Deduplicate across all sources: the same installation can appear
        // multiple times in the EGL journal and in both launcher files.
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var unique = new List<UnrealEngineInstallInfo>(result.Count);
        foreach (UnrealEngineInstallInfo info in result)
        {
            string key = $"{info.NamespaceId}|{info.AppName}|{NormalizeInstallLocation(info.InstallLocation)}";
            if (seen.Add(key))
                unique.Add(info);
        }

        return unique.ToArray();
    }

    /// <summary>
    /// Reads the EGL v2 JSONL installation journal. Only complete engine
    /// installations (artifactId "UE_&lt;version&gt;") are returned; plugin
    /// sidecars such as FabPlugin_* / QuixelBridge_* are ignored. Repeated
    /// snapshots of the same installationId are collapsed to the latest one.
    /// </summary>
    private static IEnumerable<UnrealEngineInstallInfo> ReadEglInstallations()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
            return Array.Empty<UnrealEngineInstallInfo>();

        string path = Path.Combine(localAppData, EglInstallationsRelativePath);
        if (!File.Exists(path))
            return Array.Empty<UnrealEngineInstallInfo>();

        var latestById = new Dictionary<string, EglInstallationEntry>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (string line in File.ReadLines(path, Encoding.UTF8))
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                EglInstallationEntry? entry;
                try
                {
                    entry = JsonSerializer.Deserialize<EglInstallationEntry>(line, JsonOptions);
                }
                catch
                {
                    // Skip malformed lines (including the journal header line)
                    continue;
                }

                if (entry == null || !entry.Complete || string.IsNullOrWhiteSpace(entry.Dir))
                    continue;
                // Only engine installments, not FabPlugin_* / QuixelBridge_* sidecars.
                if (!entry.ArtifactId.StartsWith("UE_", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (string.IsNullOrWhiteSpace(entry.Version))
                    continue;

                string id = string.IsNullOrWhiteSpace(entry.InstallationId)
                    ? NormalizeInstallLocation(entry.Dir)
                    : entry.InstallationId;

                if (!latestById.TryGetValue(id, out EglInstallationEntry? existing) ||
                    string.CompareOrdinal(entry.WrittenAt, existing.WrittenAt) >= 0)
                {
                    latestById[id] = entry;
                }
            }
        }
        catch
        {
            // Journal unavailable or locked — other sources still apply
        }

        return latestById.Values.Select(e => new UnrealEngineInstallInfo
        {
            AppName = e.ArtifactId,
            AppVersion = e.Version,
            InstallLocation = e.Dir,
            NamespaceId = string.IsNullOrWhiteSpace(e.Namespace) ? "ue" : e.Namespace,
            ItemId = e.ItemId,
            ArtifactId = e.ArtifactId
        }).ToArray();
    }

    private static string NormalizeInstallLocation(string location)
    {
        if (string.IsNullOrWhiteSpace(location))
            return "";
        try
        {
            return Path.GetFullPath(location)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return location.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
    }

    /// <summary>
    /// Whether any Unreal Engine (launcher or source build) is installed.
    /// </summary>
    public static bool IsUnrealEngineInstalled()
    {
        foreach (UnrealEngineInstallInfo info in GetAllUnrealApplications())
        {
            string ns = info.NamespaceId?.ToLowerInvariant() ?? "";
            if (ns is "ue" or "regue")
            {
                if ((info.AppName ?? "").ToLowerInvariant().StartsWith("ue_"))
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Resolves a .uproject EngineAssociation to an installed engine:
    /// first by GUID (source builds), then by "UE_&lt;version&gt;" app name (launcher builds).
    /// Returns <see langword="null"/> when nothing matches.
    /// </summary>
    public static UnrealEngineInstallInfo? FindUnrealEngine(string association)
    {
        UnrealEngineInstallInfo[] allApplications = GetAllUnrealApplications();

        // GUID association → source build registered in the registry
        if (Guid.TryParse(association, out Guid guid))
        {
            string guidString = guid.ToString("N");

            foreach (UnrealEngineInstallInfo app in allApplications)
            {
                if (app.ItemId == guidString)
                {
                    string ns = app.NamespaceId?.ToLowerInvariant() ?? "";
                    if (ns == "regue")
                        return app;

                    if (ns == "ue" && (app.AppName ?? "").ToLowerInvariant().StartsWith("ue_"))
                        return app;
                }
            }
        }

        // Version association → launcher build named "UE_<version>"
        foreach (UnrealEngineInstallInfo app in allApplications)
        {
            if (app.AppName == "UE_" + association)
                return app;
        }

        return null;
    }
}
