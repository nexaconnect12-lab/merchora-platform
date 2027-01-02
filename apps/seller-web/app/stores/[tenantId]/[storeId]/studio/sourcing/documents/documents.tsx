'use client';

import {useState} from 'react';

const kinds={receipt:'Receipt',supporting:'Supporting document',authenticity:'Authenticity evidence'};
type Kind=keyof typeof kinds;
type Item={id:string;kind:Kind;type:string;length:number;added:string;archived:boolean;delivered:boolean;revision:number};
export type View={name:string;draftRevision:number;sourceRevision:number;enabled:boolean;items:Item[];
  shop:{id:string;revision:number;name:string;branch:string;country:string}};

export default function Documents({view,csrf,archive,filePath}:{
  view:View;csrf:string;filePath:string;archive:(id:string,revision:number,archived:boolean)=>Promise<number>;
}){
  const [kind,setKind]=useState<Kind>('receipt');
  const [retry,setRetry]=useState<Item|null>(null);
  const [file,setFile]=useState<File>();
  const [pending,setPending]=useState('');
  const [confirm,setConfirm]=useState('');
  const [busy,setBusy]=useState(false);
  const [error,setError]=useState('');
  const valid=file && file.size>=12 && file.size<=10_000_000 &&
    ['image/png','image/jpeg','image/webp','application/pdf'].includes(file.type) &&
    (!retry || (retry.type===file.type && retry.length===file.size));
  function choose(item:Item|null){
    setFile(undefined);setRetry(item);setPending('');setConfirm('');setError('');
    if(item) setKind(item.kind);
  }
  async function perform(action:()=>Promise<number>){
    if(busy) return;
    setBusy(true);setError('');
    let status=503;
    try{status=await action();}catch{ /* A retry must keep the same file ID. */ }
    if(status===200 || status===204){location.reload();return;}
    setBusy(false);
    setError(status===409?'The source or file changed, the file already exists, or the limit was reached. Reload and check archived files.':
      [400,413,415].includes(status)?'Invalid or unsupported file. Choose a supported scan or photo.':
      [401,403,404].includes(status)?'Access unavailable. Return to sourcing.':
      'Result uncertain. Reload to check the list or retry the same file.');
  }
  async function upload(){
    if(!file || !valid || busy) return;
    const id=retry?.id || pending || crypto.randomUUID();
    setPending(id);
    await perform(async()=> (await fetch(filePath+id,{method:'PUT',body:file,redirect:'error',headers:{
      'Content-Type':file.type,'X-Csrf':csrf,'X-Shop-Id':view.shop.id,'X-Document-Kind':kind,
      'X-Shop-Revision':String(view.shop.revision),'X-Source-Revision':String(view.sourceRevision),
      'X-Draft-Revision':String(view.draftRevision)
    }})).status);
  }
  return <section className="form-panel">
    <h2>Receipts and evidence</h2>
    {view.enabled ? <>
      <p className="help">JPEG, PNG, WebP or a simple PDF with a classic cross-reference table. Up to 10 MB per file and 100 files per source, including archived files. Remove unnecessary personal details before upload.</p>
      <label className="field">Document type<select disabled={busy||!!retry} value={kind}
        onChange={e=>{setKind(e.target.value as Kind);setPending('');}}>
        {Object.entries(kinds).map(([key,title])=><option value={key} key={key}>{title}</option>)}
      </select></label>
      {retry && <p>Choose the identical file for the pending {kinds[retry.kind].toLowerCase()}.</p>}
      <label className="field">Evidence file<input type="file" disabled={busy} key={retry?.id??'new'}
        accept="image/png,image/jpeg,image/webp,application/pdf" style={{maxWidth:'100%'}}
        onChange={e=>{setFile(e.target.files?.[0]);setPending('');setError('');}}/></label>
      {file && !valid && <p role="alert">Check file size, type and the pending upload.</p>}
      <button disabled={busy||!valid} onClick={upload}>{pending||retry?'Retry identical file':'Upload private file'}</button>{' '}
      {retry && <button className="secondary" disabled={busy} onClick={()=>choose(null)}>Cancel retry</button>}
    </> : <p>Private file storage is unavailable.</p>}
    <p role="status">{busy?'Saving…':''}</p>
    {error && <p role="alert">{error} <a className="text-link" href="">Reload documents</a></p>}
    <p className="help">Archive hides downloads and retains the file. Restore to access it again. Files are not scanned for malware. Open only trusted files.</p>
    {[false,true].map(archived=>{
      const items=view.items.filter(i=>i.archived===archived).sort((a,b)=>b.added.localeCompare(a.added));
      return <section key={String(archived)}>
        <h3>{archived?'Archived':'Current'} ({items.length})</h3>
        {items.map(item=><article key={item.id} style={{borderTop:'1px solid var(--line)',padding:'1rem 0'}}>
          <strong>{kinds[item.kind]} · {item.delivered?'Saved':'Pending'}</strong>
          <p className="help">{item.added.slice(0,19).replace('T',' ')} UTC · {item.type} · {item.length} bytes</p>
          {!archived && view.enabled && (item.delivered?
            <a className="text-link" href={filePath+item.id} download>Download {kinds[item.kind].toLowerCase()}</a>:
            <button disabled={busy} onClick={()=>choose(item)}>Resume upload</button>)}{' '}
          {confirm===item.id ? <>
            <button disabled={busy} onClick={()=>perform(()=>archive(item.id,item.revision,!archived))}>
              {archived?'Confirm restore':'Confirm archive'}</button>{' '}
            <button className="secondary" disabled={busy} onClick={()=>setConfirm('')}>Cancel</button>
          </> : <button className="secondary" disabled={busy} onClick={()=>setConfirm(item.id)}>{archived?'Restore':'Archive'}</button>}
        </article>)}
      </section>;
    })}
  </section>;
}
