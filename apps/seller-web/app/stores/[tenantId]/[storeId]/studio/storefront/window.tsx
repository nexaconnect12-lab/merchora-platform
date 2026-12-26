'use client';
import {useState} from 'react';
export type Option={id:string;size:string;color:string;currency:string;price:string;available:number|null};
export type Item={id:string;draftId:string;revision:number;listingRevision:number;title:string;description:string;
  category:string;brand:string;model:string;mode:string;photo:number;options:Option[]};
export type Shop={name:string;slug:string;items:Item[];more:boolean};
export default function Window({shop,studio,page,filters}:{filters:{q:string;category:string;mode:string;sort:string;product?:string};shop:Shop;studio:string;page:number}){
  const [grid,layout]=useState(true);
  const {q,category,mode,sort,product}=filters;
  const browse=(n:number)=>'?'+new URLSearchParams({q,category,mode,sort,page:String(n)});
  return <section className="form-panel" style={{overflowWrap:'anywhere'}}>
    <h1>{shop.name}</h1><p>@{shop.slug} · Unpublished</p>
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
    {!shop.items.length && <p>No current approved store listings on this page.</p>}
    <div style={{display:'grid',gap:20,gridTemplateColumns:grid?'repeat(auto-fit,minmax(min(100%,210px),1fr))':'1fr'}}>
      {shop.items.map(p=><article key={p.id}>
        <img alt={p.title} loading="lazy" style={{width:'100%',maxHeight:360,objectFit:'contain'}}
          src={studio+'/preview?id='+p.draftId+'&version='+p.photo}/>
        <h2><a href={'?product='+p.id}>{p.title}</a></h2><p>{p.brand} · {p.category}</p><p>{p.mode}</p>
      </article>)}
    </div>
    <nav>{page>1 && <a href={browse(page-1)}>Previous</a>} Page {page} {shop.more && <a href={browse(page+1)}>Next</a>}</nav>
  </section>;
}
