using ChartForgeX.Themes;
using ChartForgeX.Topology;

internal static partial class TopologyVisualExamples {
    private static TopologyIconCatalog BuildSecureAccessIconCatalog() {
        return TopologyIconCatalog.Default().Pack(new TopologyIconPack("secure-access", "Secure Access Diagram Icons", vendor: "ChartForgeX sample")
            .Tags("secure-access", "sample", "inline-svg")
            .Icon(new TopologyIconDefinition("secure-access", "tenant-cloud", "Tenant Cloud", TopologyNodeKind.Cloud, TopologyIconShape.Cloud) {
                Symbol = "TEN",
                Color = ChartColor.FromHex("#0E7490"),
                Category = "Tenant",
                DisplayMode = TopologyNodeDisplayMode.Icon,
                Artwork = TopologyIconArtwork.InlineSvg("<path d=\"M14 34 H38 C44 34 48 30 48 24 C48 18 44 14 38 14 C36 7 30 4 24 6 C19 7 15 11 14 16 C8 16 4 20 4 25 C4 31 8 34 14 34 Z\" fill=\"#1D9ED8\"/><path d=\"M25 10 L35 20 L25 30 L15 20 Z M25 15 L20 20 L25 25 L30 20 Z\" fill=\"#FFFFFF\" opacity=\"0.88\"/>", "0 0 52 42")
            }.Tags("tenant", "cloud", "identity"))
            .Icon(new TopologyIconDefinition("secure-access", "device-stack", "Device Stack", TopologyNodeKind.Endpoint, TopologyIconShape.Desktop) {
                Symbol = "DEV",
                Color = ChartColor.FromHex("#334155"),
                Category = "Endpoint",
                DisplayMode = TopologyNodeDisplayMode.Tile,
                Artwork = TopologyIconArtwork.InlineSvg("<rect x=\"10\" y=\"13\" width=\"26\" height=\"19\" rx=\"3\" fill=\"#111827\"/><rect x=\"13\" y=\"16\" width=\"20\" height=\"12\" rx=\"1.8\" fill=\"#F8FAFC\"/><rect x=\"19\" y=\"34\" width=\"8\" height=\"3\" rx=\"1\" fill=\"#111827\"/><rect x=\"5\" y=\"20\" width=\"12\" height=\"20\" rx=\"3\" fill=\"#111827\"/><rect x=\"8\" y=\"25\" width=\"6\" height=\"10\" rx=\"1.2\" fill=\"#F8FAFC\"/>", "0 0 44 44")
            }.Tags("device", "client", "endpoint"))
            .Icon(new TopologyIconDefinition("secure-access", "lock", "Policy Lock", TopologyNodeKind.Service, TopologyIconShape.Service) {
                Symbol = "POL",
                Color = ChartColor.FromHex("#0E7490"),
                Category = "Policy",
                DisplayMode = TopologyNodeDisplayMode.Icon,
                Artwork = TopologyIconArtwork.InlineSvg("<circle cx=\"22\" cy=\"22\" r=\"18\" fill=\"#0E7490\"/><rect x=\"14\" y=\"20\" width=\"16\" height=\"13\" rx=\"3\" fill=\"#FFFFFF\"/><path d=\"M17 20 v-5 a5 5 0 0 1 10 0 v5\" fill=\"none\" stroke=\"#FFFFFF\" stroke-width=\"3\" stroke-linecap=\"round\"/><circle cx=\"22\" cy=\"26\" r=\"2\" fill=\"#0E7490\"/>", "0 0 44 44")
            }.Tags("policy", "lock", "secure"))
            .Icon(new TopologyIconDefinition("secure-access", "gateway", "Tunnel Gateway", TopologyNodeKind.Gateway, TopologyIconShape.LoadBalancer) {
                Symbol = "GW",
                Color = ChartColor.FromHex("#0E7490"),
                Category = "Gateway",
                Artwork = TopologyIconArtwork.InlineSvg("<rect x=\"6\" y=\"13\" width=\"36\" height=\"18\" rx=\"9\" fill=\"#0E7490\"/><path d=\"M15 22 H31 M26 17 L32 22 L26 27\" fill=\"none\" stroke=\"#FFFFFF\" stroke-width=\"3\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>", "0 0 48 44")
            }.Tags("gateway", "tunnel"))
            .Icon(new TopologyIconDefinition("secure-access", "saas", "SaaS", TopologyNodeKind.Cloud, TopologyIconShape.Application) {
                Symbol = "365",
                Color = ChartColor.FromHex("#6366F1"),
                Category = "Destination",
                DisplayMode = TopologyNodeDisplayMode.Card,
                Artwork = TopologyIconArtwork.InlineSvg("<path d=\"M24 5 L40 14 V32 L24 41 L8 32 V14 Z\" fill=\"#6366F1\"/><path d=\"M24 11 L34 17 V29 L24 35 L14 29 V17 Z\" fill=\"#22D3EE\" opacity=\"0.78\"/><path d=\"M24 17 L29 20 V26 L24 29 L19 26 V20 Z\" fill=\"#FFFFFF\" opacity=\"0.92\"/>", "0 0 48 48")
            }.Tags("saas", "m365", "cloud"))
            .Icon(new TopologyIconDefinition("secure-access", "internet", "Internet", TopologyNodeKind.Network, TopologyIconShape.Network) {
                Symbol = "NET",
                Color = ChartColor.FromHex("#111827"),
                Category = "Destination",
                DisplayMode = TopologyNodeDisplayMode.Card,
                Artwork = TopologyIconArtwork.InlineSvg("<circle cx=\"24\" cy=\"24\" r=\"18\" fill=\"none\" stroke=\"#111827\" stroke-width=\"3\"/><path d=\"M6 24 H42 M24 6 C16 14 16 34 24 42 M24 6 C32 14 32 34 24 42\" fill=\"none\" stroke=\"#111827\" stroke-width=\"2.4\" stroke-linecap=\"round\"/>", "0 0 48 48")
            }.Tags("internet", "web", "ai"))
            .Icon(new TopologyIconDefinition("secure-access", "datacenter", "Datacenter", TopologyNodeKind.Location, TopologyIconShape.Site) {
                Symbol = "DC",
                Color = ChartColor.FromHex("#111827"),
                Category = "Destination",
                DisplayMode = TopologyNodeDisplayMode.Card,
                Artwork = TopologyIconArtwork.InlineSvg("<path d=\"M10 40 V12 H27 L38 23 V40\" fill=\"none\" stroke=\"#111827\" stroke-width=\"3\" stroke-linejoin=\"round\"/><path d=\"M27 12 V23 H38 M16 20 H23 M16 27 H23 M16 34 H23 M30 30 H34 M30 36 H34\" fill=\"none\" stroke=\"#111827\" stroke-width=\"2.4\" stroke-linecap=\"round\"/>", "0 0 48 48")
            }.Tags("iaas", "paas", "datacenter")));
    }

