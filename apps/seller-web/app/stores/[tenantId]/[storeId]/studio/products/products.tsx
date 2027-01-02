'use client';

import {useEffect,useState,type ReactNode} from 'react';

import {Supply} from './supply';

type Listing={channel:string;revision:number;status:string;binding:string;blocker:string|null;stale:boolean;
  preview:{title:string;description:string;photo:number;mode:string;options:{size:string;color:string;currency:string;price:string}[]}};
type StockPin={shopId:string;linkRevision:number;availabilityRevision:number};
type Quote={channel:string;currency:string;priceRevision:number;revision:number;rate:string;override:string;converted:string;selling:string;profit:string};
type Movement={revision:number;at:string;actor:string;sku:string;order:string|null;action:string;
  units:number;before:number;after:number;damageDelta:number;grade:string;note:string};
type Lot={order:string;quantity:number;uninspected:number;pending:number;damaged:number;sameCount:boolean;canApprove:boolean};
export type Variant={id:string;revision:number;size:string;color:string;sku:string;archived:boolean;quotes:Quote[];
  returns?:Lot[];stock:{campaign?:{coupon:string;percent:number;ends:string;listingRevision:number}|null;purchases?:{receipts?:{reference:string;units:number}[];name:string;reference:string;ordered:number;received:number;outstanding:number;closed:boolean}[];reorderAt?:number|null;movements?:Movement[];damaged?:number;revision:number;quantity:number;countedAt:number;dispatched?:number}|null;verifiedQuantity:number;
  allocated:number;available:number;shortage:number;
  priceCurrent:boolean;price:{revision:number;inputs:Record<string,string>;result:Record<string,string>}|null};
export type Workspace={canApproveStock?:boolean;supplier?:{name:string}|null;name:string;draftRevision:number;variants:Variant[];verification:StockPin|null;expiresAt:number|null;currencies:string[];
  listings:{canApprove:boolean;channels:Listing[]}|null;
  conversion:{ready:boolean;variantRevision:number;approvedPhoto:number;product:null|{id:string;name:string;revision:number;archived:boolean;
    snapshot:{draftRevision:number;variantRevision:number;approvedPhoto:number;attributes:Record<string,string>;variants:Variant[]}}};
  cost:{currency:string;cost:string;shopId:string;shopRevision:number;linkRevision:number;purchaseRevision:number}|null};
export type Save=(action:'variant'|'stock'|'promotion'|'supply'|'returns'|'price'|'quote'|'convert'|'listing',input:object)=>Promise<number>;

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

export function AvailabilityNotice({expiresAt}:{expiresAt:number}){
  const [now,setNow]=useState(()=>Date.now());
  useEffect(()=>{
    const refresh=()=>setNow(Date.now());
    const timer=setInterval(refresh,15000);
    window.addEventListener('focus',refresh);
    return ()=>{clearInterval(timer);window.removeEventListener('focus',refresh)};
  },[]);
  const remaining=expiresAt*1000-now;
  return <p role="status">{remaining<=0?'Availability expired':remaining<=3600000?'Availability expires within an hour':'Availability check expires'} · {new Date(expiresAt*1000).toISOString()}
    {remaining<=3600000 && ' · Verify the source again, then recount each variant before selling.'}</p>;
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
    {view.expiresAt!=null && <AvailabilityNotice expiresAt={view.expiresAt}/>}
    <Master view={view} save={save}/>
    {view.listings && !view.conversion.product?.archived && <Listings view={view} save={save}/>}
    <h2>Variants ({view.variants.length})</h2>
    {!view.cost && <p className="help">Link a shop and save a purchase cost to enable pricing.</p>}
    <p>Verified units · {verified?view.variants.reduce((sum,v)=>sum+v.verifiedQuantity,0):0}</p>
    {!verified && <p className="help">Confirm purchase and ready stock under Manage sourcing → Configure availability before recording positive counts.</p>}
    <p>Use a unique seller SKU for each size and color combination. Leave both blank for a standard item. Archived variants reserve their SKUs.</p>
    <p className="help">Save one form at a time. A successful save reloads this workspace.</p>
    {view.variants.length<100 && <details><summary>New variant</summary><VariantEditor save={save}/></details>}
    {view.variants.map(v=><article key={v.id} style={{borderTop:'1px solid var(--line)',padding:'1rem 0'}}>
      <h3>{v.sku} · {[v.size,v.color].filter(Boolean).join(' / ')||'Standard'}{v.archived?' · Archived':''}</h3>
      <details><summary>Edit variant</summary><VariantEditor item={v} save={save}/></details>
      <p>Verified stock · {verified?v.verifiedQuantity:0} units</p>
      <p>Allocated · {v.allocated} · Available · {verified?v.available:0}</p>
      {(verified?v.shortage:v.allocated)>0 && <p role="alert">Shortage · {verified?v.shortage:v.allocated} units. Verify stock before fulfilment.</p>}
      {v.stock && <p className="help">On hand · {v.stock.quantity} units · Net dispatched since count · {v.stock.dispatched??0} · {new Date(v.stock.countedAt*1000).toISOString()}
        {v.stock.quantity>0 && (!verified||!v.verifiedQuantity)?' · Recheck and recount required':''}</p>}
      {v.stock && !v.archived && <Supply view={view} item={v} save={save} verified={verified}/>}
      {v.stock && <Inventory item={v} save={save} verified={verified}/>}
      {!v.archived && <details><summary>Record physical count</summary>
        <Editor action="stock" label="Save stock count" save={save} build={f=>({id:v.id,variantRevision:v.revision,
          expectedRevision:v.stock?.revision??0,pin:view.verification,quantity:Number(f.get('units')),counted:f.has('counted')})}>
          <label className="field">Units on hand<input type="number" min="0" max={verified?1000000:0} step="1" required name="units"/></label>
          <label><input type="checkbox" required name="counted"/> I counted this exact variant. Only sellable units are included. Exclude damaged goods and returns awaiting restock. Replace its previous count.</label>
        </Editor>
      </details>}
      {!v.archived && <Price variant={v} view={view} save={save}/>}
      {v.priceCurrent && <Quotes item={v} currencies={view.currencies} save={save}/>}
    </article>)}
  </section>;
}

