'use client';

import { useState } from 'react';

export type Version = {number:number; revision:number; source:string; method:string;
  width:number; height:number; createdAt:string};

function label(source:string) {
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
  create:(source:string,operation:string,head:number)=>Promise<Version|number>;
}) {
  const [source,setSource]=useState('');
  const [loaded,setLoaded]=useState(false);
  const [history,setHistory]=useState(initial);
  const [selected,setSelected]=useState<Version>();
  const [busy,setBusy]=useState(false);
  const [retry,setRetry]=useState('');
  const [message,setMessage]=useState('');
  const [blocked,setBlocked]=useState(false);
  const src=source==='preview' ? 'preview?id='+id+'&size=preview' :
    'original?draft='+id+(source==='original'?'':'&angle='+(Number(source.slice(6))-1));
  const image=(n:number)=>'preview?id='+id+'&version='+n;

  async function save() {
    if (!loaded || busy || blocked) return;
    const operation=retry || crypto.randomUUID();
    setBusy(true);
    setMessage('Creating a private PNG…');
    const result=await create(source,operation,history[0]?.number ?? 0).catch(()=>503);
    setBusy(false);
    if (typeof result!=='number') {
      setRetry('');
      setHistory([result,...history]);
      setSelected(result);
      setMessage('Version '+result.number+' saved privately.');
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
      {!sources.length ? <p>Add a preview or private photo to the draft first.</p> : <>
        <label>Source photo
          <select value={source} disabled={busy || !!retry || blocked} onChange={e=>{
            setSource(e.target.value);setLoaded(false);setMessage('');
          }}>
            <option value="">Choose a saved photo</option>
            {sources.map(s=><option key={s} value={s}>{label(s)}{s==='angle-'+primary?' · Primary':''}</option>)}
          </select>
        </label>
        {source && <Picture key={source} src={src} alt={label(source)} ready={()=>setLoaded(true)}/>}
        <p>Fit within 1,024 × 1,024 pixels. Keeps proportions, removes metadata and never enlarges the image.</p>
        {history.length>=50 ? <p>All 50 version slots are used.</p> :
          <button disabled={!loaded || busy || blocked} onClick={save}>{retry?'Retry save':'Create private version'}</button>}
        <p role="status">{message}</p>
        {(blocked || retry) && <button className="secondary" onClick={()=>location.reload()}>Reload history</button>}
      </>}
    </section>
    <section className="form-panel">
      <h2>Version history · {history.length}</h2>
      {!history.length && <p>Saved versions will appear here, newest first.</p>}
      {selected && <figure>
        <Picture key={selected.number} src={image(selected.number)} alt={'Version '+selected.number}/>
        <figcaption>Version {selected.number} · <a className="text-link" download={'version-'+selected.number+'.png'}
          href={image(selected.number)}>Download PNG</a></figcaption>
      </figure>}
      <ol>{history.map(v=><li key={v.number}>
        <button className="secondary" aria-pressed={selected?.number===v.number} onClick={()=>setSelected(v)}>
          Version {v.number} · {label(v.source)}
        </button>
        <small>Draft v{v.revision} · {v.width} × {v.height} · {v.method}</small>
        <time dateTime={v.createdAt}>{new Date(v.createdAt).toUTCString()}</time>
      </li>)}</ol>
    </section>
  </div>;
}
