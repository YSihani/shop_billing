// Camera barcode scan using the browser's BarcodeDetector. Needs HTTPS or localhost.
// Returns the code, null if cancelled, or "ERR:unsupported" / "ERR:denied".
window.shopScan = {
  scan: () => new Promise(async res => {
    if (!('BarcodeDetector' in window) || !navigator.mediaDevices) { res('ERR:unsupported'); return; }
    let st;
    try { st = await navigator.mediaDevices.getUserMedia({ video: { facingMode: 'environment' } }); }
    catch { res('ERR:denied'); return; }
    const o = document.createElement('div');
    o.className = 'scan-overlay';
    o.innerHTML = '<div class="scan-box"><h2>Point at the barcode</h2><video playsinline muted></video><button class="s">Cancel</button></div>';
    document.body.appendChild(o);
    const v = o.querySelector('video'); v.srcObject = st; await v.play();
    const det = new BarcodeDetector(); let on = true;
    const end = r => { on = false; st.getTracks().forEach(t => t.stop()); o.remove(); res(r); };
    o.querySelector('button').onclick = () => end(null);
    while (on) {
      try { const r = await det.detect(v); if (r.length) { end(r[0].rawValue); return; } } catch { }
      await new Promise(r => setTimeout(r, 250));
    }
  })
};
