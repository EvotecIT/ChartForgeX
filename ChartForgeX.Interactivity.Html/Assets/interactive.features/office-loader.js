// Optional script. An offline host can supply packed assets by name and SHA-256 through ChartForgeXOfficeLoader.
(() => {
  const registry = window[Symbol.for('ChartForgeX.chartFeatures')] ||= {};
  if (registry.office) return;
  const source = document.currentScript;
  const coreReady = () => {
    const modules = globalThis.OfficeIMO?.[Symbol.for('@evotecit/officeimo/modules')];
    return !!modules && '__CFX_OFFICE_IMPORTS__'.every(key => modules.has(key));
  };
  const writer = () => typeof globalThis.OfficeIMO?.exportChartForgeX === 'function' && globalThis.OfficeIMO.exportChartForgeX;
  const request = (name, version, integrity) => {
    const fileName = name + '.' + version.slice(0, 12) + '.js';
    if (typeof globalThis.ChartForgeXOfficeLoader === 'function')
      return globalThis.ChartForgeXOfficeLoader({ name, version, fileName, integrity });
    if (!source?.src) throw new Error('An inline Office loader needs a ChartForgeXOfficeLoader callback.');
    return new Promise((resolve, reject) => {
      const script = document.createElement('script');
      script.src = new URL(fileName, source.src).href;
      if (source.nonce) script.nonce = source.nonce;
      if (source.integrity) { script.integrity = integrity; script.crossOrigin = 'anonymous'; }
      script.onload = () => resolve();
      script.onerror = () => { script.remove(); reject(new Error('Could not load ' + fileName)); };
      document.head.appendChild(script);
    });
  };
  const load = async () => {
    if (writer()) return writer();
    if (!coreReady()) await request('officeimo', '__CFX_OFFICE_CORE__', '__CFX_CORE_SRI__');
    if (writer()) return writer();
    if (!coreReady()) throw new Error('The OfficeIMO core did not provide the required modules.');
    await request('officeimo-chartforgex-adapter', '__CFX_OFFICE_ADAPTER__', '__CFX_ADAPTER_SRI__');
    if (!writer()) throw new Error('The OfficeIMO adapter did not register a chart writer.');
    return writer();
  };
  // Each caller retains its own capture and cancellation. A failed delivery can be retried.
  let pending;
  registry.office = signal => {
    if (signal.aborted) return Promise.resolve(null);
    const shared = pending ||= Promise.resolve().then(load).finally(() => { pending = null; });
    let cancel;
    const canceled = new Promise(resolve => {
      cancel = () => resolve(null);
      signal.addEventListener('abort', cancel, { once: true });
    });
    return Promise.race([shared, canceled]).finally(() => signal.removeEventListener('abort', cancel));
  };
})();
