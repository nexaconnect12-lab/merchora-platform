'use client';

import {useEffect,useRef,useState} from 'react';
import {labels,suggestFields,targets,reviewedText,type Target} from '../../../../../lib/label-text.ts';

type ReviewProps={
  review?:boolean;
  current:(key:Target)=>string; allowed:(key:Target)=>boolean; stage:(key:Target,value:string)=>void;
};

function Suggestions({raw,current,allowed,stage,close,review}:ReviewProps & {raw:string;close:()=>void}) {
  const [rows,setRows]=useState(()=>suggestFields(raw));
  const [sku,setSku]=useState<''|'sellerSku'|'manufacturerSku'>('');
  const choices=rows.map(row=>{
    const field=row.key==='sku'?sku:row.key;
    const checked=field && allowed(field) && reviewedText(field,row.text);
    return {...row,field,checked};
  });
  const approved=choices.filter(item=>item.approved && item.checked);
  if (!rows.length) return <p>No clear field suggestions. Review the text manually below.</p>;
  return <section className="label-suggestions">
    <h4>Suggested details</h4>
    <p>Compare each value with the photo. Approve only the edits you want. Confirmation on save is separate.</p>
    {choices.map(({field,key,text,approved,checked})=>{
      const locked=field && !allowed(field);
      function update(value:string,approve=false) {
        setRows(previous=>previous.map(row=>row.key===key?{key,text:value,approved:approve}:row));
      }
      return <div key={key}>
        {key==='sku' && <label>SKU type<select value={sku} onChange={e=>{
          setSku(e.target.value as typeof sku);update(text);
        }}>
          <option value="">Choose whose SKU</option>
          <option value="sellerSku" disabled={!allowed('sellerSku')}>Seller SKU</option>
          <option value="manufacturerSku" disabled={!allowed('manufacturerSku')}>Manufacturer SKU</option>
        </select></label>}
        <label>Suggested {labels[key]}<input value={text} disabled={!!locked}
          onChange={e=>update(e.target.value)}/></label>
        {field && <small>Current value · {current(field)||'Empty'}</small>}
        {locked ? <p>Confirmed · Locked</p> : <>
          {field && !checked && <p>Check the format and length before approving.</p>}
          <label className="fact-choice"><input type="checkbox" checked={approved} disabled={!checked}
            onChange={e=>update(text,e.target.checked)}/> Approve {labels[key]}</label>
        </>}
      </div>;
    })}
    <button type="button" disabled={!approved.length} onClick={()=>{
      for (const {field,checked} of approved) if (field && checked && allowed(field)) stage(field,checked);
      close();
    }}>{review?'Add approved to review':'Apply approved edits'} ({approved.length})</button>
  </section>;
}