function Price({variant:v,view,save}:{variant:Variant;view:Workspace;save:Save}){
  const cost=view.cost;
  const fields={shipping:'Shipping',handling:'Handling',packaging:'Packaging',tax:'Tax per unit',promotion:'Promotional cost',
    feePercent:'Selling fee (%)',targetPercent:'Target (%)',override:'Manual selling price (optional)'};
  const price=v.price;
  const result=price?.result;
  const values=v.priceCurrent?price?.inputs:undefined;
  return <>
    {result && <section aria-label="Pricing result">
      <h4>{v.priceCurrent?'Private price':'Stale price · recalculate'} · {result.currency} {result.selling}</h4>
      <p>Unit cost {result.unitCost} · Suggested {result.suggested} · Fee {result.fee}</p>
      <p>Profit {result.profit} · Margin {result.marginPercent}% · Markup {result.markupPercent===null?'—':result.markupPercent+'%'}</p>
    </section>}
    {cost && <details><summary>Calculate selling price</summary>
      <p>Purchase cost · {cost.currency} {cost.cost}. Enter all expenses per unit in {cost.currency}.</p>
      <Editor action="price" label="Calculate and save price" save={save}
        build={data=>({id:v.id,variantRevision:v.revision,expectedRevision:price?.revision??0,pin:cost,inputs:Object.fromEntries(data)})}>
        <label className="field">Target basis<select name="basis" defaultValue={values?.basis??'margin'}>
          <option value="margin">Profit margin</option><option value="markup">Markup on cost</option>
        </select></label>
        {Object.entries(fields).map(([key,title])=><label className="field" key={key}>{title}
          <input name={key} inputMode="decimal" maxLength={15} required={key!=='override'}
            defaultValue={values?.[key]??(key==='override'?'':'0')}/></label>)}
        <p className="help">Enter fixed tax amounts and your actual fee rate. Margin plus fees must be below 100%. An override may result in a loss.</p>
      </Editor>
    </details>}
  </>;
}

