  const physicsSolverPrefix = (solver) => {
    if (solver === 'BarnesHut') return 'barnes-hut';
    if (solver === 'ForceAtlas2') return 'force-atlas2';
    if (solver === 'HierarchicalRepulsion') return 'hierarchical-repulsion';
    return 'repulsion';
  };
  const physicsProfileAttribute = (solver, field) => `data-cfx-physics-${physicsSolverPrefix(solver)}-${field}`;
  const physicsProfileValue = (root, solver, field, fallback) => num(root, physicsProfileAttribute(solver, field), fallback);
  // Settings are checked when they are written, so the solver uses the values that capturePhysics reports.
  const profile = (root) => {
    const solver = attr(root, 'data-cfx-graph-physics');
    const common = {
      solver,
      iterations: num(root, 'data-cfx-physics-stabilization-iterations', 1000),
      progressInterval: num(root, 'data-cfx-physics-stabilization-update-interval', 4),
      stabilizationFit: attr(root, 'data-cfx-physics-stabilization-fit') !== 'false',
      minVelocity: num(root, 'data-cfx-physics-min-velocity', 0.1),
      maxVelocity: num(root, 'data-cfx-physics-max-velocity', 50),
      timestep: num(root, 'data-cfx-physics-timestep', 0.5),
      adaptiveTimestep: attr(root, 'data-cfx-physics-adaptive-timestep') === 'true'
    };
    const shared = {
      ...common,
      centerGravity: physicsProfileValue(root, solver, 'central-gravity', 0.01),
      springLength: physicsProfileValue(root, solver, 'spring-length', 100),
      springConstant: physicsProfileValue(root, solver, 'spring-constant', 0.04),
      damping: physicsProfileValue(root, solver, 'damping', 0.09),
      avoidOverlap: physicsProfileValue(root, solver, 'avoid-overlap', 0),
      theta: physicsProfileValue(root, solver, 'theta', 0.5),
      gravitationalConstant: physicsProfileValue(root, solver, 'gravitational-constant', solver === 'ForceAtlas2' ? -50 : -2000),
      nodeDistance: physicsProfileValue(root, solver, 'node-distance', solver === 'HierarchicalRepulsion' ? 120 : 100),
      repulsionStrength: physicsProfileValue(root, solver, 'strength', 1)
    };
    return { ...shared, linkDistance: shared.springLength, repulsion: Math.abs(shared.gravitationalConstant) };
  };
  const updateAdaptiveTimestep = (settings, maxVelocity) => {
    if (!settings.adaptiveTimestep) return settings.timestep;
    const current = Number.isFinite(settings.currentTimestep) ? settings.currentTimestep : settings.timestep;
    const pressure = maxVelocity / Math.max(settings.minVelocity, settings.maxVelocity);
    const next = pressure > 0.65 ? current * 0.86 : pressure < 0.12 ? current * 1.06 : current;
    settings.currentTimestep = Math.max(settings.timestep, Math.min(settings.timestep * 2.5, next));
    return settings.currentTimestep;
  };
