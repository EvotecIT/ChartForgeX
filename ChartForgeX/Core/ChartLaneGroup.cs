using System;

namespace ChartForgeX.Core;

/// <summary>
/// Describes one level of a nested lane hierarchy for state timelines and Gantt lanes, such as a site, a service
/// under that site, or a host role under that service. A lane joins the group whose <see cref="Id"/> it passes as
/// its <c>group</c> and is listed under every ancestor of that group. Register groups through
/// <see cref="Chart.AddLaneGroup(string, string, string, bool)"/>.
/// </summary>
public sealed class ChartLaneGroup {
    /// <summary>Initializes a lane group.</summary>
    /// <param name="id">The stable group identity, for example <c>site/warsaw</c>. Lanes refer to it through their group.</param>
    /// <param name="label">The text drawn in the group header row.</param>
    /// <param name="parentId">The identity of the enclosing group, or null for a top-level group.</param>
    /// <param name="collapsed">Whether the interactive HTML adapter starts with this group collapsed. Static SVG, PNG and print
    /// output always list every lane.</param>
    public ChartLaneGroup(string id, string label, string? parentId = null, bool collapsed = false) {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Group ID must not be empty.", nameof(id));
        if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("Group label must not be empty.", nameof(label));
        if (parentId != null && string.IsNullOrWhiteSpace(parentId)) throw new ArgumentException("Parent group ID must not be blank.", nameof(parentId));
        if (string.Equals(id, parentId, StringComparison.Ordinal)) throw new ArgumentException("A group cannot be its own parent.", nameof(parentId));
        Id = id;
        Label = label;
        ParentId = parentId;
        Collapsed = collapsed;
    }

    /// <summary>Gets the stable group identity.</summary>
    public string Id { get; }

    /// <summary>Gets the header text.</summary>
    public string Label { get; }

    /// <summary>Gets the identity of the enclosing group, or null for a top-level group.</summary>
    public string? ParentId { get; }

    /// <summary>Gets whether the interactive adapter starts with this group collapsed.</summary>
    public bool Collapsed { get; }
}
