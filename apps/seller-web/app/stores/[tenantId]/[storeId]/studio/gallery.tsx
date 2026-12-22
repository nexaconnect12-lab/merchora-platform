'use client';

import { selectionLimit, type DraftReference, defaults, type GalleryFilters } from '../../../../../lib/gallery.ts';
import { useRef, useState } from 'react';

type Item = {id:string; name:string; revision:number; confirmed:boolean; hasPreview:boolean};
export type ReviewResult = Item[] | 'denied' | 'stale';
export type GalleryPage = {items:Item[]; total:number; page:number; pageSize:number};

function Picture({item, size}:{item:Item; size:'preview'|'thumbnail'}) {
  const [failed,setFailed] = useState(false);
  if (failed) return <span>Preview unavailable</span>;
  return <img src={`studio/preview?id=${item.id}&size=${size}`} alt={item.name}
    loading={size === 'thumbnail' ? 'lazy' : 'eager'} onError={()=>setFailed(true)}/>;
}

function differs(a:GalleryFilters,b:GalleryFilters) {
  return a.search !== b.search || a.order !== b.order || a.confirmed !== b.confirmed || a.hasPreview !== b.hasPreview;
}

function choice(value:string) {
  return value === 'all' ? null : value === 'yes';
}

export default function Gallery({first,browse,review,editing}:{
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
  const ids = new Set(chosen.map(item=>item.id));
  const remaining = data.items.filter(item=>!ids.has(item.id));
  const visible = data.items.length - remaining.length;
  const pages = Math.ceil(data.total/data.pageSize);

  function select(items:Item[]) {
    setNotice('');
    setChosen(items);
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
      <button disabled={busy}>Search</button>
      {(dirty || differs(applied,defaults)) && <button type="button" className="secondary" disabled={busy} onClick={()=>load(1,defaults)}>Clear</button>}
      {editing && <a className="text-link" href="?">+ New draft</a>}
    </form>
    {dirty && !busy && <p>Choose Search to apply your changes.</p>}
    {failed && <p role="alert">Gallery unavailable. Try again to refresh these results.</p>}
    {!data.items.length && <p>{(applied.search || applied.confirmed !== null || applied.hasPreview !== null) ? 'No matching drafts.' : data.page > 1 ? 'No more drafts.' : 'Save your first draft to see it here.'}</p>}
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
    </li>)}</ul>
    {(pages > 1 || data.page > 1) && <nav aria-label="Gallery pages">
      <button className="secondary" disabled={busy || dirty || data.page === 1} onClick={()=>load(data.page-1,applied)}>Previous</button>
      <span aria-live="polite">Page {data.page} of {Math.max(data.page,pages)}</span>
      <button disabled={busy || dirty || data.page >= pages} onClick={()=>load(data.page+1,applied)}>Next</button>
    </nav>}
    <dialog ref={batch} className="batch" aria-label="Selected draft review" onClose={()=>setReviewed([])}>
      <h3>Review selected drafts</h3>
      <p>Read only · {reviewed.length} selected · {reviewed.filter(item=>item.confirmed).length} confirmed · {reviewed.filter(item=>item.hasPreview).length} with preview</p>
      <ol>{reviewed.map(item=><li key={item.id}>
        <strong>{item.name}</strong>
        <small>v{item.revision} · {item.confirmed ? 'Name confirmed' : 'Unconfirmed'} · {item.hasPreview ? 'With preview' : 'No preview'}</small>
      </li>)}</ol>
      <button onClick={()=>batch.current?.close()}>Close review</button>
    </dialog>
    <dialog ref={dialog} aria-label="Capture preview" onClose={()=>setSelected(null)}>
      {selected && <><Picture item={selected} size="preview"/><h3>{selected.name}</h3></>}
      <button onClick={()=>dialog.current?.close()}>Close</button>
    </dialog>
  </section>;
}
