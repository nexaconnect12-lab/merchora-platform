'use client';

import {useEffect,useState,type ReactNode} from 'react';

type StockPin={shopId:string;linkRevision:number;availabilityRevision:number};
export type Variant={id:string;revision:number;size:string;color:string;sku:string;archived:boolean;
  stock:{revision:number;quantity:number;countedAt:number}|null;verifiedQuantity:number};
export type Workspace={name:string;draftRevision:number;variants:Variant[];verification:StockPin|null;expiresAt:number|null};
export type Save=(action:'variant'|'stock',input:object)=>Promise<number>;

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
  const [expired,setExpired]=useState(false);
  useEffect(()=>{
    if(!view.verification||!view.expiresAt) return;
    const timer=setTimeout(()=>setExpired(true),Math.max(0,Math.min(86400000,view.expiresAt*1000-Date.now())));
    return ()=>clearTimeout(timer);
  },[view]);
  const verified=!!view.verification && !expired;
  return <section className="form-panel">
    <h2>Variants ({view.variants.length})</h2>
    <p>Verified units · {verified?view.variants.reduce((sum,v)=>sum+v.verifiedQuantity,0):0}</p>
    {!verified && <p className="help">Confirm purchase and ready stock under Manage sourcing → Configure availability before recording positive counts.</p>}
    <p>Use a unique seller SKU for each size and color combination. Leave both blank for a standard item. Archived variants reserve their SKUs.</p>
    <p className="help">Save one form at a time. A successful save reloads this workspace.</p>
    {view.variants.length<100 && <details><summary>New variant</summary><VariantEditor save={save}/></details>}
    {view.variants.map(v=><article key={v.id} style={{borderTop:'1px solid var(--line)',padding:'1rem 0'}}>
      <h3>{v.sku} · {[v.size,v.color].filter(Boolean).join(' / ')||'Standard'}{v.archived?' · Archived':''}</h3>
      <details><summary>Edit variant</summary><VariantEditor item={v} save={save}/></details>
      <p>Verified stock · {verified?v.verifiedQuantity:0} units</p>
      {v.stock && <p className="help">Last count · {v.stock.quantity} units · {new Date(v.stock.countedAt*1000).toISOString()}
        {v.stock.quantity>0 && (!verified||!v.verifiedQuantity)?' · Recheck and recount required':''}</p>}
      {!v.archived && <details><summary>Record physical count</summary>
        <Editor action="stock" label="Save stock count" save={save} build={f=>({id:v.id,variantRevision:v.revision,
          expectedRevision:v.stock?.revision??0,pin:view.verification,quantity:Number(f.get('units')),counted:f.has('counted')})}>
          <label className="field">Units on hand<input type="number" min="0" max={verified?1000000:0} step="1" required name="units"/></label>
          <label><input type="checkbox" required name="counted"/> I counted this exact variant. Replace its previous count.</label>
        </Editor>
      </details>}
    </article>)}
  </section>;
}
