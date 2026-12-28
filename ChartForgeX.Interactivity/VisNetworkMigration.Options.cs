using System;

namespace ChartForgeX.Interactivity;

internal static class VisNetworkMigrationOptions {
    internal static void Apply(GraphScene scene, VisJsonObject? options, VisNetworkMigrationReport report) {
        ResetPhysics(scene.Options.Physics);
        var root = new VisNetworkMigrationScope(report, "options");
        var layout = VisNetworkMigrationItems.Child(options, "layout", "options.layout", report);
        var hierarchical = ApplyLayout(scene, layout, root.Child("layout"));
        options ??= new VisJsonObject();
        scene.Options.Disable(GraphSceneFeatures.MultiSelection | GraphSceneFeatures.BoxSelection);
        if (!options.TryGet("physics", out var physics)) {
            EnablePhysics(scene, hierarchical ? GraphPhysicsSolver.HierarchicalRepulsion : GraphPhysicsSolver.BarnesHut, stabilize: true);
            report.Add("options.physics", VisNetworkMigrationOutcome.Mapped, "Not set, so the vis-network default applies: live " + (hierarchical ? "hierarchicalRepulsion" : "barnesHut") + " physics with stabilization.");
        }

        foreach (var entry in options.Entries) {
            switch (entry.Key) {
                case "nodes":
                case "edges":
                case "groups":
                    break;
                case "physics":
                    ApplyPhysics(scene, entry.Value, hierarchical, root);
                    break;
                case "layout":
                    break;
                case "interaction":
                    if (entry.Value is VisJsonObject interaction) ApplyInteraction(scene, interaction, root.Child("interaction"));
                    else root.Invalid("interaction", entry.Value, "an object");
                    break;
                case "manipulation":
                    ApplyManipulation(scene, entry.Value, root);
                    break;
                case "configure":
                    ApplyConfigure(scene, entry.Value, root);
                    break;
                case "autoResize":
                case "width":
                case "height":
                    root.NotNeeded(entry.Key, "The explorer sizes itself to its container.");
                    break;
                case "clickToUse":
                    root.Unsupported(entry.Key, "There's no click-to-activate overlay.");
                    break;
                case "locale":
                case "locales":
                    root.Unsupported(entry.Key, "vis-network strings don't apply; Graph Explorer has its own control text.");
                    break;
                default:
                    root.Unknown(entry.Key, "network");
                    break;
            }
        }
    }

    private static bool ApplyLayout(GraphScene scene, VisJsonObject? layout, VisNetworkMigrationScope scope) {
        if (layout == null) return false;
        var hierarchical = false;
        foreach (var entry in layout.Entries) {
            switch (entry.Key) {
                case "hierarchical":
                    hierarchical = ApplyHierarchical(scene, entry.Value, scope);
                    break;
                case "randomSeed":
                    ApplyRandomSeed(scene, entry.Value, scope);
                    break;
                case "improvedLayout":
                case "clusterThreshold":
                    scope.NotNeeded(entry.Key, "The prepared layout always places nodes before physics starts.");
                    break;
                default:
                    scope.Unknown(entry.Key, "layout");
                    break;
            }
        }

        return hierarchical;
    }

    private static void ApplyRandomSeed(GraphScene scene, object? value, VisNetworkMigrationScope scope) {
        // getSeed() returns text in current vis-network releases, so text and fractions map to a stable whole number.
        scene.Options.Layout.Seed = value switch {
            double number when number >= int.MinValue && number <= int.MaxValue && Math.Floor(number) == number => (int)number,
            double number => StableSeed(number.ToString("R", System.Globalization.CultureInfo.InvariantCulture)),
            string text when text.Length > 0 => StableSeed(text),
            _ => null
        };
        if (scene.Options.Layout.Seed == null) scope.Invalid("randomSeed", value, "a number or non-empty text");
        else scope.Approximated("randomSeed", "Layout Seed. The same seed repeats the same Graph Explorer layout, which isn't the picture vis-network draws for it. Hierarchical layouts don't use it.");
    }

    private static int StableSeed(string text) {
        unchecked {
            var hash = 2166136261u;
            foreach (var ch in text) hash = (hash ^ ch) * 16777619u;
            return (int)hash;
        }
    }

