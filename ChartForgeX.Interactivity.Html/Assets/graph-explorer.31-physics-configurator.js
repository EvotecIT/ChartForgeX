  const graphPhysicsText = (root, value) => uiText(root, 'GraphPhysics' + value[0].toUpperCase() + value.slice(1), value);
  const physicsCommonFields = {
    minVelocity: 'data-cfx-physics-min-velocity',
    maxVelocity: 'data-cfx-physics-max-velocity',
    timestep: 'data-cfx-physics-timestep',
    iterations: 'data-cfx-physics-stabilization-iterations',
    adaptiveTimestep: 'data-cfx-physics-adaptive-timestep'
  };
  const physicsSolverFields = {
    BarnesHut: new Set(['theta', 'gravitationalConstant', 'centralGravity', 'springLength', 'springConstant', 'damping', 'avoidOverlap']),
    ForceAtlas2: new Set(['theta', 'gravitationalConstant', 'centralGravity', 'springLength', 'springConstant', 'damping', 'avoidOverlap']),
    Repulsion: new Set(['nodeDistance', 'strength', 'centralGravity', 'springLength', 'springConstant', 'damping', 'avoidOverlap']),
    HierarchicalRepulsion: new Set(['nodeDistance', 'strength', 'centralGravity', 'springLength', 'springConstant', 'damping', 'avoidOverlap'])
  };
  const physicsKebab = (value) => String(value).replace(/[A-Z]/g, letter => `-${letter.toLowerCase()}`);
  const physicsFieldAttribute = (root, field) => physicsCommonFields[field] || physicsProfileAttribute(attr(root, 'data-cfx-graph-physics'), physicsKebab(field));
  const physicsFieldSupported = (solver, field) => !!physicsCommonFields[field] || physicsSolverFields[solver]?.has(field) === true;
  const physicsFieldValue = (root, field) => attr(root, physicsFieldAttribute(root, field));
  const syncPhysicsConfigurator = (root) => {
    const panel = root.querySelector('[data-cfx-role="graph-physics-configurator"]');
    if (!panel) return;
    const solver = attr(root, 'data-cfx-graph-physics');
    const solverInput = panel.querySelector('[data-cfx-physics-field="solver"]');
    if (solverInput) solverInput.value = solver;
    items(panel, '[data-cfx-physics-field]').forEach(input => {
      const field = attr(input, 'data-cfx-physics-field');
      if (!field || field === 'solver') return;
      const supported = physicsFieldSupported(solver, field);
      input.disabled = !supported;
      const value = physicsFieldValue(root, field);
      if (input.type === 'checkbox') input.checked = value === 'true';
      else if (supported && value !== '') input.value = value;
    });
    const status = panel.querySelector('[data-cfx-role="graph-physics-status"]');
    if (status) status.textContent = uiText(root, 'GraphPhysicsStatus', '{solver} · {state} · {thread}', { solver: uiText(root, 'GraphSolver' + solver, solver), state: graphPhysicsText(root, root.dataset.cfxGraphPhysicsState || 'ready'), thread: graphPhysicsText(root, root.dataset.cfxGraphPhysicsThread || 'idle') });
  };
  const applyPhysicsConfiguration = (root, configuration) => applyGraphPhysics(root, readPhysicsConfiguration(root, configuration || {}), 'configuration');
  const bindPhysicsConfigurator = (root) => {
    const panel = root.querySelector('[data-cfx-role="graph-physics-configurator"]');
    if (!panel || panel.dataset.cfxPhysicsBound === 'true') return;
    panel.dataset.cfxPhysicsBound = 'true';
    listenGraph(root, panel, 'change', event => {
      const input = event.target.closest?.('[data-cfx-physics-field]');
      if (!input) return;
      const field = attr(input, 'data-cfx-physics-field');
      try { applyPhysicsConfiguration(root, field === 'solver' ? { solver: input.value } : { [field]: input.type === 'checkbox' ? input.checked : input.value }); }
      catch (error) {
        // Put the setting in use back into the field and say why the typed one was refused.
        syncPhysicsConfigurator(root);
        const status = panel.querySelector('[data-cfx-role="graph-physics-status"]');
        if (status) status.textContent = error.message;
      }
    });
    listenGraph(root, panel, 'click', event => {
      const action = attr(event.target.closest?.('[data-cfx-physics-action]'), 'data-cfx-physics-action');
      if (action === 'reheat') reheatPhysics(root, 'configurator', { rebuild: true, fit: false });
      if (action === 'reset') resetGraphPhysics(root);
      if (action) syncPhysicsConfigurator(root);
    });
    listenGraph(root, root, 'cfxgraphstabilized', () => syncPhysicsConfigurator(root));
    syncPhysicsConfigurator(root);
  };
