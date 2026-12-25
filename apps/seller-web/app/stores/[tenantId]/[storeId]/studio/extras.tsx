'use client';

import {extra,extras,claim,choices,measures,applies,type Facts,type Changes} from '../../../../../lib/draft-facts.ts';

export type HistoryItem={revision:number; field:string; previous:string|null; value:string|null;
  confirmed:boolean; origin:string; evidence:string|null; recordedAt:string};

export default function Extras({facts,edits,setEdits,history}:{
  facts:Facts; edits:Changes; setEdits:(edits:Changes)=>void; history?:HistoryItem[];
}) {
  const category=(edits.category?.value??facts.category?.value??'').trim().toLowerCase();
  return <>
    <h2>Specifications</h2>
    <p>Leave unknown values blank. Kitchen and Drinkware support capacity, Bags supports strap drop and Apparel supports sleeve length.</p>
    <div className="draft-facts">
    {extras.map(field=>{
      const saved=facts[field];
      const original={value:saved?.value??'',confirm:false,replaceConfirmed:false,evidence:''};
      const edit=edits[field]??original;
      const protectedValue=saved?.source==='UserConfirmed';
      const locked=protectedValue && !edit.replaceConfirmed;
      const units=measures[field], options=choices[field], categories=applies[field];
      if(categories && !categories.includes(category) && !saved && !edit.value) return null;
      const title=extra[field];
      const update=(value:string)=>setEdits({...edits,[field]:{...edit,value,confirm:false,evidence:''}});
      const id='fact-'+field;
      return <div className="field" key={field}>
        <label htmlFor={id}>{title}</label>
        {options?<select id={id} value={edit.value} disabled={locked} onChange={e=>update(e.target.value)}>
          <option value="">Unknown</option>{options.map(v=><option key={v}>{v}</option>)}
        </select>:<input id={id} maxLength={120} readOnly={locked} value={edit.value}
          placeholder={units?'12 '+units[0]:field==='tags'?'Separate with commas':'Unknown'} onChange={e=>update(e.target.value)}/>}
        {units && <small>Number with up to three decimal places · {units.join(' / ')}</small>}
        {claim(field) && edit.value.trim() && !locked && <label>Source for {title}
          <input maxLength={240} placeholder="For example, sewn label, back panel" value={edit.evidence??''}
            onChange={e=>setEdits({...edits,[field]:{...edit,evidence:e.target.value,confirm:false}})}/>
        </label>}
        {protectedValue && <label className="fact-choice"><input type="checkbox" checked={edit.replaceConfirmed}
          onChange={e=>setEdits({...edits,[field]:{...original,replaceConfirmed:e.target.checked}})}/>
          Allow replacing or clearing confirmed {title}</label>}
        {!locked && <label className="fact-choice"><input type="checkbox" checked={edit.confirm} disabled={!edit.value.trim()}
          onChange={e=>setEdits({...edits,[field]:{...edit,confirm:e.target.checked}})}/>Confirm {title} on save</label>}
      </div>;
    })}
    </div>
    {!!history?.length && <details className="evidence">
      <summary>Evidence history · {history.length} recent changes</summary>
      <p>Latest 100 changes. Sources describe how a value was entered. Seller confirmation is recorded separately.</p>
      <ol>{history.map(item=><li key={item.revision+item.field}>
        <b>Revision {item.revision} · {item.field}</b> · {item.origin} · {item.confirmed?'Seller confirmed':item.value?'Unconfirmed':'Cleared'}
        <p>{item.previous??'Unknown'} → {item.value??'Unknown'}</p>
        {item.evidence && <p>Source · {item.evidence}</p>}
        <small>{item.recordedAt}</small>
      </li>)}</ol>
    </details>}
  </>;
}
