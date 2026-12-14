/* Optional diagnostic observer for the ORIGINAL A75 official WebHID driver.
   Paste on the official driver's page only. Never opens a device, sends reports,
   replays captured data, requests permissions, records normal keyboard events,
   or uses the network. Tracking captures include physical analog depths: use
   only the stated test keys, and do not type private information during a capture.
   Reload page to remove, or call a75Perf.restore(). */
(() => {
  'use strict';
  if (window.a75Perf || window.a75Capture) throw Error('Reload the official page first to remove an existing observer.');
  if (!window.HIDDevice) throw Error('WebHID unavailable.');
  const proto = HIDDevice.prototype, originals = new Map(), attached = new Set(), reports = [];
  const limit = 10000;
  let active = null, dropped = 0;
  const match = d => d.vendorId === 0x352d && d.productId === 0x2383;
  const vendorInput = d => d.collections.some(c => c.usagePage === 0xff00 && c.usage === 0 && c.inputReports.some(r => r.reportId === 4));
  const view = data => ArrayBuffer.isView(data) ? new Uint8Array(data.buffer, data.byteOffset, data.byteLength) : new Uint8Array(data);
  function record(direction, method, reportId, data) {
    if (!active || performance.now() > active.until || reportId !== 4) return;
    const bytes = view(data);
    if (bytes.length !== 63) return;
    if (reports.length >= limit) { dropped++; return; }
    reports.push({action:active.label,ms:performance.now(),direction,method,reportId,length:bytes.length,hex:Array.from(bytes,x=>x.toString(16).padStart(2,'0')).join(' ')});
  }
  function receive(e) {
    try {
      if (!active || !active.depth || !match(e.device) || !vendorInput(e.device)) return;
      record('in','inputreport',e.reportId,e.data);
    } catch (_) { /* diagnostic observer only */ }
  }
  for (const key of ['sendReport','sendFeatureReport']) {
    const desc = Object.getOwnPropertyDescriptor(proto,key);
    if (!desc || typeof desc.value !== 'function') continue;
    originals.set(key,desc);
    Object.defineProperty(proto,key,{...desc,value:function(...args) {
      try {
        if (match(this)) {
          if (!attached.has(this) && vendorInput(this)) {
            this.addEventListener('inputreport',receive); attached.add(this);
          }
          record('out',key,args[0],args[1]);
        }
      } catch (_) { /* never prevent original command */ }
      return Reflect.apply(desc.value,this,args);
    }});
  }
  const api = Object.freeze({
    start(label) {
      if (active && performance.now() <= active.until) throw Error('Stop the current capture first: a75Perf.stop()');
      label=String(label).slice(0,80);
      // Explicit tracking labels are the only ones permitted to record input.
      // Short capture windows prevent accidental continuous input logging.
      const depth = /^tracking-(on|sample|off)(?:-retry)?$/.test(label);
      active={label,depth,until:performance.now()+(depth?15000:120000)};
      console.info('Recording '+label+'; stop when done.');
    },
    stop() { active=null; console.info('Capture stopped. '+reports.length+' reports saved.'); },
    json() { return JSON.stringify({format:'a75-performance-observation-v1',firmware:'0x0027 (user reported)',dropped,reports},null,2); },
    restore() {
      active=null;
      for (const d of attached) d.removeEventListener('inputreport',receive);
      for (const [key,desc] of originals) Object.defineProperty(proto,key,desc);
      attached.clear(); delete window.a75Perf;
    }
  });
  Object.defineProperty(window,'a75Perf',{configurable:true,value:api});
  console.info('A75 performance observer ready. Use a75Perf.start("label") and a75Perf.stop().');
})();
