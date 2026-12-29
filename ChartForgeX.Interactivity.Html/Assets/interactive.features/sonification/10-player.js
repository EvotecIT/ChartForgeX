  // One player for the page: starting a chart stops the one that plays.
  let audio = null, playing = null, suspendTimer = 0, suspending = null;
  const picked = new WeakMap(); // The chosen series, by its key, outlives a drawing that a host replaces or reorders.
  const bound = new WeakSet();
  const listenIcon = 'M2 6v4h2.5L8 13V3L4.5 6zM10.5 5.75a3 3 0 0 1 0 4.5M12.5 3.75a6 6 0 0 1 0 8.5';
  const stopIcon = 'M4 4h8v8H4z';
  const playable = new Set(['line', 'stepline', 'area', 'steparea', 'stackedarea', 'scatter', 'bar', 'horizontalbar']);
  const level = .15, attack = .012, release = .03; // Quiet enough to start without a warning, with fades short enough to stay crisp and free of clicks.
  const audioClass = () => window.AudioContext || window.webkitAudioContext;
  const text = (view, key, values = {}) => (view.words[key] || '').replace(/\{(\w+)\}/g, (match, name) => name in values ? values[name] : match);
  const announce = (view, message) => {
    const live = view.root.querySelector('[data-cfx-live]');
    if (live) { live.setAttribute('aria-atomic', 'true'); live.textContent = message; }
  };
  const shown = node => !node.closest('.cfx-series-muted,.cfx-series-isolated-out');
  // The drawing can be replaced, so series are read when they are needed. A stacked mark sounds its own share of the stack.
  const readSeries = view => {
    const { root, k } = view, horizontal = k.horizontalChart(root), groups = new Map();
    for (const node of root.querySelectorAll('.cfx-stage svg [data-cfx-role="point"][data-cfx-point][data-cfx-series][data-cfx-x]')) {
      const kind = (node.dataset.cfxKind || node.closest('[data-cfx-role="series"]')?.dataset.cfxKind || '').toLowerCase();
      if (!playable.has(kind)) continue;
      const id = node.dataset.cfxSeries;
      let series = groups.get(id);
      if (!series) groups.set(id, series = { id, key: k.seriesKey(node) || id, name: k.seriesLabel(node), shown: false, points: [],
        axis: k.chartAxisProjection(root, node.dataset.cfxAxis === 'secondary' ? horizontal ? 'secondaryX' : 'secondaryY' : horizontal ? 'x' : 'y') });
      if (!shown(node)) continue;
      series.shown = true;
      const y = node.dataset.cfxRenderedY ?? node.dataset.cfxY;
      // A mark without a value still holds its place in time.
      if (node.dataset.cfxVisible !== 'false') series.points.push({ x: Number(node.dataset.cfxX), y: y ? Number(y) : NaN, node });
    }
    return [...groups.values()];
  };
  const clearGuide = view => {
    view.mark?.classList.remove('cfx-hovered');
    view.mark = null;
    view.k.hideCrosshair(view.root, view.root.querySelector('.cfx-crosshair'));
  };
  // Notes follow each other faster than a hovered marker fades, so the marker moves with the note instead.
  const skipFade = node => {
    for (const animation of node?.getAnimations?.({ subtree: true }) ?? []) if (animation.transitionProperty) animation.finish();
  };
  const guide = (view, node) => {
    const previous = view.mark;
    clearGuide(view);
    view.mark = node; node.classList.add('cfx-hovered');
    skipFade(previous); skipFade(node);
    view.k.showFocusCrosshair(view.root, view.root.querySelector('.cfx-crosshair'), node);
  };
  const paintControls = view => {
    const active = playing?.view === view, label = text(view, active ? 'SonificationStop' : 'SonificationListen');
    view.button.setAttribute('aria-label', label); view.button.title = label + ' (S)';
    const icon = view.button.querySelector('path');
    icon.setAttribute('d', active ? stopIcon : listenIcon); icon.setAttribute('fill', active ? 'currentColor' : 'none');
    // The way to stop stays in sight for as long as something sounds.
    view.toolbar.style.opacity = active ? '1' : ''; view.toolbar.style.pointerEvents = active ? 'auto' : '';
  };
  const syncChoices = (view, list = readSeries(view)) => {
    const { picker } = view, chosen = picked.get(view.root) ?? '';
    const option = (value, label, disabled) => { const node = document.createElement('option'); node.value = value; node.textContent = label; node.disabled = disabled; return node; };
    picker.replaceChildren(option('', text(view, 'SonificationAll'), false), ...list.map(series => option(series.key, series.name, !series.shown)));
    picker.value = list.some(series => series.key === chosen) ? chosen : '';
    picker.hidden = list.length < 2;
  };
  const stop = (message, released = false) => {
    if (!playing) return;
    const { view, context, voice, frame, releases } = playing;
    playing = null;
    cancelAnimationFrame(frame);
    for (const undo of releases) undo();
    if (voice) {
      const now = context.currentTime;
      voice.master.gain.cancelScheduledValues(now);
      voice.master.gain.setValueAtTime(1, now); voice.master.gain.linearRampToValueAtTime(0, now + release);
      voice.oscillator.onended = null; voice.oscillator.stop(now + release * 2);
    }
    // A suspended context stops using the sound device; the fade ends first.
    suspendTimer = setTimeout(() => {
      if (playing || audio.state === 'closed') return;
      const pending = suspending = audio.suspend().catch(() => {}).then(() => { if (suspending === pending) suspending = null; });
    }, 200);
    clearGuide(view); paintControls(view);
    const focused = view.root.getRootNode().activeElement?.closest?.('[data-cfx-point]');
    // A drawing on its way out gets no new guide.
    if (!released && focused && view.root.contains(focused)) view.k.showFocusCrosshair(view.root, view.root.querySelector('.cfx-crosshair'), focused);
    if (message) announce(view, text(view, message));
  };
  // Everything is scheduled on the audio clock at once, so a busy page cannot make the rhythm uneven.
  const schedule = (context, notes, start, duration) => {
    const oscillator = context.createOscillator(), gain = context.createGain(), master = context.createGain();
    const panner = context.createStereoPanner?.();
    oscillator.type = 'triangle'; gain.gain.setValueAtTime(0, context.currentTime);
    oscillator.connect(gain);
    if (panner) { gain.connect(panner); panner.connect(master); } else gain.connect(master);
    master.connect(context.destination);
    for (const note of notes) {
      const at = start + note.time, end = at + note.duration;
      oscillator.frequency.setValueAtTime(note.frequency, at);
      panner?.pan.setValueAtTime(note.pan, at);
      gain.gain.setValueAtTime(0, at);
      gain.gain.linearRampToValueAtTime(level, at + Math.min(attack, note.duration / 4));
      gain.gain.setValueAtTime(level, end - Math.min(release, note.duration / 3));
      gain.gain.linearRampToValueAtTime(0, end);
    }
    oscillator.start(start); oscillator.stop(start + duration + release);
    return { oscillator, master };
  };
  // A normalized stack sounds shares, whose order can differ from the values behind them, so the summary names the share first.
  const spokenValue = ({ root, k }, { node, y }) => {
    const whole = node.dataset.cfxNormalizedTo, value = k.valueText(node);
    if (!whole) return value;
    const spoken = language => new Intl.NumberFormat(language, { style: 'percent', maximumFractionDigits: 1 }).format(y / whole) + ' (' + value + ')';
    try { return spoken(root.lang); } catch { return spoken('en'); } // A page may name a language that Intl rejects, such as en_US.
  };
  const summarize = (view, plan, list, index) => {
    const { k } = view, category = point => k.categoryText(point.node);
    if (plan.series.length > 8) {
      if (index) return;
      const points = plan.series.flatMap(series => [series.first, series.last]).sort((a, b) => a.x - b.x);
      announce(view, text(view, 'SonificationManySeries', { count: plan.series.length, first: category(points[0]), last: category(points[points.length - 1]) }));
      return;
    }
    const item = plan.series[index];
    announce(view, text(view, 'SonificationSummary', { series: list[item.index].name, count: item.count, first: category(item.first), last: category(item.last),
      low: spokenValue(view, item.low), lowAt: category(item.low), high: spokenValue(view, item.high), highAt: category(item.high) }));
  };
  const follow = run => {
    if (playing !== run) return;
    const { view, context, plan, list, notes } = run;
    if (!view.root.getClientRects().length) { stop(); return; }
    // The guide belongs to the tone that is heard now, not to the one that was just handed to the device.
    const elapsed = context.currentTime - run.start - (context.outputLatency || 0);
    let index = run.note;
    while (index + 1 < notes.length && notes[index + 1].time <= elapsed) index++;
    while (run.announced + 1 < plan.series.length && plan.series[run.announced + 1].start <= elapsed) summarize(view, plan, list, ++run.announced);
    const now = performance.now(), calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
    // A pointer that moves over the plot keeps its own readout. With reduced motion the guide moves at most twice a second.
    if (index !== run.note && index >= 0 && now - run.pointed > 1000 && (!calm || now - run.painted >= 500)) {
      run.note = index; run.painted = now;
      guide(view, notes[index].point.node);
    }
    if (elapsed >= plan.duration) { stop('SonificationFinished'); return; }
    run.frame = requestAnimationFrame(() => follow(run));
  };
  const watch = run => {
    const { view } = run, { root } = view, window_ = root.dataset.cfxPreparedChart;
    const listen = (target, name, listener) => {
      target.addEventListener(name, listener, true);
      run.releases.push(() => target.removeEventListener(name, listener, true));
    };
    listen(document, 'visibilitychange', () => { if (document.hidden) stop(); });
    listen(window, 'pagehide', () => stop());
    listen(window, 'keydown', event => {
      if (event.key !== 'Escape') return;
      // The first Escape only stops the sound; selections, zoom and pinned values stay for the next one.
      if (root.contains(root.getRootNode().activeElement) || event.target === document.body) { event.preventDefault(); event.stopImmediatePropagation(); }
      stop('SonificationStopped');
    });
    const stage = root.querySelector('.cfx-stage');
    listen(stage, 'pointermove', () => {
      run.pointed = performance.now();
      if (view.mark) { view.mark.classList.remove('cfx-hovered'); view.mark = null; }
    });
    // Arrow keys read single values, so moving to a mark ends the playback instead of talking over it.
    listen(stage, 'focusin', () => stop());
    // What plays is a snapshot: a changed window or a hidden series or point ends it rather than sounding values that are gone.
    const state = value => value === 'false' ? '' : value || '';
    const observer = new MutationObserver(records => {
      if (playing === run && (root.dataset.cfxPreparedChart !== window_ || records.some(({ target, attributeName: name, oldValue }) =>
        name !== 'data-cfx-prepared-chart' && state(oldValue) !== state(target.getAttribute(name))))) stop();
    });
    observer.observe(root, { subtree: true, attributes: true, attributeOldValue: true, attributeFilter: ['data-cfx-prepared-chart', 'data-cfx-muted', 'data-cfx-isolated', 'data-cfx-isolated-series'] });
    run.releases.push(() => observer.disconnect());
    const interrupted = () => { if (playing === run && run.voice && run.context.state !== 'running') stop(); };
    run.context.addEventListener?.('statechange', interrupted);
    run.releases.push(() => run.context.removeEventListener?.('statechange', interrupted));
  };
  const start = view => {
    stop();
    // A window that still eases would give pitches between two axes, and its next frame would end the playback.
    view.k.settleViewport(view.root);
    const { root, k, picker } = view, list = readSeries(view);
    syncChoices(view, list);
    const horizontal = k.horizontalChart(root);
    const plan = planNotes({ category: k.chartAxisProjection(root, horizontal ? 'y' : 'x'), horizontal,
      series: list.map(series => ({ axis: series.axis, points: !picker.value || picker.value === series.key ? series.points : [] })) }, k.projectedAxisRatio);
    if (!plan.series.length) { announce(view, text(view, 'SonificationEmpty')); return; }
    clearTimeout(suspendTimer);
    if (!audio || audio.state === 'closed') audio = new (audioClass())();
    const run = playing = { view, context: audio, plan, list, notes: plan.series.flatMap(series => series.notes), releases: [],
      voice: null, start: 0, frame: 0, note: -1, announced: -1, pointed: -Infinity, painted: -Infinity };
    watch(run); paintControls(view);
    k.clearHover(root, true, true);
    k.hideTip(root, root.querySelector('.cfx-tooltip'), root.dataset.cfxTooltipPinned !== 'true');
    // A suspend that was asked for still reads as running until it completes, and then silences what started meanwhile.
    const ready = suspending ? suspending.then(() => run.context.resume()) : audio.state === 'running' ? null : audio.resume();
    Promise.resolve(ready).then(() => {
      if (playing !== run) return;
      run.start = run.context.currentTime + .05;
      run.voice = schedule(run.context, run.notes, run.start, plan.duration);
      run.voice.oscillator.onended = () => { if (playing === run) stop('SonificationFinished'); };
      follow(run);
    }, () => { if (playing === run) stop(); });
  };
  const toggle = view => { if (playing?.view === view) stop('SonificationStopped'); else start(view); };
  const bind = (root, k) => {
    const button = root.querySelector('.cfx-toolbar > [data-cfx-sonify]');
    // Two updates can wait for the same lazily loaded bundle, and both then find the newest button.
    if (!button || !audioClass() || bound.has(button)) return;
    bound.add(button);
    let words = {};
    try { words = JSON.parse(button.dataset.cfxSonify) || {}; } catch (_) { /* The button keeps the name it was written with. */ }
    const picker = document.createElement('select'), view = { root, k, button, picker, words, toolbar: button.parentElement, mark: null };
    picker.className = 'cfx-tool'; picker.dataset.cfxSonifySeries = 'true'; picker.style.maxWidth = '9.5rem'; picker.style.marginInlineStart = '4px';
    picker.setAttribute('aria-label', text(view, 'SonificationSeries')); picker.title = text(view, 'SonificationSeries');
    button.after(picker);
    syncChoices(view); paintControls(view); button.hidden = false;
    // Sound starts only from the reader's own click or key press, never from a script or while the page loads.
    k.listenChart(root, button, 'click', event => { if (event.isTrusted || playing?.view === view) toggle(view); });
    k.listenChart(root, picker, 'change', () => { picked.set(root, picker.value); if (playing?.view === view) start(view); });
    for (const name of ['pointerdown', 'focus']) k.listenChart(root, picker, name, () => syncChoices(view));
    k.listenChart(root, root, 'keydown', event => {
      if (event.key.toLowerCase() !== 's' || !event.isTrusted || event.repeat || event.defaultPrevented || event.ctrlKey || event.metaKey || event.altKey
        || event.target.closest('input,select,textarea,[contenteditable]') || event.target.closest('.cfx-interactive-chart') !== root) return;
      event.preventDefault(); toggle(view);
    });
    k.ownChartWork(root, () => {
      if (playing?.view === view) stop('', true);
      picker.remove(); button.hidden = true; bound.delete(button);
    });
  };
  registry.sonification = Object.freeze({ bind });
})();
