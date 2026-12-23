'use client';

import {useEffect,useState} from 'react';
import {readiness,type Conflicts,type Snapshot} from '../../../../../lib/readiness.ts';
import {labels} from '../../../../../lib/label-text.ts';

export default function Readiness(props:Snapshot & {conflicts:Conflicts; saveWarning:string}) {
  const {initial,edits,name,confirm,conflicts,saveWarning}=props;
  const report=readiness(props,conflicts,saveWarning);
  const [open,setOpen]=useState(false);
  const [reviewed,setReviewed]=useState(false);
  useEffect(()=>setReviewed(false),[initial,edits,name,confirm,conflicts,saveWarning]);
  const status=saveWarning?'Check saved version':report.ready?'Identification ready':report.complete?'Check confirmations and save':'Needs attention';
  return <section className="readiness" aria-label="Identification readiness">
    <h3>Identification readiness</h3>
    <p aria-live="polite">{status} · {5-report.missing}/5 facts · {report.validCount} valid {report.validCount===1?'identifier':'identifiers'}</p>
    {!!report.warnings && <p>Validation warnings · {report.warnings}</p>}
    <button type="button" className="secondary" aria-expanded={open} onClick={()=>setOpen(!open)}>
      {open?'Hide readiness summary':'Review readiness'}
    </button>
    {reviewed && <small>Summary reviewed in this session</small>}
    {open && <>
      <p>{initial?'Based on revision '+initial.revision:'New draft'}{report.unsaved?' · Unsaved changes':''}</p>
      <p>For identification readiness, save and confirm all five facts and at least one identifier. Check every identifier you supply. Incomplete drafts can still be saved with a name and valid entries.</p>
      {!!report.unchecked && <p>Saved specifications awaiting confirmation · {report.unchecked}</p>}
      {!report.validCount && <p>Add a valid SKU or GTIN.</p>}
      {!!report.unresolved && <p>Unresolved identifiers · {report.unresolved}</p>}
      {report.skuConflict && <p>SKU conflict in this store. Check both codes.</p>}
      {saveWarning && <p>{saveWarning}</p>}
      <ul>{report.rows.map(row=>{
        const title=row.key==='gtin'?'GTIN':labels[row.key];
        const state=row.warning || (!row.value ? row.id?'Not supplied':'Missing' :
          row.verified?'Confirmed':row.pending?'Confirmation pending save':'Needs confirmation');
        return <li key={row.key}>
          <a href={row.key==='name'?'#product-name':'#fact-'+row.key}>{title}</a>
          <span>{row.value||'—'}</span>
          <small>{state}{row.changed?' · Edited':''}</small>
        </li>;
      })}</ul>
      <p>Saving checks store duplicates. Reviewing this summary only records your review here until you edit or leave. It does not confirm fields, save or publish.</p>
      <button type="button" disabled={reviewed} onClick={()=>setReviewed(true)}>Mark summary reviewed</button>
    </>}
  </section>;
}
