'use client';

import { useRef, useState } from 'react';

type Item = {id:string; name:string; revision:number; confirmed:boolean; hasPreview:boolean};
export type GalleryPage = {items:Item[]; total:number; page:number; pageSize:number};

function Picture({item, size}:{item:Item; size:'preview'|'thumbnail'}) {
  const [failed,setFailed] = useState(false);
  if (failed) return <span>Preview unavailable</span>;
  return <img src={`studio/preview?id=${item.id}&size=${size}`} alt={item.name}
    loading={size === 'thumbnail' ? 'lazy' : 'eager'} onError={()=>setFailed(true)}/>;
}

export default function Gallery({first,browse,editing}:{
  first:GalleryPage; browse:(page:number,search:string)=>Promise<GalleryPage|null>; editing:boolean;
}) {
  const [data,setData] = useState(first);
  const [input,setInput] = useState('');
  const [term,setTerm] = useState('');
  const [busy,setBusy] = useState(false);
  const [failed,setFailed] = useState(false);
  const [selected,setSelected] = useState<Item|null>(null);
  const dialog = useRef<HTMLDialogElement>(null);
  const pages = Math.ceil(data.total/data.pageSize);

  async function load(page:number,search:string) {
    if (busy) return;
    setBusy(true);
    setFailed(false);
    try {
      const result = await browse(page,search);
      if (!result) { window.location.replace('/'); return; }
      setData(result);
      setTerm(search);
      setInput(search);
    } catch { setFailed(true); }
    finally { setBusy(false); }
  }

  return <section id="gallery" aria-label="Studio Gallery" aria-busy={busy}>
    <p className="eyebrow">PRIVATE · STUDIO GALLERY</p>
    <h2 aria-live="polite">Saved drafts ({data.total})</h2>
    <form onSubmit={event=>{event.preventDefault(); void load(1,input.trim());}}>
      <input type="search" placeholder="Search by product name" aria-label="Search drafts" maxLength={120}
        disabled={busy} value={input} onChange={event=>setInput(event.target.value)}/>
      <button disabled={busy}>Search</button>
      {(input || term) && <button type="button" className="secondary" disabled={busy} onClick={()=>load(1,'')}>Clear</button>}
      {editing && <a className="text-link" href="?">+ New draft</a>}
    </form>
    {failed && <p role="alert">Gallery unavailable. Try again to refresh these results.</p>}
    {!data.items.length && <p>{term ? 'No matching drafts.' : data.page > 1 ? 'No more drafts.' : 'Save your first draft to see it here.'}</p>}
    <ul>{data.items.map(item=><li key={item.id}>
      {item.hasPreview ? <button className="picture" aria-label={'Preview '+item.name}
        onClick={()=>{setSelected(item); dialog.current?.showModal();}}>
        <Picture item={item} size="thumbnail"/>
      </button> : <div className="picture">No preview</div>}
      <a href={'?draft='+item.id}>{item.name}</a>
      <small>{item.confirmed ? 'Name confirmed' : 'Draft'} · v{item.revision}</small>
    </li>)}</ul>
    {(pages > 1 || data.page > 1) && <nav aria-label="Gallery pages">
      <button className="secondary" disabled={busy || data.page === 1} onClick={()=>load(data.page-1,term)}>Previous</button>
      <span aria-live="polite">Page {data.page} of {Math.max(data.page,pages)}</span>
      <button disabled={busy || data.page >= pages} onClick={()=>load(data.page+1,term)}>Next</button>
    </nav>}
    <dialog ref={dialog} aria-label="Capture preview" onClose={()=>setSelected(null)}>
      {selected && <><Picture item={selected} size="preview"/><h3>{selected.name}</h3></>}
      <button onClick={()=>dialog.current?.close()}>Close</button>
    </dialog>
  </section>;
}