    private static bool ApplyHierarchical(GraphScene scene, object? value, VisNetworkMigrationScope scope) {
        var layout = scene.Options.Layout;
        if (value is bool enabledFlag) {
            if (enabledFlag) layout.Mode = GraphLayoutMode.Hierarchical;
            scope.Mapped("hierarchical", enabledFlag ? "Hierarchical layout, top to bottom." : "Prepared force layout.");
            return enabledFlag;
        }

        if (value is not VisJsonObject options) {
            scope.Invalid("hierarchical", value, "a boolean or object");
            return false;
        }

        var child = scope.Child("hierarchical");
        var enabled = ReadEnabled(options, child, fallback: true);
        if (enabled) layout.Mode = GraphLayoutMode.Hierarchical;
        foreach (var entry in options.Entries) {
            var number = VisJsonValue.Number(entry.Value);
            switch (entry.Key) {
                case "enabled":
                    if (entry.Value is bool) child.Mapped(entry.Key, "GraphLayoutMode.Hierarchical.");
                    break;
                case "direction":
                    GraphLayoutDirection? direction = (entry.Value as string) switch {
                        "UD" => GraphLayoutDirection.TopToBottom,
                        "DU" => GraphLayoutDirection.BottomToTop,
                        "LR" => GraphLayoutDirection.LeftToRight,
                        "RL" => GraphLayoutDirection.RightToLeft,
                        _ => null
                    };
                    if (direction.HasValue) { layout.Direction = direction.Value; child.Mapped(entry.Key, "Layout direction " + direction.Value + "."); }
                    else child.Invalid(entry.Key, entry.Value, "UD, DU, LR or RL");
                    break;
                case "levelSeparation":
                case "nodeSpacing":
                case "treeSpacing":
                    if (number is not > 0) { child.Invalid(entry.Key, entry.Value, "a positive number"); break; }
                    if (entry.Key == "levelSeparation") { layout.LevelSeparation = number.Value; child.Mapped(entry.Key, "Layout LevelSeparation."); }
                    else if (entry.Key == "nodeSpacing") { layout.NodeSpacing = number.Value; child.Mapped(entry.Key, "Layout NodeSpacing."); }
                    else { layout.ComponentSpacing = number.Value; child.Approximated(entry.Key, "Layout ComponentSpacing, the gap between separate trees."); }
                    break;
                case "sortMethod":
                    layout.InferLevelsFromEdges = true;
                    if (entry.Value as string == "directed") child.Mapped(entry.Key, "Levels follow edge direction.");
                    else child.Approximated(entry.Key, "Levels follow edge direction; explicit node levels still win.");
                    break;
                case "blockShifting":
                case "edgeMinimization":
                case "parentCentralization":
                    child.Approximated(entry.Key, "The layered layout runs its own spacing and crossing passes; they can't be switched off one by one.");
                    break;
                default:
                    child.Unsupported(entry.Key, "Not available in the layered layout.");
                    break;
            }
        }

        return enabled;
    }

