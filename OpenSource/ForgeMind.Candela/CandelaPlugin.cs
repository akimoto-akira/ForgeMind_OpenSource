// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using ForgeMindServer.Authorization;
using ForgeMindServer.Plugins;

namespace ForgeMind.Candela;

/// <summary>
/// Candela runtime plugin: registers the local translation tool (<see cref="CandelaTool"/>) so the
/// host can reach the shipped model package.
/// <para>The package itself is a data payload next to the DLL, not embedded in it. Keeping weights out
/// of the assembly means the plugin can ship through the open-source export unchanged while the model
/// payload stays a separate, access-controlled artifact.</summary>
public sealed class CandelaPlugin : IPlugin
{
    public string Name => "ForgeMind.Candela";

    public string Version => "0.1.0";

    public string Description =>
        "Candela local model runtime: tokenizer-backed inspection and translation entry for the shipped CPU model";

    public ModuleIdentity Identity => new()
    {
        ModuleId = "ForgeMind.Candela",
        PublisherId = "ForgeMind",
        Version = "0.1.0",
        MinCoreVersion = "",
        MaxCoreVersion = "",
        Capabilities = ["translate"]
    };

    public void OnLoad(IPluginContext context)
    {
        // Only the plugin's own directory is used to resolve the payload: the host directory belongs
        // to the host, and a model directory found there would make two deployments collide.
        context.RegisterTool(new CandelaTool(context.PluginDirectory, context.HostDirectory, context.Logger));
    }

    public void OnUnload()
    {
        // The tool instance is held by the host tool table for the process lifetime.
    }
}