    private static TopologyIconArtwork BuildServiceEdgeCloudArtwork() {
        return TopologyIconArtwork.InlineSvg("<path d=\"M150 248 H424 C492 248 538 208 538 154 C538 99 491 58 430 67 C405 25 356 7 310 21 C272 32 244 61 231 98 C189 84 139 101 119 139 C75 144 42 177 42 218 C42 238 88 248 150 248 Z\" fill=\"#EAF4EE\" opacity=\"0.82\"/><path d=\"M150 248 H424 C492 248 538 208 538 154 C538 99 491 58 430 67 C405 25 356 7 310 21 C272 32 244 61 231 98 C189 84 139 101 119 139 C75 144 42 177 42 218 C42 238 88 248 150 248 Z\" fill=\"none\" stroke=\"#D8E8DE\" stroke-width=\"6\"/><circle cx=\"190\" cy=\"160\" r=\"6\" fill=\"#0E7490\" opacity=\"0.22\"/><circle cx=\"270\" cy=\"118\" r=\"7\" fill=\"#FACC15\" opacity=\"0.34\"/><circle cx=\"352\" cy=\"148\" r=\"5\" fill=\"#0E7490\" opacity=\"0.24\"/><circle cx=\"310\" cy=\"195\" r=\"6\" fill=\"#15803D\" opacity=\"0.28\"/><path d=\"M118 205 C180 170 233 185 280 150 S384 120 452 158\" fill=\"none\" stroke=\"#D6EAD9\" stroke-width=\"3\" opacity=\"0.7\"/>", "0 0 580 280");
    }

