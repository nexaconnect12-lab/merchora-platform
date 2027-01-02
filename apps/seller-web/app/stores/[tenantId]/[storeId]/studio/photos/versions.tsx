'use client';

import { useState } from 'react';
import PhotoEditor from './photo-editor';
import type { Edit } from '../../../../../../lib/photo-edit.ts';

export type Approval={number:number;revision:number;approvedAt:string;byYou:boolean};
export type Review={canApprove:boolean;history:Approval[]};

export type Version = {number:number; revision:number; source:string; method:string;
  width:number; height:number; byteCount:number; createdAt:string; edit:Edit|null};

function label(source:string) {
  if (source.startsWith('version-')) return 'Saved version '+source.slice(8);
  if (source==='preview') return 'Gallery preview';
  if (source==='original') return 'Private original';
  return 'Angle '+source.slice(6);
}

function Picture({src,alt,ready}:{src:string;alt:string;ready?:()=>void}) {
  const [failed,setFailed]=useState(false);
  return failed ? <p role="alert">Photo unavailable. Check access and storage, then reload.</p> :
    <img src={src} alt={alt} onLoad={ready} onError={()=>setFailed(true)}/>;
}

export default function Versions({id,sources,primary,initial,create,review,approve,restore}:{
  restore:(number:number,head:number,operation:string,confirmed:boolean)=>Promise<Version|number>;
  review:Review;
  approve:(number:number,head:number,operation:string,confirmed:boolean)=>Promise<Approval|number>;
  id:string; sources:string[]; primary:number; initial:Version[];
  create:(source:string,operation:string,head:number,edit:Edit)=>Promise<Version|number>;
}) {
  const [source,setSource]=useState('');
  const [edit,setEdit]=useState<Edit>();
  const [history,setHistory]=useState(initial);
  const [selected,setSelected]=useState<Version>();
  const [approvals,setApprovals]=useState(review.history);
  const [compare,setCompare]=useState(0);
  const [ready,setReady]=useState(false);
  const [confirmed,setConfirmed]=useState(false);
  const [pending,setPending]=useState('');
  const [restoring,setRestoring]=useState(false);
  const [restoreConfirmed,setRestoreConfirmed]=useState(false);
  const [restoreRetry,setRestoreRetry]=useState('');
  const [notice,setNotice]=useState('');
  const approved=(n:number)=>approvals.some(a=>a.number===n);
  function selectVersion(v:Version){
    if(selected?.number!==v.number) setReady(false);
    setSelected(v);
    setRestoring(false);
    setRestoreConfirmed(false);
    setCompare(0);
    setConfirmed(false);
    setNotice('');
  }
  async function confirmRestore(){
    if(!selected || !restoring || !restoreConfirmed || !ready || busy || blocked || pending || retry) return;
    const head=history[0].number;
    if(selected.number>=head || head>=50) return;
    const operation=restoreRetry || crypto.randomUUID();
    setBusy(true);
    setNotice('Restoring private image…');
    const result=await restore(selected.number,head,operation,restoreConfirmed).catch(()=>503);
    setBusy(false);
    if(typeof result!=='number'){
      setRestoreRetry('');
      setHistory([result,...history]);
      selectVersion(result);
      setMessage('');
      setNotice('Restored version '+selected.number+' as version '+result.number+'. The new copy is unapproved.');
    }else if(result>=500 || result===429){
      setRestoreRetry(operation);
      setNotice('Restoration unconfirmed. Retry this operation or reload history to check for the copy.');
    }else{
      setRestoreRetry('');
      setBlocked(true);
      setNotice(result===409?'The draft or versions changed. Reload history before restoring.':'Restoration unavailable. Reload to check access.');
    }
  }
  async function confirmApproval(){
    if(!selected || !ready || !confirmed || busy || blocked || retry || !review.canApprove || approved(selected.number)) return;
    const operation=pending || crypto.randomUUID();
    setBusy(true);
    setNotice('Recording private approval…');
    const result=await approve(selected.number,history[0].number,operation,confirmed).catch(()=>503);
    setBusy(false);
    if(typeof result!=='number'){
      setPending('');
      setConfirmed(false);
      setApprovals([result,...approvals]);
      setNotice('Version '+result.number+' approved privately.');
    }else if(result>=500 || result===429){
      setPending(operation);
      setNotice('Approval unconfirmed. Retry this approval or reload history.');
    }else{
      setPending('');
      setBlocked(true);
      setNotice(result===409?'Review changed. Reload history before approving.':'Approval unavailable. Reload to check access.');
    }
  }
  const [busy,setBusy]=useState(false);
  const [readyEdit,setReadyEdit]=useState<Edit>();
  const [retry,setRetry]=useState('');
  const [message,setMessage]=useState('');
  const [blocked,setBlocked]=useState(false);
  const image=(n:number)=>'preview?id='+id+'&version='+n;
  const choices=[...sources,...history.map(v=>'version-'+v.number)];
  const src=source.startsWith('version-') ? image(Number(source.slice(8))) :
    source==='preview' ? 'preview?id='+id+'&size=preview' :
    'original?draft='+id+(source==='original'?'':'&angle='+(Number(source.slice(6))-1));
  const format=selected?.edit?.format ?? 'png';

  async function save() {
    if (!edit || readyEdit!==edit || busy || blocked || pending || restoring) return;
    const operation=retry || crypto.randomUUID();
    setBusy(true);
    setMessage('Creating a private version…');
    const result=await create(source,operation,history[0]?.number ?? 0,edit).catch(()=>503);
    setBusy(false);
    if (typeof result!=='number') {
      setRetry('');
      setHistory([result,...history]);
      selectVersion(result);
      setMessage('Version '+result.number+' saved privately.');
    } else if (result===400 && edit.cutout) {
      setRetry('');
      setMessage('Could not render this cutout. Check the crop and reduce tolerance before saving again.');
    } else if (result>=500 || result===429) {
      setRetry(operation);
      setMessage('Save unconfirmed. Retry the same request or reload to check history.');
    } else {
      setBlocked(true);
      setMessage(result===409?'The draft or history changed. Reload before creating another version.':
        'Source unavailable or access changed. Reload to check the saved draft.');
    }
  }

  return <div className="photo-workspace">
    <section className="form-panel">
      <h2>Create a version</h2>
      {!choices.length ? <p>Add a preview or private photo to the draft first.</p> : <>
        <label>Source photo
          <select value={source} disabled={busy || !!retry || blocked} onChange={e=>{
            setSource(e.target.value);setEdit(undefined);setMessage('');
          }}>
            <option value="">Choose a saved photo</option>
            {choices.map(s=><option key={s} value={s}>{label(s)}{s==='angle-'+primary?' · Primary':''}</option>)}
          </select>
        </label>
        {source && <PhotoEditor key={source} src={src} edit={edit} change={setEdit} onReady={setReadyEdit} locked={busy || !!retry || blocked}/>}
        {history.length>=50 ? <p>All 50 version slots are used.</p> :
          <button disabled={!edit || readyEdit!==edit || busy || blocked || !!pending || restoring} onClick={save}>{retry?'Retry save':'Create private version'}</button>}
        <p role="status">{message}</p>
        {(blocked || retry) && <button className="secondary" onClick={()=>location.reload()}>Reload history</button>}
      </>}
    </section>
    <section className="form-panel">
      <h2>Version history · {history.length}</h2>
      {!history.length && <p>Saved versions will appear here, newest first.</p>}
      {selected && <>
        {history.length>1 && <label>Compare with
          <select disabled={busy || !!pending || !!restoreRetry} value={compare} onChange={e=>{setCompare(+e.target.value);setConfirmed(false);setRestoreConfirmed(false);}}>
            <option value={0}>No comparison</option>
            {history.filter(v=>v.number!==selected.number).map(v=>
              <option key={v.number} value={v.number}>Version {v.number}{approved(v.number)?' · Approved':''}</option>)}
          </select>
        </label>}
        <div className={compare?'photo-grid':''}>
        <figure>
        <Picture key={selected.number} src={image(selected.number)} alt={'Version '+selected.number} ready={()=>setReady(true)}/>
        <figcaption>Version {selected.number} · <a className="text-link" download={'version-'+selected.number+'.'+format}
          href={image(selected.number)}>Download {format.toUpperCase()}</a></figcaption>
        </figure>
        {!!compare && <figure>
          <Picture key={compare} src={image(compare)} alt={'Comparison version '+compare}/>
          <figcaption>Reference · Version {compare}</figcaption>
        </figure>}
        </div>
        {selected.number<history[0].number && history.length<50 && !restoring &&
          <button className="secondary" disabled={!ready || busy || blocked || !!pending || !!retry}
            onClick={()=>{setRestoring(true);setConfirmed(false);setNotice('');}}>Restore version {selected.number}</button>}
        {restoring?<fieldset disabled={busy || blocked || !ready}>
          <legend>Restore version {selected.number} as version {history[0].number+1}</legend>
          <p>This creates an exact private copy. Previous images and approvals stay in history. The copy needs its own approval and does not change the Gallery preview.</p>
          <label className="photo-confirm"><input type="checkbox" disabled={!!restoreRetry} checked={restoreConfirmed}
            onChange={e=>setRestoreConfirmed(e.target.checked)}/>I want to restore version {selected.number} as a new copy.</label>
          <button disabled={!restoreConfirmed} onClick={confirmRestore}>{restoreRetry?'Retry restoration':'Confirm restoration'}</button>
          {restoreRetry?<button className="secondary" onClick={()=>location.reload()}>Reload restoration history</button>:
            <button className="secondary" onClick={()=>{setRestoring(false);setRestoreConfirmed(false);}}>Cancel restoration</button>}
        </fieldset>:approved(selected.number)?<p>Approved privately</p>:!review.canApprove?<p>Product approval permission required.</p>:
          <fieldset disabled={!ready || busy || blocked || !!retry}>
            <legend>Private review · Version {selected.number}</legend>
            <p>Approval is permanent for this version. Other approvals and the Gallery preview stay unchanged. Nothing is published.</p>
            <label className="photo-confirm"><input type="checkbox" disabled={!!pending} checked={confirmed}
              onChange={e=>setConfirmed(e.target.checked)}/>I reviewed version {selected.number} and confirm it represents the product.</label>
            <button disabled={!confirmed} onClick={confirmApproval}>{pending?'Retry approval':'Approve version '+selected.number}</button>
          </fieldset>}
        <p role="status">{notice}</p>
        {!!pending && <button className="secondary" onClick={()=>location.reload()}>Reload approval history</button>}
      </>}
      <ol>{history.map(v=><li key={v.number}>
        <button className="secondary" disabled={busy || !!pending || !!restoreRetry || blocked} aria-pressed={selected?.number===v.number} onClick={()=>selectVersion(v)}>
          <img className="version-thumb" loading="lazy" decoding="async" alt="" src={image(v.number)+'&size=thumbnail'}
            onError={e=>{e.currentTarget.style.display='none';}}/>
          Version {v.number} · {v.method==='restore-v1'?'Restored from version '+v.source.slice(8):label(v.source)}{approved(v.number)?' · Approved':''}
        </button>
        <small>Draft v{v.revision} · {v.width} × {v.height} · {v.method}</small>
        <small>{v.byteCount} bytes · {!v.edit || v.edit.format==='png'?'Lossless PNG':
          v.edit.format.toUpperCase()+' quality '+(v.edit.quality??90)}</small>
        {v.edit?.cutout && <small>Background {v.edit.cutout.background} · Tolerance {v.edit.cutout.tolerance}</small>}
        {v.edit?.enhance && <small>Brightness {v.edit.enhance.brightness} · Contrast {v.edit.enhance.contrast} · Saturation {v.edit.enhance.saturation} · Sharpening {v.edit.enhance.sharpen}</small>}
        {v.edit && <small>{v.edit.rotation}° · Crop {v.edit.width} × {v.edit.height} at ({v.edit.x}, {v.edit.y})</small>}
        <time dateTime={v.createdAt}>{new Date(v.createdAt).toUTCString()}</time>
      </li>)}</ol>
      <h3>Approval history</h3>
      {!approvals.length && <p>No approved versions yet.</p>}
      <ol>{approvals.map(a=><li key={a.number}>
        <strong>Version {a.number} · Draft v{a.revision}</strong>
        <small>Approved by {a.byYou?'you':'another approver'}</small>
        <time dateTime={a.approvedAt}>{new Date(a.approvedAt).toUTCString()}</time>
      </li>)}</ol>
    </section>
  </div>;
}
