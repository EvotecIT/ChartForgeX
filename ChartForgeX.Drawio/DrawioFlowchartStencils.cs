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
          <shape name="Database" strokewidth="inherit"><foreground>
            <path><move x="0" y="15"/><curve x1="0" y1="-5" x2="100" y2="-5" x3="100" y3="15"/>
            <line x="100" y="85"/><curve x1="100" y1="105" x2="0" y2="105" x3="0" y3="85"/><close/></path><fillstroke/>
            <path><move x="0" y="15"/><curve x1="0" y1="35" x2="100" y2="35" x3="100" y3="15"/></path><stroke/>
          </foreground></shape>
          <shape name="Delay" strokewidth="inherit"><foreground>
            <path><move x="0" y="0"/><line x="60" y="0"/>
            <curve x1="82" y1="0" x2="100" y2="22" x3="100" y3="50"/>
            <curve x1="100" y1="78" x2="82" y2="100" x3="60" y3="100"/>
            <line x="0" y="100"/><close/></path><fillstroke/>
          </foreground></shape>
          <shape name="Display" strokewidth="inherit"><foreground>
            <path><move x="0" y="50"/><line x="20" y="0"/><line x="80" y="0"/>
            <curve x1="91" y1="0" x2="100" y2="22" x3="100" y3="50"/>
            <curve x1="100" y1="78" x2="91" y2="100" x3="80" y3="100"/>
            <line x="20" y="100"/><close/></path><fillstroke/>
          </foreground></shape>
          <shape name="Direct Data" strokewidth="inherit"><foreground>
            <path><move x="15" y="0"/><line x="85" y="0"/>
            <curve x1="105" y1="0" x2="105" y2="100" x3="85" y3="100"/>
            <line x="15" y="100"/><curve x1="-5" y1="100" x2="-5" y2="0" x3="15" y3="0"/><close/></path><fillstroke/>
            <path><move x="85" y="0"/><curve x1="65" y1="0" x2="65" y2="100" x3="85" y3="100"/></path><stroke/>
          </foreground></shape>
          <shape name="Stored Data" strokewidth="inherit"><foreground>
            <path><move x="20" y="0"/><line x="100" y="0"/>
            <curve x1="74" y1="0" x2="74" y2="100" x3="100" y3="100"/>
            <line x="20" y="100"/><curve x1="-6.6667" y1="100" x2="-6.6667" y2="0" x3="20" y3="0"/><close/></path><fillstroke/>
          </foreground></shape>
          <shape name="Internal Storage" strokewidth="inherit"><foreground>
            <rect w="100" h="100"/><fillstroke/>
            <path><move x="15" y="0"/><line x="15" y="100"/><move x="0" y="20"/><line x="100" y="20"/></path><stroke/>
          </foreground></shape>
          <shape name="Loop Limit" strokewidth="inherit"><foreground>
            <path><move x="0" y="25"/><line x="18" y="0"/><line x="82" y="0"/><line x="100" y="25"/>
            <line x="100" y="100"/><line x="0" y="100"/><close/></path><fillstroke/>
          </foreground></shape>
          <shape name="Extract or Measurement" strokewidth="inherit"><foreground>
            <path><move x="50" y="0"/><line x="100" y="100"/><line x="0" y="100"/><close/></path><fillstroke/>
          </foreground></shape>
          <shape name="Merge or Storage" strokewidth="inherit"><foreground>
            <path><move x="0" y="0"/><line x="100" y="0"/><line x="50" y="100"/><close/></path><fillstroke/>
          </foreground></shape>
          <shape name="Sort" strokewidth="inherit"><foreground>
            <path><move x="50" y="0"/><line x="100" y="50"/><line x="50" y="100"/><line x="0" y="50"/><close/></path><fillstroke/>
            <path><move x="0" y="50"/><line x="100" y="50"/></path><stroke/>
          </foreground></shape>
          <shape name="On-Page Reference" strokewidth="inherit"><foreground>
            <ellipse w="100" h="100"/><fillstroke/>
          </foreground></shape>
          <shape name="Or 2" strokewidth="inherit"><foreground>
            <ellipse w="100" h="100"/><fillstroke/>
            <path><move x="0" y="50"/><line x="100" y="50"/><move x="50" y="0"/><line x="50" y="100"/></path><stroke/>
          </foreground></shape>
          <shape name="Summing Junction" strokewidth="inherit"><foreground>
            <ellipse w="100" h="100"/><fillstroke/>
            <path><move x="14.645" y="14.645"/><line x="85.355" y="85.355"/>
            <move x="85.355" y="14.645"/><line x="14.645" y="85.355"/></path><stroke/>
          </foreground></shape>
        </shapes>
        """);
}
