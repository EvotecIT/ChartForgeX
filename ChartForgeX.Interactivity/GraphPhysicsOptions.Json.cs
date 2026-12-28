using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ChartForgeX.Interactivity;

public sealed partial class GraphPhysicsOptions {
    private const double JsonVersion = 1;

    // One table drives saving, restoring and copying, so a setting can't be saved without being restored.
    // The browser runtime reads and writes the same names (graph-explorer.31-physics-settings.js).
    private static readonly JsonField[] JsonFields = BuildJsonFields();

    /// <summary>
    /// Saves every physics setting, including those of the solvers that aren't selected, as a JSON document that
    /// <see cref="ApplyJson"/> and the browser's <c>ChartForgeXGraphExplorer.applyPhysics</c> restore exactly.
    /// </summary>
    /// <returns>A versioned JSON object.</returns>
    /// <exception cref="InvalidOperationException">A setting is outside its allowed range.</exception>
    public string ToJson() {
        Validate();
        var writer = new StringBuilder("{\"version\":1");
        foreach (var section in JsonFields.GroupBy(field => field.Section, StringComparer.Ordinal)) {
            if (section.Key.Length > 0) writer.Append(",\"").Append(section.Key).Append("\":{");
            var first = section.Key.Length > 0;
            foreach (var field in section) {
                if (!first) writer.Append(',');
                first = false;
                writer.Append('"').Append(field.Name).Append("\":").Append(WriteJsonValue(field.Get(this)));
            }

            if (section.Key.Length > 0) writer.Append('}');
        }

        return writer.Append('}').ToString();
    }

    /// <summary>
    /// Restores physics settings saved by <see cref="ToJson"/> or by the browser's <c>ChartForgeXGraphExplorer.capturePhysics</c>.
    /// Settings the document leaves out keep their current values. Nothing changes when the document is refused.
    /// </summary>
    /// <param name="json">The saved settings.</param>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
    /// <exception cref="FormatException">The JSON is malformed, has another version, or contains an unknown or invalid setting.</exception>
    public void ApplyJson(string json) {
        if (json == null) throw new ArgumentNullException(nameof(json));
        if (VisNetworkJson.Parse(json, "saved graph physics settings", string.Empty) is not VisJsonObject document) throw new FormatException("Saved graph physics settings must be a JSON object.");
        if (!document.TryGet("version", out var version) || version is not JsonVersion) throw new FormatException("Saved graph physics settings must have version 1.");

        var restored = new GraphPhysicsOptions();
        foreach (var field in JsonFields) field.Set(restored, field.Get(this));
        foreach (var entry in document.Entries) {
            if (entry.Key == "version") continue;
            if (entry.Key.Length > 0 && JsonFields.Any(field => field.Section == entry.Key)) {
                if (entry.Value is not VisJsonObject section) throw new FormatException("Saved graph physics setting '" + entry.Key + "' must be an object.");
                foreach (var setting in section.Entries) ReadJsonField(restored, entry.Key, setting.Key, setting.Value);
            } else ReadJsonField(restored, string.Empty, entry.Key, entry.Value);
        }

        try {
            restored.Validate();
        } catch (InvalidOperationException exception) {
            throw new FormatException("Saved graph physics settings are invalid. " + exception.Message, exception);
        }

        foreach (var field in JsonFields) field.Set(this, field.Get(restored));
    }

    private static void ReadJsonField(GraphPhysicsOptions target, string section, string name, object? value) {
        var path = section.Length == 0 ? name : section + "." + name;
        var field = Array.Find(JsonFields, item => item.Section == section && item.Name == name)
            ?? throw new FormatException("Saved graph physics settings contain an unknown setting: '" + path + "'.");
        field.Set(target, ConvertJsonValue(field.Get(target), value, path));
    }

    private static object ConvertJsonValue(object current, object? value, string path) {
        switch (current) {
            case bool when value is bool flag:
                return flag;
            case double when value is double number:
                return number;
            case int when value is double number && number >= int.MinValue && number <= int.MaxValue && Math.Floor(number) == number:
                return (int)number;
            case GraphPhysicsSolver when value is string text:
                foreach (GraphPhysicsSolver solver in new[] { GraphPhysicsSolver.None, GraphPhysicsSolver.StaticPrepared, GraphPhysicsSolver.Repulsion, GraphPhysicsSolver.BarnesHut, GraphPhysicsSolver.ForceAtlas2, GraphPhysicsSolver.HierarchicalRepulsion }) {
                    if (string.Equals(solver.ToString(), text, StringComparison.Ordinal)) return solver;
                }

                throw new FormatException("Saved graph physics settings name an unknown solver: '" + text + "'.");
        }