    private static TopologyIconArtwork BuildIdentityCloudArtwork() {
        return TopologyIconArtwork.InlineSvg("<path d='M50 100 H175 C207 100 230 79 230 50 C230 22 205 2 177 10 C164 -6 135 -9 112 4 C94 14 81 31 75 52 C56 45 32 55 23 74 C10 76 2 86 2 99 C2 108 18 112 50 100 Z' fill='#1D9ED8'/><path d='M116 21 L146 51 L116 81 L86 51 Z M116 32 L97 51 L116 70 L135 51 Z M116 39 L128 51 L116 63 L104 51 Z' fill='#FFFFFF' opacity='0.88'/><text x='116' y='70' text-anchor='middle' fill='#FFFFFF' font-family='Inter,Segoe UI,Arial,sans-serif' font-size='13' font-weight='700'>Microsoft Entra ID /</text><text x='116' y='88' text-anchor='middle' fill='#FFFFFF' font-family='Inter,Segoe UI,Arial,sans-serif' font-size='13' font-weight='700'>Cross Tenant Access</text>", "0 0 232 116")
            .PreserveAspectRatio("none");
    }

    private static TopologyIconArtwork BuildTenantCloudArtwork(ChartColor color, bool includeApps) {
        var fill = color.ToCss();
        var apps = includeApps
            ? "<rect x='144' y='22' width='14' height='14' fill='#0078D4'/><rect x='160' y='22' width='14' height='14' fill='#61B7FF'/><rect x='144' y='38' width='14' height='14' fill='#1D9ED8'/><rect x='160' y='38' width='14' height='14' fill='#8BD7FF'/><rect x='186' y='12' width='28' height='26' rx='3' fill='#1E5A9E'/><text x='200' y='29' text-anchor='middle' fill='#FFFFFF' font-family='Consolas,monospace' font-size='14' font-weight='700'>&lt;/&gt;</text><path d='M196 55 L214 65 V85 L196 95 L178 85 V65 Z' fill='none' stroke='#8B5CF6' stroke-width='3'/><path d='M178 65 L196 75 L214 65 M196 75 V95' fill='none' stroke='#22D3EE' stroke-width='2.4'/>"
            : "<rect x='164' y='34' width='24' height='22' rx='4' fill='#A78BFA'/><path d='M176 28 L199 41 L199 68 L176 81 L153 68 L153 41 Z' fill='none' stroke='#38BDF8' stroke-width='3'/><rect x='194' y='42' width='28' height='26' rx='3' fill='#1E5A9E'/><text x='208' y='59' text-anchor='middle' fill='#FFFFFF' font-family='Consolas,monospace' font-size='14' font-weight='700'>&lt;/&gt;</text>";
        return TopologyIconArtwork.InlineSvg("<path d='M30 76 H108 C122 76 132 67 132 55 C132 43 123 35 111 35 C106 20 91 12 76 17 C64 20 56 29 52 42 C44 37 31 39 24 47 C12 48 4 57 4 68 C4 75 12 76 30 76 Z' fill='" + fill + "'/><path d='M71 25 L91 45 L71 65 L51 45 Z M71 33 L59 45 L71 57 L83 45 Z M71 39 L77 45 L71 51 L65 45 Z' fill='#FFFFFF' opacity='0.82'/>" + apps, "0 0 228 104")
            .PreserveAspectRatio("xMidYMid meet");
    }

