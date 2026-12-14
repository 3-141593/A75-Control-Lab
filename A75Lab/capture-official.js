/* Paste only into DevTools on the official driver you already trust.
   Observes outgoing WebHID calls, never initiates a call to a keyboard.
   No network, input-report logging, device open or replay. Reload to remove. */
(() => {
  'use strict';
  if (window.a75Capture) throw Error('Already installed; reload to reset.');
  if (!window.HIDDevice) throw Error('WebHID unavailable.');
  const proto = HIDDevice.prototype, rows = [], originals = new Map();
  const target = d => d.vendorId === 0x352d && d.productId === 0x2383;
  let label = 'unlabeled', active = false, dropped = 0;
  const api = Object.freeze({
    start(name) { label = String(name).slice(0,80); active = true; },
    stop() { active = false; },
    json() { return JSON.stringify({format:'a75-official-output-v1', firmware:'0x0027 (user reported)', dropped, reports:rows},null,2); },
    restore() { active=false; for(const [key,desc] of originals) Object.defineProperty(proto,key,desc); delete window.a75Capture; }
  });
  for(const key of ['sendReport','sendFeatureReport']) {
    const desc = Object.getOwnPropertyDescriptor(proto,key);
    if(!desc || typeof desc.value !== 'function') continue;
    const original=desc.value;
    originals.set(key,desc);
    Object.defineProperty(proto,key,{...desc,value:function(...args) {
      try {
        if(active && target(this)) {
          if(rows.length >= 10000) dropped++;
          else {
            const data=args[1];
            const view=ArrayBuffer.isView(data)?new Uint8Array(data.buffer,data.byteOffset,data.byteLength):new Uint8Array(data);
            rows.push({action:label,ms:performance.now(),method:key,reportId:args[0],length:view.length,hex:Array.from(view,x=>x.toString(16).padStart(2,'0')).join(' ')});
          }
        }
      } catch (_) { /* capture never prevents forwarding */ }
      return Reflect.apply(original,this,args);
    }});
  }
  Object.defineProperty(window,'a75Capture',{configurable:true,value:api});
  console.info('A75 observer ready. Start/stop around one ordinary official UI action.');
})();
