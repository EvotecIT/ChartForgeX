using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using Precise=ChartForgeX.Rendering.ChartColorMath.PreciseColor;
namespace ChartForgeX.Mermaid;
/// <summary>A finite native materialization of common and Sequence preset roles; no runtime expression interpreter.</summary>
internal sealed partial class MermaidThemePreset {
    private readonly Dictionary<string,ChartColor> _colors;
    private readonly ChartColor[]? _backgrounds,_borders;
    private readonly bool _topology,_authoredBackgrounds,_authoredBorders;
    private readonly HashSet<string> _authored;
    internal readonly string? Name;
    private MermaidThemePreset(string? name,Dictionary<string,ChartColor> colors,ChartColor[]? backgrounds,ChartColor[]? borders,bool topology,IEnumerable<string> authored,bool authoredBackgrounds,bool authoredBorders){Name=name;_authored=new HashSet<string>(authored,StringComparer.Ordinal);_authoredBackgrounds=authoredBackgrounds;_authoredBorders=authoredBorders;_colors=colors;_backgrounds=backgrounds;_borders=borders;_topology=topology;}
    internal static bool IsKnown(string? name)=>IsNative(name)||IsPreset(name);
    /// <summary>Mermaid's own default theme and its dark mode select the native Graphite theme in the matching mode.</summary>
    internal static bool IsNative(string? name)=>name is "default" or "dark";
    /// <summary>Named alternative Mermaid looks that a source opts into explicitly.</summary>
    internal static bool IsPreset(string? name)=>name is "base" or "forest" or "neutral" or "neo" or "neo-dark" or "redux" or "redux-dark" or "redux-color" or "redux-dark-color";
    internal static MermaidThemePreset Create(string? name,bool hostTheme,Dictionary<string,Precise> authored,bool darkMode,ChartColor[]? backgrounds,ChartColor[]? borders,bool topology=false,bool family=false) {
        var selected=IsPreset(name)&&!hostTheme?name:null;
        var values=selected!=null?Seed(selected):new Dictionary<string,Precise>(StringComparer.Ordinal);
        if((topology||family)&&selected!=null)SeedTopologyRoles(selected,values);
        foreach(var pair in authored)values[pair.Key]=pair.Value;
        if(selected!=null){DeriveRoles(selected,values,darkMode);if(topology||family)DeriveTopologyRoles(selected,values,darkMode);}
        // Upstream calculate replays authored literals after its derived-role assignments.
        foreach(var pair in authored)values[pair.Key]=pair.Value;
        // A host theme owns every colour the source did not name directly, so nothing is derived for it.
        if(family&&!hostTheme)DeriveFamilyRoles(selected,values,darkMode,backgrounds??DefaultBackgrounds(selected),borders??DefaultBorders(selected));
        // The base colours fill whole theme tokens, which a host theme replaces; individually named marks remain.
        if(family&&hostTheme)foreach(var role in MermaidThemeFamilies.BaseColors)values.Remove(role);
        var colors=new Dictionary<string,ChartColor>(StringComparer.Ordinal);foreach(var pair in values)colors[pair.Key]=pair.Value.ToColor();
        // A host theme replaces the shared outline and tint arrays. Sequence keeps authored arrays as literal participant colours.
        var palette=(name=="redux-color"||name=="redux-dark-color")&&!(family&&hostTheme);
        return new MermaidThemePreset(selected,colors,palette?Clone(backgrounds??DefaultBackgrounds(selected)):null,palette?Clone(borders??DefaultBorders(selected)):null,topology,authored.Keys,backgrounds!=null,borders!=null);
    }
    internal bool TryGet(string name,out ChartColor value)=>_colors.TryGetValue(name,out value);
    internal ChartColor? AtBackground(int sourceIndex)=>At(_backgrounds,sourceIndex);
    internal ChartColor? AtBorder(int sourceIndex)=>At(_borders,sourceIndex);
    internal ChartColor? AtActivationBackground(int sourceIndex)=>_backgrounds==null?null:_backgrounds.Length>0?At(_backgrounds,sourceIndex):TryGet("mainBkg",out var value)?value:(ChartColor?)null;
    private static ChartColor? At(ChartColor[]? values,int index)=>values!=null&&values.Length>0?values[index%values.Length]:(ChartColor?)null;
    private static ChartColor[]? Clone(ChartColor[]? values)=>values==null?null:(ChartColor[])values.Clone();
    private static ChartColor[]? DefaultBackgrounds(string? name)=>name=="redux-color"?Palette("#FDF4FF #F0FDFA #FFF7ED #ECFEFF #F0FDF4 #F5F3FF #FEF2F2 #FEFCE8 #EEF2FF #F7FEE7 #F0F9FF #FFF1F2"):name=="redux-dark-color"?Array.Empty<ChartColor>():null;
    private static ChartColor[]? DefaultBorders(string? name)=>name=="redux-color"||name=="redux-dark-color"?Palette("#E879F9 #2DD4BF #FB923C #22D3EE #4ADE80 #A78BFA #F87171 #FACC15 #818CF8 #A3E635 #38BDF8 #FB7185"):null;
    private static ChartColor[] Palette(string value){var parts=value.Split(' ');var result=new ChartColor[parts.Length];for(var i=0;i<parts.Length;i++)result[i]=ChartColor.FromHex(parts[i]);return result;}
    internal VisualTheme Apply(VisualTheme source,bool card=false) {
        if(_colors.Count==0)return source;
        return source.Configure(builder=>{Apply(builder.Light,card);Apply(builder.Dark,card);});
    }
    private void Apply(VisualDesignTokens tokens,bool card) {
        // Charts and visual blocks draw on a card, which stands in for the Mermaid canvas.
        if(TryGet("background",out var background)){tokens.Background=background;if(card&&background.A==255)tokens.ElevatedSurface=background;}
        if(TryGet("primaryColor",out var primary)){tokens.Surface=primary;tokens.Neutral=primary;}
        if(TryGet("secondaryColor",out var secondary)){if(!card||background.A!=255)tokens.ElevatedSurface=secondary;tokens.SecondaryAccent=secondary;}
        if(TryGet("tertiaryColor",out var tertiary))tokens.Neutral2=tertiary;
        if(TryGet("textColor",out var text)){tokens.Foreground=text;tokens.MutedForeground=text;}
        if(TryGet("primaryTextColor",out var primaryText))tokens.Foreground=primaryText;
        // Topology diagram headings use textColor; node/edge and cluster captions have explicit source roles.
        if(_topology&&TryGet("textColor",out var topologyText))tokens.Foreground=topologyText;
        if(TryGet("primaryBorderColor",out var border))tokens.Border=border;
        if(TryGet("lineColor",out var line)){tokens.Axis=line;tokens.Grid=card&&Name!=null&&!_authored.Contains("lineColor")?ChartForgeX.Rendering.ChartColorMath.Blend(line,tokens.ElevatedSurface,.75):line;tokens.Status.Neutral=new VisualTokenColor(line,line);}
    }
}
