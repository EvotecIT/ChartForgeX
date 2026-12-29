
  const capturedText = (data, key, fallback) => data[key] !== undefined ? data[key] : fallback;
  const tooltipNumber = (value) => value !== undefined && value !== null && String(value).trim() !== '' && Number.isFinite(Number(value));

  const numericDisplayText = (value) => tooltipNumber(value) ? String(Number(value)) : value;
  const numericFactText = (data, member) => capturedText(data, 'cfxFormatted' + member, numericDisplayText(data['cfx' + member]));

  const targetCategoryPath = node => {
    const root = node.closest?.('.cfx-interactive-chart'), paths = root?._cfxCategoryPaths;
    if (!paths) return undefined;
    const data = node.dataset || {}, path = data.cfxX === undefined ? undefined : paths.get(Number(data.cfxX));
    return path?.slice();
  };
  const categoryReadoutText = (node, fallback) => targetCategoryPath(node)?.join(' / ') ?? fallback;
  const text = (node, tooltipTitle = false) => {
    const data = node.dataset || {};
    if (tooltipTitle && ['rangebar', 'boxplot', 'boxplotoutlier'].includes((data.cfxKind || '').toLowerCase()))
      return [seriesLabel(node), data.cfxAuthoredLabel ?? targetCategory(node) ?? data.cfxLabel].filter(Boolean).join(': ');
    if (isDataTarget(node)) return data.cfxAuthoredLabel ?? targetCategory(node) ?? data.cfxDisplayLabel ?? (data.cfxLabel || data.cfxText || seriesLabel(node) || data.cfxRole || '');
    const aria = node.getAttribute('aria-label') || data.cfxDescription;
    if (aria) return aria;
    const label = data.cfxLabel || data.cfxText || '';
    const parts = [];
    if (label) parts.push(label);
    else if (data.cfxRole) parts.push(data.cfxRole.replace(/-/g, ' '));
    if (data.cfxSeries !== undefined && !label) parts.push(seriesLabel(node));
    if (data.cfxPoint !== undefined && (!tooltipTitle || !label)) parts.push('Point ' + data.cfxPoint);
    const value = capturedText(data, 'cfxFormattedValue', data.cfxValue || data.cfxY || data.cfxEnd || data.cfxTarget || '');
    if (value) parts.push(rowName(node, 'value', 'Value') + ' ' + value);
    return parts.join(' / ');
  };
  const targetIdentity = (node) => {
    const data = node.dataset || {};
    const targetKind = renderedTargetKind(node);
    const state = (data.cfxKind || '').toLowerCase() === 'statetimeline';
    const rawValue = (data.cfxKind || '').toLowerCase() === 'boxplot' ? data.cfxMedian : data.cfxValue ?? data.cfxY ?? data.cfxEnd;
    const categoryPath = targetCategoryPath(node);
    return {
      targetKind,
      targetId: renderedTargetId(node, targetKind),
      id: data.cfxId || node.id || '',
      role: data.cfxRole || '',
      label: data.cfxAuthoredLabel ?? targetCategory(node) ?? data.cfxDisplayLabel ?? (data.cfxLabel || data.cfxText || node.getAttribute('aria-label') || ''),
      rangeLabel: data.cfxRangeLabel,
      series: data.cfxSeries,
      seriesKey: seriesKey(node),

      seriesScope: targetKind === 'annotation' ? node._cfxAnnotationId === undefined ? 'local' : 'shared' : data.cfxSeriesScope,
      annotationId: node._cfxAnnotationId,
      observationId: data.cfxObservationId,
      observationIds: contributorObservationIds(node),
      category: targetCategory(node),
      ...(categoryPath ? { categoryPath } : {}),
      x: targetRawX(node),
      numericValue: !state && tooltipNumber(rawValue) ? Number(rawValue) : undefined,
      range: targetDataRange(node),
      point: data.cfxPoint,
      sourcePoint: sourcePointIndex(node),
      sourcePoints: sourcePointCollection(node),
      derived: data.cfxDerived,
      groupIndex: data.cfxGroupIndex === undefined ? undefined : Number(data.cfxGroupIndex),
      groupId: data.cfxGroupId,
      sourceCount: data.cfxSourceCount === undefined ? undefined : Number(data.cfxSourceCount),
      legendTargetKind: data.cfxLegendTargetKind,
      legendTargetId: data.cfxLegendTargetId,
      value: state ? data.cfxStateLabel ?? data.cfxLabel ?? '' : capturedText(data, 'cfxFormattedValue', rawValue ?? ''),
      kind: data.cfxKind || ''
    };
  };
  const metaLabel = (attributeName) => attributeName
    .replace(/^data-cfx-meta-/i, '')
    .split('-')
    .filter(Boolean)
    .map((part) => part.charAt(0).toUpperCase() + part.slice(1))
    .join(' ');
  const metadataRows = (node) => Array.from(node.attributes || [])
    .filter((attribute) => attribute.name.toLowerCase().indexOf('data-cfx-meta-') === 0 && attribute.value !== '')
    .map((attribute) => ({ name: metaLabel(attribute.name), value: attribute.value, authored: true, secondary: true }));
  const rowName = (node, key, fallback) => {
    const owner = node.closest ? node.closest('[data-cfx-label-' + key + ']') : null;
    return (owner && owner.getAttribute('data-cfx-label-' + key)) || fallback;
  };
  const percentFormat = new Intl.NumberFormat('en', { style: 'percent', maximumFractionDigits: 2 });
  const percentText = (value) => value === undefined || value === '' ? value : percentFormat.format(Number(value));
  const colorTooltipRows = (node) => {
    const data = node.dataset || {};
    const value = data.cfxColorMissing === 'true' ? rowName(node, 'no-data', 'No data')
      : capturedText(data, 'cfxFormattedColorValue', data.cfxColorValue);
    return value === undefined ? [] : [{ name: rowName(node, 'color', 'Color'), value }];
  };
  const sizeTooltipRows = (node) => {
    const data = node.dataset || {}, raw = data.cfxSize;
    if (raw === undefined || raw === null || raw === '') return [];
    return [{ name: rowName(node, 'size', 'Size'), value: capturedText(data, 'cfxFormattedSize', raw) }];
  };
  const dimensionTooltipRows = (node) => sizeTooltipRows(node).map((row) => ({ ...row, dimension: 'size' }))
    .concat(colorTooltipRows(node).map((row) => ({ ...row, dimension: 'color' })));

  const financialTooltipRows = (node) => {
    const data = node.dataset || {};
    if (!['candlestick', 'ohlc'].includes((data.cfxKind || '').toLowerCase())) return null;
    const rows = ['Open', 'High', 'Low', 'Close'].filter((part) => {
      const value = data['cfx' + part];
      return value !== undefined && value !== null && value !== '';
    }).map((part) => ({ name: rowName(node, part.toLowerCase(), part), value: tooltipValueText(node, part) }));
    if (tooltipNumber(data.cfxOpen) && tooltipNumber(data.cfxClose)) {
      const change = Number(data.cfxClose) - Number(data.cfxOpen), direction = change < 0 ? 'negative' : change > 0 ? 'positive' : 'neutral';
      if (Number.isFinite(change)) rows.push({ name: rowName(node, 'change', 'Change'), value: (change > 0 ? '+' : '') + tooltipNumberText(node, change), direction });
      const ratio = Number(data.cfxOpen) === 0 ? NaN : change / Math.abs(Number(data.cfxOpen));
      if (Number.isFinite(ratio)) rows.push({ name: rowName(node, 'change-percent', 'Change (%)'), value: (ratio > 0 ? '+' : '') + percentText(ratio), direction });
    }
    return rows;
  };
  const waterfallTooltipRows = (node) => {
    const data = node.dataset || {};
    if (!data.cfxWaterfallKind) return [];
    const fallback = data.cfxWaterfallKind === 'total' ? 'Total' : data.cfxWaterfallKind === 'subtotal' ? 'Subtotal' : data.cfxWaterfallKind === 'opening-balance' ? 'Opening balance' : 'Change';
    return [{ name: rowName(node, 'waterfall-value', fallback), value: numericFactText(data, 'Value') },
      { name: 'Start', value: numericFactText(data, 'Start') }, { name: 'End', value: numericFactText(data, 'End') }]
      .filter((row) => row.value !== undefined && row.value !== null);
  };
  const boxPlotTooltipRows = (node) => {
    const data = node.dataset || {};
    const kind = (data.cfxKind || '').toLowerCase();
    if (!['boxplot', 'boxplotoutlier'].includes(kind)) return null;
    const rows = [{ name: rowName(node, 'category', 'Category'), value: categoryReadoutText(node, data.cfxCategoryLabel !== undefined ? data.cfxCategoryLabel : data.cfxXLabel ?? data.cfxX) }];
    if (kind === 'boxplotoutlier') {
      rows.push({ name: rowName(node, 'outlier', 'Outlier'), value: capturedText(data, 'cfxFormattedValue', numericDisplayText(data.cfxValue ?? data.cfxY)) });
      return rows.filter(row => row.value !== undefined && row.value !== null);
    }
    const iqr = data.cfxWhiskerPolicy === 'Iqr';
    ['minimum', 'q1', 'median', 'q3', 'maximum'].forEach(key => rows.push({
      name: rowName(node, iqr && key === 'minimum' ? 'lower-whisker' : iqr && key === 'maximum' ? 'upper-whisker' : key,
        iqr && key === 'minimum' ? 'Lower whisker' : iqr && key === 'maximum' ? 'Upper whisker' : key === 'q1' ? 'Q1' : key === 'q3' ? 'Q3' : key.charAt(0).toUpperCase() + key.slice(1)),
      value: numericFactText(data, key.charAt(0).toUpperCase() + key.slice(1))
    }));
    if (data.cfxDerived === 'five-number-summary') {
      const add = (key, caption, value) => rows.push({ name: rowName(node, key, caption), value });
      add('sample-count', 'Sample count', data.cfxSourceCount);
      add('whisker-policy', 'Whisker policy', data.cfxWhiskerPolicy);
      add('quartile-estimator', 'Quartile estimator', data.cfxQuartileEstimator);
      if (iqr) add('iqr-multiplier', 'IQR multiplier', numericFactText(data, 'IqrMultiplier'));
      add('source-minimum', 'Source minimum', numericFactText(data, 'SourceMinimum'));
      add('source-maximum', 'Source maximum', numericFactText(data, 'SourceMaximum'));
      add('outlier-count', 'Outlier count', data.cfxOutlierCount);
      if (iqr && (data.cfxInlierMinimum === undefined || Number(data.cfxInlierMinimum) !== Number(data.cfxMinimum)))
        add('inlier-minimum', 'Inlier minimum', data.cfxInlierMinimum === undefined ? rowName(node, 'no-inliers', 'None') : numericFactText(data, 'InlierMinimum'));
      if (iqr && (data.cfxInlierMaximum === undefined || Number(data.cfxInlierMaximum) !== Number(data.cfxMaximum)))
        add('inlier-maximum', 'Inlier maximum', data.cfxInlierMaximum === undefined ? rowName(node, 'no-inliers', 'None') : numericFactText(data, 'InlierMaximum'));
    }
    return rows.filter(row => row.value !== undefined && row.value !== null);
  };
  const rangeBarTooltipRows = (node) => {
    const data = node.dataset || {};
    if ((data.cfxKind || '').toLowerCase() !== 'rangebar') return null;
    return [{ name: rowName(node, 'category', ''), value: categoryReadoutText(node, data.cfxCategoryLabel !== undefined ? data.cfxCategoryLabel : data.cfxX) },
      { name: rowName(node, 'start', ''), value: numericFactText(data, 'Start') },
      { name: rowName(node, 'end', ''), value: numericFactText(data, 'End') }]
      .filter((row) => row.value !== undefined && row.value !== null);
  };
  const emptyHistogramTooltipRows = (node) => {
    const data = node.dataset || {};
    if (data.cfxDerived !== 'histogram-bin' || data.cfxBinHasValue !== 'false') return null;
    return [{ name: rowName(node, 'value', 'Value'), value: rowName(node, 'no-data', 'No data') },
      { name: rowName(node, 'sample-count', 'Sample count'), value: numericDisplayText(data.cfxBinCount) }]
      .filter((row) => row.value !== undefined && row.value !== null);
  };
  const differenceTooltipRows = (node) => {
    const data = node.dataset || {};
    if ((data.cfxKind || '').toLowerCase() !== 'differencearea') return null;
    return ['First', 'Second'].map((part) => ({
      name: rowName(node, part.toLowerCase(), part),
      value: numericFactText(data, part)
    }));
  };
  const errorBarTooltipRows = (node) => {
    const data = node.dataset || {};
    if ((data.cfxKind || '').toLowerCase() !== 'errorbar') return [];
    return ['X', 'Y'].filter(axis => tooltipNumber(data['cfx' + axis + 'Lower']) && tooltipNumber(data['cfx' + axis + 'Upper']))
      .map(axis => {
        const lower = numericFactText(data, axis + 'Lower'), upper = numericFactText(data, axis + 'Upper');
        return { name: rowName(node, axis.toLowerCase() + '-range', axis + ' range'), value: lower === '' && upper === '' ? '' : lower + ' - ' + upper };
      });
  };
  const gaugeTargetTooltipRows = (node) => Array.from({ length: Number((node.dataset || {}).cfxGaugeTargetCount) || 0 }, (_, index) => {
    const prefix = 'data-cfx-gauge-target-' + index + '-';
    return { name: node.getAttribute(prefix + 'label') || rowName(node, 'target', 'Target'),
      value: node.getAttribute(prefix + 'formatted-value') };
  }).filter((row) => row.value !== null);
  const tooltipRows = (node) => {
    const data = node.dataset || {};
    const rows = [];
    const push = (name, value) => {
      if (value !== undefined && value !== null && value !== '') rows.push({ name, value: String(value) });
    };
    const pushX = () => {
      const value = categoryReadoutText(node, capturedText(data, 'cfxXLabel', capturedText(data, 'cfxFormattedX', numericDisplayText(data.cfxX) || data.cfxCategory || data.cfxDate || capturedText(data, 'cfxFormattedStart', data.cfxStart))));
      if (data.cfxXLabel !== undefined || data.cfxFormattedX !== undefined) rows.push({ name: 'X', value });
      else push('X', value);
    };
    push('Series', seriesLabel(node));
    const boxPlotRows = boxPlotTooltipRows(node);
    if (boxPlotRows) return rows.concat(boxPlotRows, metadataRows(node));
    const rangeBarRows = rangeBarTooltipRows(node);
    if (rangeBarRows) return rows.concat(rangeBarRows, metadataRows(node));
    const emptyHistogramRows = emptyHistogramTooltipRows(node);
    if (emptyHistogramRows) return rows.concat(emptyHistogramRows, metadataRows(node));
    const differenceRows = differenceTooltipRows(node);
    if (differenceRows) {
      pushX();
      rows.push(...differenceRows);
      rows.push(...metadataRows(node));
      return rows;
    }
    if (data.cfxWaterfallKind) push('Category', categoryReadoutText(node, data.cfxCategoryLabel !== undefined ? data.cfxCategoryLabel : data.cfxXLabel || data.cfxX));
    else pushX();
    const financialRows = financialTooltipRows(node);
    if (financialRows) rows.push(...financialRows);
    else if (data.cfxWaterfallKind) rows.push(...waterfallTooltipRows(node));
    else if (data.cfxEmpty !== 'true') {
      const name = data.cfxValue !== undefined || data.cfxValueOverflow === 'true' ? rowName(node, 'value', 'Value') : 'Y';
      const value = capturedText(data, 'cfxFormattedValue', numericDisplayText(data.cfxValue !== undefined ? data.cfxValue : data.cfxY));
      if (data.cfxFormattedValue !== undefined) rows.push({ name, value });
      else push(name, value);
      if (data.cfxMilestone !== 'true' || data.cfxEnd !== data.cfxStart) push('End', capturedText(data, 'cfxFormattedEnd', data.cfxEnd));
    }
    rows.push(...sizeTooltipRows(node));
    rows.push(...gaugeTargetTooltipRows(node));
    push(rowName(node, 'target', 'Target'), data.cfxTarget);
    push('Status', data.cfxStatus);
    push(rowName(node, 'level', 'Level'), data.cfxLevel);
    rows.push(...colorTooltipRows(node));
    if (data.cfxLeaf === 'false' && data.cfxAuthoredValue !== undefined && Number(data.cfxAuthoredValue) !== Number(data.cfxValue))
      push(rowName(node, 'authored-value', 'Provided value'), data.cfxAuthoredValue);
    if (Number(data.cfxRemainderValue) > 0)
      push(rowName(node, 'remainder', 'Remainder'), data.cfxRemainderValue);
    push('Percent', percentText(data.cfxPercent));
    if (!data.cfxWaterfallKind) push('Delta', numericFactText(data, 'Delta'));
    if (tooltipNumber(data.cfxLower) && tooltipNumber(data.cfxUpper)) {
      const lower = numericFactText(data, 'Lower'), upper = numericFactText(data, 'Upper');
      rows.push({ name: 'Range', value: lower === '' && upper === '' ? '' : lower + ' - ' + upper });
    }
    rows.push(...errorBarTooltipRows(node));
    rows.push(...metadataRows(node));
    return rows;
  };
  const renderTip = (tip, node) => {
    if ((node.dataset || {}).cfxRole === 'legend-item')
      return renderTooltipContent(tip, text(node, true), legendSummaryRows(node), node);
    const root = node.closest && node.closest('.cfx-interactive-chart');
    const shared = root && (root.dataset.cfxTooltipMode === 'shared-x'
      || root.dataset.cfxTooltipMode === 'auto' && automaticSharedKinds.has((node.dataset.cfxKind || '').toLowerCase()));
    if (shared && renderSharedXTip(tip, node, root)) return true;
    // Authored tooltip text replaces the generated readout; an empty text suppresses it.
    const captured = (node.dataset || {}).cfxTooltipText;
    if (captured === '') { tip.replaceChildren(); tip.hidden = true; return false; }
    const label = captured === undefined ? tooltipHeading(node) : captured;

    if (label === undefined || label === null) return false;
    return renderTooltipContent(tip, label, captured === undefined ? tooltipDomainRows(node, tooltipRows(node)) : [], node);
  };
  const showTip = (root, tip, node, event) => {
    if (!hasFeature(root, 'Tooltips') || root.dataset.cfxTooltipPinned === 'true') { cancelTooltipRequest(root); return; }
    if (!tooltipReadoutAvailable(node, event)) { hideTip(root, tip, false); return; }
    if (event instanceof PointerEvent && tooltipDelay(root) > 0) { requestPointerTip(root, tip, node, event); return; }
    cancelTooltipRequest(root);
    if (displayTip(tip, node, event)) rememberImmediateTooltip(root, tip, node, event);
  };
  const displayTip = (tip, node, event) => {
    if (!renderTip(tip, node)) return false;
    tip.hidden = false;
    moveTip(tip, event, node);
    return true;
  };
  const moveTip = (tip, event, node) => {
    updateTooltipPointer(tip, node, event);
    positionTooltip(tip, event, node);
  };
  const targetKey = (target) => target?.annotationId !== undefined ? JSON.stringify(['annotation', target.annotationId])
    : target ? [target.targetKind || '', target.targetId || '', target.id || '', target.role || '', target.label || '', target.series ?? '', target.point ?? '', target.value || '', target.kind || ''].join('|') : '';
  const selectedTargetEntries = (root) => {
    const seen = new Set();
    return dataTargets(root).filter(node => node.classList.contains('cfx-selected')).flatMap(node => {
      const target = targetIdentity(node);
      const key = targetKey(target);
      if (!key || seen.has(key)) return [];
      seen.add(key);
      return [{ node, target }];
    });
  };
  const compareItems = root => selectedTargetEntries(root).map(({ node, target }) => {
      const data = node.dataset || {};
      let label = target.targetKind === 'annotation'
        ? target.label || target.role || target.id || 'Target'
        : data.cfxAuthoredLabel ?? targetCategory(node) ?? data.cfxRangeLabel
          ?? data.cfxFormattedX ?? data.cfxDisplayLabel ?? tooltipValueText(node, 'X') ?? seriesLabel(node);
      const series = seriesLabel(node);
      const path = tooltipHierarchy(node)?.path;
      if (path) label = path;
      const value = tooltipValueText(node);
      if (target.targetKind !== 'annotation' && data.cfxAuthoredLabel !== '') label = [series, label !== series ? label : undefined, value]
        .filter(part => part !== undefined && part !== null && part !== '').join(' · ');
      return { label: label ?? target.label ?? target.role ?? target.id ?? 'Target', target };
  });
  const selectedTargets = root => selectedTargetEntries(root).map(item => item.target);
  const publishCompare = (root, sync) => {
    const items = renderCompare(root);
    if (!hasFeature(root, 'CompareMarkers')) return items;
    const targets = items.map((item) => item.target);
    emitHostEvent(root, 'cfxcompare', { count: targets.length, targets });
    if (sync !== false) emitSync(root, { action: 'compare', count: targets.length, targets });
    return items;
  };
  const hideTip = (root, tip, force) => {

    const restoreKeyboardReadout = tip && (!tip.hidden || tooltipRequests.has(root));
    cancelTooltipRequest(root);
    const pinned = !force && root.dataset.cfxTooltipPinned === 'true';
    if (!tip) return;

    const active = !force && hasFeature(root, 'Tooltips') && root.getRootNode().activeElement;
    const focused = active && root.contains(active) && interactiveTargets(root).find(node => targetFocusNode(node) === active);
    // A pinned tooltip has no part in the readout, so a guide the pointer still holds stays until the pointer lets it go.
    if ((pinned ? root.querySelector('.cfx-crosshair')?.hidden !== false : restoreKeyboardReadout) && focused && active.matches(':focus-visible') && tooltipReadoutAvailable(focused)) {
      if (renderedTargetKind(focused) === 'legend' && (focused.dataset.cfxMuted === 'true'
        || root.dataset.cfxIsolatedSeries && focused.dataset.cfxIsolated !== 'true')) {
        clearHover(root, true, true); if (!pinned) showTip(root, tip, focused); return;
      }
      if (root.dataset.cfxHoverKey !== targetKey(targetIdentity(focused))) setHover(root, focused, true, true);
      showFocusCrosshair(root, root.querySelector('.cfx-crosshair'), focused);
      if (!pinned) showTip(root, tip, focused);
      return;
    }
    if (pinned) return;
    forgetTooltipPosition(tip);
    tip.hidden = true;
    tip.classList.remove('cfx-tooltip--pinned');
    tip.removeAttribute('aria-description');
    root.removeAttribute('data-cfx-tooltip-pinned');
    root.removeAttribute('data-cfx-pinned-target');
  };
  const pinTip = (root, tip, node, event, toggle = true, isCurrent) => {
    cancelTooltipRequest(root);
    if (root.dataset.cfxPinOnSelect === 'false') return;
    if (!hasFeature(root, 'Tooltips') || !tooltipReadoutAvailable(node, event) || !renderTip(tip, node)) return;
    if (isCurrent && !isCurrent()) return;
    const target = targetIdentity(node);
    const key = targetKey(target);
    const pinned = root.dataset.cfxTooltipPinned === 'true' && root.dataset.cfxPinnedTarget === key;
    if (pinned && toggle) {
      hideTip(root, tip, true);
      emitHostEvent(root, 'cfxtooltip', { pinned: false, target });
      return;
    }
    tip.hidden = false;
    tip.classList.add('cfx-tooltip--pinned');
    tip.setAttribute('aria-description', uiText(root, 'Pinned', 'Pinned'));
    const close = document.createElement('button');
    close.type = 'button'; close.className = 'cfx-tooltip__close';
    close.setAttribute('aria-label', uiText(root, 'Close', 'Close tooltip')); close.textContent = '×';
    close.addEventListener('pointerdown', event => event.stopPropagation());
    close.addEventListener('click', event => {
      event.stopPropagation();
      const recovering = root._cfxRecoveringFocus === true;
      root._cfxRecoveringFocus = true;
      try { targetFocusNode(node)?.focus?.({ preventScroll: true }); } finally { if (!recovering) delete root._cfxRecoveringFocus; }
      unpinTooltip(root);
    });
    tip.appendChild(close);
    root.dataset.cfxTooltipPinned = 'true';
    root.dataset.cfxPinnedTarget = key;
    moveTip(tip, event, node);
    if (!tip.hidden && root.dataset.cfxTooltipPinned === 'true' && root.dataset.cfxPinnedTarget === key)
      emitHostEvent(root, 'cfxtooltip', { pinned: true, label: text(node), target });
  };
  const unpinTooltip = root => {
    const key = root.dataset.cfxPinnedTarget;
    const target = key && interactiveTargets(root).find(node => targetKey(targetIdentity(node)) === key);
    hideTip(root, root.querySelector('.cfx-tooltip'), true);
    if (key) emitHostEvent(root, 'cfxtooltip', { pinned: false, ...(target ? { target: targetIdentity(target) } : {}) });
  };
