'use client';

import ExportPanel,{type Inspect} from './export-panel';
import {useState} from 'react';
type Card={id:string;draftId:string;name:string;revision:number;archived:boolean;photo:number;skus:string[]};
export type Page={items:Card[];total:number;page:number;pageSize:number};
export type Query={page:number;search:string;photo:string;status:string;order:string};

export default function Catalog({initial,defaults,run,studio,inspect,scope}:{scope:string;inspect:Inspect;initial:Page;defaults:Query;studio:string;
  run:(action:'search'|'batch',input:object)=>Promise<Page|number>}){
  const [page,setPage]=useState(initial);
  const [query,setQuery]=useState(defaults);
  const [selected,setSelected]=useState<Card[]>([]);
  const [busy,setBusy]=useState(false);
  const [message,setMessage]=useState('');
  const [review,setReview]=useState(false);
  async function browse(next:Query,apply=false){
    setBusy(true);setMessage('');setReview(false);
    try{
      if(apply){
        const status=await run('batch',{items:selected.map(({id,revision})=>({id,revision})),
          archived:!selected[0].archived,confirmed:true});
        if(status!==200) throw Error();
        setSelected([]);setMessage('Catalog updated.');
      }
      const result=await run('search',next);
      if(typeof result==='number') throw Error();
      setQuery(next);setPage(result);
    }catch{
      setMessage('Request could not be confirmed. Reload to check access and saved revisions.');
      setPage({...initial,total:0,items:[]});setSelected([]);
    }finally{setBusy(false);}
  }
  return <section className="form-panel studio" style={{overflowWrap:'anywhere'}}>
    <form onSubmit={event=>{
      event.preventDefault();
      const f=new FormData(event.currentTarget);
      void browse({page:1,search:String(f.get('search')).trim(),status:String(f.get('status')),
        order:String(f.get('order')),photo:String(f.get('photo'))});
    }}>
      <fieldset disabled={busy}>
        <label className="field">Name or SKU<input type="search" name="search" maxLength={120}/></label>
        <label className="field">Catalog status<select name="status"><option value="active">Active</option>
          <option value="archived">Archived</option><option value="all">All</option></select></label>
        <label className="field">Approved photo<select name="photo"><option value="all">Any</option>
          <option value="with">With photo</option><option value="without">Without photo</option></select></label>
        <label className="field">Sort by name<select name="order"><option value="asc">A–Z</option><option value="desc">Z–A</option></select></label>
        <button>Search catalog</button>
      </fieldset>
    </form>
    <p role="status">{busy?'Loading…':message}</p>
    <h2>{page.total} products · {selected.length} selected</h2>
    {!busy && !review && selected.length>0 && <ExportPanel scope={scope} key={JSON.stringify(selected)} items={selected} studio={studio} inspect={inspect}/>}
    {selected.length>0 && <aside>
      {review?<><h3>Review selected products</h3>
        <ul>{selected.map(c=><li key={c.id}>{c.name} · {c.skus.join(', ')}</li>)}</ul>
        <button disabled={busy} onClick={()=>browse({...query,page:1},true)}>{selected[0].archived?'Confirm restore':'Confirm archive'}</button>
        <button className="secondary" onClick={()=>setReview(false)}>Cancel</button></>:
        <button disabled={busy} onClick={()=>setReview(true)}>Review selection</button>}
      <button disabled={busy} className="secondary" onClick={()=>{setSelected([]);setReview(false);}}>Clear selection</button>
      <p className="help">Select up to 50 products of the same status across pages. Archiving keeps drafts and product history private.</p>
    </aside>}
    {page.items.map(item=>{
      const picked=selected.some(c=>c.id===item.id);
      return <article key={item.id} style={{borderTop:'1px solid var(--line)',padding:'1rem 0'}}>
        <label><input type="checkbox" aria-label={'Select '+item.name} checked={picked}
          disabled={busy||review||(!picked&&(selected.length>=50||!!selected.length&&selected[0].archived!==item.archived))}
          onChange={()=>setSelected(picked?selected.filter(c=>c.id!==item.id):[...selected,item])}/> {item.name}</label>
        <p>{item.archived?'Archived':'Active'} · Revision {item.revision} · {item.photo?'Approved photo v'+item.photo:'No approved photo'}</p>
        <p>{item.skus.join(' · ')}</p>
        <a className="text-link" href={studio+'/products?draft='+item.draftId}>Open product</a>
      </article>;
    })}
    <button disabled={busy||page.page<=1} onClick={()=>browse({...query,page:page.page-1})}>Previous</button>
    {' Page '+page.page+' '}
    <button disabled={busy||page.page*page.pageSize>=page.total} onClick={()=>browse({...query,page:page.page+1})}>Next</button>
  </section>;
}
