'use client';

import { keys, stages, type Statuses, selectionLimit, type DraftReference, defaults, type GalleryFilters } from '../../../../../lib/gallery.ts';
import { useRef, useState } from 'react';

type Item = Statuses & {id:string; name:string; revision:number; confirmed:boolean; hasPreview:boolean;
  ready:boolean; missingBrand:boolean; missingCategory:boolean; missingModel:boolean;
  missingDescription:boolean; missingIdentifier:boolean; unconfirmedCount:number};

function ReadinessBadge({item}:{item:Item}) {
  const missing=[item.missingBrand && 'brand',item.missingCategory && 'category',
    item.missingModel && 'model',item.missingDescription && 'description',item.missingIdentifier && 'SKU or GTIN'].filter(Boolean);
  return <div className="gallery-readiness">
    <span className={item.ready?'ready':'incomplete'}>{item.ready?'Ready':'Incomplete'}</span>
    {missing.length>0 && <small>Missing · {missing.join(', ')}</small>}
    {item.unconfirmedCount>0 && <small>Awaiting confirmation · {item.unconfirmedCount}</small>}
    <dl className="workflow">{keys.map(key=>{
      const {title,options}=stages[key];
      return <div key={key}><dt>{title}</dt><dd>{(options as Record<string,string>)[item[key]]}</dd></div>;
    })}</dl>
  </div>;
}
export type ReviewResult = Item[] | 'denied' | 'stale';
export type GalleryPage = {items:Item[]; total:number; page:number; pageSize:number};

function Picture({item, size}:{item:Item; size:'preview'|'thumbnail'}) {
  const [failed,setFailed] = useState(false);
  if (failed) return <span>Preview unavailable</span>;
  return <img src={`studio/preview?id=${item.id}&size=${size}`} alt={item.name}
    loading={size === 'thumbnail' ? 'lazy' : 'eager'} onError={()=>setFailed(true)}/>;
}

function differs(a:GalleryFilters,b:GalleryFilters) {
  return keys.some(k=>a[k]!==b[k]) || a.search !== b.search || a.order !== b.order || a.confirmed !== b.confirmed || a.hasPreview !== b.hasPreview || a.ready !== b.ready;
}

function choice(value:string) {
  return value === 'all' ? null : value === 'yes';
}

