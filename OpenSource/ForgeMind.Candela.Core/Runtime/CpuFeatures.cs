// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Hoshino Kennji

using System.Runtime.Intrinsics.X86;

namespace ForgeMind.Candela.Runtime;

/// <summary>Kernel dispatch targets selected at process start.</summary>
public enum CpuBackend
{
    /// <summary>No vector unit detected; portable loops only.</summary>
    Scalar = 0,

    /// <summary>SSE4.2 wide path.</summary>
    Sse42 = 1,

    /// <summary>AVX2 wide path (256-bit).</summary>
    Avx2 = 2,

    /// <summary>AVX-512 foundation (512-bit).</summary>
    Avx512 = 3
}

/// <summary>
/// Runtime CPU capability probe.
/// <para>The model runs on CPU only, and the installed base includes machines without AVX2 or
/// AVX-512, so the kernel target must be decided once at start from the actual capability bits and
/// never assumed from the build machine. An AVX-512 build executed on a machine without it faults
/// with an illegal instruction, which is exactly the failure this probe exists to prevent.</para>
/// </summary>
public static class CpuFeatures
{
    /// <summary>Best kernel target this machine can execute.</summary>
    public static CpuBackend Detect()
    {
        // X86 classes report IsSupported=false on non-x86 hosts, so an ARM machine falls through to
        // Scalar instead of crashing on a reference to an unavailable instruction set.
        if (Avx512F.IsSupported)
            return CpuBackend.Avx512;

        if (Avx2.IsSupported)
            return CpuBackend.Avx2;

        if (Sse42.IsSupported)
            return CpuBackend.Sse42;

        return CpuBackend.Scalar;
    }

    /// <summary>Human-readable description of the selected target, for diagnostics output.</summary>
    public static string Describe(CpuBackend backend) => backend switch
    {
        CpuBackend.Avx512 => "avx512f",
        CpuBackend.Avx2 => "avx2",
        CpuBackend.Sse42 => "sse4.2",
        _ => "scalar"
    };

    /// <summary>Number of lanes a single vector register holds for 32-bit floats on the given target.</summary>
    public static int FloatLanes(CpuBackend backend) => backend switch
    {
        CpuBackend.Avx512 => 16,
        CpuBackend.Avx2 => 8,
        CpuBackend.Sse42 => 4,
        _ => 1
    };
}
