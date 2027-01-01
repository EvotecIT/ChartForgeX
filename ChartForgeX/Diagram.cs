using System;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;
using ChartForgeX.VisualBlocks;

namespace ChartForgeX;

/// <summary>Creates diagrams. Each method takes the title and a callback that fills the model in.</summary>
public static class Diagram {
    /// <summary>Creates a topology diagram of nodes, groups and edges.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static TopologyChart Topology(string title, Action<TopologyChart>? configure = null) => Configure(new TopologyChart { Title = Required(title) }, configure);

    /// <summary>Creates a flow diagram with lanes, steps and connectors.</summary>
    /// <param name="id">A stable identifier for links, exports and accessibility.</param>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static FlowArtifact Flow(string id, string title, Action<FlowArtifact>? configure = null) => Configure(new FlowArtifact(id) { Title = Required(title) }, configure);

    /// <summary>Creates a sequence diagram of participants and messages.</summary>
    /// <param name="id">A stable identifier for links, exports and accessibility.</param>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static SequenceArtifact Sequence(string id, string title, Action<SequenceArtifact>? configure = null) => Configure(new SequenceArtifact(id) { Title = Required(title) }, configure);

    /// <summary>Creates a block diagram with nested blocks.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static BlockLayoutBlock Blocks(string title, Action<BlockLayoutBlock>? configure = null) => Configure(new BlockLayoutBlock { Title = Required(title) }, configure);

    /// <summary>Creates a cause-and-effect diagram.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static FishboneDiagramBlock Fishbone(string title, Action<FishboneDiagramBlock>? configure = null) => Configure(new FishboneDiagramBlock { Title = Required(title) }, configure);

    /// <summary>Creates a graph of branches and commits.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static GitGraphBlock GitGraph(string title, Action<GitGraphBlock>? configure = null) => Configure(new GitGraphBlock { Title = Required(title) }, configure);

    /// <summary>Creates a user journey with scored tasks.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static JourneyDiagramBlock Journey(string title, Action<JourneyDiagramBlock>? configure = null) => Configure(new JourneyDiagramBlock { Title = Required(title) }, configure);

    /// <summary>Creates a bit layout of a packet or register.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static PacketLayoutBlock Packet(string title, Action<PacketLayoutBlock>? configure = null) => Configure(new PacketLayoutBlock { Title = Required(title) }, configure);

    /// <summary>Creates a railroad diagram of grammar rules.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static RailroadDiagramBlock Railroad(string title, Action<RailroadDiagramBlock>? configure = null) => Configure(new RailroadDiagramBlock { Title = Required(title) }, configure);

    /// <summary>Creates a timeline of periods and events.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static TimelineDiagramBlock Timeline(string title, Action<TimelineDiagramBlock>? configure = null) => Configure(new TimelineDiagramBlock { Title = Required(title) }, configure);

    /// <summary>Creates an indented tree.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static TreeViewBlock Tree(string title, Action<TreeViewBlock>? configure = null) => Configure(new TreeViewBlock { Title = Required(title) }, configure);

    /// <summary>Creates a Venn diagram of sets and intersections.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static VennDiagramBlock Venn(string title, Action<VennDiagramBlock>? configure = null) => Configure(new VennDiagramBlock { Title = Required(title) }, configure);

    /// <summary>Creates a Wardley map.</summary>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new model.</returns>
    public static WardleyMapBlock Wardley(string title, Action<WardleyMapBlock>? configure = null) => Configure(new WardleyMapBlock { Title = Required(title) }, configure);

    private static string Required(string title) => title ?? throw new ArgumentNullException(nameof(title));

    private static T Configure<T>(T model, Action<T>? configure) {
        configure?.Invoke(model);
        return model;
    }
}
