  // Saved physics settings use the same names and limits as GraphPhysicsOptions.ToJson in .NET.
  const physicsSolverSections = { BarnesHut: 'barnesHut', ForceAtlas2: 'forceAtlas2', Repulsion: 'repulsion', HierarchicalRepulsion: 'hierarchicalRepulsion' };
  const physicsSolverNames = ['None', 'StaticPrepared', ...Object.keys(physicsSolverSections)];
  const physicsRules = {
    flag: { test: value => typeof value === 'boolean', text: 'true or false' },
    count: { test: value => Number.isInteger(value) && value > 0 && value <= 2147483647, text: 'a whole number greater than zero' },
    positive: { test: value => Number.isFinite(value) && value > 0, text: 'a number greater than zero' },
    negative: { test: value => Number.isFinite(value) && value < 0, text: 'a number less than zero' },
    nonNegative: { test: value => Number.isFinite(value) && value >= 0, text: 'zero or a greater number' },
    unit: { test: value => Number.isFinite(value) && value >= 0 && value <= 1, text: 'a number from zero to one' },
    solver: { test: value => physicsSolverNames.includes(value), text: `one of ${physicsSolverNames.join(', ')}` }
  };
  const physicsSolverRules = {
    theta: 'positive', gravitationalConstant: 'negative', nodeDistance: 'positive', strength: 'positive',
    centralGravity: 'nonNegative', springLength: 'positive', springConstant: 'positive', damping: 'unit', avoidOverlap: 'unit'
  };
  const physicsSettings = (() => {
    const settings = [
      ['', 'solver', 'data-cfx-graph-physics', 'solver'],
      ['', 'minVelocity', 'data-cfx-physics-min-velocity', 'positive'],
      ['', 'maxVelocity', 'data-cfx-physics-max-velocity', 'positive'],
      ['', 'timestep', 'data-cfx-physics-timestep', 'positive'],
      ['', 'adaptiveTimestep', 'data-cfx-physics-adaptive-timestep', 'flag'],
      ['stabilization', 'enabled', 'data-cfx-physics-stabilization-enabled', 'flag'],
      ['stabilization', 'iterations', 'data-cfx-physics-stabilization-iterations', 'count'],
      ['stabilization', 'updateInterval', 'data-cfx-physics-stabilization-update-interval', 'count'],
      ['stabilization', 'fit', 'data-cfx-physics-stabilization-fit', 'flag']
    ];
    Object.entries(physicsSolverSections).forEach(([solver, section]) => physicsSolverFields[solver].forEach(name =>
      settings.push([section, name, physicsProfileAttribute(solver, physicsKebab(name)), physicsSolverRules[name]])));
    return settings.map(([section, name, attribute, rule]) => ({ section, name, attribute, rule }));
  })();
  const physicsSettingValue = (rule, text) => rule === 'solver' ? text : rule === 'flag' ? text === 'true' : Number(text);
  const checkPhysicsSetting = (path, rule, value) => {
    if (!physicsRules[rule].test(value)) throw new Error(`Graph physics setting '${path}' must be ${physicsRules[rule].text}.`);
    return String(value);
  };
  const checkPhysicsVelocityRange = (root, changes) => {
    const value = name => Number(changes.get(name) ?? attr(root, name));
    if (value('data-cfx-physics-max-velocity') < value('data-cfx-physics-min-velocity')) throw new Error("Graph physics setting 'maxVelocity' must not be less than 'minVelocity'.");
    return changes;
  };
  const graphPhysicsDocument = (root, include) => {
    const document = { version: 1 };
    physicsSettings.filter(include).forEach(({ section, name, attribute, rule }) => {
      const target = section ? document[section] ||= {} : document;
      target[name] = physicsSettingValue(rule, attr(root, attribute));
    });
    return document;
  };
  const captureGraphPhysics = (root) => hasFeature(root, 'RuntimePhysics') ? graphPhysicsDocument(root, () => true) : null;
  // Read the whole document before writing any of it, so a refused document changes nothing.
  const readGraphPhysics = (root, document) => {
    const isObject = value => !!value && typeof value === 'object' && !Array.isArray(value);
    if (!hasFeature(root, 'RuntimePhysics')) throw new Error('This graph scene does not enable RuntimePhysics.');
    if (!isObject(document)) throw new Error('Graph physics settings must be an object.');
    if (document.version !== 1) throw new Error('Graph physics settings must have version 1.');
    const changes = new Map();
    const read = (section, name, value) => {
      const path = section ? `${section}.${name}` : name, setting = physicsSettings.find(item => item.section === section && item.name === name);
      if (!setting) throw new Error(`Graph physics settings contain an unknown setting: '${path}'.`);
      changes.set(setting.attribute, checkPhysicsSetting(path, setting.rule, value));
    };
    Object.keys(document).forEach(key => {
      if (key === 'version') return;
      if (!key || !physicsSettings.some(item => item.section === key)) { read('', key, document[key]); return; }
      if (!isObject(document[key])) throw new Error(`Graph physics setting '${key}' must be an object.`);
      Object.keys(document[key]).forEach(name => read(key, name, document[key][name]));
    });
    return checkPhysicsVelocityRange(root, changes);
  };
  // The flat form tunes the active solver. A setting that only another solver has is skipped, as in the configurator.
  const readPhysicsConfiguration = (root, configuration) => {
    const changes = new Map();
    const solver = configuration.solver === undefined ? attr(root, 'data-cfx-graph-physics') : configuration.solver;
    if (configuration.solver !== undefined) {
      if (!Object.hasOwn(physicsSolverFields, solver)) throw new Error(`Graph physics setting 'solver' must be one of ${Object.keys(physicsSolverFields).join(', ')}.`);
      changes.set('data-cfx-graph-physics', solver);
    }
    Object.keys(configuration).forEach(field => {
      let value = configuration[field];
      if (field === 'solver' || value === undefined) return;
      const rule = field === 'adaptiveTimestep' ? 'flag' : field === 'iterations' ? 'count' : Object.hasOwn(physicsCommonFields, field) ? 'positive' : Object.hasOwn(physicsSolverRules, field) ? physicsSolverRules[field] : '';
      if (!rule) throw new Error(`Graph physics settings contain an unknown setting: '${field}'.`);
      // Hosts may pass the text of a form field.
      if (typeof value === 'string' && value.trim() && rule !== 'flag') value = Number(value);
      const text = checkPhysicsSetting(field, rule, value);
      if (physicsFieldSupported(solver, field)) changes.set(physicsCommonFields[field] || physicsProfileAttribute(solver, physicsKebab(field)), text);
    });
    return checkPhysicsVelocityRange(root, changes);
  };
  const writeGraphPhysics = (root, changes) => {
    let changed = false;
    changes.forEach((value, attribute) => { if (attr(root, attribute) !== value) { root.setAttribute(attribute, value); changed = true; } });
    if (changed) { root.__cfxGraphUnusedPhysics = null; syncPhysicsConfigurator(root); }
    return changed;
  };
  const publishGraphPhysics = root => emit(root, 'cfxgraphphysicschange', { graphId: attr(root, 'data-cfx-graph-id'), solver: attr(root, 'data-cfx-graph-physics'), settings: profile(root) });
  // Settings apply to a new run from the current positions; a solver that doesn't run leaves the nodes where they are.
  const applyGraphPhysics = (root, changes, reason) => {
    writeGraphPhysics(root, changes);
    if (physicsSolverFields[attr(root, 'data-cfx-graph-physics')]) reheatPhysics(root, reason, { rebuild: true, fit: false });
    else pausePhysics(root);
    syncPhysicsConfigurator(root);
    publishGraphPhysics(root);
    return profile(root);
  };
  const resetGraphPhysics = (root) => {
    if (!hasFeature(root, 'RuntimePhysics')) return false;
    root.__cfxGraphUnusedPhysics = null;
    applyGraphPhysics(root, root.__cfxGraphPhysicsDefaults, 'configuration-reset');
    return true;
  };
  // Browser storage keeps only the settings that differ from the page, so a page generated with new settings uses them.
  // Settings this page couldn't use stay stored until its own settings change or are reset.
  const storedGraphPhysics = (root) => {
    const document = hasFeature(root, 'RuntimePhysics') ? graphPhysicsDocument(root, ({ attribute }) => attr(root, attribute) !== root.__cfxGraphPhysicsDefaults.get(attribute)) : {};
    return Object.keys(document).length > 1 ? document : root.__cfxGraphUnusedPhysics ?? null;
  };
  // Settings that a regenerated page can't use don't cost the reader the rest of the stored view.
  const readStoredGraphPhysics = (root, document) => {
    try { return readGraphPhysics(root, document); }
    catch { root.__cfxGraphUnusedPhysics = document; return null; }
  };

  // The page's settings and starting positions, kept from the first mount for the two reset commands.
  const graphLayoutStart = node => ({ x: node.x, y: node.y, fixed: node.fixed });
  const rememberGraphStart = (root) => {
    root.__cfxGraphPhysicsDefaults ||= new Map(physicsSettings.map(({ attribute }) => [attribute, attr(root, attribute)]));
    root.__cfxGraphLayoutStart ||= new Map((root.__cfxGraphState || graphState(root)).nodes.map(node => [node.id, graphLayoutStart(node)]));
  };
  // A host's coordinates are a new starting point; a reader's edit is not. History entries keep the starts of the
  // nodes they bring back, so a removed node's start is dropped here.
  const syncGraphLayoutStart = (root, state, patch, removedNodeIds, options) => {
    const starts = root.__cfxGraphLayoutStart;
    if (!starts) return;
    const restoring = options?.reason === 'state-restore';
    if (!restoring) removedNodeIds.forEach(id => starts.delete(id));
    (patch.upsertNodes || []).forEach(value => {
      const id = String(value.id), node = state.byId.get(id), start = starts.get(id);
      if (!node) return;
      if (!start) { starts.set(id, graphLayoutStart(node)); return; }
      if (restoring || options?.hostUpdate !== true) return;
      starts.set(id, {
        x: Number.isFinite(Number(value.x)) ? node.x : start.x,
        y: Number.isFinite(Number(value.y)) ? node.y : start.y,
        fixed: node.fixed
      });
    });
    if (restoring) starts.forEach((_start, id) => { if (!state.byId.has(id)) starts.delete(id); });
  };
  const resetGraphLayout = (root) => {
    checkpointGraphState(root, 'Reset layout');
    stopWorkerPhysics(root, true); stopMainPhysics(root, true);
    const state = root.__cfxGraphState || graphState(root);
    state.nodes.forEach(node => {
      const start = root.__cfxGraphLayoutStart?.get(node.id);
      if (!start) return;
      node.x = node.homeX = start.x; node.y = node.homeY = start.y; node.vx = 0; node.vy = 0; node.fixed = start.fixed;
      node.el.setAttribute('data-node-x', node.x.toFixed(3)); node.el.setAttribute('data-node-y', node.y.toFixed(3)); node.el.setAttribute('data-node-fixed', node.fixed ? 'true' : 'false');
    });
    applyLayout(root, state); drawCanvas(root, state); if (typeof updateOverview === 'function') updateOverview(root, state);
    emit(root, 'cfxgraphlayoutreset', { graphId: attr(root, 'data-cfx-graph-id'), seed: graphLayoutSeed(root) });
    if (hasFeature(root, 'Viewport')) { root.__cfxGraphViewportTouched = false; fitViewport(root); }
    if (!startInitialPhysics(root, 'layout-reset') && hasFeature(root, 'RuntimePhysics')) pausePhysics(root);
    syncPhysicsControls(root); syncPhysicsConfigurator(root);
    return true;
  };
  const graphLayoutSeed = root => attr(root, 'data-cfx-graph-layout-seed') === '' ? null : Number(attr(root, 'data-cfx-graph-layout-seed'));
  const startInitialPhysics = (root, reason) => hasFeature(root, 'RuntimePhysics') && hasFeature(root, 'Stabilization') && attr(root, 'data-cfx-physics-stabilization-enabled') !== 'false' && startPhysics(root, { reason });
