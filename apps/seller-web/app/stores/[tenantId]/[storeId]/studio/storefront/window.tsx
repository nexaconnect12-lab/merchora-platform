'use client';
import {useState} from 'react';
export type Option={id:string;size:string;color:string;currency:string;price:string;available:number|null};
export type Item={id:string;draftId:string;revision:number;listingRevision:number;title:string;description:string;
  category:string;brand:string;model:string;mode:string;photo:number;options:Option[]};
export type Shop={name:string;slug:string;items:Item[];more:boolean};
export default function Window({shop,studio,page}:{shop:Shop;studio:string;page:number}){
  const [grid,layout]=useState(true);
  return <section className="form-panel" style={{overflowWrap:'anywhere'}}>
    <h1>{shop.name}</h1><p>@{shop.slug} · Unpublished</p>
    <button className="secondary" onClick={()=>layout(!grid)}>{grid?'List view':'Grid view'}</button>
    {!shop.items.length && <p>No current approved store listings on this page.</p>}
    <div style={{display:'grid',gap:20,gridTemplateColumns:grid?'repeat(auto-fit,minmax(min(100%,210px),1fr))':'1fr'}}>
      {shop.items.map(p=><article key={p.id}>
        <img alt={p.title} loading="lazy" style={{width:'100%',maxHeight:360,objectFit:'contain'}}
          src={studio+'/preview?id='+p.draftId+'&version='+p.photo}/>
        <h2>{p.title}</h2><p>{p.brand} · {p.category}</p><p>{p.mode}</p>
      </article>)}
    </div>
    <nav>{page>1 && <a href={'?page='+(page-1)}>Previous</a>} Page {page} {shop.more && <a href={'?page='+(page+1)}>Next</a>}</nav>
  </section>;
}