export default function Gallery({first,browse,review,editing,retry}:{
  retry:(item:DraftReference)=>Promise<number>;
  review:(items:DraftReference[])=>Promise<ReviewResult>;
  first:GalleryPage; browse:(page:number,filters:GalleryFilters)=>Promise<GalleryPage|null>; editing:boolean;
}) {
  const [data,setData] = useState(first);
  const [input,setInput] = useState(defaults);
  const [applied,setApplied] = useState(defaults);
  const dirty = differs(input,applied);
  const [busy,setBusy] = useState(false);
  const [failed,setFailed] = useState(false);
  const [selected,setSelected] = useState<Item|null>(null);
  const dialog = useRef<HTMLDialogElement>(null);
  const [chosen,setChosen] = useState<Item[]>([]);
  const [reviewed,setReviewed] = useState<Item[]>([]);
  const [notice,setNotice] = useState('');
  const batch = useRef<HTMLDialogElement>(null);
  const readyCount=reviewed.filter(item=>item.ready).length;
  const ids = new Set(chosen.map(item=>item.id));
  const remaining = data.items.filter(item=>!ids.has(item.id));
  const visible = data.items.length - remaining.length;
  const pages = Math.ceil(data.total/data.pageSize);

  function select(items:Item[]) {
    setNotice('');
    setChosen(items);
  }

  async function retryTransfer(item:Item) {
    if(busy) return;
    setBusy(true);
    setNotice('');
    try {
      const status=await retry({id:item.id,revision:item.revision});
      if([401,403,404].includes(status)) {window.location.replace('/');return;}
      if(status===409) {
        setChosen([]);
        setNotice('Draft changed. Refresh the gallery before retrying.');
        return;
      }
      if(status!==200) throw Error();
      const fresh=await browse(data.page,applied);
      if(!fresh) {window.location.replace('/');return;}
      setData(fresh);
      setNotice('Delivery checked. Gallery refreshed.');
    } catch {setNotice('Delivery unconfirmed. Refresh or retry the same transfer.');}
    finally {setBusy(false);}
  }

  async function openReview() {
    if (busy || !chosen.length) return;
    setBusy(true);
    setNotice('');
    try {
      const result = await review(chosen.map(({id,revision})=>({id,revision})));
      if (result === 'denied') {
        setChosen([]);
        window.location.replace('/');
        return;
      }
      if (result === 'stale') {
        setChosen([]);
        setNotice('A selected draft changed. Search again to refresh the gallery and reselect your drafts.');
        return;
      }
      setReviewed(result);
      batch.current?.showModal();
    } catch { setNotice('Review unavailable. Your selection is preserved. Try again.'); }
    finally { setBusy(false); }
  }

  async function load(page:number,filters:GalleryFilters) {
    if (busy) return;
    setBusy(true);
    setFailed(false);
    try {
      const result = await browse(page,filters);
      if (!result) { window.location.replace('/'); return; }
      setNotice('');
      setData(result);
      setApplied(filters);
      setInput(filters);
    } catch { setFailed(true); }
    finally { setBusy(false); }
  }

  return <section id="gallery" aria-label="Studio Gallery" aria-busy={busy}>
    <p className="eyebrow">PRIVATE · STUDIO GALLERY</p>
    <h2 aria-live="polite">Saved drafts ({data.total})</h2>
    <form onSubmit={event=>{event.preventDefault(); void load(1,{...input,search:input.search.trim()});}}>
      <label>Product name
        <input type="search" placeholder="Search by product name" aria-label="Search drafts" maxLength={120}
          disabled={busy} value={input.search} onChange={event=>setInput({...input,search:event.target.value})}/>
      </label>
      <label>Sort by
        <select disabled={busy} value={input.order} onChange={event=>setInput({...input,order:event.target.value === 'nameDesc' ? 'nameDesc' : 'nameAsc'})}>
          <option value="nameAsc">Name A–Z</option><option value="nameDesc">Name Z–A</option>
        </select>
      </label>
      <label>Name confirmation
        <select disabled={busy} value={input.confirmed === null ? 'all' : input.confirmed ? 'yes' : 'no'}
          onChange={event=>setInput({...input,confirmed:choice(event.target.value)})}>
          <option value="all">All names</option><option value="yes">Confirmed</option><option value="no">Unconfirmed</option>
        </select>
      </label>
      <label>Preview
        <select disabled={busy} value={input.hasPreview === null ? 'all' : input.hasPreview ? 'yes' : 'no'}
          onChange={event=>setInput({...input,hasPreview:choice(event.target.value)})}>
          <option value="all">All drafts</option><option value="yes">With preview</option><option value="no">Without preview</option>
        </select>
      </label>
      <label>Identification status
        <select disabled={busy} value={input.ready===null?'all':input.ready?'yes':'no'}
          onChange={event=>setInput({...input,ready:choice(event.target.value)})}>
          <option value="all">All statuses</option><option value="yes">Ready</option><option value="no">Incomplete</option>
        </select>
      </label>
      {keys.map(k=><label key={k}>{stages[k].title}
        <select disabled={busy} value={input[k]??''} onChange={e=>setInput({...input,[k]:e.target.value||null})}>
          <option value="">All</option>
          {Object.entries(stages[k].options).map(([v,label])=><option key={v} value={v}>{label}</option>)}
        </select>
      </label>)}
      <button disabled={busy}>Search</button>
      {(dirty || differs(applied,defaults)) && <button type="button" className="secondary" disabled={busy} onClick={()=>load(1,defaults)}>Clear</button>}
      {editing && <a className="text-link" href="?">+ New draft</a>}
    </form>
    <p className="help">Ready means the saved name, brand, category, model, description and all supplied fields are confirmed, with at least one SKU or GTIN. Recognition shows the last recorded outcome or saved evidence. Open a draft by name to finish it.</p>
    {dirty && !busy && <p>Choose Search to apply your changes.</p>}
    {failed && <p role="alert">Gallery unavailable. Try again to refresh these results.</p>}
    {!data.items.length && <p>{(keys.some(k=>applied[k]) || applied.search || applied.confirmed !== null || applied.hasPreview !== null || applied.ready !== null) ? 'No matching drafts.' : data.page > 1 ? 'No more drafts.' : 'Save your first draft to see it here.'}</p>}
    <div className="selection">
      <div aria-live="polite">
        <strong>{chosen.length} of {selectionLimit} selected</strong>
        {chosen.length > 0 && <small>{chosen.filter(item=>item.confirmed).length} confirmed · {chosen.filter(item=>item.hasPreview).length} with preview · {chosen.length-visible} off page</small>}
      </div>
      {data.items.length > 0 && <button className="secondary" disabled={busy || chosen.length+remaining.length > selectionLimit}
        onClick={()=>select(remaining.length ? [...chosen,...remaining] : chosen.filter(x=>!data.items.some(item=>item.id===x.id)))}>
        {remaining.length ? 'Select page' : 'Deselect page'}
      </button>}
      {chosen.length > 0 && <>
        <button className="secondary" disabled={busy} onClick={()=>select([])}>Clear selection</button>
        <button disabled={busy} onClick={openReview}>Review selected</button>
      </>}
    </div>
    {notice && <p role="alert">{notice}</p>}
    <ul>{data.items.map(item=><li key={item.id} className={ids.has(item.id) ? 'chosen' : ''}>
      <label className="pick"><input type="checkbox" aria-label={'Select '+item.name} checked={ids.has(item.id)}
        disabled={busy || (!ids.has(item.id) && chosen.length >= selectionLimit)}
        onChange={event=>select(event.target.checked ? [...chosen,item] : chosen.filter(x=>x.id!==item.id))}/> Select</label>
      {item.hasPreview ? <button className="picture" aria-label={'Preview '+item.name}
        onClick={()=>{setSelected(item); dialog.current?.showModal();}}>
        <Picture item={item} size="thumbnail"/>
      </button> : <div className="picture">No preview</div>}
      <a href={'?draft='+item.id}>{item.name}</a>
      <small>{item.confirmed ? 'Name confirmed' : 'Draft'} · v{item.revision}</small>
      <ReadinessBadge item={item}/>
      {!item.ready && <button className="secondary" disabled={busy}
        onClick={()=>window.location.assign('?draft='+item.id+'#product-name')}>Continue review</button>}
      {item.transferStatus==='pending' && <button disabled={busy} onClick={()=>retryTransfer(item)}>Retry transfer</button>}
      {item.transferStatus==='partial' && <button disabled={busy} onClick={()=>document.getElementById('quick-capture')?.scrollIntoView()}>Resume in quick capture</button>}
      {item.transferStatus==='original' && <button disabled={busy} onClick={()=>window.location.assign('?draft='+item.id+'#original')}>Retry identical file</button>}
      {['error','unknown','conflict'].includes(item.recognitionStatus) && <button disabled={busy}
        onClick={()=>window.location.assign('?draft='+item.id+'#recognition')}>Retry recognition</button>}
    </li>)}</ul>
    {(pages > 1 || data.page > 1) && <nav aria-label="Gallery pages">
      <button className="secondary" disabled={busy || dirty || data.page === 1} onClick={()=>load(data.page-1,applied)}>Previous</button>
      <span aria-live="polite">Page {data.page} of {Math.max(data.page,pages)}</span>
      <button disabled={busy || dirty || data.page >= pages} onClick={()=>load(data.page+1,applied)}>Next</button>
    </nav>}
    <dialog ref={batch} className="batch" aria-label="Selected draft review" onClose={()=>setReviewed([])}>
      <h3>Review selected drafts</h3>
      <p>Read only · {reviewed.length} selected · {reviewed.filter(item=>item.confirmed).length} confirmed · {reviewed.filter(item=>item.hasPreview).length} with preview</p>
      <p>{readyCount} ready · {reviewed.length-readyCount} incomplete · {reviewed.filter(item=>item.missingIdentifier).length} missing an identifier</p>
      <ol>{reviewed.map(item=><li key={item.id}>
        <strong>{item.name}</strong>
        <small>v{item.revision} · {item.confirmed ? 'Name confirmed' : 'Unconfirmed'} · {item.hasPreview ? 'With preview' : 'No preview'}</small>
        <ReadinessBadge item={item}/>
      </li>)}</ol>
      <button onClick={()=>batch.current?.close()}>Close review</button>
    </dialog>
    <dialog ref={dialog} aria-label="Capture preview" onClose={()=>setSelected(null)}>
      {selected && <><Picture item={selected} size="preview"/><h3>{selected.name}</h3></>}
      <button onClick={()=>dialog.current?.close()}>Close</button>
    </dialog>
  </section>;
}