    private static void ApplyPhysics(GraphScene scene, object? value, bool hierarchical, VisNetworkMigrationScope root) {
        var physics = scene.Options.Physics;
        var defaultSolver = hierarchical ? GraphPhysicsSolver.HierarchicalRepulsion : GraphPhysicsSolver.BarnesHut;
        if (value is bool enabledFlag) {
            if (enabledFlag) EnablePhysics(scene, defaultSolver, stabilize: true);
            else physics.Solver = GraphPhysicsSolver.StaticPrepared;
            root.Mapped("physics", enabledFlag ? "Live " + defaultSolver + " physics." : "Static prepared layout; nodes stay where the layout put them.");
            return;
        }

        if (value is not VisJsonObject options) {
            root.Invalid("physics", value, "a boolean or object");
            return;
        }

        var scope = root.Child("physics");
        var enabled = ReadEnabled(options, scope, fallback: true);
        var solver = defaultSolver;
        var stabilize = true;
        double? minVelocity = null;
        foreach (var entry in options.Entries) {
            var number = VisJsonValue.Number(entry.Value);
            switch (entry.Key) {
                case "enabled":
                    if (entry.Value is bool) scope.Mapped(entry.Key, enabled ? "Live physics." : "Static prepared layout.");
                    break;
                case "solver":
                    GraphPhysicsSolver? mapped = (entry.Value as string) switch {
                        "barnesHut" => GraphPhysicsSolver.BarnesHut,
                        "forceAtlas2Based" => GraphPhysicsSolver.ForceAtlas2,
                        "repulsion" => GraphPhysicsSolver.Repulsion,
                        "hierarchicalRepulsion" => GraphPhysicsSolver.HierarchicalRepulsion,
                        _ => null
                    };
                    if (mapped.HasValue) {
                        if (hierarchical && mapped.Value != defaultSolver) scope.NotNeeded(entry.Key, "vis-network uses hierarchical repulsion while hierarchical layout is enabled.");
                        else { solver = mapped.Value; scope.Mapped(entry.Key, "GraphPhysicsSolver." + mapped.Value + "."); }
                    }
                    else scope.Invalid(entry.Key, entry.Value, "barnesHut, forceAtlas2Based, repulsion or hierarchicalRepulsion");
                    break;
                case "barnesHut":
                    ApplySolver(physics.BarnesHut, entry.Value, scope.Child(entry.Key), entry.Key);
                    break;
                case "forceAtlas2Based":
                    ApplySolver(physics.ForceAtlas2, entry.Value, scope.Child(entry.Key), entry.Key);
                    break;
                case "repulsion":
                    ApplySolver(physics.Repulsion, entry.Value, scope.Child(entry.Key), entry.Key);
                    break;
                case "hierarchicalRepulsion":
                    ApplySolver(physics.HierarchicalRepulsion, entry.Value, scope.Child(entry.Key), entry.Key);
                    break;
                case "maxVelocity":
                case "minVelocity":
                case "timestep":
                    if (number is not > 0) { scope.Invalid(entry.Key, entry.Value, "a positive number"); break; }
                    if (entry.Key == "maxVelocity") physics.MaxVelocity = number.Value;
                    else if (entry.Key == "minVelocity") { minVelocity = number.Value; break; }
                    else physics.Timestep = number.Value;
                    scope.Mapped(entry.Key, "Physics " + char.ToUpperInvariant(entry.Key[0]) + entry.Key.Substring(1) + ".");
                    break;
                case "adaptiveTimestep":
                    if (entry.Value is bool adaptive) { physics.AdaptiveTimestep = adaptive; scope.Mapped(entry.Key, "Physics AdaptiveTimestep."); }
                    else scope.Invalid(entry.Key, entry.Value, "a boolean");
                    break;
                case "stabilization":
                    stabilize = ApplyStabilization(physics.Stabilization, entry.Value, scope);
                    break;
                case "wind":
                    scope.Unsupported(entry.Key, "There's no constant wind force.");
                    break;
                default:
                    scope.Unknown(entry.Key, "physics");
                    break;
            }
        }

        var minimum = minVelocity ?? physics.MinVelocity;
        physics.MinVelocity = Math.Min(minimum, physics.MaxVelocity);
        if (minimum > physics.MaxVelocity) scope.Approximated("minVelocity", "The minimum velocity was reduced to the configured maximum.");
        else if (minVelocity.HasValue) scope.Mapped("minVelocity", "Physics MinVelocity.");

        if (enabled) EnablePhysics(scene, solver, stabilize);
        else physics.Solver = GraphPhysicsSolver.StaticPrepared;
    }

