  // Mirrors ChartNiceNumbers.Step and ChartTicks.GenerateInside for a linear window. Whole-number
  // axes (hours, counts, indexes) step by 1, 2 or 5 × 10ⁿ only, never below one.
  const standaloneNiceStep = (value, whole) => {
    if (whole) value = Math.max(1, value);
    const power = Math.pow(10, Math.floor(Math.log10(value))), fraction = value / power, tolerance = fraction * 8 * 2.220446049250313e-16;
    return (fraction <= 1 + tolerance ? 1 : fraction <= 2 + tolerance ? 2 : !whole && fraction <= 2.5 + tolerance ? 2.5 : fraction <= 5 + tolerance ? 5 : 10) * power;
  };
  const standaloneInsideTicks = (minimum, maximum, count, whole) => {
    const step = standaloneNiceStep((maximum - minimum) / (count - 1), whole), start = Math.ceil(minimum / step) * step, values = [];
    for (let index = 0; index < count && Number.isFinite(step) && step > 0; index++) {
      let value = start + step * index;
      if (value > maximum) {
        if (value - maximum > Math.max(Math.abs(value), Math.abs(maximum)) * 8 * 2.220446049250313e-16) break;
        value = maximum;
      }
      values.push(Math.abs(value) < step / 1e6 ? 0 : value);
    }
    // A whole-number window narrower than two steps keeps its whole values rather than fractional endpoints.
    return { values: values.length >= 2 || whole && values.length ? values : [minimum, maximum], step };
  };
  // ChartTicks.GeneratePositiveLogarithmic places ticks on whole powers, thinned by an exponent stride.
  // A window holding fewer than two powers adds the 1-2-5 and 1…9 multiples of base ten, then the
  // linear policy for a window inside one sub-decade. Negative domains mirror their magnitudes.
  const standaloneLogarithmicTicks = axis => {
    const negative = axis.logarithmicDomain === 'negative', base = axis.logarithmBase ?? 10;
    const low = negative ? -axis.maximum : axis.minimum, high = negative ? -axis.minimum : axis.maximum;
    const log = value => Math.log(value) / Math.log(base), sets = [];
    const add = values => {
      values = values.filter(value => value >= low * (1 - 1e-12) && value <= high * (1 + 1e-12));
      if (values.length) sets.push(negative ? values.map(value => -value).reverse() : values);
    };
    const first = Math.ceil(log(low) - 1e-9), last = Math.floor(log(high) + 1e-9), powers = [];
    for (let exponent = first; exponent <= last && powers.length < 400; exponent++) powers.push(Math.pow(base, exponent));
    for (let stride = 1; stride <= Math.max(1, powers.length - 1); stride++) add(powers.filter((_, index) => index % stride === 0));
    if (base === 10 && last - first < 40) for (const mantissas of [[1, 2, 5], [1, 2, 3, 4, 5, 6, 7, 8, 9]]) {
      const values = [];
      for (let exponent = first - 1; exponent <= last; exponent++) for (const mantissa of mantissas) values.push(Number((mantissa * Math.pow(10, exponent)).toPrecision(12)));
      add(values);
    }
    for (let count = 2; count <= 10; count++) add(standaloneInsideTicks(low, high, count, false).values);
    return sets;
  };
  // ChartTicks.GenerateTransformed: nice steps in the symmetric-log space, mapped back to data values.
  const standaloneSymmetricTicks = (axis, limit) => {
    const low = transformedAxisValue(axis, axis.minimum), high = transformedAxisValue(axis, axis.maximum);
    return Array.from({ length: limit - 1 }, (_, index) => standaloneInsideTicks(low, high, index + 2, false).values.map(value => unscaledAxisValue(axis, value)));
  };
  // ChartNumericFormatter.FormatCompactScaleValues: invariant compact captions ("0.##", or "0.#" with k/M/B). Captions
  // that would not name their own ticks take the step's grouped decimals, then six significant digits, then every digit.
  const standaloneCompact = value => {
    const fixed = (number, digits) => String(Number(number.toFixed(digits)) || 0), magnitude = Math.abs(value);
    return magnitude >= 1e9 ? fixed(value / 1e9, 1) + 'B' : magnitude >= 1e6 ? fixed(value / 1e6, 1) + 'M'
      : magnitude >= 1e3 ? fixed(value / 1e3, 1) + 'k' : fixed(value, 2);
  };
  const standaloneCompactValue = text => Number(text.replace(/[kMB]$/, '').replace(/,/g, '')) * ({ k: 1e3, M: 1e6, B: 1e9 }[text.slice(-1)] || 1);
  const standaloneDecimalPlaces = value => {
    const fraction = Math.abs(value - Math.trunc(value));
    for (let places = 0; places < 15; places++) {
      const scaled = fraction * Math.pow(10, places);
      if (Math.abs(scaled - Math.round(scaled)) <= Math.abs(scaled) * 1e-10) return places;
    }
    return 15;
  };
  // .NET's exponent spelling (1E-20), with the given decimals or as many as the value needs.
  const standaloneScientific = (value, decimals) => {
    const [digits, exponent] = value.toExponential(decimals).split('e');
    return Number(digits) + 'E' + exponent[0] + exponent.slice(1).padStart(2, '0');
  };
  // ChartValueFormat.FormatSignificant and ExactNumber: six significant digits, and every digit.
  const standaloneSignificant = value => {
    const exponent = Number(value.toExponential(5).split('e')[1]);
    return exponent > -5 && exponent < 6 ? String(Number(value.toPrecision(6))) : standaloneScientific(value, 5);
  };
  const standaloneExact = value => Math.abs(value) < 1e-4 || Math.abs(value) >= 1e18 ? standaloneScientific(value)
    : String(value).replace(/^-?\d+/, whole => whole.replace(/\B(?=(\d{3})+$)/g, ','));
  const standaloneScaleCaptions = (values, step) => {
    const names = texts => texts.every((text, index) => Math.abs(standaloneCompactValue(text) - values[index]) <= step * .01);
    const places = Math.max(standaloneDecimalPlaces(step), standaloneDecimalPlaces(values[0] ?? 0));
    const grouped = value => Math.abs(value) < .001 ? standaloneSignificant(value) : value.toLocaleString('en-US', { maximumFractionDigits: places });
    let texts;
    for (const format of [standaloneCompact, grouped, standaloneSignificant, standaloneExact]) {
      texts = values.map(value => value === 0 ? '0' : format(value));
      if (names(texts)) break;
    }
    return texts;
  };
  const standaloneCaptions = (axis, values, step) => {
    const captured = [...(axis.displayTicks || []), ...(axis.displayBounds || [])];
    // A captured caption names one tick, never its neighbours a small step away at a large value.
    const exact = value => captured.find(tick => Math.abs(tick.value - value) <= Math.min(Math.abs(value) * 1e-12, step * 1e-6))?.text;
    if (axis.scale === 'time') return values.map(value => exact(value) ?? String(dataValue(value, value >= 0)));
    const texts = standaloneScaleCaptions(values, step);
    // A default caption follows the other ticks' precision; an authored one keeps its own words.
    return values.map((value, index) => { const own = exact(value); return own === undefined || own === standaloneCompact(value) ? texts[index] : own; });
  };
  // The captions of a painted window's own ends, which a brush beyond the outer ticks reads.
  const standaloneBounds = (view, axis, ticks) => {
    const ends = [axis.minimum, axis.maximum], calendar = axis.captions === 'calendar' && (view.calendar ||= standaloneCalendar(axis));
    const texts = calendar ? ends.map(value => standaloneTimeCaption(value, ticks, calendar)) : standaloneCaptions(axis, ends, ends[1] - ends[0]);
    return ends.map((value, index) => ({ value, text: texts[index] }));
  };
  // ChartAxisTickPolicy: explicit values inside the window, or whole multiples of a fixed step
  // (whole powers of the base on a logarithmic axis, mirrored for a negative domain).
  const standaloneFixedTicks = axis => {
    if (axis.tickValues) return axis.tickValues.filter(value => value >= axis.minimum && value <= axis.maximum);
    const step = axis.tickStep, log = axis.scale === 'logarithmic', sign = log && axis.logarithmicDomain === 'negative' ? -1 : 1, base = axis.logarithmBase ?? 10;
    if (!step) return null;
    const at = value => log ? Math.log(value * sign) / Math.log(base) : value, ends = [at(axis.minimum), at(axis.maximum)].sort((a, b) => a - b), ticks = [];
    // Counting the ticks ends the walk where the multiples themselves are too large to grow by one; such a step repeats a tick, which is left out.
    const first = Math.ceil(ends[0] / step - 1e-9);
    for (let offset = 0; offset < 1000 && first + offset <= ends[1] / step + 1e-9; offset++) {
      const value = cleanCoordinate((first + offset) * step), tick = log ? sign * Math.pow(base, value) : value;
      if (tick !== ticks.at(-1)) ticks.push(tick);
    }
    return ticks.sort((a, b) => a - b);
  };
  // ChartAxisTickPolicy.Minor: each major interval, and the partial ones at both ends, divided evenly in data units.
  const standaloneMinorTicks = (axis, ticks) => {
    const values = ticks.map(tick => tick.value), count = axis.minorTicks, result = [];
    const outer = (end, next) => standaloneAxisValue(axis, 2 * projectedAxisRatio(axis, end) - projectedAxisRatio(axis, next));
    const bounds = count && values.length > 1 ? [outer(values[0], values[1]), ...values, outer(values.at(-1), values.at(-2))] : [];
    for (let index = 1; index < bounds.length; index++) for (let part = 1; part <= count; part++) {
      const value = bounds[index - 1] + (bounds[index] - bounds[index - 1]) * part / (count + 1);
      if (value >= axis.minimum && value <= axis.maximum) result.push(value);
    }
    return result;
  };
  const standaloneGridLine = (template, position, plot, vertical) => {
    const line = template.cloneNode(false);
    line.style.removeProperty('display'); line.removeAttribute('id');
    line.removeAttribute('data-cfx-replaced-axis');
    for (const [key, value] of Object.entries(vertical ? { x1: plot.x, x2: plot.x + plot.width, y1: position, y2: position }
      : { x1: position, x2: position, y1: plot.y, y2: plot.y + plot.height })) line.setAttribute(key, value);
    return line;
  };
  // Picks the static tick policy's densest layout whose labels keep their own room,
  // preferring at least three ticks wherever three fit along the axis.
  const standaloneTicks = (axis, length, room, desired, categories, whole, authored) => {
    const position = value => projectedAxisRatio(axis, value) * length, [narrowest, widest] = axis.tickSpacing || [];
    // Authored spacing bounds steer the search like VisualCartesianCompiler.SpacingFittingCount and TickSpacingFits.
    if (widest) desired = Math.max(desired, Math.ceil(length / widest) + 1);
    if (narrowest) desired = Math.min(desired, Math.floor(length / narrowest) + 1);
    const fits = ticks => ticks.every((tick, index) => !index || Math.abs(position(tick.value) - position(ticks[index - 1].value))
      >= (room(tick.text) + room(ticks[index - 1].text)) / 2 && !(Math.abs(position(tick.value) - position(ticks[index - 1].value)) + 1e-6 < narrowest));
    // Logarithmic captions are checked against their nearest neighbour, since steps vary along the axis.
    const label = values => standaloneCaptions(axis, values, values.length > 1 ? Math.min(...values.slice(1).map((value, index) => Math.abs(value - values[index])))
      : Math.abs(values[0]) || 1).map((text, index) => ({ value: values[index], text }));
    // A fixed step, explicit values or authored captions keep every tick and grid line; captions thin on a regular stride, as natively.
    // A thinned tick is drawn without its caption but still has one, which a brush ending there reads.
    const fixed = authored || standaloneFixedTicks(axis);
    if (fixed?.length) {
      const ticks = authored || label(fixed);
      for (let stride = 1; stride <= ticks.length; stride++) {
        const thinned = ticks.map((tick, index) => index % stride ? { ...tick, thinned: true } : tick);
        if (fits(thinned.filter(tick => !tick.thinned && tick.text))) return thinned;
      }
    }
    if (categories) {
      const values = categories.filter(tick => tick.value >= axis.minimum && tick.value <= axis.maximum);
      for (let stride = 1; stride < values.length; stride++) {
        const ticks = values.filter((_, index) => index % stride === 0);
        if (fits(ticks)) return ticks;
      }
      return values.slice(0, 1);
    }
    const target = Math.max(3, desired), candidates = [];
    const generated = axis.scale === 'logarithmic' ? standaloneLogarithmicTicks(axis)
      : axis.scale === 'symmetriclogarithmic' ? standaloneSymmetricTicks(axis, Math.min(40, Math.max(target * 2, 6)))
      : Array.from({ length: Math.min(40, Math.max(target * 2, 6)) - 1 }, (_, index) => standaloneInsideTicks(axis.minimum, axis.maximum, index + 2, whole).values);
    for (const values of generated) {
      const ticks = label(values);
      if (fits(ticks) && !candidates.some(item => item.length === ticks.length)) candidates.push(ticks);
    }
    candidates.sort((first, second) => first.length - second.length);
    const readable = candidates.filter(ticks => ticks.length >= 3);
    return readable.filter(ticks => ticks.length <= target).pop() || readable[0] || candidates.pop()
      || label(standaloneInsideTicks(axis.minimum, axis.maximum, 2, whole).values);
  };
  // The native automatic search start (VisualCartesianCompiler.NumericFittingCount) for a linear window:
  // whole units on short domains across, then about one tick per 80 px across or 50 px down an axis of at
  // least 160 px. The densest fitting layout at or below it is what a native preparation of the window paints.
  const standaloneNativeTickCount = (axis, length, vertical, size) => {
    const unit = Math.max(6, Math.ceil(axis.maximum - axis.minimum) + 1);
    const count = vertical || !Number.isFinite(unit) ? 6 : unit <= 100 ? unit : Math.min(100, Math.max(7, Math.floor(length / (size * 5)) + 2));
    if (axis.integerTicks || length < 160) return count;
    return vertical ? Math.max(count, Math.min(9, Math.round(length / 50) + 1)) : count <= 13 ? count : Math.min(count, Math.max(4, Math.floor(length / 80) + 1));
  };
  // Values an observation places on one of its value axes, including its range and summary extents.
  const standaloneExtentKeys = ['cfxLow', 'cfxHigh', 'cfxOpen', 'cfxClose', 'cfxLower', 'cfxUpper', 'cfxYLower', 'cfxYUpper', 'cfxMinimum', 'cfxMaximum', 'cfxStart', 'cfxEnd'];
  const standalonePointValues = (point, keys = standaloneExtentKeys) => [point.y,
    ...keys.filter(key => point.node.dataset[key] !== undefined).map(key => Number(point.node.dataset[key]))];
  // An axis is whole-numbered when the static policy said so, or when its full domain and every
  // observation on it are whole numbers. Logarithmic axes keep their own policy.
  const standaloneWholeAxis = (view, name, axis) => (view.whole ||= {})[name] ??= axis.scale !== 'logarithmic' && (!!axis.integerTicks
    || [axis.fullMinimum ?? axis.minimum, axis.fullMaximum ?? axis.maximum,
      ...view.points.filter(point => name === view.categoryAxis || point.axis === name).flatMap(point => name === view.categoryAxis ? [point.x] : standalonePointValues(point))]
      .every(value => Number.isFinite(value) && Number.isInteger(value)));
