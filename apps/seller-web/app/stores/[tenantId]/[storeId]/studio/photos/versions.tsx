'use client';

import { useState } from 'react';
import PhotoEditor from './photo-editor';
import type { Edit } from '../../../../../../lib/photo-edit.ts';

export type Version = {number:number; revision:number; source:string; method:string;
  width:number; height:number; createdAt:string; edit:Edit|null};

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

export default function Versions({id,sources,primary,initial,create}:{
  id:string; sources:string[]; primary:number; initial:Version[];
  create:(source:string,operation:string,head:number,edit:Edit)=>Promise<Version|number>;
}) {
  const [source,setSource]=useState('');
  const [edit,setEdit]=useState<Edit>();
  const [history,setHistory]=useState(initial);
  const [selected,setSelected]=useState<Version>();
  const [busy,setBusy]=useState(false);
  const [empty,setEmpty]=useState(false);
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
    if (!edit || empty || busy || blocked) return;
    const operation=retry || crypto.randomUUID();
    setBusy(true);
    setMessage('Creating a private version…');
    const result=await create(source,operation,history[0]?.number ?? 0,edit).catch(()=>503);
    setBusy(false);
    if (typeof result!=='number') {
      setRetry('');
      setHistory([result,...history]);
      setSelected(result);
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
        {source && <PhotoEditor key={source} src={src} edit={edit} change={setEdit} onEmpty={setEmpty} locked={busy || !!retry || blocked}/>}
        {history.length>=50 ? <p>All 50 version slots are used.</p> :
          <button disabled={!edit || empty || busy || blocked} onClick={save}>{retry?'Retry save':'Create private version'}</button>}
        <p role="status">{message}</p>
        {(blocked || retry) && <button className="secondary" onClick={()=>location.reload()}>Reload history</button>}
      </>}
    </section>
    <section className="form-panel">
      <h2>Version history · {history.length}</h2>
      {!history.length && <p>Saved versions will appear here, newest first.</p>}
      {selected && <figure>
        <Picture key={selected.number} src={image(selected.number)} alt={'Version '+selected.number}/>
        <figcaption>Version {selected.number} · <a className="text-link" download={'version-'+selected.number+'.'+format}
          href={image(selected.number)}>Download {format.toUpperCase()}</a></figcaption>
      </figure>}
      <ol>{history.map(v=><li key={v.number}>
        <button className="secondary" aria-pressed={selected?.number===v.number} onClick={()=>setSelected(v)}>
          Version {v.number} · {label(v.source)}
        </button>
        <small>Draft v{v.revision} · {v.width} × {v.height} · {v.method}</small>
        {v.edit?.cutout && <small>Background {v.edit.cutout.background} · Tolerance {v.edit.cutout.tolerance}</small>}
        {v.edit?.enhance && <small>Brightness {v.edit.enhance.brightness} · Contrast {v.edit.enhance.contrast} · Saturation {v.edit.enhance.saturation} · Sharpening {v.edit.enhance.sharpen}</small>}
        {v.edit && <small>{v.edit.rotation}° · Crop {v.edit.width} × {v.edit.height} at ({v.edit.x}, {v.edit.y})</small>}
        <time dateTime={v.createdAt}>{new Date(v.createdAt).toUTCString()}</time>
      </li>)}</ol>
    </section>
  </div>;
}
