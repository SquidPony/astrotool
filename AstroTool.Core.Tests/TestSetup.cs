using System.Runtime.CompilerServices;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

internal static class TestSetup
{
    /// <summary>
    /// Run the whole suite under another ΔT model: <c>ASTROTOOL_DELTAT=EspenakMeeus dotnet test</c>. Tests never
    /// change <see cref="DeltaT.Model"/> themselves (it is process-wide); they use <see cref="DeltaT.Use"/> scopes.
    /// </summary>
    [ModuleInitializer]
    internal static void Init()
    {
        var m = Environment.GetEnvironmentVariable("ASTROTOOL_DELTAT");
        if (!string.IsNullOrEmpty(m)) DeltaT.Model = Enum.Parse<DeltaTModel>(m, ignoreCase: true);
    }
}
