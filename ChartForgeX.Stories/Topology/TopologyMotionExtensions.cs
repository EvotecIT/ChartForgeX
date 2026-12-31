using System;
using System.IO;
using ChartForgeX.Raster;

namespace ChartForgeX.Topology;

/// <summary>Adds animation exports to core topology models without storing motion in static render options.</summary>
public static class TopologyMotionExtensions {
    /// <summary>Prepares one detached native topology and adds motion.</summary>
    /// <param name="chart">The topology chart.</param>
    /// <param name="motion">What moves and how, or null for a pulse along every route.</param>
    /// <param name="options">Static render options, or null for the chart's own defaults.</param>
    public static TopologyMotionPresentation Motion(this TopologyChart chart, TopologyMotionOptions? motion = null,
        TopologyRenderOptions? options = null) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        return new TopologyMotionPresentation(chart.Prepare(options), motion ?? TopologyMotionOptions.RoutePulse());
    }
    /// <summary>Prepares motion with a preferred route scenario independently of static highlighting.</summary>
    /// <remarks>The preference uses the normal active-scenario fallback policy. Explicit motion ScenarioId and EdgeIds
    /// remain authoritative. Hosts can clear static highlighting for interactive controls while retaining route selection.</remarks>
    public static TopologyMotionPresentation Motion(this TopologyChart chart, TopologyMotionOptions motion,
        TopologyRenderOptions? options, string? preferredScenarioId) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        return new TopologyMotionPresentation(chart.Prepare(options), motion, preferredScenarioId);
    }
    /// <summary>Adds motion to an already prepared topology without repeating layout.</summary>
    public static TopologyMotionPresentation Motion(this PreparedTopology prepared, TopologyMotionOptions motion) => new(prepared, motion);
    /// <summary>Adds motion to prepared geometry with an independent route scenario preference.</summary>
    /// <remarks>Explicit motion selection remains authoritative; this preference does not change static highlighting.</remarks>
    public static TopologyMotionPresentation Motion(this PreparedTopology prepared, TopologyMotionOptions motion,
        string? preferredScenarioId) => new(prepared, motion, preferredScenarioId);
    internal static double RasterFrameProgress(TopologyMotionOptions motion, int frame, int frameCount) {
        if (motion == null) throw new ArgumentNullException(nameof(motion));
        if (frameCount <= 0) throw new ArgumentOutOfRangeException(nameof(frameCount));
        if (frame < 0 || frame >= frameCount) throw new ArgumentOutOfRangeException(nameof(frame));
        if (frameCount == 1) return motion.Loop ? 0 : 1;
        return motion.Loop ? frame / (double)frameCount : frame / (double)(frameCount - 1);
    }
}
