  // Match the SVG's inherited family without changing the host's UI typography.
  const graphNodeFontFamily = root => root?.__cfxGraphFrameFont || root?.ownerDocument?.defaultView?.getComputedStyle(root)?.fontFamily
    || 'Archivo, "Segoe UI Variable Text", "Segoe UI", system-ui, -apple-system, sans-serif';
  const graphNodePrimaryRingPaint = node => ({ radius: node.size + 9, color: '#0f766e', width: 3 });
  const drawCanvasNodeDetails = (context, root, node, compact, moving, gpuNodes, fontFamily) => {
    if (!visible(node.el)) return;
    const dimmed = node.el.classList.contains('cfx-graph-neighborhood-dim');
    const primary = node.el.classList.contains('cfx-graph-neighborhood-primary');
    const related = node.el.classList.contains('cfx-graph-neighborhood-related');
    const selected = node.el.classList.contains('cfx-graph-selected');
    if (gpuNodes?.has(node) && (compact || moving) && !selected && !primary && !related) return;
    const palette = graphThemePalette(root);
    const card = node.card === true;
    const cardHalfWidth = node.size * 1.45;
    const cardHalfHeight = Math.min(node.size * 1.05, 36);
    const labels = (!compact && !moving) || node.shape === 'text' || selected || primary || related;
    const nodeColors = labels ? graphReadableNodeColors(root, node.el, palette)
      : { halo: card ? node.backgroundColor || '#2563eb' : palette.paper };
    context.save();
    context.globalAlpha = (dimmed ? .18 : 1) * graphLinkOpacity(node.el);
    const status = attr(node.el, 'data-cfx-status').toLowerCase();
    if (status && status !== 'unknown' && !gpuNodes?.has(node)) {
      const statusColor = status === 'healthy' ? '#22c55e' : status === 'warning' ? '#f59e0b' : status === 'critical' ? '#ef4444' : '#94a3b8';
      context.beginPath();
      context.arc(card ? node.x + cardHalfWidth - 15 : node.x - node.size * .8, card ? node.y + cardHalfHeight - 14 : node.y - node.size * .8, 4.5, 0, Math.PI * 2);
      context.fillStyle = statusColor;
      context.fill();
      context.strokeStyle = nodeColors.halo;
      context.lineWidth = 2;
      context.stroke();
    }
    if (node.badge && !compact && !moving) {
      const badge = graphBadgeGeometry(node, root), badgeX = node.x + badge.x, badgeY = node.y + badge.y;
      context.beginPath();
      if (badge.width <= 16) context.arc(badgeX, badgeY, 8, 0, Math.PI * 2);
      else if (context.roundRect) context.roundRect(badgeX - badge.width / 2, badgeY - 8, badge.width, 16, 8);
      else context.rect(badgeX - badge.width / 2, badgeY - 8, badge.width, 16);
      context.fillStyle = palette.text;
      context.fill();
      context.strokeStyle = palette.halo;
      context.lineWidth = 2;
      context.stroke();
      context.font = `800 7px ${fontFamily}`;
      context.textAlign = 'center';
      context.textBaseline = 'middle';
      context.fillStyle = palette.paper;
      context.fillText(badge.text, badgeX, badgeY + .5);
    }
    if (primary) {
      const ring = graphNodePrimaryRingPaint(node);
      context.beginPath();
      context.arc(node.x, node.y, ring.radius, 0, Math.PI * 2);
      context.strokeStyle = ring.color;
      context.lineWidth = ring.width;
      context.stroke();
    }
    if (labels) {
      context.font = `${card ? '720 12.5px' : '12px'} ${fontFamily}`;
      context.textAlign = card ? 'left' : 'center';
      context.textBaseline = node.shape === 'text' ? 'middle' : card ? 'alphabetic' : 'top';
      context.lineWidth = 4;
      context.strokeStyle = nodeColors.halo;
      context.fillStyle = nodeColors.label;
      const fullLabel = node.label || attr(node.el, 'data-node-label');
      const label = card ? graphCardText(fullLabel, node) : fullLabel;
      const labelX = card ? node.x - cardHalfWidth + graphCardTextInset(node) : node.x;
      const labelY = node.shape === 'text' ? node.y : card ? node.y + graphCardCaptionBaseline(node) : node.y + node.size + 8;
      if (node.labelBackgroundColor) {
        if (!card) {
          const metrics = context.measureText(label);
          const width = Math.max(48, metrics.width + 18);
          const x = node.x - width / 2;
          const y = node.shape === 'text' ? node.y - 9 : node.y + node.size + 4;
          context.save();
          context.fillStyle = node.labelBackgroundColor;
          context.beginPath();
          if (context.roundRect) context.roundRect(x, y, width, 18, 5);
          else context.rect(x, y, width, 18);
          context.fill();
          context.restore();
        }
      }
      context.strokeText(label, labelX, labelY);
      context.fillText(label, labelX, labelY);
      if (node.secondaryLabel && (!hasFeature(root, 'LevelOfDetail') || root.classList.contains('cfx-graph-semantic-detail'))) {
        context.font = `${card ? '10px' : '9.5px'} ${fontFamily}`;
        context.fillStyle = nodeColors.secondary;
        context.lineWidth = 3;
        const secondaryLabel = card ? graphCardText(node.secondaryLabel, node, true) : node.secondaryLabel;
        context.strokeText(secondaryLabel, labelX, card ? labelY + 19 : labelY + 15);
        context.fillText(secondaryLabel, labelX, card ? labelY + 19 : labelY + 15);
      }
    }
    context.restore();
  };
  const drawCanvasNodes = (context, root, nodes, compact, moving, gpuNodes, palette = graphThemePalette(root)) => {
    nodes.forEach(node => {
      if (!visible(node.el) || gpuNodes?.has(node)) return;
      context.save();
      context.globalAlpha = (node.el.classList.contains('cfx-graph-neighborhood-dim') ? .18 : 1) * graphLinkOpacity(node.el);
      drawNodeMark(context, node, node.el.classList.contains('cfx-graph-selected') || node.el.classList.contains('cfx-graph-highlighted'), compact, root, moving, palette.selected, palette);
      context.restore();
    });
    const fontFamily = graphNodeFontFamily(root);
    nodes.forEach(node => drawCanvasNodeDetails(context, root, node, compact, moving, gpuNodes, fontFamily));
  };