    private static void ApplySolver(GraphPhysicsSolverOptions solver, object? value, VisNetworkMigrationScope scope, string name) {
        if (value is not VisJsonObject options) {
            scope.Unsupported("(value)", "Expected the " + name + " options object.");
            return;
        }

        foreach (var entry in options.Entries) {
            var number = VisJsonValue.Number(entry.Value);
            if (number == null) { scope.Invalid(entry.Key, entry.Value, "a number"); continue; }
            var value2 = number.Value;
            var applied = entry.Key switch {
                "centralGravity" when value2 >= 0 => Set(() => solver.CentralGravity = value2),
                "springLength" when value2 > 0 => Set(() => solver.SpringLength = value2),
                "springConstant" when value2 > 0 => Set(() => solver.SpringConstant = value2),
                "damping" when value2 is >= 0 and <= 1 => Set(() => solver.Damping = value2),
                "avoidOverlap" when value2 is >= 0 and <= 1 => Set(() => solver.AvoidOverlap = value2),
                "theta" when value2 > 0 && solver is GraphBarnesHutPhysicsOptions barnes => Set(() => barnes.Theta = value2),
                "theta" when value2 > 0 && solver is GraphForceAtlas2PhysicsOptions atlas => Set(() => atlas.Theta = value2),
                "gravitationalConstant" when value2 < 0 && solver is GraphBarnesHutPhysicsOptions barnes => Set(() => barnes.GravitationalConstant = value2),
                "gravitationalConstant" when value2 < 0 && solver is GraphForceAtlas2PhysicsOptions atlas => Set(() => atlas.GravitationalConstant = value2),
                "nodeDistance" when value2 > 0 && solver is GraphRepulsionPhysicsOptions repulsion => Set(() => repulsion.NodeDistance = value2),
                "nodeDistance" when value2 > 0 && solver is GraphHierarchicalRepulsionPhysicsOptions layered => Set(() => layered.NodeDistance = value2),
                _ => false
            };
            if (applied) scope.Mapped(entry.Key, "Solver option of the same name.");
            else scope.Unsupported(entry.Key, "Not a " + name + " option, or out of the range the solver accepts.");
        }
    }

    private static bool ApplyStabilization(GraphPhysicsStabilizationOptions stabilization, object? value, VisNetworkMigrationScope scope) {
        if (value is bool enabledFlag) {
            stabilization.Enabled = enabledFlag;
            scope.Mapped("stabilization", "Physics Stabilization.Enabled.");
            return enabledFlag;
        }

        if (value is not VisJsonObject options) {
            scope.Invalid("stabilization", value, "a boolean or object");
            return true;
        }

        var child = scope.Child("stabilization");
        stabilization.Enabled = ReadEnabled(options, child, fallback: true);
        foreach (var entry in options.Entries) {
            var number = VisJsonValue.Number(entry.Value);
            switch (entry.Key) {
                case "enabled":
                    if (entry.Value is bool) child.Mapped(entry.Key, "Stabilization.Enabled.");
                    break;
                case "iterations":
                case "updateInterval":
                    if (number is not (>= 1 and <= int.MaxValue) || number != Math.Truncate(number.Value)) {
                        child.Invalid(entry.Key, entry.Value, "a positive whole number in the supported iteration range");
                        break;
                    }
                    if (entry.Key == "iterations") stabilization.Iterations = (int)number.Value;
                    else stabilization.UpdateInterval = (int)number.Value;
                    child.Mapped(entry.Key, "Stabilization." + char.ToUpperInvariant(entry.Key[0]) + entry.Key.Substring(1) + ".");
                    break;
                case "fit":
                    if (entry.Value is bool fit) { stabilization.Fit = fit; child.Mapped(entry.Key, "Stabilization.Fit."); }
                    else child.Invalid(entry.Key, entry.Value, "a boolean");
                    break;
                case "onlyDynamicEdges":
                    child.Unsupported(entry.Key, "Stabilization always moves every free node.");
                    break;
                default:
                    child.Unknown(entry.Key, "stabilization");
                    break;
            }
        }

        return stabilization.Enabled;
    }

