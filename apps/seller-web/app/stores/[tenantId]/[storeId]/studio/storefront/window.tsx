'use client';
import {Checkout,type Send} from './orders';
import {add,total,type Line} from '../../../../../../lib/cart.ts';
import {useEffect,useState} from 'react';
export type Option={id:string;size:string;color:string;currency:string;price:string;available:number|null};
export type Item={id:string;draftId:string;revision:number;listingRevision:number;title:string;description:string;
  category:string;brand:string;model:string;mode:string;photo:number;options:Option[]};
export type Shop={name:string;slug:string;items:Item[];more:boolean};
export default function Window({shop,studio,page,filters,scope,send}:{send:Send;scope:string;filters:{q:string;category:string;mode:string;sort:string;product?:string};shop:Shop;studio:string;page:number}){
  const cartKey='preview-cart.'+scope;
  const [cart,replace]=useState<Line[]>([]);
  const [notice,say]=useState('');
  useEffect(()=>{
    try{
      const lines=JSON.parse(sessionStorage.getItem(cartKey)??'[]');
      if(Array.isArray(lines) && lines.length<=10 && lines.every(l=>typeof l.title==='string' && typeof l.label==='string' &&
        typeof l.variant==='string' && typeof l.price==='string' && typeof l.currency==='string')){
        total(lines);replace(lines);
      }
    }catch{say('Saved cart unavailable.');}
  },[cartKey]);
  function change(lines:Line[]){
    replace(lines);say('');
    try{sessionStorage.setItem(cartKey,JSON.stringify(lines));}catch{say('Cart available on this page only.');}
  }
  function put(item:Item,option:Option){
    try{change(add(cart,item,option));say('Added to preview cart.');}
    catch(e){say((e as Error).message);}
  }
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
        <Details item={p} put={put}/>
      </article>)}
    </div>
    <aside aria-label="Preview cart">
      <h2>Preview cart ({cart.length})</h2>
      <p role="status">{notice}</p>
      {cart.map(l=><div key={l.variant}><p>{l.title} · {l.label} · {l.currency} {l.price}</p>
        <label className="field">Quantity<select value={l.quantity} onChange={e=>change(cart.map(v=>v===l?{...v,quantity:Number(e.target.value)}:v))}>
          {Array.from({length:Math.min(l.limit,99)},(_,i)=><option key={i}>{i+1}</option>)}</select></label>
        <button className="secondary" onClick={()=>change(cart.filter(v=>v!==l))}>Remove</button></div>)}
      {!!cart.length && <><h3>Estimated subtotal · {total(cart)}</h3>
        <p>Prices and quantities will be checked again. No stock is reserved.</p>
        <button onClick={()=>change([])}>Clear cart</button>
        <Checkout storage={cartKey} lines={cart} send={send} clear={()=>change([])}/></>}
    </aside>
    <nav>{page>1 && <a href={browse(page-1)}>Previous</a>} Page {page} {shop.more && <a href={browse(page+1)}>Next</a>}</nav>
  </section>;
}

function Details({item,put}:{item:Item;put:(p:Item,v:Option)=>void}){
  const [choice,select]=useState(item.options[0].id);
  const variant=item.options.find(o=>o.id===choice)??item.options[0];
  return <>
    <p>{item.model}</p>
    <p style={{whiteSpace:'pre-line'}}>{item.description}</p>
    <label className="field">Choose variant<select value={variant.id} onChange={e=>select(e.target.value)}>
      {item.options.map(v=><option key={v.id} value={v.id}>{[v.size,v.color].filter(Boolean).join(' / ')||'Standard'}</option>)}
    </select></label>
    <button disabled={variant.available===0} onClick={()=>put(item,variant)}>Add to cart</button>
    <strong>{variant.currency} {variant.price}</strong>
    <p>{variant.available===null?'Estimate · seller confirmation required':variant.available+' verified units'}</p>
  </>;
}
