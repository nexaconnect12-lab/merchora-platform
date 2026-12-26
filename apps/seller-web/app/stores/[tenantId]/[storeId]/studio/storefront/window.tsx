'use client';
import {useEffect,useState} from 'react';
export type Option={id:string;size:string;color:string;currency:string;price:string;available:number|null};
export type Item={id:string;draftId:string;revision:number;listingRevision:number;title:string;description:string;
  category:string;brand:string;model:string;mode:string;photo:number;options:Option[]};
export type Shop={name:string;slug:string;items:Item[];more:boolean};
export default function Window({shop,studio,page,filters,scope}:{scope:string;filters:{q:string;category:string;mode:string;sort:string;product?:string};shop:Shop;studio:string;page:number}){
  const [saved,setSaved]=useState<string[]>([]);
  const [favorites,filter]=useState(false);
  const key='shop.'+scope;
  useEffect(()=>{
    try{
      const ids=JSON.parse(sessionStorage.getItem(key)??'[]');
      if(Array.isArray(ids)) setSaved(ids.filter(x=>typeof x==='string'));
    }catch{/* Tab storage is optional. */}
  },[key]);
  function toggle(id:string){
    const next=saved.includes(id)?saved.filter(v=>v!==id):[...saved,id];
    setSaved(next);
    try{sessionStorage.setItem(key,JSON.stringify(next));}catch{/* Keep in memory. */}
  }
  const visible=shop.items.filter(p=>!favorites||saved.includes(p.id));
  const [grid,layout]=useState(true);
  const {q,category,mode,sort,product}=filters;
  const browse=(n:number)=>'?'+new URLSearchParams({q,category,mode,sort,page:String(n)});
  return <section className="form-panel" style={{overflowWrap:'anywhere'}}>
    <h1>{shop.name}</h1><p>@{shop.slug} · Unpublished</p>
    <p>Preferences stay in this session and tab.</p>
    <button className="secondary" aria-pressed={saved.includes('follow')} onClick={()=>toggle('follow')}>{saved.includes('follow')?'Unfollow store':'Follow store'}</button>
    <form>
      <label className="field">Find products<input type="search" name="q" maxLength={120} defaultValue={q}/></label>
      <label className="field">Category<input name="category" maxLength={120} defaultValue={category}/></label>
      <label className="field">Availability<select name="mode" defaultValue={mode}>
        <option value="">All modes</option><option value="ready-stock">Ready stock</option>
        <option value="pre-order">Pre-order</option><option value="personal-shopper">Personal shopper</option>
      </select></label>
      <label className="field">Catalog order<select name="sort" defaultValue={sort}>
        <option value="asc">A–Z</option><option value="desc">Z–A</option>
      </select></label>
      <button>Find listings</button> <a href={studio+'/storefront'}>All products</a>
    </form>
    {product && <p>Private product link · requires store access</p>}
    <button className="secondary" onClick={()=>layout(!grid)}>{grid?'List view':'Grid view'}</button>
    <label><input type="checkbox" checked={favorites} onChange={e=>filter(e.target.checked)}/> Favorites on this page</label>
    {!visible.length && <p>No current approved store listings on this page.</p>}
    <div style={{display:'grid',gap:20,gridTemplateColumns:grid?'repeat(auto-fit,minmax(min(100%,210px),1fr))':'1fr'}}>
      {visible.map(p=><article key={p.id}>
        <img alt={p.title} loading="lazy" style={{width:'100%',maxHeight:360,objectFit:'contain'}}
          src={studio+'/preview?id='+p.draftId+'&version='+p.photo}/>
        <h2><a href={'?product='+p.id}>{p.title}</a></h2><p>{p.brand} · {p.category}</p><p>{p.mode}</p>
        <button className="secondary" aria-pressed={saved.includes(p.id)} onClick={()=>toggle(p.id)}>{saved.includes(p.id)?'Remove favorite':'Add favorite'}</button>
        <Details item={p}/>
      </article>)}
    </div>
    <nav>{page>1 && <a href={browse(page-1)}>Previous</a>} Page {page} {shop.more && <a href={browse(page+1)}>Next</a>}</nav>
  </section>;
}

function Details({item}:{item:Item}){
  const [choice,select]=useState(item.options[0].id);
  const variant=item.options.find(o=>o.id===choice)??item.options[0];
  return <>
    <p>{item.model}</p>
    <p style={{whiteSpace:'pre-line'}}>{item.description}</p>
    <label className="field">Choose variant<select value={variant.id} onChange={e=>select(e.target.value)}>
      {item.options.map(v=><option key={v.id} value={v.id}>{[v.size,v.color].filter(Boolean).join(' / ')||'Standard'}</option>)}
    </select></label>
    <strong>{variant.currency} {variant.price}</strong>
    <p>{variant.available===null?'Estimate · seller confirmation required':variant.available+' verified units'}</p>
  </>;
}
