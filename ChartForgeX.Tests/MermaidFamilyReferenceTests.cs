using System.Text.Json;
using System.Text.Json.Nodes;
using ChartForgeX.Mermaid;
using ChartForgeX.Themes;
using ChartForgeX.VisualArtifacts;
using Microsoft.Playwright;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>
/// Renders every accepted corpus source with pinned Mermaid 12 and natively, and compares the visible words.
/// Words shown by only one side must match tests/mermaid-conformance/reference-differences.json, which also says why.
/// </summary>
public sealed class MermaidFamilyReferenceTests {
    private static readonly string Corpus = Path.Combine(TestRepository.Root, "tests", "mermaid-conformance");

    public static IEnumerable<object[]> Families() => Fixtures().Select(name => name.Split('-')[0]).Distinct().OrderBy(name => name, StringComparer.Ordinal)
        .SelectMany(family => new[] { new object[] { family, false }, new object[] { family, true } });

    [Fact]
    public void RecordedDifferencesNameExistingFixturesAndSayWhy() {
        var fixtures = Fixtures().ToHashSet(StringComparer.Ordinal);
        Assert.All(Recorded(), pair => {
            Assert.Contains(pair.Key, fixtures);
            Assert.False(string.IsNullOrWhiteSpace((string?)pair.Value!["reason"]), pair.Key);
        });
    }

