#if NET
using System.Reflection;
using Xunit;

namespace ChartForgeX.Tests.Api;

/// <summary>The public API of every published assembly against the baselines under <c>api/</c>.</summary>
public sealed class ApiSurfaceTests {
    [Theory]
    [InlineData("ChartForgeX")]
    [InlineData("ChartForgeX.Visuals")]
    [InlineData("ChartForgeX.Stories")]
    [InlineData("ChartForgeX.Interactivity")]
    [InlineData("ChartForgeX.Interactivity.Html")]
    [InlineData("ChartForgeX.Mermaid")]
    [InlineData("ChartForgeX.Markup")]
    [InlineData("ChartForgeX.Markup.Mermaid")]
    [InlineData("ChartForgeX.Drawio")]
    public void PublicApi_MatchesTheBaseline(string assembly) => ApiSurface.AssertMatches(Assembly.Load(assembly), assembly + ".txt");
}
#endif
