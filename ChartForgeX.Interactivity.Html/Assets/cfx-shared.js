/*! ChartForgeX shared interaction parts: one page tooltip (value first, series second, a line key), the polite live region,
    and small DOM helpers. Used by cfx-enhance.js and available to any other ChartForgeX runtime. */
(function (w, d) {
  "use strict";
  if (w.CfxShared) return;
  var NS = "http://www.w3.org/2000/svg", tip, tipDialog, tipOwner, live = new WeakMap();
  function make(name, cls, parent, html) {
    var el = html ? d.createElement(name) : d.createElementNS(NS, name);
    if (cls) el.setAttribute("class", cls);
    if (parent) parent.appendChild(el);
    return el;
  }
  function set(el, values) { for (var key in values) el.setAttribute(key, values[key]); return el; }
  function fire(el, type, detail) { el.dispatchEvent(new CustomEvent(type, { bubbles: true, composed: true, detail: detail })); }
  function parse(text, fallback) { try { return text ? JSON.parse(text) : fallback; } catch (e) { return fallback; } }
  function format(text, values) { return String(text).replace(/\{(\w+)\}/g, function (_, key) { return values[key] == null ? "" : values[key]; }); }
  function announce(text, anchor, prepare) {
    var dialog = dialogOf(anchor, prepare), slotted = dialogSlot(anchor, dialog);
    var parent = slotted ? slotted.parentNode : dialog || d.body;
    if (!parent) return;
    var key = slotted ? slotted.assignedSlot : parent, region = live.get(key);
    if (!region || region.parentNode !== parent) {
      region = set(make("div", "cfx-e-live", null, 1), { "aria-live": "polite", role: "status" });
      if (slotted) region.slot = slotted.slot;
      parent.appendChild(region);
      live.set(key, region);
    }
    if (prepare) return;
    region.textContent = "";
    setTimeout(function () { region.textContent = text; }, 40);
  }
  function slot(root, name, text) {
    var el = root.querySelector('[data-cfx-slot="' + name + '"]');
    if (el && text != null) el.textContent = text;
    return el;
  }
  function dialogOf(node, includeClosed) {
    for (; node; node = node.assignedSlot || node.parentElement || node.getRootNode().host)
      if (node.localName === "dialog" && (includeClosed || node.open)) return node;
    return null;
  }
  // Project into the dialog without leaving the chart's tree and its styles and ARIA references.
  function dialogSlot(anchor, dialog) {
    if (dialog && dialog.getRootNode() !== anchor.getRootNode())
      for (var node = anchor; node; node = node.parentElement) if (node.assignedSlot) return node;
    return null;
  }
  function layered() { return !!tip.popover && tip.matches(":popover-open"); }
  function dialogClosed(event) { if (!event.currentTarget.open) hide(); }
  // A modal dialog paints over the rest of the page, so the tip joins the anchor's open dialog and, where the
  // Popover API exists, the top layer above it.
  function layer(anchor) {
    var dialog = dialogOf(anchor), slotted = dialogSlot(anchor, dialog);
    var parent = slotted ? slotted.parentNode : dialog || d.body, slotName = slotted ? slotted.slot : "";
    if (tipDialog !== dialog) {
      if (tipDialog) tipDialog.removeEventListener("close", dialogClosed);
      if (dialog) dialog.addEventListener("close", dialogClosed);
      tipDialog = dialog;
    }
    if (tip.parentNode !== parent || tip.slot !== slotName) {
      if (layered()) tip.hidePopover();
      if (slotted) tip.slot = slotName; else tip.removeAttribute("slot");
      parent.appendChild(tip);
    }
    if (dialog && tip.showPopover) { tip.popover = "manual"; if (!layered()) tip.showPopover(); }
    else if (tip.popover) { if (layered()) tip.hidePopover(); tip.removeAttribute("popover"); }
    return dialog;
  }
  // content: { head, rows: [{ color, value, name }], hint }. Host templates are cloned and filled with text only.
  // anchor: the chart element the tip describes, so it follows that chart into an open dialog.
  // Width sets position the tip and paint its keys with attributes, so hovering adds no style attributes.
  function show(content, x, y, template, anchor, attributes) {
    if (!tip) tip = set(make("div", "cfx-e-tip", d.body, 1), { role: "tooltip", id: "cfx-e-tip" });
    if (attributes && tip.hasAttribute("style")) tip.removeAttribute("style");
    tip.classList.toggle("cfx-h-tip", !!attributes);
    tip.textContent = "";
    var rows = content.rows || [];
    if (template) {
      var copy = template.content.cloneNode(true), row = slot(copy, "row");
      slot(copy, "head", content.head || ""); slot(copy, "hint", content.hint || "");
      rows.forEach(function (r) {
        if (!row) return;
        var line = row.cloneNode(true), key = slot(line, "key");
        slot(line, "value", r.value); slot(line, "name", r.name);
        if (key && r.color) key.style.background = r.color;
        row.parentNode.insertBefore(line, row);
      });
      if (row) row.parentNode.removeChild(row);
      tip.appendChild(copy);
    } else {
      if (content.head) make("div", "cfx-e-tip-head", tip, 1).textContent = content.head;
      rows.forEach(function (r) {
        var line = make("div", "cfx-e-tip-row", tip, 1);
        if (attributes) {
          var swatch = set(make("svg", "cfx-e-tip-key", line), { "aria-hidden": "true" });
          if (r.color) set(make("rect", null, swatch), { width: 8, height: 8, fill: r.color });
        } else {
          var key = make("span", "cfx-e-tip-key", line, 1);
          if (r.color) key.style.background = r.color;
        }
        make("strong", "cfx-e-tip-value", line, 1).textContent = r.value;
        make("span", "cfx-e-tip-name", line, 1).textContent = r.name || "";
      });
      if (content.hint) make("div", "cfx-e-tip-hint", tip, 1).textContent = content.hint;
    }
    tip.hidden = false;
    tipOwner = anchor;
    var dialog = layer(anchor);
    if (attributes) {
      // Older browsers dock the tip away from the pointer using the same stylesheet.
      tip.classList.toggle("cfx-h-tip-start", x > d.documentElement.clientWidth / 2);
      tip.classList.toggle("cfx-h-tip-top", y > d.documentElement.clientHeight / 2);
      if (!w.CSS.supports("left", "attr(data-cfx-left px, 0px)")) return;
    }
    // Prefer above-right of the pointer, flip to the left or below, and always clamp to the viewport.
    var box = tip.getBoundingClientRect(), vw = d.documentElement.clientWidth, vh = d.documentElement.clientHeight;
    var minX = 8, minY = 8, maxX = vw - 8, maxY = vh - 8, fallback = dialog && !layered();
    if (fallback) {
      var clip = dialog.getBoundingClientRect();
      minX = Math.max(minX, clip.left + 8); minY = Math.max(minY, clip.top + 8);
      maxX = Math.min(maxX, clip.right - 8); maxY = Math.min(maxY, clip.bottom - 8);
    }
    var left = x + 14, top = y - box.height - 12;
    if (left + box.width > maxX) left = x - box.width - 14;
    if (top < minY) top = y + 16;
    left = Math.max(minX, Math.min(left, maxX - box.width));
    top = Math.max(minY, Math.min(top, maxY - box.height));
    if (fallback) {
      left = (parseFloat(attributes ? tip.getAttribute("data-cfx-left") : tip.style.left) || 0) + (left - box.left) / (box.width / tip.offsetWidth || 1);
      top = (parseFloat(attributes ? tip.getAttribute("data-cfx-top") : tip.style.top) || 0) + (top - box.top) / (box.height / tip.offsetHeight || 1);
    }
    if (attributes) set(tip, { "data-cfx-left": left, "data-cfx-top": top });
    else {
      tip.style.left = left + "px";
      tip.style.top = top + "px";
    }
  }
  function hide(anchor) {
    if (!tip || anchor && anchor !== tipOwner) return;
    tip.hidden = true;
    tipOwner = null;
    if (layered()) tip.hidePopover();
    if (tipDialog) layer(null);
  }
  d.addEventListener("keydown", function (e) { if (e.key === "Escape") hide(); });
  w.CfxShared = { make: make, set: set, fire: fire, parse: parse, format: format, announce: announce, tip: { id: "cfx-e-tip", show: show, hide: hide } };
})(window, document);