    private static void ApplyInteraction(GraphScene scene, VisJsonObject interaction, VisNetworkMigrationScope scope) {
        var options = scene.Options;
        bool? dragView = null, zoomView = null, selectable = null, multiselect = null;
        foreach (var entry in interaction.Entries) {
            var flag = VisJsonValue.Bool(entry.Value);
            switch (entry.Key) {
                case "dragNodes":
                    if (flag == null) { scope.Invalid(entry.Key, entry.Value, "a boolean"); break; }
                    if (flag.Value) options.Enable(GraphSceneFeatures.DragNodes); else options.Disable(GraphSceneFeatures.DragNodes);
                    scope.Mapped(entry.Key, "GraphSceneFeatures.DragNodes.");
                    break;
                case "dragView":
                case "zoomView":
                    if (flag == null) { scope.Invalid(entry.Key, entry.Value, "a boolean"); break; }
                    if (entry.Key == "dragView") dragView = flag; else zoomView = flag;
                    scope.Approximated(entry.Key, "Pan and zoom are one Viewport feature; it's turned off only when both are off.");
                    break;
                case "selectable":
                    if (flag == null) { scope.Invalid(entry.Key, entry.Value, "a boolean"); break; }
                    selectable = flag;
                    scope.Mapped(entry.Key, "GraphSceneFeatures.Selection.");
                    break;
                case "multiselect":
                    if (flag == null) { scope.Invalid(entry.Key, entry.Value, "a boolean"); break; }
                    multiselect = flag;
                    break;
                case "hover":
                    scope.Approximated(entry.Key, "Hover highlighting and tooltips are always on.");
                    break;
                case "navigationButtons":
                    scope.Approximated(entry.Key, "The explorer toolbar always has zoom and fit controls.");
                    break;
                case "keyboard":
                    scope.Approximated(entry.Key, "Keyboard navigation is always on and uses the explorer's key map.");
                    break;
                case "hideEdgesOnDrag":
                case "hideEdgesOnZoom":
                case "hideNodesOnDrag":
                    scope.NotNeeded(entry.Key, "Level of detail and the Canvas and WebGL renderers keep large graphs responsive.");
                    break;
                case "hoverConnectedEdges":
                case "selectConnectedEdges":
                    scope.Unsupported(entry.Key, "Connected edges aren't highlighted separately; use neighbourhood focus.");
                    break;
                case "tooltipDelay":
                case "zoomSpeed":
                    scope.Unsupported(entry.Key, "The explorer uses its own timing and zoom steps.");
                    break;
                default:
                    scope.Unknown(entry.Key, "interaction");
                    break;
            }
        }

        if (dragView == false && zoomView == false) options.Disable(GraphSceneFeatures.Viewport);
        const GraphSceneFeatures multiple = GraphSceneFeatures.MultiSelection | GraphSceneFeatures.BoxSelection;
        if (selectable == false) options.Disable(GraphSceneFeatures.Selection | multiple);
        else if (multiselect == true) options.Enable(multiple);
        if (multiselect.HasValue) {
            if (selectable == false) scope.NotNeeded("multiselect", "Selection is disabled.");
            else scope.Mapped("multiselect", "GraphSceneFeatures.MultiSelection and BoxSelection.");
        }
    }

    private static void ApplyManipulation(GraphScene scene, object? value, VisNetworkMigrationScope root) {
        if (value is not (bool or VisJsonObject)) {
            root.Invalid("manipulation", value, "a boolean or object");
            return;
        }

        var scope = root.Child("manipulation");
        var enabled = value is true;
        if (value is VisJsonObject options) {
            enabled = options.TryGet("enabled", out _)
                ? ReadEnabled(options, scope, fallback: false)
                : options.Entries.Count > 0;
        }

        var manipulation = scene.Options.Manipulation;
        if (enabled) {
            scene.Options.Enable(GraphSceneFeatures.Manipulation | GraphSceneFeatures.IncrementalUpdates | GraphSceneFeatures.History);
            manipulation.CanAddNodes = manipulation.CanAddEdges = manipulation.CanEditEdges = manipulation.CanDeleteNodes = manipulation.CanDeleteEdges = true;
            manipulation.CanEditNodes = false;
        } else scene.Options.Disable(GraphSceneFeatures.Manipulation);

        if (value is bool) {
            root.Mapped("manipulation", "GraphSceneFeatures.Manipulation with vis-network's default tools.");
            return;
        }

        foreach (var entry in ((VisJsonObject)value!).Entries) {
            switch (entry.Key) {
                case "enabled":
                    if (entry.Value is bool) scope.Mapped(entry.Key, "GraphSceneFeatures.Manipulation.");
                    break;
                case "addNode": manipulation.CanAddNodes = ReadTool(entry.Key, entry.Value, scope); break;
                case "addEdge": manipulation.CanAddEdges = ReadTool(entry.Key, entry.Value, scope); break;
                case "editEdge": manipulation.CanEditEdges = ReadTool(entry.Key, entry.Value, scope); break;
                case "deleteNode": manipulation.CanDeleteNodes = ReadTool(entry.Key, entry.Value, scope); break;
                case "deleteEdge": manipulation.CanDeleteEdges = ReadTool(entry.Key, entry.Value, scope); break;
                case "editNode":
                    manipulation.CanEditNodes = false;
                    scope.Unsupported(entry.Key, "vis-network node editing requires a callback.");
                    break;
                case "initiallyActive":
                    scope.NotNeeded(entry.Key, "Edit tools are on the toolbar whenever editing is enabled.");
                    break;
                case "controlNodeStyle":
                    scope.Unsupported(entry.Key, VisNetworkMigrationText.ThemeStates);
                    break;
                default:
                    scope.Unknown(entry.Key, "manipulation");
                    break;
            }
        }
    }

