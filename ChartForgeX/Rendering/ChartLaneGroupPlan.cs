using System;
using System.Collections.Generic;
using ChartForgeX.Core;

namespace ChartForgeX.Rendering;

/// <summary>
/// Resolves lane group text into header rows for state timelines and Gantt lanes. A registered <see cref="ChartLaneGroup"/>
/// expands into its ancestor chain; any other text is a single top-level header, as before nesting existed.
/// </summary>
internal sealed class ChartLaneGroupPlan {
    /// <summary>Horizontal indent per nesting level, in pixels, for header and lane labels.</summary>
    public const double LevelIndent = 12;

    private readonly Dictionary<string, ChartLaneGroup> _groups = new(StringComparer.Ordinal);
    private IReadOnlyList<string> _current = Array.Empty<string>();

    public ChartLaneGroupPlan(Chart chart) {
        foreach (var group in chart.Options.StateTimeline.Groups) {
            if (group == null) throw new InvalidOperationException("Lane groups must not contain null entries.");
            if (_groups.ContainsKey(group.Id)) throw new InvalidOperationException("Lane group IDs must be unique: " + group.Id);
            _groups.Add(group.Id, group);
        }
    }

    /// <summary>Gets whether any nested group is registered; only then do rows carry browser collapse geometry.</summary>
    public bool HasRegistered => _groups.Count > 0;

    /// <summary>Adds the logical row top the browser adapter uses to close the space of collapsed rows.</summary>
    public void Geometry(IDictionary<string, string>? metadata, Chart chart, double logicalTop) {
        if (metadata == null || !HasRegistered) return;
        metadata[RowTopAttribute] = logicalTop.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        if (chart.Options.YAxis.Reversed) metadata[RowsReversedAttribute] = "true";
    }

    /// <summary>Renderer detail, not contract: a row's logical top in plot pixels, top to bottom before any y-axis reversal.</summary>
    public const string RowTopAttribute = "data-cfx-row-top";

    /// <summary>Renderer detail: rows are drawn bottom to top.</summary>
    public const string RowsReversedAttribute = "data-cfx-rows-reversed";

    /// <summary>Renderer detail: the row height a collapsed classic Gantt section keeps for its name.</summary>
    public const string SectionSlotAttribute = "data-cfx-section-slot";

    /// <summary>Returns the root-to-leaf keys a lane group resolves to, or an empty chain for an ungrouped lane.</summary>
    public IReadOnlyList<string> Chain(string? group) {
        if (group == null) return Array.Empty<string>();
        if (!_groups.ContainsKey(group)) return new[] { group };
        var chain = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var key = group; key != null; key = _groups[key].ParentId) {
            if (!seen.Add(key)) throw new InvalidOperationException("Lane group parents form a cycle at: " + key);
            if (!_groups.ContainsKey(key)) throw new InvalidOperationException("Lane group parent is not registered: " + key);
            chain.Add(key);
        }
        chain.Reverse();
        return chain;
    }

    /// <summary>
    /// Returns the header rows to insert before the next lane, in order. Shared ancestors with the previous lane are not repeated;
    /// a lane without a group after a grouped one gets one separator header with an empty key.
    /// </summary>
    public IReadOnlyList<ChartLaneGroupHeader> Next(string? group, out int laneDepth) {
        var chain = Chain(group);
        var shared = 0;
        while (shared < chain.Count && shared < _current.Count && string.Equals(chain[shared], _current[shared], StringComparison.Ordinal)) shared++;
        var headers = new List<ChartLaneGroupHeader>();
        if (chain.Count == 0 && _current.Count > 0) headers.Add(ChartLaneGroupHeader.Separator);
        for (var depth = shared; depth < chain.Count; depth++) headers.Add(Header(chain[depth], depth));
        _current = chain;
        // Lanes inside registered groups step in one level below their innermost header; single-level text groups keep flush labels.
        laneDepth = group != null && _groups.ContainsKey(group) ? chain.Count : 0;
        return headers;
    }

    private ChartLaneGroupHeader Header(string key, int depth) => _groups.TryGetValue(key, out var group)
        ? new ChartLaneGroupHeader(key, group.Label, group.ParentId, depth, registered: true, group.Collapsed)
        : new ChartLaneGroupHeader(key, key, null, depth, registered: false, collapsed: false);

    /// <summary>Returns the header text a lane group shows, for data tables and readouts: labels joined from the root down.</summary>
    public string Path(string group) {
        var chain = Chain(group);
        var labels = new string[chain.Count];
        for (var i = 0; i < chain.Count; i++) labels[i] = _groups.TryGetValue(chain[i], out var registered) ? registered.Label : chain[i];
        return string.Join(" / ", labels);
    }

    /// <summary>Adds the innermost registered group ID to a lane mark.</summary>
    public void DescribeMark(IDictionary<string, string> metadata, string? group) {
        if (group != null && _groups.ContainsKey(group)) metadata[ChartDomRoles.LaneGroupIdAttribute] = group;
    }
}

/// <summary>A header row for one group level, or a separator (empty key) closing grouped lanes.</summary>
internal readonly struct ChartLaneGroupHeader {
    public static readonly ChartLaneGroupHeader Separator = new(string.Empty, string.Empty, null, 0, false, false);

    public ChartLaneGroupHeader(string key, string label, string? parentKey, int depth, bool registered, bool collapsed) {
        Key = key; Label = label; ParentKey = parentKey; Depth = depth; Registered = registered; Collapsed = collapsed;
    }

    public string Key { get; }
    public string Label { get; }
    public string? ParentKey { get; }
    public int Depth { get; }
    public bool Registered { get; }
    public bool Collapsed { get; }
    public bool IsSeparator => Key.Length == 0;

    /// <summary>Returns the header group metadata: the existing group attribute plus the nested identity for registered groups.</summary>
    public Dictionary<string, string>? Metadata() {
        if (IsSeparator) return null;
        var metadata = new Dictionary<string, string> { [ChartDomRoles.LaneGroupAttribute] = Key };
        if (!Registered) return metadata;
        metadata[ChartDomRoles.LaneGroupIdAttribute] = Key;
        metadata[ChartDomRoles.LaneGroupLevelAttribute] = (Depth + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (ParentKey != null) metadata[ChartDomRoles.LaneGroupParentAttribute] = ParentKey;
        if (Collapsed) metadata[ChartDomRoles.LaneGroupCollapsedAttribute] = "true";
        return metadata;
    }
}
