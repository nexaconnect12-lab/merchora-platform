'use client';

import {useState} from 'react';

type Shop={id:string;revision:number;name:string;branch:string;country:string;currency:string};
type Source={shopId:string;revision:number;supplierReference:string;notes:string};
export type View={name:string;draftRevision:number;shops:Shop[];source:Source|null};
export type Command=
  | {kind:'shop';data:Omit<Shop,'revision'> & {expectedRevision:number}}
  | {kind:'source';data:Omit<Source,'revision'> & {expectedRevision:number;draftRevision:number;shopRevision:number}};

export default function Sourcing({initial,save,countries,currencies,purchasePath}:{
  initial:View;save:(command:Command)=>Promise<number>;countries:string[];currencies:string[];purchasePath:string;
}){
  const [shops,setShops]=useState(initial.shops);
  const [source,setSource]=useState(initial.source);
  const [choice,setChoice]=useState(source?.shopId??'');
  const [editing,setEditing]=useState<Shop|null>(null);
  const [reference,setReference]=useState(source?.supplierReference??'');
  const [notes,setNotes]=useState(source?.notes??'');
  const [busy,setBusy]=useState(false);
  const [message,setMessage]=useState('');
  const [error,setError]=useState('');
  const selected=shops.find(s=>s.id===choice);
  const assigned=shops.find(s=>s.id===source?.shopId);
  const label=(s:Shop)=>[s.name,s.branch,s.country,s.currency].filter(Boolean).join(' · ');
  function edit(shop:Shop|null){
    setMessage('');
    setError('');
    setEditing(shop);
  }
  async function submit(command:Command){
    if(busy) return;
    setBusy(true);
    setMessage('');
    setError('');
    try {
      const status=await save(command);
      if(status!==200){
        setError(status===409?'A record changed or this shop already exists. Reload to review saved details.':
          status===400?'Check the fields and try again.':
          [401,403,404].includes(status)?'Access unavailable. Return to your store.':
          'Save could not be confirmed. Reload before retrying.');
        return;
      }
      const revision=command.data.expectedRevision+1;
      if(command.kind==='shop'){
        const {expectedRevision,...fields}=command.data;
        const updated={...fields,revision};
        setShops([...shops.filter(s=>s.id!==updated.id),updated]);
        setChoice(updated.id);
        setEditing(null);
        setMessage(expectedRevision?'Shared shop updated.':'Shop created. Save sourcing to link it to this draft.');
      }else{
        const {shopId,supplierReference,notes}=command.data;
        setSource({shopId,supplierReference,notes,revision});
        setMessage('Private sourcing saved.');
      }
    } catch {
      setError('Save could not be confirmed. Reload before retrying.');
    } finally { setBusy(false); }
  }
  return <section className="form-panel" style={{overflowWrap:'anywhere'}}>
    <h2>Source shop</h2>
    <p>{assigned?'Saved source · '+label(assigned):'No shop linked to this draft.'}</p>
    {assigned && !editing && !busy && choice===assigned.id && <p>
      <a className="text-link" href={purchasePath}>Manage purchase costs</a>
      {' · '}<a className="text-link" href={purchasePath.replace('/purchase?', '/availability?')}>Configure availability</a>
      {' · '}<a className="text-link" href={purchasePath.replace('/purchase?', '/documents?')}>Receipts and evidence</a>
      <span className="help"> · Save sourcing changes before opening.</span>
    </p>}
    {editing ? <form key={editing.id} onSubmit={event=>{
      event.preventDefault();
      const form=new FormData(event.currentTarget);
      const value=(key:string)=>String(form.get(key)??'').trim();
      void submit({kind:'shop',data:{id:editing.id,expectedRevision:editing.revision,
        name:value('name'),branch:value('branch'),country:value('country'),currency:value('currency')}});
    }}>
      <h3>{editing.revision?'Edit shared shop':'New shop'}</h3>
      <p className="help">Shop details are shared by every draft using this shop. Supplier references and notes stay with each draft.</p>
      <label className="field">Shop name<input required pattern=".*\S.*" name="name" maxLength={120} defaultValue={editing.name}/></label>
      <label className="field">Branch or outlet<input name="branch" maxLength={120} defaultValue={editing.branch}/></label>
      <label className="field">Source country<select required name="country" defaultValue={editing.country}>
        <option value="">Choose country</option>{countries.map(c=><option key={c}>{c}</option>)}
      </select></label>
      <label className="field">Source currency<select required name="currency" defaultValue={editing.currency}>
        <option value="">Choose currency</option>{currencies.map(c=><option key={c}>{c}</option>)}
      </select></label>
      <button disabled={busy}>{editing.revision?'Update shared shop':'Create shop'}</button>{' '}
      <button type="button" className="secondary" disabled={busy} onClick={()=>edit(null)}>Cancel</button>
    </form> : <>
      <label className="field">Choose source shop<select disabled={busy} style={{maxWidth:'100%'}} value={choice}
        onChange={e=>{setChoice(e.target.value);edit(null);}}>
        <option value="">Select a shop</option>
        {shops.map(s=><option key={s.id} value={s.id}>{label(s)}</option>)}
      </select></label>
      <button className="secondary" disabled={busy} onClick={()=>edit({id:crypto.randomUUID(),revision:0,name:'',branch:'',country:'',currency:''})}>Add shop</button>{' '}
      {selected && <button className="secondary" disabled={busy} onClick={()=>edit(selected)}>Edit shop</button>}
      <h3>Draft details</h3>
      {source && selected && source.shopId!==choice && <p>Saving will replace the linked shop. Check the reference and notes first.</p>}
      <label className="field">Supplier reference<input disabled={busy} value={reference} maxLength={120}
        onChange={e=>{setReference(e.target.value);setMessage('');}}/></label>
      <label className="field">Sourcing notes<textarea disabled={busy} value={notes} rows={4} maxLength={1000}
        onChange={e=>{setNotes(e.target.value);setMessage('');}}/></label>
      <button disabled={!selected || busy} onClick={()=>selected && submit({kind:'source',data:{
        shopId:selected.id,shopRevision:selected.revision,expectedRevision:source?.revision??0,
        draftRevision:initial.draftRevision,supplierReference:reference.trim(),notes:notes.trim()}})}>Save sourcing</button>
    </>}
    <p role="status">{busy?'Saving…':message}</p>
    {error && <p role="alert">{error} <a className="text-link" href="">Reload sourcing</a></p>}
  </section>;
}