    private static TopologyIconArtwork BuildClientDeviceArtwork(string color) {
        return TopologyIconArtwork.InlineSvg("<rect x='70' y='4' width='68' height='48' rx='6' fill='none' stroke='" + color + "' stroke-width='6'/><rect x='15' y='22' width='34' height='62' rx='7' fill='none' stroke='" + color + "' stroke-width='6'/><rect x='23' y='69' width='18' height='4' rx='2' fill='" + color + "'/><text x='80' y='112' text-anchor='middle' fill='#111827' font-family='Inter,Segoe UI,Arial,sans-serif' font-size='15' font-weight='800'>Devices with</text><text x='80' y='130' text-anchor='middle' fill='#111827' font-family='Inter,Segoe UI,Arial,sans-serif' font-size='15' font-weight='800'>Global Secure Access</text><text x='80' y='148' text-anchor='middle' fill='#111827' font-family='Inter,Segoe UI,Arial,sans-serif' font-size='15' font-weight='800'>clients</text><rect x='12' y='166' width='17' height='17' fill='#0078D4'/><rect x='31' y='166' width='17' height='17' fill='#1D9ED8'/><rect x='12' y='185' width='17' height='17' fill='#1D9ED8'/><rect x='31' y='185' width='17' height='17' fill='#0078D4'/><path d='M78 181 C76 170 84 163 91 165 C93 159 99 156 104 158 C101 164 96 166 91 166 C96 170 106 169 111 177 C116 186 110 201 103 201 C98 201 96 198 91 198 C86 198 83 201 78 201 C70 201 62 187 67 177 C70 171 74 181 78 181 Z' fill='#BDBDBD'/><path d='M139 171 C151 171 160 180 160 191 C160 202 151 211 139 211 C127 211 118 202 118 191 C118 180 127 171 139 171 Z' fill='#E6F5D6'/><path d='M126 184 V199 M152 184 V199 M129 179 L125 173 M149 179 L153 173 M133 191 H145' stroke='#D5EAC8' stroke-width='4' stroke-linecap='round'/>", "0 0 176 216")
            .PreserveAspectRatio("xMidYMid meet");
    }

    private static TopologyIconArtwork BuildDestinationCardArtwork(string label, string icon) {
        string iconSvg = icon switch {
            "m365" => "<path d='M74 23 L110 43 V83 L74 103 L38 83 V43 Z' fill='#6366F1'/><path d='M74 36 L96 49 V76 L74 90 L52 76 V49 Z' fill='#22D3EE' opacity='0.82'/><path d='M74 50 L86 57 V70 L74 77 L62 70 V57 Z' fill='#FFFFFF' opacity='0.9'/>",
            "internet" => "<circle cx='74' cy='58' r='29' fill='none' stroke='#111827' stroke-width='5'/><path d='M45 58 H103 M74 29 C61 43 61 73 74 87 M74 29 C87 43 87 73 74 87' fill='none' stroke='#111827' stroke-width='4' stroke-linecap='round'/>",
            _ => "<path d='M48 99 V35 H82 L110 63 V99' fill='none' stroke='#111827' stroke-width='5' stroke-linejoin='round'/><path d='M82 35 V63 H110 M59 52 H73 M59 66 H73 M59 81 H73 M91 78 H100 M91 92 H100' fill='none' stroke='#111827' stroke-width='4' stroke-linecap='round'/>"
        };
        var text = label.Contains('\n', StringComparison.Ordinal)
            ? "<text x='74' y='119' text-anchor='middle' fill='#111827' font-family='Inter,Segoe UI,Arial,sans-serif' font-size='17' font-weight='800'>" + EscapeSvgText(label.Split('\n')[0]) + "</text><text x='74' y='140' text-anchor='middle' fill='#111827' font-family='Inter,Segoe UI,Arial,sans-serif' font-size='17' font-weight='800'>" + EscapeSvgText(label.Split('\n')[1]) + "</text>"
            : "<text x='74' y='126' text-anchor='middle' fill='#111827' font-family='Inter,Segoe UI,Arial,sans-serif' font-size='17' font-weight='800'>" + EscapeSvgText(label) + "</text>";
        return TopologyIconArtwork.InlineSvg("<rect x='0' y='0' width='148' height='148' rx='4' fill='#F3F4F6'/>" + iconSvg + text, "0 0 148 148")
            .PreserveAspectRatio("none");
    }

