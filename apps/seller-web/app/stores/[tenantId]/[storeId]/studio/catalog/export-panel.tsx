'use client';
import {defaults,labels,mapped,names,worksheet,type Mapping} from '../../../../../../lib/marketplace.ts';
import {useState} from 'react';
import {strToU8,zipSync} from 'fflate';
import {channels,type Channel,type Review,type Picked} from '../../../../../../lib/export.ts';

export type Inspect=(items:Picked[],channel:Channel)=>Promise<Review>;
export default function ExportPanel({items,studio,inspect}:{items:Picked[];studio:string;inspect:Inspect}){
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
      for(const [i,p] of result.products.entries()){
        const response=await fetch(studio+'/preview?id='+picks[i].draftId+'&version='+p.photo,{cache:'no-store',redirect:'error'});
        if(!response.ok) throw Error();
        const bitmap=await createImageBitmap(await response.blob());
        try{
          const canvas=document.createElement('canvas');
          canvas.width=bitmap.width;canvas.height=bitmap.height;
          canvas.getContext('2d')!.drawImage(bitmap,0,0);
          const blob=await new Promise<Blob|null>(resolve=>canvas.toBlob(resolve,'image/webp',0.95));
          if(!blob || blob.type!=='image/webp'||blob.size>12000000) throw Error();
          files['photo-'+(i+1)+'.webp']=new Uint8Array(await blob.arrayBuffer());
        }finally{bitmap.close();}
      }
      const manifest={format:1,channel,validation:'Private checks passed',products:result.products.map((p,i)=>({...p,mapping:mappings[i],image:'photo-'+(i+1)+'.webp'}))};
      const sheet=worksheet(channel,manifest.products);
      if(sheet) files[channel+'-worksheet.json']=strToU8(JSON.stringify(sheet,null,2));
      files['products.json']=strToU8(JSON.stringify(manifest,null,2));
      const current=await inspect(picks,channel);
      if(current.errors.length || current.pin!==review.pin) throw Error();
      const link=document.createElement('a');
      link.href=URL.createObjectURL(new Blob([new Uint8Array(zipSync(files,{level:0}))],{type:'application/zip'}));
      link.download='merchora-'+channel+'.zip';
      link.click();setTimeout(()=>URL.revokeObjectURL(link.href),60000);
      say('Download requested. Keep your package private.');
    }catch{set(undefined);say('Package unavailable. Check access, selection and approved photos, then review again.');}
    finally{lock(false);}
  }
  return <fieldset disabled={busy}>
    <legend>Private manual export</legend>
    <p>Choose up to five products. Only current, privately approved listings qualify. Downloading creates a local copy outside Merchora.</p>
    <label className="field">Destination<select value={channel} onChange={e=>{choose(e.target.value as Channel);set(undefined);say('');}}>
      {channels.map(c=><option key={c} value={c}>{names[c]}</option>)}</select></label>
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
    <p role="status">{busy?'Checking private listings…':message}</p>
  </fieldset>;
}