        var expected = current switch { bool => "true or false", int => "a whole number", double => "a number", _ => "a solver name" };
        throw new FormatException("Saved graph physics setting '" + path + "' must be " + expected + ".");
    }

    private static string WriteJsonValue(object value) => value switch {
        bool flag => flag ? "true" : "false",
        double number => number.ToString("R", CultureInfo.InvariantCulture),
        int count => count.ToString(CultureInfo.InvariantCulture),
        _ => "\"" + value + "\""
    };

    private static JsonField[] BuildJsonFields() {
        var fields = new List<JsonField> {
            new(string.Empty, "solver", options => options.Solver, (options, value) => options.Solver = (GraphPhysicsSolver)value),
            new(string.Empty, "minVelocity", options => options.MinVelocity, (options, value) => options.MinVelocity = (double)value),
            new(string.Empty, "maxVelocity", options => options.MaxVelocity, (options, value) => options.MaxVelocity = (double)value),
            new(string.Empty, "timestep", options => options.Timestep, (options, value) => options.Timestep = (double)value),
            new(string.Empty, "adaptiveTimestep", options => options.AdaptiveTimestep, (options, value) => options.AdaptiveTimestep = (bool)value),
            new("stabilization", "enabled", options => options.Stabilization.Enabled, (options, value) => options.Stabilization.Enabled = (bool)value),
            new("stabilization", "iterations", options => options.Stabilization.Iterations, (options, value) => options.Stabilization.Iterations = (int)value),
            new("stabilization", "updateInterval", options => options.Stabilization.UpdateInterval, (options, value) => options.Stabilization.UpdateInterval = (int)value),
            new("stabilization", "fit", options => options.Stabilization.Fit, (options, value) => options.Stabilization.Fit = (bool)value)
        };
        AddSolver("barnesHut", options => options.BarnesHut);
        AddNumber("barnesHut", "theta", options => options.BarnesHut.Theta, (options, value) => options.BarnesHut.Theta = value);
        AddNumber("barnesHut", "gravitationalConstant", options => options.BarnesHut.GravitationalConstant, (options, value) => options.BarnesHut.GravitationalConstant = value);
        AddSolver("forceAtlas2", options => options.ForceAtlas2);
        AddNumber("forceAtlas2", "theta", options => options.ForceAtlas2.Theta, (options, value) => options.ForceAtlas2.Theta = value);
        AddNumber("forceAtlas2", "gravitationalConstant", options => options.ForceAtlas2.GravitationalConstant, (options, value) => options.ForceAtlas2.GravitationalConstant = value);
        AddSolver("repulsion", options => options.Repulsion);
        AddNumber("repulsion", "nodeDistance", options => options.Repulsion.NodeDistance, (options, value) => options.Repulsion.NodeDistance = value);
        AddNumber("repulsion", "strength", options => options.Repulsion.Strength, (options, value) => options.Repulsion.Strength = value);
        AddSolver("hierarchicalRepulsion", options => options.HierarchicalRepulsion);
        AddNumber("hierarchicalRepulsion", "nodeDistance", options => options.HierarchicalRepulsion.NodeDistance, (options, value) => options.HierarchicalRepulsion.NodeDistance = value);
        AddNumber("hierarchicalRepulsion", "strength", options => options.HierarchicalRepulsion.Strength, (options, value) => options.HierarchicalRepulsion.Strength = value);
        return fields.ToArray();

        void AddSolver(string section, Func<GraphPhysicsOptions, GraphPhysicsSolverOptions> solver) {
            AddNumber(section, "centralGravity", options => solver(options).CentralGravity, (options, value) => solver(options).CentralGravity = value);
            AddNumber(section, "springLength", options => solver(options).SpringLength, (options, value) => solver(options).SpringLength = value);
            AddNumber(section, "springConstant", options => solver(options).SpringConstant, (options, value) => solver(options).SpringConstant = value);
            AddNumber(section, "damping", options => solver(options).Damping, (options, value) => solver(options).Damping = value);
            AddNumber(section, "avoidOverlap", options => solver(options).AvoidOverlap, (options, value) => solver(options).AvoidOverlap = value);
        }

        void AddNumber(string section, string name, Func<GraphPhysicsOptions, double> get, Action<GraphPhysicsOptions, double> set) =>
            fields.Add(new JsonField(section, name, options => get(options), (options, value) => set(options, (double)value)));
    }

    private sealed class JsonField {
        public JsonField(string section, string name, Func<GraphPhysicsOptions, object> get, Action<GraphPhysicsOptions, object> set) {
            Section = section;
            Name = name;
            Get = get;
            Set = set;
        }

        public string Section { get; }
        public string Name { get; }
        public Func<GraphPhysicsOptions, object> Get { get; }
        public Action<GraphPhysicsOptions, object> Set { get; }
    }
}
