using System;
using System.Linq;

namespace ChartForgeX.Core;

public sealed partial class Chart {
    /// <summary>
    /// Registers a nested lane group for state timeline and Gantt lanes, for example a site, a service under it, and a role
    /// under that service. Lanes join a group by passing its <paramref name="id"/> as their <c>group</c>; they are then
    /// listed under the group and every ancestor, with one indented header row per level. Lanes keep the order they were
    /// added in, and a header repeats when lanes of the same group are not consecutive.
    /// </summary>
    /// <param name="id">The stable group identity. It is written as <c>data-cfx-lane-group-id</c> so browser state survives updates.</param>
    /// <param name="label">The header text.</param>
    /// <param name="parentId">The enclosing group's ID, which must already be registered, or null for a top-level group.</param>
    /// <param name="collapsed">Whether the interactive HTML adapter starts with the group collapsed. Static output lists every lane.</param>
    /// <returns>The current chart.</returns>
    public Chart AddLaneGroup(string id, string label, string? parentId = null, bool collapsed = false) {
        var group = new ChartLaneGroup(id, label, parentId, collapsed);
        var groups = Options.StateTimeline.Groups;
        if (groups.Any(existing => string.Equals(existing.Id, id, StringComparison.Ordinal)))
            throw new ArgumentException("Lane group IDs must be unique: " + id, nameof(id));
        if (parentId != null && !groups.Any(existing => string.Equals(existing.Id, parentId, StringComparison.Ordinal)))
            throw new ArgumentException("Register the parent group before its children: " + parentId, nameof(parentId));
        groups.Add(group);
        return this;
    }
}