    private static string EscapeSvgText(string value) =>
        value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    private static TopologyChart BuildSecureAccessArbitraryIconTopology() {
        return new TopologyChart()
            .Id("visual-secure-access-arbitrary-icons")
            .Title("Secure Access Arbitrary Icon Topology")
            .Subtitle("Manual relationship diagram using catalog and node-supplied inline SVG artwork, icon-only nodes, gateway bars, panels, dashed tunnels, and destination cards.")
            .Viewport(new TopologyViewport(1280, 655, 22))
            .Theme(VisualTheme.Graphite())
            .Legend(new TopologyLegend("Flow Legend")
                .NodeKind("Tenant", TopologyNodeKind.Cloud, ChartColor.FromHex("#0E7490"), "TEN", iconId: "secure-access:tenant-cloud")
                .NodeKind("Gateway", TopologyNodeKind.Gateway, ChartColor.FromHex("#0E7490"), "GW", iconId: "secure-access:gateway")
                .NodeKind("Destination", TopologyNodeKind.Location, ChartColor.FromHex("#111827"), "DST", iconId: "secure-access:datacenter")
                .EdgeKind("Policy Tunnel", TopologyEdgeKind.AuthenticationPath, ChartColor.FromHex("#0E7490"), TopologyEdgeLineStyle.Dashed)
                .EdgeKind("Service Route", TopologyEdgeKind.DataFlow, ChartColor.FromHex("#0E7490"), TopologyEdgeLineStyle.Solid))
            .Group("resource-tenant", "Resource Tenant", 22, 43, 248, 282, node => node.Status(TopologyHealthStatus.Healthy).Symbol("TEN").IconId("secure-access:tenant-cloud").Color(ChartColor.FromHex("#0E7490")))
            .Group("home-tenant", "User's Home Tenant", 22, 343, 248, 282, node => node.Status(TopologyHealthStatus.Unknown).Symbol("TEN").IconId("secure-access:tenant-cloud").Color(ChartColor.FromHex("#64748B")))
            .Node("resource-cloud", "Resource Tenant", 52, 68, node => node.Artwork(BuildTenantCloudArtwork(ChartColor.FromHex("#1D9ED8"), true), TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Cloud).Status(TopologyHealthStatus.Unknown).GroupId("resource-tenant").Width(178).Height(84).Symbol("TEN").Color(ChartColor.FromHex("#0E7490")))
            .Node("resource-devices", "Devices with Global Secure Access clients", 86, 154, node => node.Artwork(BuildClientDeviceArtwork("#111827"), TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Endpoint).Status(TopologyHealthStatus.Unknown).GroupId("resource-tenant").Width(152).Height(158).Symbol("DEV").Color(ChartColor.FromHex("#334155")))
            .Node("home-cloud", "User Home Tenant", 52, 368, node => node.Artwork(BuildTenantCloudArtwork(ChartColor.FromHex("#8A8A8A"), false), TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Cloud).Status(TopologyHealthStatus.Unknown).GroupId("home-tenant").Width(178).Height(84).Symbol("TEN").Color(ChartColor.FromHex("#64748B")))
            .Node("home-devices", "Devices with Global Secure Access clients", 86, 454, node => node.Artwork(BuildClientDeviceArtwork("#808080"), TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Endpoint).Status(TopologyHealthStatus.Unknown).GroupId("home-tenant").Width(152).Height(158).Symbol("DEV").Color(ChartColor.FromHex("#64748B")))
            .Node("resource-lock", "Policy", 292, 160, node => node.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Unknown).Width(44).Height(44).Symbol("POL").IconId("secure-access:lock").Color(ChartColor.FromHex("#0E7490")))
            .Node("home-lock", "Policy", 292, 460, node => node.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Unknown).Width(44).Height(44).Symbol("POL").IconId("secure-access:lock").Color(ChartColor.FromHex("#0E7490")))
            .Node("entra", "Microsoft Entra ID / Cross Tenant Access", 625, 38, node => node.Artwork(BuildIdentityCloudArtwork(), TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Cloud).Status(TopologyHealthStatus.Unknown).Width(224).Height(114).Symbol("ID").Color(ChartColor.FromHex("#1D9ED8")))
            .Node("service-edge-cloud", "Service Edge Cloud", 468, 192, node => node.Artwork(BuildServiceEdgeCloudArtwork(), TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Cloud).Status(TopologyHealthStatus.Unknown).Width(540).Height(292).Symbol("SSE").Color(ChartColor.FromHex("#0E7490")))
            .Node("gateway-policy", "Microsoft tunnel gateways", 598, 291, node => node.Kind(TopologyNodeKind.Gateway).Status(TopologyHealthStatus.Unknown).Width(308).Height(34).Symbol("GW").IconId("secure-access:gateway").Color(ChartColor.FromHex("#FACC15")).BackgroundColor(ChartColor.FromHex("#FEF3C7")))
            .Node("gateway-internet", "Internet Access tunnel gateways", 598, 340, node => node.Kind(TopologyNodeKind.Gateway).Status(TopologyHealthStatus.Unknown).Width(308).Height(34).Symbol("GW").IconId("secure-access:gateway").Color(ChartColor.FromHex("#0E7490")))
            .Node("gateway-private", "Private Access tunnel gateways", 598, 390, node => node.Kind(TopologyNodeKind.Gateway).Status(TopologyHealthStatus.Unknown).Width(308).Height(34).Symbol("GW").IconId("secure-access:gateway").Color(ChartColor.FromHex("#15803D")))
            .Node("sse", "Microsoft's Security Service Edge (SSE) solution", 510, 435, node => node.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Unknown).Width(500).Height(40).Symbol("SSE").Color(ChartColor.FromHex("#334155")).BackgroundColor(ChartColor.FromHex("#2F4F83")))
            .Node("m365", "Microsoft 365", 1085, 45, node => node.Artwork(BuildDestinationCardArtwork("Microsoft 365", "m365"), TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Cloud).Status(TopologyHealthStatus.Unknown).Width(170).Height(148).Symbol("365").Color(ChartColor.FromHex("#6366F1")))
            .Node("internet", "AI & Internet", 1085, 262, node => node.Artwork(BuildDestinationCardArtwork("AI & Internet", "internet"), TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Network).Status(TopologyHealthStatus.Unknown).Width(170).Height(148).Symbol("NET").Color(ChartColor.FromHex("#111827")))
            .Node("datacenter", "IaaS, PaaS,\nDatacenter", 1085, 480, node => node.Artwork(BuildDestinationCardArtwork("IaaS, PaaS\nDatacenter", "datacenter"), TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Location).Status(TopologyHealthStatus.Unknown).Width(170).Height(148).Symbol("DC").Color(ChartColor.FromHex("#111827")))
            .Edge("resource-policy", "resource-devices", "resource-lock", "user aware policy distribution", node => node.Kind(TopologyEdgeKind.AuthenticationPath).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Backward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("over tunnels").Color(ChartColor.FromHex("#111827")))
            .Edge("home-policy", "home-devices", "home-lock", "policy tunnel", node => node.Kind(TopologyEdgeKind.AuthenticationPath).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Backward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).Color(ChartColor.FromHex("#0E7490")))
            .Edge("resource-gateway", "resource-lock", "gateway-policy", node => node.Kind(TopologyEdgeKind.AuthenticationPath).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).Color(ChartColor.FromHex("#111827")))
            .Edge("home-gateway", "home-lock", "gateway-private", node => node.Kind(TopologyEdgeKind.AuthenticationPath).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).Color(ChartColor.FromHex("#0E7490")))
            .Edge("entra-policy", "entra", "gateway-policy", "policy", node => node.Kind(TopologyEdgeKind.AuthenticationPath).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).Color(ChartColor.FromHex("#0E7490")))
            .Edge("gateway-m365", "gateway-policy", "m365", node => node.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).Color(ChartColor.FromHex("#0E7490")))
            .Edge("gateway-internet-route", "gateway-internet", "internet", node => node.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).Color(ChartColor.FromHex("#0E7490")))
            .Edge("gateway-private-route", "gateway-private", "datacenter", node => node.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).Color(ChartColor.FromHex("#0E7490")))
            .UpdateNode("resource-lock", n => n.DisplayMode(TopologyNodeDisplayMode.Icon).Badge((string?)null))
            .UpdateNode("home-lock", n => n.DisplayMode(TopologyNodeDisplayMode.Icon).Badge((string?)null))
            .UpdateEdge("resource-policy", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("home-policy", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("resource-gateway", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("home-gateway", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("resource-policy", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("home-policy", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("resource-gateway", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("home-gateway", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("gateway-m365", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("gateway-internet-route", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("gateway-private-route", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left));
    }
}
