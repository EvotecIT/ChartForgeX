using System;
#if NET8_0
using System.Reflection;
using System.Runtime.Versioning;
using ChartForgeX.Drawio;
using ChartForgeX.Topology;
#endif

internal static class Program {
    private static void Main() {
#if NET8_0
        string? adapterTarget = typeof(DrawioDocument).Assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;
        string? coreTarget = typeof(TopologyChart).Assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;
        if (Environment.Version.Major != 8 || adapterTarget != ".NETCoreApp,Version=v8.0" || coreTarget != ".NETStandard,Version=v2.0")
            throw new InvalidOperationException($"Unexpected draw.io consumer runtime or assets: runtime {Environment.Version}, adapter {adapterTarget}, core {coreTarget}.");
#endif
        DrawioPackageSmoke.Run();
        Console.WriteLine("Draw.io package consumer passed.");
    }
}