    [MermaidReferenceTheory]
    [Trait("Category", "MermaidReference")]
    [MemberData(nameof(Families))]
    public async Task VisibleWordsMatchCurrentMermaidExceptForRecordedDifferences(string family, bool dark) {
        var recorded = Recorded();
        var captures = Environment.GetEnvironmentVariable("CFX_BROWSER_CAPTURE_DIRECTORY");
        await using var session = await InteractiveChartBrowser.OpenAsync("<main></main>", 1500, 900);
        var page = session.Page;
        // Relative dates and formats without a year read the same clock on every run.
        await page.Clock.SetFixedTimeAsync(new DateTime(2028, 2, 20, 12, 0, 0, DateTimeKind.Utc));
        await page.AddScriptTagAsync(new PageAddScriptTagOptions { Path = Path.Combine(Corpus, "node_modules", "mermaid", "dist", "mermaid.min.js") });
        await BrowserProofCaptions.InstallAsync(page);
        var mismatches = new List<string>(); var observations = new JsonObject();
        foreach (var name in Fixtures().Where(name => name.Split('-')[0] == family)) {
            var source = MermaidConformanceCorpusTests.Read("fixtures", name + ".mmd");
            var options = MermaidConformanceCorpusTests.Options(name + ".mmd");
            options.Presentation = new MermaidPresentationOptions { ThemeMode = dark ? ThemeMode.Dark : ThemeMode.Light };
            var artifact = MermaidRenderer.Render(source, options).Artifact!;
            var observed = await page.EvaluateReferenceJsonAsync(CompareScript, new { source, dark, name, svg = artifact.ToSvg(), png = Convert.ToBase64String(artifact.ToPng()) });
            Assert.Equal(0, observed.GetProperty("nativeScripts").GetInt32());
            Assert.True(observed.GetProperty("pngWidth").GetInt32() > 0, name);
            var expected = recorded[name] as JsonObject;
            foreach (var side in new[] { "mermaidFails", "onlyMermaid", "onlyNative" }) {
                var actual = observed.GetProperty(side).EnumerateArray().Select(value => value.GetString()!).ToArray();
                var known = (expected?[side] as JsonArray)?.Select(value => (string)value!).ToArray() ?? Array.Empty<string>();
                if (!actual.SequenceEqual(known, StringComparer.Ordinal)) mismatches.Add(name + " " + side + ": [" + string.Join(", ", actual) + "] instead of [" + string.Join(", ", known) + "]");
            }
            observations[name] = JsonNode.Parse(observed.GetRawText());
            if (string.IsNullOrEmpty(captures)) continue;
            Directory.CreateDirectory(captures);
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(captures, "family-" + name + (dark ? "-dark" : "-light") + ".png"), FullPage = true });
        }
        if (!string.IsNullOrEmpty(captures)) File.WriteAllText(Path.Combine(captures, "family-" + family + (dark ? "-dark" : "-light") + ".json"), observations.ToJsonString());
        Assert.True(mismatches.Count == 0, string.Join(Environment.NewLine, mismatches));
    }

    [MermaidReferenceTheory]
    [Trait("Category", "MermaidReference")]
    [InlineData("<tspan>Fast </tspan><tspan>Food</tspan>", "Fast,Food")]
    [InlineData("<tspan>Fast</tspan><tspan dx='6'>Food</tspan>", "Fast,Food")]
    [InlineData("<tspan>Fast</tspan><tspan font-weight='bold'>Food</tspan>", "")]
    [InlineData("<tspan x='10'>Fast</tspan><tspan x='10' dy='1.2em'>Food</tspan>", "")]
    public async Task OnlyWrappedOrTouchingTextSpellsOneWord(string runs, string differences) {
        await using var session = await InteractiveChartBrowser.OpenAsync("<main></main>", 400, 200);
        var observed = await session.Page.EvaluateReferenceJsonAsync("({runs}) => {" + WordScript + """
                const read=content=> { document.body.innerHTML=`<svg width="300" height="100"><text x="10" y="30" font-family="Arial">${content}</text></svg>`; return captions(document.querySelector('svg')); };
                const split=read(runs), whole=read('FastFood'); return {split:only(split,whole),whole:only(whole,split)};
            }
            """, new { runs });
        Assert.Equal(differences, string.Join(",", observed.GetProperty("split").EnumerateArray().Select(value => value.GetString())));
        Assert.Equal(differences.Length == 0 ? 0 : 1, observed.GetProperty("whole").GetArrayLength());
    }

    private static JsonObject Recorded() => JsonNode.Parse(File.ReadAllText(Path.Combine(Corpus, "reference-differences.json")))!["fixtures"]!.AsObject();

    private static IEnumerable<string> Fixtures() => Directory.EnumerateFiles(Path.Combine(Corpus, "fixtures"), "*.mmd")
        .Select(path => Path.GetFileNameWithoutExtension(path)!).OrderBy(name => name, StringComparer.Ordinal);

    private const string WordScript = """

            // One entry per caption, holding its painted lines in order. Text hidden by any ancestor or without a box is not painted.
            const captions=root=> {
                const owners=new Map(); if(!root) return [];
                const walker=document.createTreeWalker(root,NodeFilter.SHOW_TEXT), range=document.createRange();
                while(walker.nextNode()) {
                    const node=walker.currentNode, parent=node.parentElement;
                    if(!node.textContent.trim()||parent.closest('style,script,title,desc,defs,metadata')||!parent.checkVisibility({opacityProperty:true,visibilityProperty:true})) continue;
                    range.selectNodeContents(node); const boxes=[...range.getClientRects()].filter(box=>box.width>0&&box.height>0); if(!boxes.length) continue;
                    const owner=parent.closest('text,foreignObject')??parent, lines=owners.get(owner)??[], line=lines.at(-1), box=boxes[0]; owners.set(owner,lines);
                    // Styled runs beside each other are one line; a visible gap between them separates words even without a space in the text.
                    if(line&&Math.min(line.box.bottom,box.bottom)-Math.max(line.box.top,box.top)>Math.min(line.box.height,box.height)/2) {
                        line.text+=(box.left-line.box.right>1||line.box.left-box.right>1?' ':'')+node.textContent; line.box=boxes.at(-1);
                    } else lines.push({text:node.textContent,box:boxes.at(-1)});
                }
                return [...owners.values()].map(lines=>lines.map(line=>line.text));
            };
            const words=text=>text.split(/[^\p{L}\p{N}_.%$€+-]+/u).filter(Boolean);
            // Wrapping can split a word, so both sides may also spell one across neighbouring lines of a caption. Parts of longer words do not count.
            const spellings=lines=> {
                const parts=lines.flatMap(line=>words(line).map((text,index)=>({text,starts:index===0}))), found=[];
                parts.forEach((part,start)=> { let text=part.text; found.push({text,start,end:start});
                    for(let end=start+1;end<parts.length&&end-start<8&&parts[end].starts;end++) found.push({text:text+=parts[end].text,start,end}); });
                return {parts,found};
            };
            const only=(own,other)=> {
                const shown=new Set(other.flatMap(caption=>spellings(caption).found.map(item=>item.text)));
                return [...new Set(own.flatMap(caption=> { const {parts,found}=spellings(caption), covered=new Set();
                    for(const item of found) if(shown.has(item.text)) for(let i=item.start;i<=item.end;i++) covered.add(i);
                    return parts.filter((_,index)=>!covered.has(index)).map(part=>part.text); }))].sort();
            };
        """;

    // Words are compared without counts or order: layouts differ, but neither side may lose or invent a fact.
    private const string CompareScript = "async ({source,dark,name,svg,png}) => {" + WordScript + """
            const paper=dark?'#171b23':'#fff', ink=dark?'#edf2f7':'#182235';
            document.body.innerHTML=`<style>body{margin:0;padding:12px;font:13px Arial;background:${paper};color:${ink}}main{display:flex;gap:16px;align-items:flex-start}
                section{flex:1;min-width:0}section svg,section img{max-width:100%!important;max-height:860px;height:auto}</style><h3>${name}: Mermaid 12, native SVG, native PNG</h3>
                <main><section id="reference"></section><section id="native"></section><section><img id="png"></section></main>`;
            mermaid.initialize({startOnLoad:false,deterministicIds:true,securityLevel:'strict',theme:dark?'dark':'default',look:'classic',fontFamily:'Arial'});
            const mermaidFails=[];
            try { document.querySelector('#reference').innerHTML=(await mermaid.render('reference-diagram',source)).svg; }
            catch(error) { mermaidFails.push(String(error.message??error).split('\n')[0]); }
            document.querySelectorAll('body>#dreference-diagram,body>#reference-diagram').forEach(node=>node.remove());
            document.querySelector('#native').innerHTML=svg;
            const image=document.querySelector('#png'); image.src='data:image/png;base64,'+png; await image.decode();
            // Mermaid gives commits without an id a random hash after their sequence number.
            const reference=captions(document.querySelector('#reference svg')).map(pieces=>pieces.map(text=>text.replace(/\b\d+-[0-9a-f]{7}\b/g,'<commit>')));
            // Styled captions are painted as captured glyphs, so a caption only counts when the shared observer finds its ink.
            await window.cfxCaptionPrepareRaster(document.querySelector('#native'));
            const nativeRoot=document.querySelector('#native svg');
            const native=[...captions(nativeRoot),...[...nativeRoot.querySelectorAll('[data-cfx-caption]')].filter(node=>window.cfxReferenceLabelText(node)).map(node=>node.dataset.cfxCaption.split('\n'))];
            return {mermaidFails,onlyMermaid:mermaidFails.length?[]:only(reference,native),onlyNative:mermaidFails.length?[]:only(native,reference),
                nativeScripts:document.querySelectorAll('#native script,#native foreignObject').length,pngWidth:image.naturalWidth};
        }
        """;
}
