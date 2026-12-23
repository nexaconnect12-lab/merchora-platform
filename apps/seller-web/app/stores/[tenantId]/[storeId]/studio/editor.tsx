'use client';

import Extras,{type HistoryItem} from './extras';
import Readiness from './readiness';
import {identifierKey,type Conflicts} from '../../../../../lib/readiness.ts';
import Identification from './identification';
import LabelReader from './label-reader';
import {canStage,type Target} from '../../../../../lib/label-text.ts';
import Scanner from './scanner';
import { useEffect, useRef, useState } from 'react';

import { validGtin, identifierLabels, validSku, type DuplicateIdentifier, fields, detailIssue, factChanges, type Changes, type Facts } from '../../../../../lib/draft-facts.ts';

export type Draft = {
  recognition?:string|null; facts:Facts; history?:HistoryItem[];
  id:string; name:string; revision:number; confirmed:boolean; capture:string|null;
  suggestion:{value:string}|null; storageEnabled:boolean; originalBound:boolean; angleCount:number; primaryPhoto:number;
};
export type Save = {
  recognition?:string; nameOrigin?:string;
  changes:ReturnType<typeof factChanges>;
  expectedRevision:number; name:string; confirmName:boolean; replaceConfirmedName:boolean; capture:string|null;
};

async function preview(file: File) {
  if (!['image/jpeg','image/png','image/webp'].includes(file.type) || file.size > 10_000_000) throw Error();
  const bitmap = await createImageBitmap(file);
  try {
    const canvas = document.createElement('canvas');
    canvas.width = canvas.height = 256;
    const ctx = canvas.getContext('2d')!;
    ctx.fillStyle = 'white';
    ctx.fillRect(0,0,256,256);
    const scale = 256 / Math.max(bitmap.width,bitmap.height);
    const w = bitmap.width * scale, h = bitmap.height * scale;
    ctx.drawImage(bitmap,(256-w)/2,(256-h)/2,w,h);
    const pixels = ctx.getImageData(0,0,256,256).data;
    let bytes = '';
    for (let i=0; i<pixels.length; i+=4) bytes += String.fromCharCode(pixels[i],pixels[i+1],pixels[i+2]);
    return btoa(bytes);
  } finally { bitmap.close(); }
}

