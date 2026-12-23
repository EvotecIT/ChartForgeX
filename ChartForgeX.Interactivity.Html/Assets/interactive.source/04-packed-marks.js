  // Long mark runs arrive as columns (HtmlPackedMarks). Rebuilding them restores the elements, attributes and prepared
  // regions the renderer describes, so everything after this reads one drawing form.
  const packedColumns = count => {
    const texts = [], numbers = [];
    const whole = spec => {
      if (spec.n !== undefined) return numbers[spec.n];
      let value = 0;
      return Array.from({ length: count }, (_, row) => spec.i ? spec.i[0] + row * spec.i[1] : value += spec.d[row]);
    };
    const text = spec => {
      if (Array.isArray(spec)) return row => spec.map(part => typeof part === 'number' ? texts[part](row) : part).join('');
      if (Array.isArray(spec.v)) return row => spec.v[row];
      const suffix = spec.s || '';
      if (spec.v !== undefined) {
        let above = '';
        const rows = spec.v.split(spec.l ? '\n' : '|').map(row => {
          const code = row.charCodeAt(0);
          return above = above.slice(0, code - (code > 96 ? 61 : code > 64 ? 55 : 48)) + row.slice(1);
        });
        return row => rows[row] + suffix;
      }
      const values = numbers[texts.length] = whole(spec), divisor = spec.q || 1, prefix = spec.p || '';
      return row => {
        const value = values[row] / divisor;
        return prefix + (spec.e === undefined ? value : spec.e < 0 ? value.toPrecision(17).replace(/\.?0+$/, '') : value.toFixed(spec.e)) + suffix;
      };
    };
    return {
      text: spec => {
        const read = typeof spec === 'string' ? () => spec : typeof spec === 'number' ? texts[spec] : text(spec);
        texts.push(read);
        return read;
      },
      position: spec => {
        if (!Array.isArray(spec)) { const values = whole(spec); return row => values[row] / spec.q; }
        const [column, from, origin, slope] = spec;
        return spec.length < 2 ? () => column : row => origin + (numbers[column][row] - from) * slope;
      }
    };
  };
  const unpackMarks = section => {
    const packs = section.querySelectorAll('.cfx-stage svg [data-cfx-marks]');
    if (!packs.length) return section;
    const regions = Array.from(packs, pack => {
      const count = Number(pack.dataset.cfxMarks), source = pack.firstElementChild, spec = JSON.parse(source.textContent);
      const columns = packedColumns(count), shape = pack.cloneNode(false), varying = [], drawing = pack.ownerDocument.createDocumentFragment();
      source.remove(); shape.removeAttribute('data-cfx-marks');
      let id;
      for (const [name, value] of spec.a) {
        const read = columns.text(value);
        shape.setAttribute(name, read(0));
        if (typeof value !== 'string') varying.push([name, read]);
        if (name === 'data-cfx-source-id') id = read;
      }
      for (let row = 0; row < count; row++) {
        const mark = shape.cloneNode(false);
        for (const [name, read] of varying) mark.setAttribute(name, read(row));
        for (let child = 0; child < (spec.c || 0); child++) mark.appendChild(pack.firstElementChild);
        drawing.appendChild(mark);
      }
      pack.replaceWith(drawing);
      if (!spec.r) return [];
      const label = columns.text(spec.r[0]), [x, y, width, height] = spec.r.slice(1).map(columns.position);
      return Array.from({ length: count }, (_, row) => ({ id: id(row), role: 'point', label: label(row),
        x: x(row), y: y(row), width: width(row), height: height(row), ...(spec.f?.[row] ? { fillInteriors: spec.f[row] } : {}) }));
    });
    const metadata = JSON.parse(section.dataset.cfxPreparedChart);
    metadata.regions = metadata.regions.flatMap(region => region.marks === undefined ? region : regions[region.marks]);
    section.dataset.cfxPreparedChart = JSON.stringify(metadata);
    return section;
  };
