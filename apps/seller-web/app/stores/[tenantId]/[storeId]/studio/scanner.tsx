'use client';

import { useEffect, useRef, useState } from 'react';
import type { Candidate } from '../../../../../lib/barcode.ts';

export default function Scanner({current,locked,onUse,review=false}:{
  review?:boolean;
  current:string; locked:boolean; onUse:(digits:string)=>void;
}) {
  const dialog = useRef<HTMLDialogElement>(null);
  const video = useRef<HTMLVideoElement>(null);
  const canvas = useRef<HTMLCanvasElement>(null);
  const stream = useRef<MediaStream|null>(null);
  const request = useRef(0);
  const [candidate,setCandidate] = useState<Candidate|null>(null);
  const [state,setState] = useState<'idle'|'busy'|'starting'|'camera'|'review'>('idle');
  const [message,setMessage] = useState('');

  function stop() {
    stream.current?.getTracks().forEach(track=>track.stop());
    stream.current = null;
    if (video.current) video.current.srcObject = null;
  }

  function reset() {
    request.current++;
    stop();
    if (canvas.current) canvas.current.width = 0;
    setCandidate(null);
    setMessage('');
    setState('idle');
  }

  useEffect(()=>{
    function leave() {
      if (dialog.current?.open) dialog.current.close();
      reset();
    }
    function visibility() { if (document.hidden && stream.current) leave(); }
    window.addEventListener('pagehide',leave);
    document.addEventListener('visibilitychange',visibility);
    return ()=>{
      window.removeEventListener('pagehide',leave);
      document.removeEventListener('visibilitychange',visibility);
      request.current++;
      stop();
    };
  },[]);

  async function startCamera() {
    reset();
    const ticket = request.current;
    setState('busy');
    try {
      const active = await navigator.mediaDevices.getUserMedia({
        audio:false,video:{facingMode:{ideal:'environment'},width:{ideal:1920}}
      });
      if (ticket !== request.current || document.hidden || !dialog.current?.open) {
        active.getTracks().forEach(track=>track.stop());
        if (ticket === request.current) reset();
        return;
      }
      stream.current = active;
      const track = active.getVideoTracks()[0];
      track.addEventListener('ended',()=>{
        if (stream.current !== active) return;
        reset();
        setMessage('Camera interrupted. Start again or choose a photo.');
      },{once:true});
      setState('starting');
      video.current!.srcObject = active;
      await video.current!.play();
      if (ticket !== request.current) return;
      setState('camera');
      // Continuous focus is optional. Keep the native default when unsupported.
      try {
        const caps = track.getCapabilities?.() as MediaTrackCapabilities & {focusMode?: string[]};
        if (caps?.focusMode?.includes('continuous')) {
          await track.applyConstraints({advanced:[{focusMode:'continuous'} as MediaTrackConstraintSet]});
        }
      } catch { /* A rejected focus preference must not block capture. */ }
    } catch (error) {
      if (ticket !== request.current) return;
      reset();
      setMessage(error instanceof DOMException && error.name==='NotAllowedError'
        ? 'Camera permission denied. Allow access in site settings and try again, or choose a photo.'
        : 'Camera unavailable. Use a secure connection or choose a photo.');
    }
  }

  async function scan(file?:File) {
    const ticket = ++request.current;
    setState('busy');
    setMessage('');
    setCandidate(null);
    let bitmap:ImageBitmap|undefined;
    try {
      if (file) {
        if (!['image/jpeg','image/png','image/webp'].includes(file.type) || file.size > 10_000_000) throw Error();
        bitmap = await createImageBitmap(file);
      }
      if (ticket !== request.current) return;
      const source = bitmap ?? video.current!;
      const width = bitmap?.width ?? video.current!.videoWidth;
      const height = bitmap?.height ?? video.current!.videoHeight;
      if (!width || !height || width*height > 24_000_000) throw Error();
      const scale = Math.min(1,1920/Math.max(width,height));
      const frame = canvas.current!;
      frame.width = Math.max(1,Math.round(width*scale));
      frame.height = Math.max(1,Math.round(height*scale));
      const ctx = frame.getContext('2d')!;
      ctx.fillStyle = 'white';
      ctx.fillRect(0,0,frame.width,frame.height);
      ctx.drawImage(source,0,0,frame.width,frame.height);
      stop();
      const {decodeBarcode} = await import('../../../../../lib/barcode.ts');
      if (ticket !== request.current) return;
      const result = decodeBarcode(ctx.getImageData(0,0,frame.width,frame.height));
      if (!result) {
        reset();
        setMessage('Could not identify a single valid barcode. Try another label or enter the digits manually. Unsupported QR content is ignored.');
        return;
      }
      setCandidate(result);
      setState('review');
    } catch {
      if (ticket !== request.current) return;
      reset();
      setMessage('Unable to read this image. Use a JPEG, PNG or WebP up to 10 MB and 24 megapixels.');
    } finally { bitmap?.close(); }
  }

  return <>
    <button type="button" className="secondary" disabled={locked}
      onClick={()=>{reset(); dialog.current?.showModal();}}>Scan barcode</button>
    <dialog ref={dialog} className="barcode-scan" aria-label="Scan barcode" onClose={reset}>
      <h3>Scan barcode</h3>
      <p>Center one EAN-8, UPC-A, EAN-13 or ITF-14 barcode, or a QR with GTIN digits or an exact id.gs1.org GTIN path. Links never open. The image stays on this device.</p>
      <video ref={video} muted playsInline hidden={state!=='camera' && state!=='starting'}/>
      <canvas ref={canvas} hidden={state!=='review'} aria-label="Scanned barcode image"/>
      {state==='busy' && <p role="status">Preparing scan…</p>}
      {state==='camera' && <>
        <p>Hold steady until the bars look sharp. Move farther away if needed.</p>
        <button type="button" onClick={()=>scan()}>Read frame</button>
      </>}
      {candidate && <>
        <p>Barcode detected · {candidate.format}</p>
        <strong>{candidate.digits}</strong>
        <p>Check digit matches. Compare the digits with the product label before confirming.</p>
        {current && <p>Current GTIN · {current}</p>}
        <p>{review?'Compare this code in identification review before changing the editor.':'This updates the editor. Save the draft separately to check for duplicates and keep the change.'}</p>
        <button type="button" onClick={()=>{onUse(candidate.digits); dialog.current?.close();}}>{review?'Add barcode to review':'Confirm and use GTIN'}</button>
      </>}
      {message && <p role="alert">{message}</p>}
      {state==='idle' ? <>
        <button type="button" onClick={startCamera}>Start camera</button>
        <label>Barcode photo<input type="file" accept="image/jpeg,image/png,image/webp" onChange={event=>{
          const file = event.target.files?.[0];
          event.target.value='';
          if (file) void scan(file);
        }}/></label>
      </> : state!=='busy' && <button type="button" className="secondary" onClick={reset}>Try again</button>}
      <button type="button" className="secondary" onClick={()=>{reset(); dialog.current?.close();}}>Cancel scan</button>
    </dialog>
  </>;
}
