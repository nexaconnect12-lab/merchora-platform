'use client';
import {defaults,labels,mapped,names,worksheet,type Mapping} from '../../../../../../lib/marketplace.ts';
import {edges,formatPhoto} from '../../../../../../lib/export-image.ts';
import {useEffect,useRef,useState} from 'react';
import {strToU8,zipSync} from 'fflate';
import {channels} from '../../../../../../lib/export-channels.ts';
import type {Channel,Review,Picked} from '../../../../../../lib/export.ts';

export type Inspect=(items:Picked[],channel:Channel)=>Promise<Review>;
export default function ExportPanel({items,studio,inspect,scope}:{scope:string;items:Picked[];studio:string;inspect:Inspect}){
  const historyKey='merchora.export.'+scope;
  const [log,record]=useState<string[]>([]);
  const mounted=useRef(true);
  useEffect(()=>{
    mounted.current=true;
    try{
      const rows=JSON.parse(sessionStorage.getItem(historyKey)??'[]');
      if(Array.isArray(rows)) record(rows.filter(x=>typeof x==='string').slice(0,20));
    }catch{/* Storage can be unavailable in private tabs. */}
    return ()=>{mounted.current=false;};
  },[historyKey]);
  function note(id:string){
    const rows=[id+' · '+names[channel]+' · '+items.length+' product(s) · '+new Date().toISOString(),
      ...log.filter(row=>!row.startsWith(id))].slice(0,20);
    record(rows);
    try{sessionStorage.setItem(historyKey,JSON.stringify(rows));}catch{/* In-memory only. */}
  }
  const [channel,choose]=useState<Channel>('store');
  const [review,set]=useState<Review>();
  const [maps,update]=useState<Mapping[]>([]);
  const [busy,lock]=useState(false);
  const [message,say]=useState('');
  async function run(download=false){
    if(download){
      try{review?.products.forEach((p,i)=>mapped(p,maps[i]));}
      catch(e){say((e as Error).message);return;}
    }
    lock(true);say('');
    try{
      const picks=items.map(({id,draftId,revision})=>({id,draftId,revision}));
      const result=await inspect(picks,channel);
      set(result);
      if(!download || result.errors.length){update(result.products.map(defaults));return;}
      if(!review || result.pin!==review.pin) throw Error();
      const mappings=result.products.map((p,i)=>mapped(p,maps[i]));
      const files:Record<string,Uint8Array>={};
      const pictures:{image:string;dimensions:Omit<Awaited<ReturnType<typeof formatPhoto>>,'bytes'|'extension'>}[]=[];
      for(const [i,p] of result.products.entries()){
        const response=await fetch(studio+'/preview?id='+picks[i].draftId+'&version='+p.photo,{cache:'no-store',redirect:'error'});
        if(!response.ok) throw Error();
        const {bytes,extension,...dimensions}=await formatPhoto(channel,await response.blob());
        const image='photo-'+(i+1)+'.'+extension;
        files[image]=bytes;
        pictures.push({image,dimensions});
      }
      const manifest={format:1,channel,validation:{destination:names[channel],publication:'Disabled',checks:['Approval','Variants','Price','Stock','Mapping','Shipping','Photo'],result:'Passed',warnings:pictures.flatMap((p,i)=>p.dimensions.upscaled?['Enlarged photo '+(i+1)]:[])},products:result.products.map((p,i)=>({...p,mapping:mappings[i],...pictures[i]}))};
      const sheet=worksheet(channel,manifest.products);
      if(sheet) files[channel+'-worksheet.json']=strToU8(JSON.stringify(sheet,null,2));
      files['products.json']=strToU8(JSON.stringify(manifest,null,2));
      const zip=new Uint8Array(zipSync(files,{level:0,mtime:new Date(2000,0,1)}));
      const digest=new Uint8Array(await crypto.subtle.digest('SHA-256',zip));
      const id=Array.from(digest.slice(0,10),b=>b.toString(16).padStart(2,'0')).join('');
      const current=await inspect(picks,channel);
      if(!mounted.current || current.errors.length || current.pin!==review.pin) throw Error();
      const link=document.createElement('a');
      link.href=URL.createObjectURL(new Blob([zip],{type:'application/zip'}));
      link.download='merchora-'+channel+'-'+id+'.zip';
      link.click();setTimeout(()=>URL.revokeObjectURL(link.href),60000);
      note(id);
      say('Download requested. Keep your package private.');
    }catch{set(undefined);say('Package unavailable. Check access, selection and approved photos, then review again.');}
    finally{lock(false);}
  }
  return <fieldset disabled={busy}>
    <legend>Private manual export</legend>
    <p>Choose up to five products. Only current, privately approved listings qualify. Downloading creates a local copy outside Merchora.</p>
    <label className="field">Destination<select value={channel} onChange={e=>{choose(e.target.value as Channel);set(undefined);say('');}}>
      {channels.map(c=><option key={c} value={c}>{names[c]}</option>)}</select></label>
    <p>{edges[channel]?edges[channel]+' px square JPEG · white margins, full photo, smaller images enlarged.':'Original dimensions · PNG'}</p>
    {channel!=='store' && <p>{names[channel]} manual worksheet · verify current regional requirements in Seller Center. No upload or publication.</p>}
    <button type="button" disabled={items.length>5} onClick={()=>run()}>Check export readiness</button>
    {review?.errors.map(e=><p key={e}>{e}</p>)}
    {review && !review.errors.length && <>
      <p>Map each item for this download only. Verify codes and packed weight against your destination requirements.</p>
      {review.products.map((p,i)=><article key={i}><h3>{p.title}</h3><p>{p.description}</p>
        <p>Approved photo v{p.photo} · {p.mode}</p>
        {maps[i] && (Object.keys(labels) as (keyof Mapping)[]).map(k=><label className="field" key={k}>{labels[k]}
          <input maxLength={120} value={maps[i][k]} onChange={e=>{update(maps.map((m,j)=>j===i?{...m,[k]:e.target.value}:m));say('');}}/>
        </label>)}
        {p.variants.map(v=><p key={v.sku}>{v.sku} · {v.currency} {v.price} · {v.stock??'No stock commitment'}</p>)}</article>)}
      <button type="button" onClick={()=>run(true)}>Download private ZIP</button>
    </>}
    {log.length>0 && <details><summary>Download requests in this tab</summary>
      <p>Repeated packages share a reference. Publication disabled.</p>
      {log.map(row=><p key={row}>{row}</p>)}</details>}
    <p role="status">{busy?'Checking private listings…':message}</p>
  </fieldset>;
}
