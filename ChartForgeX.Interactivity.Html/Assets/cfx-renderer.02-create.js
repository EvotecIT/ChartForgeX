  const hoverBridge = Symbol.for("ChartForgeX.dataHover"), hoverDrawings = new WeakMap();
  function create(host, input, options = {}, block = null) {
    // The host can belong to another document of the page, such as a frame it prints from; the chart is drawn there.
    if (host?.nodeType !== 1 || typeof host.ownerDocument?.createElementNS !== "function") throw new TypeError("ChartForgeX: a host element is required.");
    if (options.onSelect !== undefined && typeof options.onSelect !== "function")
      throw new TypeError("ChartForgeX: onSelect must be a function.");
    if (options.compact !== undefined && typeof options.compact !== "boolean")
      throw new TypeError("ChartForgeX: compact must be a boolean.");
    if (options.signal !== undefined && !(options.signal instanceof global.AbortSignal))
      throw new TypeError("ChartForgeX: signal must be an AbortSignal.");
    if (options.signal?.aborted) throw new DOMException("Chart rendering cancelled.", "AbortError");
    const live = captureWindow(options.live), range = captureRangeOptions(options.range);
    // `stop` is the mark holding the roving tab stop; `pending` is the chart staged by `batch`, drawn once at its end.
    let data = capture(input), selected = null, stop = null, pending = null, batching = false, disposed = false, frame = 0, svg, marks = [];
    const document = host.ownerDocument, listeners = new AbortController(), gapText = host.getAttribute("data-cfx-hover");
    let hoverData, hoverDrawing, renderedWidth, drawn, gestures = null;
    // The period on show, or null for all of it. A chart that joins a range group takes the group's.
    let view = range?.group && rangeGroups.get(range.group)?.view || null;
    // The area of a scatter on show, or null for all of it. A group shares periods, so a scatter keeps its area to itself.
    let area = null;
    const flat = data => data.type === "scatter", part = () => flat(data) ? area : view;
    const ranged = data => range !== null && (flat(data) || data.temporal && (paths.has(data.type) || data.type === "state-timeline" || data.type === "timeline"));
    const same = (detail, other) => !!other && detail.seriesId === other.seriesId && detail.categoryId === other.categoryId;
    function requireActive() { if (disposed) throw new Error("ChartForgeX: renderer is destroyed."); }
    function setStop(target) {
      if (stop === target) return;
      stop?.node.setAttribute("tabindex", "-1");
      target.node.setAttribute("tabindex", "0");
      stop = target;
    }
    const hostWidth = () => Math.max(120, host.clientWidth || 640);
    function publishHover() {
      if (gapText === null) return;
      if (hoverDrawing) hoverDrawings.set(host, hoverDrawing); else hoverDrawings.delete(host);
      global.CfxEnhance?.[hoverBridge]?.(host);
    }
    // Draws an accepted chart. `remembered` overrides the observation that holds the tab stop, and `focus` moves focus to it.
    function render(next, remembered, focus = false) {
      svg?.querySelector("[data-cfx-readout]")?.remove();
      // An area belongs to the axes it was chosen on.
      const kept = flat(next) && !!next.clock === !!data.clock;
      const width = hostWidth(), shown = !ranged(next) ? null : !flat(next) ? view : kept ? area : null;
      const hover = gapText !== null && (paths.has(next.type) || next.type === "scatter");
      const result = drawing(document, next, width, options.onSelect, selected, options.compact === true, shown, range?.label);
      if (data !== next) { block = null; hoverData = null; }
      // The textures its keys show belong to one drawing.
      if (forcedColors(document)?.matches) hoverData = null;
      if (hover) hoverData = hoverData || hoverSource(next, result, block, gapText);
      const active = host.getRootNode().activeElement;
      const focused = marks.find(mark => mark.node === active)?.detail;
      const emptyFocused = !!svg && active === svg, resetFocused = !!svg && svg.contains(active) && active.hasAttribute("data-cfx-range-reset");
      const hadTabStop = stop !== null || svg?.hasAttribute("tabindex");
      remembered = remembered || focused || stop?.detail;
      // A selection that left the chart, such as an old period of a sliding window, is released. One outside the range is kept.
      if (selected && (grids.has(next.type) || !(result.body || shown ? locate(next, selected) : result.marks.some(mark => same(mark.detail, selected))))) selected = null;
      // A removed mark hands its tab stop to the first remaining mark of its series, then to the first mark.
      let target = null;
      if (result.body && options.onSelect) {
        const { reader } = result, at = remembered && (reader.find(remembered) || reader.first(remembered.seriesId)) || reader.first();
        const chosen = selected && reader.find(selected);
        if (at) result.place(at[0], at[1]);
        if (chosen && !(chosen[0] === at[0] && chosen[1] === at[1])) result.place(chosen[0], chosen[1]);
        target = result.marks[0] || null;
      }
      // A dense drawing of the same size and names takes the new shapes in place, which keeps its element, focus and gestures.
      if (result.body && drawn?.body && svg && renderedWidth === width && drawn.height === result.svg.getAttribute("height")
          && data.label === next.label && data.type === next.type && data.description === next.description) {
        const nodes = new Map();
        patch(drawn.body, result.body, nodes);
        for (const mark of result.marks) mark.node = nodes.get(mark.node) || mark.node;
        svg.setAttribute("color", result.svg.getAttribute("color"));
        svg.removeAttribute("tabindex"); // Set again below when no mark takes the tab stop.
        result.svg = svg; result.body = drawn.body;
      } else if (svg) svg.replaceWith(result.svg); else host.appendChild(result.svg);
      svg = result.svg; marks = result.marks; data = next; renderedWidth = width;
      if (!kept) area = null;
      drawn = { ...result, height: svg.getAttribute("height") };
      // A scatter that has lost its last reading keeps the keyboard's place for the next one.
      hoverDrawing = hover && (hoverData.count || hoverDrawing && flat(next)) ? { svg, h: hoverPlot(next, result, hoverData, width), data: hoverData } : null;
      if (!result.body) target = remembered && (marks.find(mark => same(mark.detail, remembered))
        || marks.find(mark => mark.detail.seriesId === remembered.seriesId)) || marks[0];
      stop = marks[0] || null;
      if (target) setStop(target);
      else if (hadTabStop && !(range && !shown && !options.onSelect)) svg.setAttribute("tabindex", "0");
      if (ranged(next)) {
        svg.style.touchAction = "pan-y"; // A sideways drag is the chart's; the page keeps scrolling up and down.
        svg.setAttribute("aria-keyshortcuts", "+ - 0 Shift+ArrowLeft Shift+ArrowRight" + (flat(next) ? " Shift+ArrowUp Shift+ArrowDown" : ""));
        if (!marks.length && gapText === null) svg.setAttribute("tabindex", "0");
      }
      const reset = resetFocused && svg.querySelector("[data-cfx-range-reset]"), holder = reset || target?.node
        || (svg.hasAttribute("tabindex") ? svg : host.querySelector(".cfx-h-stop"));
      if ((focus || focused || emptyFocused || resetFocused) && holder && host.getRootNode().activeElement !== holder) holder.focus({ preventScroll: true });
      reveal();
      if (owners.get(host) === controller) publishHover();
    }
    // The mark that holds a dense line's tab stop shows its ink only while it is focused or selected.
    function reveal() {
      if (!drawn.body) return;
      const active = host.getRootNode().activeElement;
      for (const mark of marks) {
        const ink = mark.node.querySelector("[data-cfx-ink]");
        if (mark.node === active || same(mark.detail, selected)) ink.removeAttribute("opacity"); else ink.setAttribute("opacity", "0");
      }
    }
    // Shows a period, or all of the chart, here and in every chart of its range group.
    // A chart that follows another returns its notice, so the whole group moves before anyone hears of it.
    function show(next, linked = false) {
      const own = !linked && flat(data);
      // Ranges are written as ISO instants, so they start and end on whole milliseconds.
      if (next && (!own || data.clock)) next = [Math.floor(next[0]), Math.ceil(next[1]), ...next.slice(2)];
      const before = own ? area : view, set = value => { if (own) area = value; else view = value; };
      if (sameRange(before, next)) return;
      set(next);
      if (!own && (flat(data) || !ranged(data))) return; // A chart without time keeps the group's period for a later update that has it.
      try { render(data); } catch (error) { set(before); throw error; }
      const notify = () => {
        // A handler that adjusts the range has the last word: notices of the period it replaced are dropped.
        if (part() !== next || disposed) return;
        const detail = Object.freeze(next ? described(next) : { from: null, to: null, ...(own && { low: null, high: null }) });
        range.onChange?.(next ? detail : null);
        if (part() !== next || disposed) return;
        host.dispatchEvent(new (document.defaultView || global).CustomEvent("cfxrange", { bubbles: true, composed: true, detail: { ...detail, group: own ? null : range.group, linked } }));
      };
      if (linked) return notify;
      const notices = [notify], group = !own && range.group && rangeGroups.get(range.group);
      if (group) {
        group.view = next;
        for (const peer of group.members) if (peer !== show) notices.push(peer(next, true));
      }
      const failures = [];
      for (const notice of notices) try { notice?.(); } catch (error) { failures.push(error); }
      if (failures.length) throw failures[0];
    }
    // A range as it is written: instants for time, numbers for the other axes of a scatter.
    function described(next) {
      const [from, to] = flat(data) && !data.clock ? next : next.slice(0, 2).map(instant => new Date(instant).toISOString());
      return { from, to, ...(flat(data) && { low: next[2], high: next[3] }) };
    }
    const extent = () => flat(data) ? pointArea(data) : data.period || instantSpan(data);
    // A range whose periods have all left a sliding window, or an area the points have left, has nothing to return to.
    function release() {
      const whole = part() && ranged(data) && extent();
      if (whole && (part()[1] < whole[0] || flat(data) && (area[0] > whole[1] || area[2] > whole[3] || area[3] < whole[2]))) show(null);
    }
    // How far zooming goes: about four periods, or half of a chart that has few; a hundred-thousandth of a scatter's axes.
    function closest() {
      const whole = extent();
      if (flat(data)) return [0, 2].map(at => {
        const length = whole[at + 1] - whole[at], least = Math.max(length * 1e-5, Math.max(Math.abs(whole[at]), Math.abs(whole[at + 1])) * 1e-9);
        return Math.min(length / 2, at === 0 && data.clock ? Math.max(5000, least) : least);
      });
      const length = whole[1] - whole[0];
      return [data.period ? length / 1000 : Math.min(length / 2, length / Math.max(1, data.categories.length - 1) * 4)];
    }
    // The part a gesture chose. A drag over an area smaller than zooming goes shows the smallest one around it.
    function choose(next) {
      if (!ranged(data)) return;
      if (next && flat(data)) closest().forEach((least, axis) => {
        const at = 2 * axis, middle = next[at] / 2 + next[at + 1] / 2;
        if (next[at + 1] - next[at] < least) { next[at] = middle - least / 2; next[at + 1] = middle + least / 2; }
      });
      show(next);
    }
    // The place on each axis of the observation being read, or null.
    function reading() {
      const active = host.getRootNode().activeElement, mark = marks.some(mark => mark.node === active) && stop?.detail;
      const id = !mark && active?.classList.contains("cfx-h-stop") && host.contains(active) ? active.dataset.cfxX : undefined;
      if (!mark && !id) return null;
      if (!flat(data)) { const at = data.categories.find(category => category.id === (mark ? mark.categoryId : id)); return at ? [at.instant] : null; }
      const [seriesId, categoryId] = mark ? [mark.seriesId, mark.categoryId] : JSON.parse(id), found = locate(data, { seriesId, categoryId });
      return found && [data.series[found[0]].x[found[1]], data.series[found[0]].values[found[1]]];
    }
    // Validated changes draw immediately, or once when the enclosing `batch` finishes.
    // Kept for the length of a batch: the numbers points have reached, and the ids that left their series.
    let counted = null, departed = null;
    function commit(next) {
      const counters = counted || new Map();
      for (const series of (pending || data).series || []) if (series.next !== undefined) counters.set(series.id, series.next);
      next = renamed(next, counters);
      if (batching) {
        domain(next);
        pending = next;
      } else { render(next); release(); }
      return controller;
    }
    // The observation of a dense drawing nearest to the pointer, within reach of a finger, as its series and index.
    function nearest(event) {
      const matrix = drawn.body && svg.contains(event.target) && svg.getScreenCTM();
      if (!matrix) return null;
      const point = new global.DOMPoint(event.clientX, event.clientY).matrixTransform(matrix.inverse());
      return drawn.reader.nearest(point.x, point.y, 24);
    }
    function observed([index, at]) {
      const series = data.series[index];
      return Object.freeze({ seriesId: series.id, categoryId: drawn.naming(series, at).id, ...(series.x && { x: series.x[at] }), value: series.values[at] });
    }
    // Without a selection handler or hover readout, a dense drawing names the observation under the pointer in a native tooltip,
    // as its marks would. One transparent target follows the pointer.
    function readout(event) {
      if (!drawn.body || options.onSelect || gapText !== null || event.buttons || event.pointerType === "touch") return;
      const near = nearest(event);
      let target = svg.querySelector("[data-cfx-readout]");
      if (!near) { target?.remove(); return; }
      if (!target) {
        target = element(document, "circle", { r: 12, fill: "transparent", "pointer-events": "all", "aria-hidden": "true", "data-cfx-readout": "" }, svg);
        element(document, "title", {}, target);
      }
      target.setAttribute("cx", drawn.x(...near)); target.setAttribute("cy", drawn.y(...near));
      const caption = drawn.readout(...near);
      if (target.firstChild.textContent !== caption) target.firstChild.textContent = caption;
    }
    function select(event) {
      if (!options.onSelect || grids.has(data.type)) return;
      const near = !marks.some(mark => mark.node.contains(event.target)) && nearest(event);
      const detail = near ? observed(near) : marks.find(mark => mark.node.contains(event.target))?.detail;
      if (!detail) return;
      selected = detail;
      render(data, detail);
      options.onSelect(detail);
    }
    function keyboard(event) {
      const index = marks.findIndex(mark => mark.node === event.target);
      if (index < 0) return;
      // A heatmap cell or timeline period is a link, which Enter follows.
      if (!grids.has(data.type) && (event.key === "Enter" || event.key === " ")) { event.preventDefault(); select(event); return; }
      if (event.altKey || event.ctrlKey || event.metaKey) return;
      if (drawn.body) {
        if (!["Home", "End", "ArrowRight", "ArrowDown", "ArrowLeft", "ArrowUp"].includes(event.key)) return;
        event.preventDefault();
        const next = drawn.reader.step(drawn.reader.find(marks[index].detail), event.key);
        if (next) render(data, observed(next), true);
        return;
      }
      let next = index;
      // In a heatmap the arrows move through the grid: up and down to the nearest cell of the neighbouring rows.
      if (grids.has(data.type) && (event.key === "ArrowUp" || event.key === "ArrowDown")) {
        const from = marks[index], step = event.key === "ArrowUp" ? -1 : 1;
        let best = -1;
        for (let row = from.row + step; row >= 0 && row < (data.rows || data.lanes).length && best < 0; row += step) {
          let distance = Infinity;
          marks.forEach((mark, at) => {
            if (mark.row === row && Math.abs(mark.column - from.column) < distance) { distance = Math.abs(mark.column - from.column); best = at; }
          });
        }
        event.preventDefault();
        if (best >= 0) { setStop(marks[best]); marks[best].node.focus(); }
        return;
      }
      if (event.key === "Home") next = 0;
      else if (event.key === "End") next = marks.length - 1;
      else if (event.key === "ArrowRight" || event.key === "ArrowDown") next = Math.min(index + 1, marks.length - 1);
      else if (event.key === "ArrowLeft" || event.key === "ArrowUp") next = Math.max(index - 1, 0);
      else return;
      event.preventDefault();
      setStop(marks[next]);
      marks[next].node.focus();
    }
    const observer = new ResizeObserver(() => {
      if (frame || disposed) return;
      frame = global.requestAnimationFrame(() => { frame = 0; if (!disposed && hostWidth() !== renderedWidth) render(data); });
    });
    const controller = Object.freeze({
      update(next) { requireActive(); return commit(capture(next)); },
      // Live data: append periods to every series (missing series get null). `maximum` keeps at most that many
      // periods and `span` drops periods older than the newest instant minus that many milliseconds.
      append(change, settings = live) {
        requireActive();
        const current = pending || data;
        if (grids.has(current.type)) throw new TypeError("ChartForgeX: heatmaps and timelines are replaced with update.");
        const known = values => {
          for (const key of Object.keys(values)) if (!current.series.some(series => series.id === key)) throw new TypeError("ChartForgeX: unknown series id " + key + ".");
        };
        // A scatter takes points by series id, and its window counts the points of each series.
        if (current.type === "scatter") {
          if (!change?.points || typeof change.points !== "object") throw new TypeError("ChartForgeX: append to a scatter requires points by series id.");
          known(change.points);
          const next = appendPoints(current, change.points, captureWindow(settings));
          // A batch draws once, so the chart wouldn't see that an id left and came back as another point.
          if (batching) current.series.forEach((series, index) => {
            if (!series.ids || next.series[index] === series) return;
            const gone = departed.get(series.id) || new Set(), kept = new Set(next.series[index].ids);
            if (change.points[series.id]?.ids?.some(id => gone.has(id))) throw new TypeError("ChartForgeX: point ids must be unique in their series.");
            for (const id of series.ids) if (!kept.has(id)) gone.add(id);
            departed.set(series.id, gone);
          });
          return commit(next);
        }
        if (!change || !Array.isArray(change.categories) || !change.values || typeof change.values !== "object")
          throw new TypeError("ChartForgeX: append requires categories and values by series id.");
        const window = captureWindow(settings), { maximum, span } = window;
        known(change.values);
        if (paths.has(current.type)) return commit(appendPath(current, change, window));
        const next = descriptor(current), added = change.categories.length;
        next.categories.push(...change.categories);
        for (const series of next.series) {
          const values = Object.prototype.hasOwnProperty.call(change.values, series.id) ? change.values[series.id] : Array(added).fill(null);
          if (span !== undefined) {
            validateValues(values, added);
            validateValueKind(current.type, values, current.states?.length);
          } else if (!Array.isArray(values) || values.length !== added)
            throw new TypeError("ChartForgeX: append requires one value per new category.");
          series.values.push(...values);
        }
        let drop = maximum === undefined ? 0 : Math.max(0, next.categories.length - maximum);
        if (span !== undefined && next.categories.length) {
          const existing = current.categories.length;
          if (existing && !current.temporal) throw new TypeError("ChartForgeX: span requires temporal categories.");
          let newest = current.categories[existing - 1]?.instant ?? -Infinity;
          const categoryIds = new Set(current.categories.map(category => category.id));
          const appended = Array.from(change.categories, category => {
            const { instant } = captureCategory(category, categoryIds);
            if (instant === null) throw new TypeError("ChartForgeX: span requires temporal categories.");
            if (instant <= newest) throw new TypeError("ChartForgeX: temporal categories require strictly increasing instants.");
            newest = instant;
            return instant;
          });
          while (drop < next.categories.length) {
            const instant = drop < existing ? current.categories[drop].instant : appended[drop - existing];
            if (instant >= newest - span) break;
            drop++;
          }
        }
        if (drop) { next.categories.splice(0, drop); for (const series of next.series) series.values.splice(0, drop); }
        return commit(capture(next));
      },
      // Replaces one series' name or values, or adds it when the id is new.
      replaceSeries(series) {
        requireActive();
        if (grids.has(data.type)) throw new TypeError("ChartForgeX: heatmaps and timelines are replaced with update.");
        if (paths.has((pending || data).type)) return commit(replacePath(pending || data, series));
        const next = descriptor(pending || data), index = next.series.findIndex(item => item.id === series?.id);
        if (index < 0) next.series.push(series); else next.series[index] = series;
        return commit(capture(next));
      },
      // Runs several changes and draws the result once. A change that throws is not staged; when the callback
      // throws, nothing it staged is drawn.
      batch(callback) {
        requireActive();
        if (typeof callback !== "function") throw new TypeError("ChartForgeX: batch requires a function.");
        if (batching) { callback(controller); return controller; }
        batching = true; pending = null; counted = new Map(); departed = new Map();
        try { callback(controller); }
        catch (error) { pending = null; throw error; }
        finally { batching = false; counted = null; departed = null; }
        const next = pending; pending = null;
        if (next && !disposed) { render(next); release(); }
        return controller;
      },
      // The selected mark with its current value, or null when nothing is selected.
      selection() {
        requireActive();
        if (!selected) return null;
        const [series, at] = locate(data, selected), item = data.series[series];
        return Object.freeze({ ...selected, ...(item.x && { x: item.x[at] }), value: item.values[at] });
      },
      // The period or area on show, or null for all of it. Range calls need the `range` option and a chart over time or a scatter.
      range() {
        requireActive();
        return part() && ranged(data) ? Object.freeze(described(part())) : null;
      },
      setRange(next) {
        requireActive();
        if (!ranged(data)) throw new TypeError("ChartForgeX: ranges need the range option and a chart over time or a scatter.");
        show(flat(data) ? captureArea(next, data) : captureRange(next));
        return controller;
      },
      destroy() {
        if (disposed) return;
        disposed = true; gestures?.cancel(); observer.disconnect(); listeners.abort(); global.cancelAnimationFrame(frame);
        options.signal?.removeEventListener("abort", controller.destroy);
        const group = range?.group && rangeGroups.get(range.group);
        if (group && group.members.delete(show) && !group.members.size) rangeGroups.delete(range.group);
        svg?.remove(); marks = []; stop = null;
        if (owners.get(host) === controller) {
          owners.delete(host);
          hoverDrawing = null;
          publishHover();
        }
      }
    });
    render(data);
    const previous = owners.get(host);
    owners.set(host, controller);
    if (range?.group) {
      if (!rangeGroups.has(range.group)) rangeGroups.set(range.group, { view, members: new Set() });
      rangeGroups.get(range.group).members.add(show);
    }
    previous?.destroy();
    publishHover();
    if (range) gestures = navigateRange(host, {
      svg: () => svg, view: () => ranged(data) ? part() : null, show: choose, reading, closest, timed: axis => axis === 0 && (!flat(data) || !!data.clock),
      drawn: () => ({ plot: drawn.plot, span: ranged(data) ? drawn.span : null }),
      extent: () => ranged(data) ? extent() : null
    }, listeners.signal);
    host.addEventListener("focusin", reveal, { signal: listeners.signal });
    host.addEventListener("focusout", () => global.queueMicrotask(() => { if (!disposed) reveal(); }), { signal: listeners.signal });
    host.addEventListener("click", select, { signal: listeners.signal });
    host.addEventListener("pointermove", readout, { signal: listeners.signal, passive: true });
    host.addEventListener("pointerleave", () => svg?.querySelector("[data-cfx-readout]")?.remove(), { signal: listeners.signal });
    host.addEventListener("keydown", keyboard, { signal: listeners.signal });
    options.signal?.addEventListener("abort", controller.destroy, { once: true });
    // A reader can switch forced colours on and off while the page is open.
    forcedColors(document)?.addEventListener("change", () => { hoverData = null; render(data); }, { signal: listeners.signal });
    observer.observe(host);
    return controller;
  }
  // Charts written as their data (HtmlChartRenderer.TryRenderData) are hosts of this class with an inert data block, which
  // the data reader (cfx-chart-data.js, CfxEnhance.data) decodes. The renderer draws each host once per block.
  const DATA_HOST = ".chartforgex-data";
  // The block's drawing member (ChartDataBlock.Drawing): texts are dictionary references, cell lists are packed by the writer.
  const states = draw => draw.states.map(state => ({ id: state[0], label: state[1], color: state[2], fill: state[3],
    pattern: ["", "hatched", "cross-hatched", "outlined"][state[4]] || "", outline: state[5], line: state[6],
    paint: state.length > 7 ? { fill: state[7], outline: state[8], line: state[9] } : null }));
  function fromBlock(data) {
    const draw = data.draw, dictionary = data.texts, list = data.list;
    const ink = draw.ink || [];
    // The drawing shows the chart's own title; its accessible name stays on the figure the fragment writes.
    const named = { label: draw.title || data.name, showTitle: !!draw.title, description: draw.desc || null, height: draw.h ? Math.min(20000, Math.max(80, draw.h)) : undefined,
      paint: { text: ink[0], muted: ink[1], grid: ink[2], series: draw.type === "heatmap" ? [] : (data.series || []).map(series => series.paint) } };
    if (draw.type === "heatmap") {
      const columns = list(draw.cols).map(reference => dictionary[reference]), count = columns.length;
      const texts = packed => {
        const references = packed ? list(packed) : [];
        return columns.map((_, index) => references[index] != null && references[index] >= 0 ? dictionary[references[index]] : null);
      };
      return { type: "heatmap", ...named, columns, gap: draw.gap, radius: draw.r, authoredRadius: !!draw.rr, latest: !!draw.latest,
        columnLabels: !draw.nocols, rowLabels: !draw.norows, legend: draw.legend || 0,
        states: states(draw),
        rows: draw.rows.map((row, index) => {
          const cells = list(row.k);
          while (cells.length < count) cells.push(null);
          return { id: String(index), name: row.n, group: row.g == null ? null : dictionary[row.g], cells,
            tooltips: texts(row.tt), links: texts(row.hr), texts: texts(row.x) };
        }) };
    }
    // Times read in the chart's zone, with day and month in the order its culture writes them.
    const order = /(?:([DE])|[MN])([-./ ])[MNDE]/.exec(data.pattern || ""), clock = data.time && data.pattern ? { offsets: data.offsets, date: order ? order[1] ? "DD" + order[2] + "MM" : "MM" + order[2] + "DD" : "MM-DD" } : null;
    if (draw.type === "timeline") {
      const lanes = new Map(data.lanes.map(lane => [lane.key, []]));
      for (const period of data.periods()) lanes.get(period.laneKey).push({ from: period.start, to: period.end, state: period.stateKey, href: period.href,
        text: period.lane + " · " + period.stateText + " · " + period.startText + " – " + period.endText + " (" + period.durationText + ")" + (period.detail ? " · " + period.detail : "") });
      return { type: "timeline", ...named, clock, from: draw.span[0], to: draw.span[1], legend: draw.legend || 0, states: states(draw), summaryHeader: draw.sh, axisTitle: draw.at,
        laneLabels: !draw.norows, timeAxis: !draw.nocols, lanes: data.lanes.map((lane, index) => {
          const [level, summary, headers] = draw.lanes[index];
          return { id: lane.key, name: lane.name, level, summary, headers: headers.map(header => ({ level: header[0], label: header[1] })), 
            // Painted in the native order, where a later mark lies on top.
            periods: lanes.get(lane.key).sort((a, b) => a.from - b.from || a.to - b.to) };
        }) };
    }
    const labels = packed => packed ? list(packed).map(reference => dictionary[reference]) : null, id = (series, index) => series.key || String(index);
    const common = { type: draw.type, ...named, clock, references: draw.refs ? draw.refs.map(item => ({ value: item[0], to: item[1], label: item[2], paint: item[3], opacity: item[4], showLabel: !item[5] })) : null,
      valueTicks: draw.vv || null, valueLabels: labels(draw.vt), showLegend: !draw.nolegend };
    if (draw.type === "scatter") {
      // Zoomed ticks are written as the axis writes its own, with the decimals their step needs.
      const format = rule => rule && ((value, step) => {
        const wide = rule.slice();
        wide[2] = Math.max(rule[2], stepDigits(step * Math.pow(10, rule[3] || 0)));
        return data.number(value, wide);
      });
      common.paint.surface = ink[3];
      common.pinned = [draw.xd, draw.yd].map((ends, axis) => ends.map((end, side) => draw.fix?.[axis * 2 + side] ? end : null));
      return { ...common, xDomain: draw.xd, xTicks: draw.xv, xLabels: labels(draw.xt), valueDomain: draw.yd, xTitle: draw.xn, valueTitle: draw.yn,
        formatX: format(draw.xf), formatValue: format(draw.yf), series: data.series.map((series, index) => {
          const { x, values, ids, label, text, tooltip } = data.samples(index);
          return { id: id(series, index), name: series.name || id(series, index), x, values, ids, labels: label, texts: text, tooltips: tooltip, radius: draw.r[index] };
        }) };
    }
    const rows = (data.positions || []).map(data.row);
    return { ...common, step: draw.step || null, categories: rows.map((row, index) => data.time ? { id: String(index), label: row.text || new Date(row.x).toISOString(), instant: row.x }
        : { id: String(index), label: row.text || String(row.x) }),
      series: data.series.map((series, index) => ({ id: id(series, index), name: series.name || series.key || String(index + 1),
        values: rows.map(row => row.cells[index] ? row.cells[index].value : null),
        texts: rows.map(row => row.cells[index] ? row.cells[index].text : null) })) };
  }
  function hosts(scope) {
    const found = scope?.querySelectorAll ? Array.from(scope.querySelectorAll(DATA_HOST)) : [];
    return scope?.matches?.(DATA_HOST) ? [scope].concat(found) : found;
  }
  // Draws every data chart in scope that isn't drawn yet, or whose block changed, and returns how many it drew. Detached hosts
  // are left alone. Needs the data reader on the page.
  function mount(scope) {
    const read = global.CfxEnhance?.data;
    if (!read) return 0;
    let drawn = 0;
    for (const host of hosts(scope || global.document)) {
      if (!host.isConnected) continue;
      const data = read(host), current = mounted.get(host);
      if (!data?.draw || current === data && owners.has(host)) continue;
      try {
        create(host, fromBlock(data), { live: data.draw.live && { maximum: data.draw.live.max, span: data.draw.live.span },
          range: data.draw.range && { group: data.draw.range.group, label: data.draw.range.label } }, data);
        mounted.set(host, data);
        drawn++;
      } catch (error) {
        global.console?.warn("ChartForgeX: a data chart could not be drawn. " + error.message);
      }
    }
    return drawn;
  }
  // Releases the data charts in scope, which a page removes or replaces.
  function unmount(scope) {
    let released = 0;
    for (const host of hosts(scope)) {
      const chart = owners.get(host);
      if (!chart && !mounted.has(host)) continue;
      chart?.destroy();
      mounted.delete(host);
      released++;
    }
    return released;
  }
  global.ChartForgeXRenderer = Object.freeze({
    create: (host, input, options) => create(host, input, options), mount, unmount,
    // The controller of a chart created or mounted in the element, or null.
    get: host => owners.get(host) || null,
    [hoverBridge]: host => hoverDrawings.get(host)
  });
  function start() {
    mount(global.document);
    // Deferred sections and refreshed regions add data charts after the page loads, and remove them.
    new MutationObserver(records => {
      for (const record of records) {
        for (const node of record.removedNodes) if (node.nodeType === 1 && !node.isConnected) unmount(node);
        for (const node of record.addedNodes) if (node.nodeType === 1 && node.isConnected) mount(node);
      }
    }).observe(global.document.documentElement, { childList: true, subtree: true });
  }
  if (global.document.readyState === "loading") global.document.addEventListener("DOMContentLoaded", start, { once: true });
  else start();
})(window);