    private static bool ReadTool(string name, object? value, VisNetworkMigrationScope scope) {
        if (value is bool enabled) {
            scope.Mapped(name, "Graph Explorer editing tool.");
            return enabled;
        }
        scope.Unsupported(name, "Only a boolean can migrate this tool. The tool is disabled.");
        return false;
    }

    private static bool ReadEnabled(VisJsonObject options, VisNetworkMigrationScope scope, bool fallback) {
        if (!options.TryGet("enabled", out var value)) return fallback;
        if (value is bool enabled) return enabled;
        scope.Invalid("enabled", value, "a boolean");
        return fallback;
    }

    private static void ApplyConfigure(GraphScene scene, object? value, VisNetworkMigrationScope root) {
        var scope = root.Child("configure");
        var enabled = value is true || (value is VisJsonObject options && ReadEnabled(options, scope, fallback: true));
        if (enabled) scene.Metadata["vis.configure"] = "true";
        root.Approximated("configure", enabled
            ? "Set HtmlGraphExplorerOptions.IncludePhysicsConfigurator to show the physics configurator; it covers physics settings only."
            : "No configurator.");
        if (value is not VisJsonObject configure) return;
        foreach (var entry in configure.Entries) {
            if (entry.Key != "enabled") scope.Unsupported(entry.Key, "The physics configurator has a fixed set of controls and lives in the explorer chrome.");
        }
    }

    private static void EnablePhysics(GraphScene scene, GraphPhysicsSolver solver, bool stabilize) {
        scene.Options.Physics.Solver = solver;
        scene.Options.Enable(GraphSceneFeatures.RuntimePhysics);
        if (stabilize) scene.Options.Enable(GraphSceneFeatures.Stabilization);
        else scene.Options.Disable(GraphSceneFeatures.Stabilization);
    }

    // VisNetworkGraph.ToGraphScene writes its own spring and repulsion values; start again from the solver defaults,
    // which match vis-network's documented defaults.
    private static void ResetPhysics(GraphPhysicsOptions physics) {
        var defaults = new GraphPhysicsOptions();
        physics.Solver = GraphPhysicsSolver.StaticPrepared;
        physics.AdaptiveTimestep = defaults.AdaptiveTimestep;
        physics.Stabilization.Iterations = defaults.Stabilization.Iterations;
        Copy(defaults.BarnesHut, physics.BarnesHut);
        Copy(defaults.ForceAtlas2, physics.ForceAtlas2);
        Copy(defaults.Repulsion, physics.Repulsion);
        Copy(defaults.HierarchicalRepulsion, physics.HierarchicalRepulsion);
        physics.BarnesHut.GravitationalConstant = defaults.BarnesHut.GravitationalConstant;
        physics.ForceAtlas2.GravitationalConstant = defaults.ForceAtlas2.GravitationalConstant;
        physics.Repulsion.Strength = defaults.Repulsion.Strength;
        physics.HierarchicalRepulsion.Strength = defaults.HierarchicalRepulsion.Strength;
    }

    private static void Copy(GraphPhysicsSolverOptions source, GraphPhysicsSolverOptions target) {
        target.CentralGravity = source.CentralGravity;
        target.SpringLength = source.SpringLength;
        target.SpringConstant = source.SpringConstant;
        target.Damping = source.Damping;
        target.AvoidOverlap = source.AvoidOverlap;
    }

    private static bool Set(Action apply) {
        apply();
        return true;
    }
}