export default function LabelReader({current,allowed,stage,review}:ReviewProps) {
  const dialog=useRef<HTMLDialogElement>(null);
  const canvas=useRef<HTMLCanvasElement>(null);
  const job=useRef<AbortController|null>(null);
  const [busy,setBusy]=useState(false);
  const [error,setError]=useState('');
  const [raw,setRaw]=useState('');
  const [text,setText]=useState('');
  const [target,setTarget]=useState<Target|''>('');
  const value=target && reviewedText(target,text);

  function clear() {
    job.current?.abort();
    job.current=null;
    if (canvas.current) canvas.current.width=0;
    setBusy(false); setRaw(''); setText(''); setTarget(''); setError('');
  }
  useEffect(()=>{
    function leave() { dialog.current?.close(); clear(); }
    window.addEventListener('pagehide',leave);
    return ()=>{ window.removeEventListener('pagehide',leave); job.current?.abort(); };
  },[]);

  async function read(file:File) {
    clear();
    if (!['image/png','image/jpeg','image/webp'].includes(file.type) || file.size>10_000_000) {
      setError('Choose a JPEG, PNG or WebP up to 10 MB.');
      return;
    }
    const controller=new AbortController();
    job.current=controller;
    setBusy(true);
    function fail() {
      if (job.current!==controller) return;
      clear();
      setError('No readable text. Try a closer, well-lit label or enter details manually.');
    }
    const timeout=setTimeout(fail,45000);
    controller.signal.addEventListener('abort',()=>clearTimeout(timeout));
    try {
      const bitmap=await createImageBitmap(file);
      const frame=canvas.current;
      try {
        if (!frame || controller.signal.aborted) return;
        if (bitmap.width*bitmap.height>24_000_000) throw Error();
        const scale=Math.min(1,2000/Math.max(bitmap.width,bitmap.height));
        frame.width=Math.max(1,Math.round(bitmap.width*scale));
        frame.height=Math.max(1,Math.round(bitmap.height*scale));
        const ctx=frame.getContext('2d')!;
        ctx.fillStyle='white';
        ctx.fillRect(0,0,frame.width,frame.height);
        ctx.drawImage(bitmap,0,0,frame.width,frame.height);
      } finally { bitmap.close(); }
      const {createWorker}=await import('tesseract.js');
      if (controller.signal.aborted) return;
      const base=location.origin+'/label-ocr';
      const worker=await createWorker('eng',1,{
        workerPath:base+'/worker.min.js',workerBlobURL:false,
        corePath:base+'/tesseract-core-lstm.wasm.js',langPath:base,
        cacheMethod:'none',errorHandler:fail
      });
      const stop=()=>{void worker.terminate();};
      if (controller.signal.aborted) { stop(); return; }
      controller.signal.addEventListener('abort',stop,{once:true});
      const result=await worker.recognize(frame);
      if (controller.signal.aborted) return;
      const label=result.data.text.trim();
      if (!label || label.length>8000) throw Error();
      setRaw(label); setText(label); setBusy(false);
    } catch { fail(); }
    finally {
      clearTimeout(timeout);
      controller.abort();
      if (job.current===controller) job.current=null;
    }
  }

  return <>
    <button type="button" className="secondary" onClick={()=>{clear();dialog.current?.showModal();}}>Read product label</button>
    <dialog className="barcode-scan" ref={dialog} aria-label="Read product label" onClose={clear}>
      <h3>Read product label</h3>
      <p>English · JPEG, PNG or WebP up to 10 MB and 24 megapixels. The photo stays on this device.</p>
      {!busy && !raw && <label>Label photo<input type="file" accept="image/jpeg,image/png,image/webp" onChange={e=>{
        const file=e.target.files?.[0]; e.target.value=''; if (file) void read(file);
      }}/></label>}
      {busy && <p role="status">Reading text on this device…</p>}
      {error && <p role="alert">{error}</p>}
      <canvas hidden={!raw} ref={canvas} aria-label="Product label preview"/>
      {raw && <>
        <Suggestions review={review} raw={raw} current={current} allowed={allowed} stage={stage}
          close={()=>{clear();dialog.current?.close();}}/>
        <h4>Manual review</h4>
        <p>Applying manual text discards any unapplied suggestions.</p>
        <p>Compare with the photo. Correct the text and keep only the part for one field. Confirmed details are locked.</p>
        <label>Extracted text<textarea rows={5} value={text} onChange={e=>setText(e.target.value)}/></label>
        <label>Destination<select value={target} onChange={e=>setTarget(e.target.value as Target|'')}>
          <option value="">Choose a field</option>
          {targets.map(key=><option key={key} value={key} disabled={!allowed(key)}>{labels[key]}</option>)}
        </select></label>
        {target && <p>Current value · {current(target)||'Empty'}</p>}
        {target && !value && <p role="alert">{target==='sellerSku' || target==='manufacturerSku'?'Use a valid SKU up to 64 characters.':target==='description'?'Use 1–2000 printable characters.':'Use one line of 1–120 printable characters.'}</p>}
        <p>{review?'Compare in identification review before changing the editor.':'Apply to the editor only. Check confirmation separately before saving.'}</p>
        <button type="button" disabled={!value || !target || !allowed(target)} onClick={()=>{
          if (value && target && allowed(target)) {stage(target,value);clear();dialog.current?.close();}
        }}>{review?'Add text to review':'Apply reviewed text'}</button>
        <button type="button" className="secondary" onClick={clear}>Try another label</button>
      </>}
      <button type="button" className="secondary" onClick={()=>{clear();dialog.current?.close();}}>Cancel label</button>
    </dialog>
  </>;
}