export default function Editor({ id, initial, save, originalToken }: {
  originalToken:string;
  id:string; initial:Draft|null; save:(input:Save)=>Promise<number|DuplicateIdentifier>;
}) {
  const facts = initial?.facts ?? {};
  const [edits,setEdits] = useState<Changes>({});
  const [recognition,setRecognition]=useState<string>();
  const [nameOrigin,setNameOrigin]=useState<string>();
  const [name,setName] = useState(initial?.name ?? '');
  const [capture,setCapture] = useState(initial?.capture ?? null);
  const [confirm,setConfirm] = useState(false);
  const [replace,setReplace] = useState(false);
  const [busy,setBusy] = useState(false);
  const [message,setMessage] = useState('');
  const [conflicts,setConflicts]=useState<Conflicts>({});
  const [saveWarning,setSaveWarning]=useState('');
  const [recover,setRecover] = useState(false);
  const canvas = useRef<HTMLCanvasElement>(null);
  const locked = initial?.confirmed && !replace;
  const allowed=(key:Target)=>canStage(key,facts,edits,!!initial?.confirmed || confirm);
  const link = '?draft=' + id;

  useEffect(() => {
    if (!canvas.current || !capture) return;
    const ctx = canvas.current.getContext('2d')!;
    const frame = ctx.createImageData(256,256);
    const bytes = atob(capture);
    for (let i=0,j=0; i<bytes.length; i+=3,j+=4) {
      frame.data[j] = bytes.charCodeAt(i);
      frame.data[j+1] = bytes.charCodeAt(i+1);
      frame.data[j+2] = bytes.charCodeAt(i+2);
      frame.data[j+3] = 255;
    }
    ctx.putImageData(frame,0,0);
  },[capture]);

  async function choose(file?:File) {
    if (!file) return;
    setBusy(true);
    setMessage('');
    try { setCapture(await preview(file)); }
    catch { setCapture(null); setMessage('Choose a readable JPEG, PNG or WebP up to 10 MB.'); }
    finally { setBusy(false); }
  }

  async function submit() {
    setRecover(false);
    const issue=detailIssue(facts,edits);
    if(issue) {setMessage(issue);return;}
    const gtin = edits.gtin?.value.trim();
    if (gtin && !validGtin(gtin)) {
      setMessage('Check the barcode digits and final check digit before saving.');
      return;
    }
    for (const key of ['sellerSku','manufacturerSku'] as const) {
      if (!validSku(edits[key]?.value ?? '')) {
        setMessage(identifierLabels[key]+' must begin with a letter or digit. Use up to 64 letters A–Z, digits, dots, hyphens, underscores or slashes.');
        return;
      }
    }
    setBusy(true);
    const status = await save({name, recognition, nameOrigin, changes:factChanges(facts,edits), expectedRevision:initial?.revision ?? 0, confirmName:confirm,
      replaceConfirmedName:replace, capture:initial?.capture ? null : capture}).catch(() => 503);
    if (typeof status === 'string') {
      setBusy(false);
      setConflicts(previous=>({...previous,[status]:identifierKey({initial,edits},status)}));
      setMessage(identifierLabels[status]+' is already used by another draft in this store. Your edits are still here.');
      return;
    }
    if (status === 200) { window.location.assign(link); return; }
    if ([401,403,404].includes(status)) { window.location.replace('/'); return; }
    setBusy(false);
    setSaveWarning(status===400?'Server validation failed. Check your entries before retrying.':
      status===409?'Revision conflict. Compare with the saved version.':'Save outcome unknown. Check the saved version.');
    if (status === 400) { setMessage('Check the product details and photo.'); return; }
    setRecover(true);
    setMessage(status === 409 ? 'Save blocked. Compare your edits with the current draft.' :
      'Save unconfirmed. Check this draft before retrying. Your edits are still here.');
  }

  return <section className="form-panel studio">
    <fieldset disabled={busy}>
      <legend>{initial ? 'Saved revision ' + initial.revision : 'Draft details'}</legend>
      {!initial?.capture && <>
        <p>Optional photo · Choose JPEG, PNG or WebP up to 10 MB. Save private draft to attach a permanent 256 × 256 preview. The original stays on your device.</p>
        <label>Camera<input type="file" accept="image/*" capture="environment" onChange={e=>{void choose(e.target.files?.[0]); e.target.value='';}}/></label>
        <label>Photo library<input type="file" accept="image/jpeg,image/png,image/webp" onChange={e=>{void choose(e.target.files?.[0]); e.target.value='';}}/></label>
      </>}
      {capture && <canvas width="256" height="256" ref={canvas} aria-label="Private capture preview"/>}
      {capture && !initial?.capture && <button className="secondary" onClick={()=>setCapture(null)}>Remove preview</button>}
      {initial?.suggestion && <p>Mock color suggestion · {initial.suggestion.value} (center pixel only)</p>}
      <div className="field"><label htmlFor="product-name">Product name{locked ? ' · Confirmed' : ''}</label>
        <input id="product-name" maxLength={120} value={name} readOnly={!!locked}
          onChange={e=>{setName(e.target.value); setNameOrigin(undefined); setConfirm(false);}}/></div>
      {initial?.confirmed && <label><input type="checkbox" checked={replace} onChange={e=>{
        setReplace(e.target.checked); setName(initial.name); setNameOrigin(undefined); setConfirm(false);
      }}/> Allow replacing my confirmed name on save</label>}
      {!locked && <label><input type="checkbox" checked={confirm} onChange={e=>setConfirm(e.target.checked)}/> Confirm this product name</label>}
      {(recognition || initial?.recognition) && <p>Last local recognition · {recognition??initial?.recognition}
        {recognition?' · Pending save':' · Saved'}. Use identification review to retry with new evidence.</p>}
      <Identification capture={capture} saved={key=>key==='name'?initial?.name ?? '':facts[key]?.value ?? ''}
        current={key=>key==='name'?name:edits[key]?.value ?? facts[key]?.value ?? ''}
        allowed={key=>key==='gtin'?facts.gtin?.source!=='UserConfirmed' && !edits.gtin?.confirm:allowed(key)}
        apply={(selected,sources,outcome)=>{
          if(outcome) setRecognition(outcome);
          const origin=(field:string,value:string)=>sources[field+'|'+value]??(field==='gtin'?'Barcode':'OCR');
          if (selected.name) { setName(selected.name); setNameOrigin(origin('name',selected.name)); }
          const next={...edits};
          for (const field of fields) {
            const value=selected[field];
            if (value) next[field]={value,origin:origin(field,value),confirm:false,replaceConfirmed:false};
          }
          setEdits(next);
        }}/>
      <LabelReader allowed={allowed} current={key=>key==='name'?name:edits[key]?.value ?? facts[key]?.value ?? ''}
        stage={(key,value)=>{
          if (!allowed(key)) return;
          if (key==='name') {setName(value);setNameOrigin('OCR');}
          else setEdits(previous=>({...previous,[key]:{value,origin:'OCR',confirm:false,replaceConfirmed:false}}));
        }}/>
      <div className="draft-facts">
        <h2>Product details</h2>
        <p>Optional · Confirm only details you have checked. Clearing a field removes its saved value on save.</p>
        {fields.map(field=>{
          const sku = field === 'sellerSku' || field === 'manufacturerSku';
          const title = field === 'gtin' ? 'Barcode (GTIN)' : sku ? identifierLabels[field] : field[0].toUpperCase()+field.slice(1);
          const label = field === 'gtin' ? 'GTIN' : sku ? title : field;
          const saved = facts[field];
          const confirmed = saved?.source === 'UserConfirmed';
          const original = {value:saved?.value ?? '', confirm:false, replaceConfirmed:false};
          const edit = edits[field] ?? original;
          const readOnly = confirmed && !edit.replaceConfirmed;
          const props = {
            id:'fact-'+field, value:edit.value, readOnly, maxLength:sku ? 64 : field === 'description' ? 2000 : 120,
            onChange:(event:React.ChangeEvent<HTMLInputElement|HTMLTextAreaElement>)=>
              setEdits({...edits,[field]:{...edit,value:event.target.value,origin:undefined,confirm:false}})
          };
          return <div className="field" key={field}>
            {field === 'sellerSku' && <>
              <h3>Product identification</h3>
              <p>Each SKU must be unique within its type in this store, even before confirmation. Case is ignored. Use up to 64 letters A–Z, digits, dots, hyphens, underscores or slashes. Start with a letter or digit.</p>
            </>}
            <label htmlFor={props.id}>{title}</label>
            {field === 'description' ? <textarea {...props} rows={5}/> : <input {...props} {...(field === 'gtin' ? {inputMode:'numeric' as const,'aria-describedby':'gtin-help',autoComplete:'off'} : {})}/>}
            {field === 'gtin' && <small id="gtin-help" aria-live="polite">
              {!edit.value.trim() ? 'Enter 8, 12, 13 or 14 digits including the check digit. Keep leading zeros.' :
                validGtin(edit.value.trim()) ? `GTIN-${edit.value.trim().length} · Check digit matches. Verify the product before confirming.` :
                'Invalid GTIN. Check the length, digits and final check digit.'}
            </small>}
            {field === 'gtin' && <Scanner current={edit.value} locked={readOnly}
              onUse={value=>setEdits({...edits,gtin:{...edit,value,origin:'Barcode',confirm:true}})}/>}
            <small>{confirmed ? 'Saved · Seller confirmed' : saved ? 'Saved · Seller entered' : 'Not saved'}</small>
            {confirmed && <label className="fact-choice">
              <input type="checkbox" checked={edit.replaceConfirmed}
                onChange={event=>setEdits({...edits,[field]:{...original,replaceConfirmed:event.target.checked}})}/>
              Allow replacing or clearing confirmed {label}
            </label>}
            {!readOnly && <label className="fact-choice">
              <input type="checkbox" checked={edit.confirm} disabled={!edit.value.trim() || (field === 'gtin' && !validGtin(edit.value.trim()))}
                onChange={event=>setEdits({...edits,[field]:{...edit,confirm:event.target.checked}})}/>
              Confirm {label} on save
            </label>}
          </div>;
        })}
      </div>
      <Extras facts={facts} edits={edits} setEdits={setEdits} history={initial?.history}/>
      <Readiness initial={initial} name={name} edits={edits} confirm={confirm} conflicts={conflicts} saveWarning={saveWarning}/>
      <button disabled={!name.trim()} onClick={submit}>Save private draft</button>
    </fieldset>
    {initial && initial.angleCount>0 && <section>
      <h3>Private quick capture photos</h3>
      <p>Download original files with their metadata.</p>
      <ol>{Array.from({length:initial.angleCount},(_,i)=><li key={i}>
        <a className="text-link" href={'studio/original?draft='+id+'&angle='+i}>Download angle {i+1}</a>{i===initial.primaryPhoto && <strong> · Primary</strong>}
      </li>)}</ol>
    </section>}
    {initial && (initial.storageEnabled ?
      <Original draft={initial} token={originalToken}/> :
      <p>Original storage is unavailable. Keep the original on your device.</p>)}
    <p role="status">{busy ? 'Working…' : message}</p>
    {recover && <a className="text-link" href={link} target="_blank" rel="noopener">Check saved version in a new tab</a>}
  </section>;
}