function Quotes({item,currencies,save}:{item:Variant;currencies:string[];save:Save}){
  const [channel,setChannel]=useState('store');
  const price=item.price!;
  const previous=item.quotes.find(q=>q.channel===channel);
  const current=previous?.priceRevision===price.revision?previous:undefined;
  const source=price.result.currency;
  return <details><summary>Store and channel prices</summary>
    {item.quotes.map(q=><p key={q.channel}>{q.channel} · {q.currency} {q.selling}
      {q.priceRevision===price.revision?' · Converted '+q.converted+' · Profit '+q.profit:' · Recalculate'}</p>)}
    <label className="field">Destination<select value={channel} onChange={e=>setChannel(e.target.value)}>
      <option value="store">This store</option><option value="shopee">Shopee</option>
      <option value="lazada">Lazada</option><option value="tiktok">TikTok Shop</option>
    </select></label>
    <Editor key={channel} action="quote" label="Save private channel price" save={save}
      conflict="Check the rate and saved price. Use 1 for the same currency. Reload if the base price changed."
      build={data=>({id:item.id,priceRevision:price.revision,expectedRevision:previous?.revision??0,channel,...Object.fromEntries(data)})}>
      <label className="field">Destination currency<select name="currency" defaultValue={current?.currency??source}
        onChange={e=>{const form=e.target.form!; (form.elements.namedItem('rate') as HTMLInputElement).value=e.target.value===source?'1':'';
          (form.elements.namedItem('override') as HTMLInputElement).value='';}}>
        {currencies.map(c=><option key={c}>{c}</option>)}</select></label>
      <label className="field">Destination units per 1 {source}<input required inputMode="decimal" name="rate" defaultValue={current?.rate??'1'}/></label>
      <label className="field">Destination price override<input inputMode="decimal" name="override" defaultValue={current?.override??''}/></label>
      <p className="help">Enter your own rate with up to eight decimal places. Profit uses the base fee percentage. No external integration.</p>
    </Editor>
  </details>;
}

function Master({view,save}:{view:Workspace;save:Save}){
  const {product,ready,variantRevision,approvedPhoto}=view.conversion;
  const saved=product?.snapshot;
  const current=saved && saved.draftRevision===view.draftRevision && saved.variantRevision===variantRevision &&
    saved.approvedPhoto===approvedPhoto;
  return <section>
    <h2>Private catalog</h2>
    {product && saved && <details>
      <summary>{product.name} · Revision {product.revision} · {current?'Current':'Review changes'}</summary>
      <dl>{Object.entries(saved.attributes).map(([name,value])=><div key={name}><dt>{name}</dt><dd>{value}</dd></div>)}</dl>
      <p>Saved variants · {saved.variants.map(v=>v.sku).join(', ')}</p>
      <p>Approved photo · {saved.approvedPhoto||'None'}</p>
    </details>}
    {product?.archived?<p>Archived · Restore this product in the private catalog to edit it.</p>:!ready?<p>Confirm all required draft details and add an active variant first.</p>:!current &&
      <Editor save={save} action="convert" label={product?'Refresh private product':'Create private product'}
        build={f=>({expectedRevision:product?.revision??0,variantRevision,approvedPhoto,confirmed:f.has('review')})}>
        <p>Draft revision {view.draftRevision} · {view.variants.filter(v=>!v.archived).length} active variants ·
          {approvedPhoto?' Approved photo v'+approvedPhoto:' No approved photo'}</p>
        <label><input type="checkbox" name="review" required/> I reviewed the confirmed facts, variants and photo selection.</label>
      </Editor>}
  </section>;
}

function Listings({view,save}:{view:Workspace;save:Save}){
  const panel=view.listings!;
  const [channel,setChannel]=useState('store');
  const item=panel.channels.find(c=>c.channel===channel)!;
  const preview=item.preview;
  const names:Record<string,string>={store:'This store',shopee:'Shopee',lazada:'Lazada',tiktok:'TikTok Shop'};
  const actions:Record<string,string>={submit:'Submit for private review',approve:'Approve privately',reject:'Reject listing',archive:'Archive listing'};
  const allowed:string[]=[];
  if(item.status==='Draft'&&!item.blocker) allowed.push('submit');
  if(item.status==='Pending review'&&panel.canApprove){
    if(!item.blocker) allowed.push('approve');
    allowed.push('reject');
  }
  if(item.revision && item.status!=='Archived') allowed.push('archive');
  const binding={productRevision:view.conversion.product!.revision,channel,expectedRevision:item.revision,binding:item.binding};
  return <section>
    <h2>Private listings</h2>
    <p>Publication is disabled. Approval stays private.</p>
    <label className="field">Listing destination<select value={channel} onChange={e=>setChannel(e.target.value)}>
      {panel.channels.map(c=><option key={c.channel} value={c.channel}>{names[c.channel]}</option>)}
    </select></label>
    <div key={channel}>
      <h3>{item.status} · Revision {item.revision}</h3>
      {item.blocker && <p>{item.blocker}</p>}
      {item.stale && <p>Review the latest details and save a fresh draft before submitting.</p>}
      <article aria-label="Listing preview">
        <strong>{preview.title}</strong>
        <p>{preview.description}</p>
        <p>{preview.mode} · {preview.photo?'Approved photo v'+preview.photo:'No approved photo'}</p>
        {preview.options.map((o,index)=><p key={index}>{[o.size,o.color].filter(Boolean).join(' / ')||'Standard'} ·
          {o.price?' '+o.currency+' '+o.price:' Price required'}</p>)}
      </article>
      <details><summary>Edit listing draft</summary>
        <Editor action="listing" label="Save listing draft" save={save}
          build={data=>({...binding,action:'save',title:String(data.get('title')).trim(),
            description:String(data.get('description')).trim(),confirmed:data.has('review')})}>
          <label className="field">Listing title<input required name="title" maxLength={120} defaultValue={preview.title}/></label>
          <label className="field">Listing description<textarea required name="description" maxLength={2000} defaultValue={preview.description}/></label>
          <label><input required name="review" type="checkbox"/> Save as a private draft and reset any approval.</label>
        </Editor>
      </details>
      {allowed.map(action=><details key={action}><summary>{actions[action]}</summary>
        <Editor action="listing" label={'Confirm · '+actions[action]} save={save}
          build={data=>({...binding,action,title:preview.title,description:preview.description,confirmed:data.has('review')})}>
          <label><input required name="review" type="checkbox"/> I reviewed this revision for {names[channel]}.</label>
        </Editor>
      </details>)}
    </div>
  </section>;
}

