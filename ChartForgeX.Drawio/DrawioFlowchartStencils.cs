namespace ChartForgeX.Drawio;

/// <summary>Local flowchart geometry used only when a caller has not supplied the named shape.</summary>
internal static class DrawioFlowchartStencils {
    internal static readonly DrawioStencilLibrary Library = DrawioStencilLibrary.Parse("""
        <shapes name="mxgraph.flowchart">
          <shape name="Process" strokewidth="inherit"><foreground>
            <rect w="100" h="100"/><fillstroke/>
          </foreground></shape>
          <shape name="Decision" strokewidth="inherit"><foreground>
            <path><move x="50" y="0"/><line x="100" y="50"/><line x="50" y="100"/><line x="0" y="50"/><close/></path><fillstroke/>
          </foreground></shape>
          <shape name="Data" strokewidth="inherit"><foreground>
            <path><move x="20" y="0"/><line x="100" y="0"/><line x="80" y="100"/><line x="0" y="100"/><close/></path><fillstroke/>
          </foreground></shape>
          <shape name="Connector" strokewidth="inherit"><foreground>
            <ellipse w="100" h="100"/><fillstroke/>
          </foreground></shape>
          <shape name="Terminator" strokewidth="inherit"><foreground>
            <roundrect w="100" h="100" arcsize="50"/><fillstroke/>
          </foreground></shape>
          <shape name="Preparation" strokewidth="inherit"><foreground>
            <path><move x="20" y="0"/><line x="80" y="0"/><line x="100" y="50"/><line x="80" y="100"/>
            <line x="20" y="100"/><line x="0" y="50"/><close/></path><fillstroke/>
          </foreground></shape>
          <shape name="Manual Input" strokewidth="inherit"><foreground>
            <path><move x="0" y="25"/><line x="100" y="0"/><line x="100" y="100"/><line x="0" y="100"/><close/></path><fillstroke/>
          </foreground></shape>
          <shape name="Manual Operation" strokewidth="inherit"><foreground>
            <path><move x="0" y="0"/><line x="100" y="0"/><line x="80" y="100"/><line x="20" y="100"/><close/></path><fillstroke/>
          </foreground></shape>
          <shape name="Predefined Process" strokewidth="inherit"><foreground>
            <rect w="100" h="100"/><fillstroke/>
            <path><move x="12" y="0"/><line x="12" y="100"/><move x="88" y="0"/><line x="88" y="100"/></path><stroke/>
          </foreground></shape>
          <shape name="Off Page Connector" strokewidth="inherit"><foreground>
            <path><move x="0" y="0"/><line x="100" y="0"/><line x="100" y="70"/><line x="50" y="100"/>
            <line x="0" y="70"/><close/></path><fillstroke/>
          </foreground></shape>
        </shapes>
        """);
}
