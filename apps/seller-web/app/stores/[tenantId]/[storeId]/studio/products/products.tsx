'use client';

import {useState,type ReactNode} from 'react';

export type Variant={id:string;revision:number;size:string;color:string;sku:string;archived:boolean};
export type Workspace={name:string;draftRevision:number;variants:Variant[]};
export type Save=(action:'variant',input:object)=>Promise<number>;

export function Editor({save,action,build,children,label,conflict}:{
  save:Save;action:Parameters<Save>[0];build:(data:FormData)=>object;children:ReactNode;label:string;conflict?:string;
}){
  const [busy,setBusy]=useState(false);
  const [error,setError]=useState('');
  return <form className="studio" onSubmit={async event=>{
    event.preventDefault();
    if(busy) return;
    const data=new FormData(event.currentTarget);
    setBusy(true);setError('');
    let status=503;
    try{status=await save(action,build(data));}catch{/* Reconcile by reload. */}
    if(status===200){location.reload();return;}
    setBusy(false);
    setError(status===409?(conflict??'The saved information changed. Reload to review.'):
      status===400?'Check the values and confirmations.':
      [401,403,404].includes(status)?'Access unavailable. Return to the store.':
      'Save could not be confirmed. Reload before retrying.');
  }}>
    <fieldset disabled={busy}>{children}<button>{busy?'Saving…':label}</button></fieldset>
    {error && <p role="alert">{error} <a className="text-link" href="">Reload</a></p>}
  </form>;
}

function VariantEditor({save,item}:{save:Save;item?:Variant}){
  return <Editor action="variant" save={save} label={item?'Save variant':'Add variant'}
    conflict="Check for an existing combination or seller SKU, a stale revision or the 100 variant limit."
    build={data=>({id:item?.id??crypto.randomUUID(),expectedRevision:item?.revision??0,
      size:String(data.get('size')).trim(),color:String(data.get('color')).trim(),sku:String(data.get('sku')).trim(),
      archived:data.has('archived')})}>
    <label className="field">Size<input name="size" maxLength={48} defaultValue={item?.size}/></label>
    <label className="field">Color<input name="color" maxLength={48} defaultValue={item?.color}/></label>
    <label className="field">Variant SKU<input name="sku" required maxLength={64} defaultValue={item?.sku}/></label>
    {item && <label><input name="archived" type="checkbox" defaultChecked={item.archived}/> Archived</label>}
  </Editor>;
}

export default function Products({view,save}:{view:Workspace;save:Save}){
  return <section className="form-panel">
    <h2>Variants ({view.variants.length})</h2>
    <p>Use a unique seller SKU for each size and color combination. Leave both blank for a standard item. Archived variants reserve their SKUs.</p>
    <p className="help">Save one form at a time. A successful save reloads this workspace.</p>
    {view.variants.length<100 && <details><summary>New variant</summary><VariantEditor save={save}/></details>}
    {view.variants.map(v=><article key={v.id} style={{borderTop:'1px solid var(--line)',padding:'1rem 0'}}>
      <h3>{v.sku} · {[v.size,v.color].filter(Boolean).join(' / ')||'Standard'}{v.archived?' · Archived':''}</h3>
      <details><summary>Edit variant</summary><VariantEditor item={v} save={save}/></details>
    </article>)}
  </section>;
}