function Original({draft,token}:{draft:Draft; token:string}) {
  const [bound,setBound] = useState(draft.originalBound);
  const [file,setFile] = useState<File>();
  const [busy,setBusy] = useState(false);
  const [message,setMessage] = useState('');
  const url = 'studio/original?draft=' + draft.id;

  async function attach() {
    if (!file || busy) return;
    if (file.size < 1 || file.size > 10_000_000) { setMessage('Choose a file up to 10 MB.'); return; }
    setBusy(true);
    const response = await fetch(url,{method:'PUT',body:file,redirect:'error',
      headers:{'X-CSRF':token,'X-Draft-Revision':String(draft.revision),'Content-Type':file.type}}).catch(()=>null);
    setBusy(false);
    if (response?.status === 204) {
      setBound(true);
      setMessage('Private original saved.');
    } else if (response && [401,403,404].includes(response.status)) window.location.replace('/');
    else if (response?.status === 409) setMessage('Draft changed or another file is bound. Reopen this draft before retrying.');
    else if (response && [400,413,415].includes(response.status)) setMessage('Use a valid still JPEG, PNG or WebP up to 10 MB and 16 megapixels.');
    else setMessage('Save unconfirmed. Retry with exactly the same file.');
  }
  return <section>
    <h2 id="original">Private original</h2>
    {bound && <a className="text-link" download href={url}>Download original</a>}
    <p>{bound ? 'Only the identical file can be retried if delivery was interrupted.' :
      'Save one permanent original, including any embedded location data. This leaves the preview and product name unchanged.'}</p>
    <label>Original photo<input type="file" disabled={busy} accept="image/jpeg,image/png,image/webp"
      onChange={e=>{setFile(e.target.files?.[0]); setMessage('');}}/></label>
    <button disabled={!file || busy} onClick={attach}>{busy ? 'Saving…' : bound ? 'Retry identical original' : 'Save original'}</button>
    <p role="status">{message}</p>
  </section>;
}