export function Inventory({item,save,verified}:{item:Variant;save:Save;verified:boolean}){
  const stock=item.stock!;
  return <>
    <p>Damaged · {stock.damaged??0} units held outside sellable stock</p>
    {item.returns?.map(lot=>{
      function form(action:string,label:string,max:number){
        return <details><summary>{label}</summary>
          <Editor save={save} action="returns" label={label}
            conflict="Check the latest count, return balance and source verification before retrying."
            build={f=>({id:item.id,order:lot.order,variantRevision:item.revision,expectedRevision:stock.revision,
              action,units:Number(f.get('units')),grade:f.get('grade')??'',note:String(f.get('note')).trim(),confirmed:f.has('confirmed')})}>
            {action==='inspect' && <label className="field">Condition<select name="grade" required defaultValue="">
              <option value="" disabled>Select grade</option><option value="like-new">Like new</option>
              <option value="good">Good</option><option value="damaged">Damaged · quarantine</option>
            </select></label>}
            <label className="field">Units (up to {max})<input name="units" type="number" min={1} max={max} defaultValue={1} required/></label>
            <label className="field">Inspection notes or reason<input name="note" maxLength={240} required/></label>
            <label><input type="checkbox" required name="confirmed"/> {action==='reconcile'?
              'I verified these units are already included in the sellable count. No units will be added.':
              action==='write-off'?'I confirm permanent removal from damaged stock.':
              action==='restock'?'I approve adding these inspected units to sellable stock.':
              'I inspected these units and verified the grade. This does not restock them.'}</label>
          </Editor>
        </details>;
      }
      return <section key={lot.order} id={'return-'+lot.order+'-'+item.id} style={{overflowWrap:'anywhere'}}>
        <h4>Return · {lot.order}</h4>
        <p>{lot.quantity} received · {lot.uninspected} awaiting inspection · {lot.pending} awaiting approval · {lot.damaged} damaged</p>
        {lot.uninspected>0 && form('inspect','Record inspection',lot.uninspected)}
        {!lot.canApprove && (lot.pending+lot.damaged)>0 && <p>A product approver must resolve these units.</p>}
        {lot.canApprove && lot.pending>0 && (lot.sameCount?
          verified && !item.archived?form('restock','Approve restock',lot.pending):<p>Restore the variant and verify availability first.</p>:
          <><p>Shipment predates the current count or movement history. Verify the physical count and correct it if needed before reconciling.</p>
            {form('reconcile','Confirm already counted',lot.pending)}</>)}
        {lot.canApprove && lot.damaged>0 && form('write-off','Write off damaged units',lot.damaged)}
      </section>;
    })}
    <details><summary>Inventory movement history ({stock.movements?.length??0})</summary>
      <ol style={{overflowWrap:'anywhere'}}>{stock.movements?.slice().reverse().map(m=><li key={m.revision}>
        <strong>#{m.revision} · {m.sku} · {m.action} {m.grade} × {m.units}</strong>
        <p>Stock {m.before} → {m.after} · Damaged change {m.damageDelta}</p>
        {m.order && <p>Order {m.order}</p>}{m.note && <p>{m.note}</p>}
        <small>{m.at} · Seller {m.actor}</small>
      </li>)}</ol>
    </details>
  </>;
}
