using System.Text.Json;
using ChartForgeX.Mermaid;
using ChartForgeX.Themes;
using ChartForgeX.VisualArtifacts;
using Microsoft.Playwright;
using Xunit;
namespace ChartForgeX.Tests;
public sealed partial class MermaidNotationReferenceRenderingTests {
    [MermaidReferenceTheory] [Trait("Category","MermaidReference")]
    [InlineData(false,390)] [InlineData(true,390)] [InlineData(false,1100)] [InlineData(true,1100)]
    public async Task OmittedSequenceRolesAndViewGeometryAreComparedWithPinnedSourcePolicies(bool dark,int width) {
        var corpus=Path.Combine(TestRepository.Root,"tests","mermaid-conformance");using var manifest=JsonDocument.Parse(File.ReadAllText(Path.Combine(corpus,"compatibility.json")));var reference=manifest.RootElement.GetProperty("references").GetProperty("12");var bundle=Path.Combine(corpus,"node_modules",reference.GetProperty("package").GetString()!);using var installed=JsonDocument.Parse(File.ReadAllText(Path.Combine(bundle,"package.json")));Assert.Equal(reference.GetProperty("version").GetString(),installed.RootElement.GetProperty("version").GetString());var source=SequenceDefaultSourceFixture.Canonical();var result=MermaidRenderer.Render(source,new MermaidRenderOptions{WarningPolicy=MermaidWarningPolicy.Reject,Presentation=new MermaidPresentationOptions{ThemeMode=dark?ThemeMode.Dark:ThemeMode.Light,FontFamily=BrowserProofFonts.Family},Sequence=new MermaidSequenceRenderOptions{Width=width-32,Height=820}});Assert.Empty(result.Diagnostics);var artifact=result.Artifact!;var svg=artifact.ToSvg();var png=artifact.ToPng();var html="<style>body{margin:0;padding:16px;box-sizing:border-box}section{max-width:100%;overflow:auto;margin-bottom:24px}svg,img{display:block;max-width:none}</style><section id='reference'></section><section id='native'>"+svg+"</section><section><img id='png' src='data:image/png;base64,"+Convert.ToBase64String(png)+"'></section>";await using var session=await BrowserProofFonts.OpenAsync(html,width,1000);await session.Page.AddScriptTagAsync(new PageAddScriptTagOptions{Path=Path.Combine(bundle,"dist","mermaid.min.js")});var observed=await ObserveAsync(session.Page,source,"",dark,new Dictionary<string,int>{{"sequence-participant",2},{"sequence-message",2},{"sequence-note",1}});var roles=await session.Page.EvaluateReferenceJsonAsync("""
            () => Object.fromEntries(['reference','native'].map(id=>{const s=document.querySelector('#'+id+' svg');return [id,{bottom:s.querySelectorAll(id==='reference'?'.actor-bottom':'[data-cfx-role="sequence-participant-footer"]').length,lines:[...s.querySelectorAll(id==='reference'?'.actor-line':'[data-cfx-role="sequence-lifeline"]')].map(e=>({width:getComputedStyle(e).strokeWidth,dash:getComputedStyle(e).strokeDasharray})),text:[...s.querySelectorAll('text')].map(t=>({text:t.textContent,size:parseFloat(getComputedStyle(t).fontSize)}))}]}))
            """);var stem="sequence-source-defaults-reference12-"+width+(dark?"-dark":"-light");await CaptureAsync(session.Page,stem,svg,png,artifact.ToInterchangeJson(),observed);if(Environment.GetEnvironmentVariable("CFX_BROWSER_CAPTURE_DIRECTORY") is {Length:>0} output)File.WriteAllText(Path.Combine(output,stem+".roles.json"),roles.GetRawText());foreach(var surface in new[]{"reference","native"}){Assert.Equal(2,roles.GetProperty(surface).GetProperty("bottom").GetInt32());Assert.All(roles.GetProperty(surface).GetProperty("lines").EnumerateArray(),e=>{Assert.Equal(surface=="reference"?"2px":"0.5px",e.GetProperty("width").GetString());Assert.Equal("none",e.GetProperty("dash").GetString());});
            // Unset text roles inherit the host typography, including the message.
            var expectedSize = surface == "reference" ? 16 : Assert.IsType<SequenceArtifact>(artifact.Model).Theme.Typography.DataLabelSize;
            foreach (var caption in new[] { "Review", "Check", "Complete note" }) {
                var text = roles.GetProperty(surface).GetProperty("text").EnumerateArray().First(e => e.GetProperty("text").GetString() == caption);
                Assert.Equal(expectedSize, text.GetProperty("size").GetDouble());
            }
            Assert.Contains("Review work",observed.GetProperty(surface+"Text").GetString());}Assert.Empty(observed.GetProperty("clip").EnumerateArray());Assert.Equal(0,observed.GetProperty("nativeScripts").GetInt32());InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }
}
