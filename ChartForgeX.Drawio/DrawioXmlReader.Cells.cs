using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Diagnostics;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioXmlReader
{
    private const int MaximumIdentifierLength = 512;
    private const int MaximumLabelLength = 65_536;
    private const int MaximumWaypointsPerEdge = 4096;
    private const double MaximumCoordinate = 1_000_000;

    private DrawioPage ReadPage(XElement model, string pageId, string name, string sourceXml)
    {
        if (pageId.Length > MaximumIdentifierLength || name.Length > MaximumLabelLength)
        {
            throw Error("PageMetadataLimitExceeded", "The draw.io page ID or name exceeds the length limit.", pageId);
        }

        var root = model.Element("root");
        if (root == null || root.ElementsAfterSelf("root").Any())
        {
            throw Error("InvalidGraphRoot", "A draw.io page must contain one root element.", pageId);
        }

        var diagnostics = new List<DrawioDiagnostic>();
        if (model.Element("defs") != null || root.Element("defs") != null)
        {
            diagnostics.Add(new DrawioDiagnostic("UnsupportedStyleDefinitions",
                "Some cell styles use shared draw.io definitions that could not be applied.",
                VisualDiagnosticSeverity.Warning, pageId, null));
        }

        if ((string?)model.Attribute("shadow") is "1" or "true" ||
            (string?)model.Attribute("math") is "1" or "true" ||
            model.Attribute("backgroundImage") != null)
        {
            diagnostics.Add(new DrawioDiagnostic("UnsupportedPageEffects",
                "The authored page uses a background image, shadows or math markup that could not be applied.",
                VisualDiagnosticSeverity.Warning, pageId, null));
        }

        var cells = new List<DrawioCell>();
        var byId = new Dictionary<string, DrawioCell>(StringComparer.Ordinal);
        DrawioCell? graphRoot = null;
        foreach (var element in root.Elements())
        {
            if (element.Name == "defs") continue;
            if (_cellCount >= _options.MaximumCells)
            {
                throw Error("CellLimitExceeded", "The draw.io document exceeds the aggregate cell limit.", pageId);
            }
            _cellCount++;

            var cell = ReadCell(element, pageId, diagnostics);
            if (byId.ContainsKey(cell.Id))
            {
                throw Error("DuplicateCellId", "The draw.io cell ID is duplicated on this page.", pageId, cell.Id);
            }
            byId.Add(cell.Id, cell);
            cells.Add(cell);

            if (cell.ParentId == null)
            {
                if (graphRoot != null || cell.IsVertex || cell.IsEdge)
                {
                    throw Error("InvalidGraphRoot", "Only the page root cell can have no parent.", pageId, cell.Id);
                }
                graphRoot = cell;
            }
        }

        if (graphRoot == null)
        {
            throw Error("InvalidGraphRoot", "The draw.io page has no root cell.", pageId);
        }

        ValidateReferences(cells, byId, graphRoot.Id, pageId);
        return new DrawioPage(pageId, name, graphRoot.Id, (string?)model.Attribute("background"), cells, diagnostics, sourceXml);
    }

    private DrawioCell ReadCell(XElement element, string pageId, List<DrawioDiagnostic> diagnostics)
    {
        bool wrapped = element.Name == "object" || element.Name == "UserObject";
        var cell = wrapped ? element.Element("mxCell") : element;
        if (cell == null || cell.Name != "mxCell" || (wrapped && cell.ElementsAfterSelf("mxCell").Any()))
        {
            throw Error("InvalidCell", "Expected an mxCell or a draw.io object containing one mxCell.", pageId);
        }

        string? wrappedId = wrapped ? ReadIdentifier(element, "id") : null;
        string? cellId = ReadIdentifier(cell, "id");
        string? id = wrappedId ?? cellId;
        if (id == null || id.Length > MaximumIdentifierLength)
        {
            throw Error("InvalidCellId", "A draw.io cell ID must be present and within the length limit.", pageId);
        }
        if (wrappedId != null && cellId != null && !string.Equals(wrappedId, cellId, StringComparison.Ordinal))
        {
            throw Error("ConflictingCellId", "The draw.io object and its mxCell specify different IDs.", pageId, wrappedId);
        }

        string? label = (wrapped ? (string?)element.Attribute("label") : null) ?? (string?)cell.Attribute("value");
        if (label?.Length > MaximumLabelLength)
        {
            throw Error("LabelLimitExceeded", "The draw.io cell label exceeds the length limit.", pageId, id);
        }

        if (wrapped && (element.Attribute("link") != null || element.Attribute("placeholders")?.Value == "1"))
        {
            diagnostics.Add(new DrawioDiagnostic("UnsupportedObjectMetadata",
                "The draw.io object has a link or placeholders that could not be projected.",
                VisualDiagnosticSeverity.Warning, pageId, id));
        }

        var result = new DrawioCell(id)
        {
            ParentId = ReadIdentifier(cell, "parent"),
            SourceId = ReadIdentifier(cell, "source"),
            TargetId = ReadIdentifier(cell, "target"),
            Label = label,
            Style = (string?)cell.Attribute("style"),
            IsVertex = ReadFlag(cell, "vertex", false, pageId, id),
            IsEdge = ReadFlag(cell, "edge", false, pageId, id),
            IsVisible = ReadFlag(cell, "visible", true, pageId, id),
            IsCollapsed = ReadFlag(cell, "collapsed", false, pageId, id),
            Geometry = ReadGeometry(cell.Element("mxGeometry"), pageId, id)
        };
        if (result.IsVertex && result.IsEdge)
        {
            throw Error("InvalidCellKind", "A draw.io cell cannot be both a vertex and an edge.", pageId, id);
        }
        return result;
    }

    private static DrawioGeometry? ReadGeometry(XElement? element, string pageId, string cellId)
    {
        if (element == null) return null;

        var geometry = new DrawioGeometry
        {
            X = ReadNumber(element, "x", pageId, cellId),
            Y = ReadNumber(element, "y", pageId, cellId),
            Width = ReadNumber(element, "width", pageId, cellId),
            Height = ReadNumber(element, "height", pageId, cellId),
            Relative = ReadFlag(element, "relative", false, pageId, cellId)
        };
        if (geometry.Width < 0 || geometry.Height < 0)
        {
            throw Error("InvalidGeometry", "Draw.io geometry dimensions cannot be negative.", pageId, cellId);
        }

        foreach (var point in element.Elements("mxPoint"))
        {
            switch ((string?)point.Attribute("as"))
            {
                case "offset":
                    geometry.Offset = ReadPoint(point, pageId, cellId);
                    break;
                case "sourcePoint":
                    geometry.SourcePoint = ReadPoint(point, pageId, cellId);
                    break;
                case "targetPoint":
                    geometry.TargetPoint = ReadPoint(point, pageId, cellId);
                    break;
            }
        }

        var points = element.Elements("Array").FirstOrDefault(array => (string?)array.Attribute("as") == "points");
        if (points != null)
        {
            var waypoints = new List<DrawioPoint>();
            foreach (var point in points.Elements("mxPoint"))
            {
                if (waypoints.Count >= MaximumWaypointsPerEdge)
                {
                    throw Error("WaypointLimitExceeded", "The draw.io cell exceeds the waypoint limit.", pageId, cellId);
                }
                waypoints.Add(ReadPoint(point, pageId, cellId));
            }
            geometry.Points = waypoints.AsReadOnly();
        }
        return geometry;
    }

    private static DrawioPoint ReadPoint(XElement element, string pageId, string cellId) =>
        new DrawioPoint(ReadNumber(element, "x", pageId, cellId), ReadNumber(element, "y", pageId, cellId));

    private static double ReadNumber(XElement element, string name, string pageId, string cellId)
    {
        var value = (string?)element.Attribute(name);
        if (value == null) return 0;
        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double result) ||
            double.IsNaN(result) || Math.Abs(result) > MaximumCoordinate)
        {
            throw Error("InvalidGeometry",
                "Draw.io geometry requires finite " + name + " values within ±1,000,000.",
                pageId, cellId);
        }
        return result;
    }

    private static bool ReadFlag(XElement element, string name, bool defaultValue, string pageId, string cellId)
    {
        switch ((string?)element.Attribute(name))
        {
            case null: return defaultValue;
            case "0":
            case "false": return false;
            case "1":
            case "true": return true;
            default:
                throw Error("InvalidCellFlag", "Invalid draw.io " + name + " flag.", pageId, cellId);
        }
    }

    private void ValidateReferences(
        List<DrawioCell> cells,
        Dictionary<string, DrawioCell> byId,
        string rootId,
        string pageId)
    {
        foreach (var cell in cells)
        {
            ValidateReference(cell.ParentId, "parent", cell.Id, pageId, byId);
            ValidateReference(cell.SourceId, "source", cell.Id, pageId, byId);
            ValidateReference(cell.TargetId, "target", cell.Id, pageId, byId);
        }

        var depths = new Dictionary<string, int>(StringComparer.Ordinal) { [rootId] = 0 };
        var chain = new List<string>();
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        foreach (var cell in cells)
        {
            string current = cell.Id;
            if (depths.ContainsKey(current)) continue;
            chain.Clear();
            visiting.Clear();
            while (!depths.TryGetValue(current, out _))
            {
                if (!visiting.Add(current))
                {
                    throw Error("ParentCycle", "The draw.io cell parent chain contains a cycle.", pageId, current);
                }
                chain.Add(current);
                if (chain.Count > _options.MaximumDepth)
                {
                    throw Error("CellDepthExceeded", "The draw.io cell parent chain exceeds the nesting limit.", pageId, cell.Id);
                }
                current = byId[current].ParentId!;
            }

            int depth = depths[current];
            if (chain.Count > _options.MaximumDepth - depth)
            {
                throw Error("CellDepthExceeded", "The draw.io cell parent chain exceeds the nesting limit.", pageId, cell.Id);
            }
            for (int i = chain.Count - 1; i >= 0; i--)
            {
                depths.Add(chain[i], ++depth);
            }
        }
    }

    private static void ValidateReference(
        string? reference,
        string role,
        string cellId,
        string pageId,
        Dictionary<string, DrawioCell> byId)
    {
        if (reference != null && !byId.ContainsKey(reference))
        {
            throw Error("MissingCellReference",
                "The draw.io cell's " + role + " does not exist on this page.",
                pageId, cellId);
        }
    }
}
