import {extras,factChanges,fields,validGtin,validSku,type Changes,type DuplicateIdentifier,type Facts} from './draft-facts.ts';

type Saved={facts:Facts; name:string; confirmed:boolean; revision:number};
export type Snapshot={
  initial:Saved|null; name:string; confirm:boolean; edits:Changes;
};
export type Conflicts=Partial<Record<DuplicateIdentifier,string>>;

export function identifierKey({initial,edits}:Pick<Snapshot,'initial'|'edits'>,key:DuplicateIdentifier):string {
  if (key==='sku') return JSON.stringify((['sellerSku','manufacturerSku'] as const).map(k=>
    identifierKey({initial,edits},k)));
  const value=(edits[key]?.value ?? initial?.facts[key]?.value ?? '').trim();
  return key==='gtin' ? value.padStart(14,'0') : value.toUpperCase();
}

export function readiness(snapshot:Snapshot,conflicts:Conflicts={},saveWarning='') {
  const {initial,name,confirm,edits}=snapshot;
  const rows=(['name',...fields] as const).map(key=>{
    const id=key==='sellerSku'||key==='manufacturerSku'||key==='gtin';
    const saved=key==='name'?initial?.name:initial?.facts[key]?.value;
    const confirmed=key==='name'?initial?.confirmed:initial?.facts[key]?.source==='UserConfirmed';
    const edit=key==='name'?{value:name,confirm}:edits[key];
    const raw=edit?.value ?? saved ?? '';
    const value=raw.trim();
    const changed=value!==(saved ?? '');
    const pending=!!value && !!edit?.confirm && (changed || !confirmed);
    const verified=!!value && !!confirmed && !changed;
    let warning='';
    if (value) {
      if (key==='gtin' && !validGtin(value)) warning='Check GTIN length, digits and check digit';
      else if (id && key!=='gtin' && !validSku(value)) warning='Check SKU format and 64-character limit';
      else if (id && conflicts[key]===identifierKey(snapshot,key)) warning='Duplicate in this store at last check';
      else if (raw.length>(key==='description'?2000:120) ||
        /[\x00-\x1f\x7f-\x9f]/.test(key==='description'?raw.replace(/[\r\n]/g,''):raw))
        warning='Check length and control characters';
    }
    return {key,id,value,warning,verified,pending,changed};
  });
  const identifiers=rows.filter(r=>r.id && r.value);
  const missing=rows.filter(r=>!r.id && !r.value).length;
  const warnings=rows.filter(r=>r.warning).length;
  const skuConflict=conflicts.sku===identifierKey(snapshot,'sku');
  const validCount=identifiers.filter(r=>!r.warning && (!skuConflict || r.key==='gtin')).length;
  const unsaved=rows.some(r=>r.changed || r.pending) || factChanges(initial?.facts??{},edits).some(e=>extras.some(k=>k===e.field));
  const unchecked=extras.filter(k=>initial?.facts[k]?.source==='UserEntered').length;
  const unresolved=identifiers.filter(r=>r.warning || !r.verified || (skuConflict && r.key!=='gtin')).length;
  const complete=!missing && validCount>0 && !warnings && !skuConflict;
  const ready=!unchecked && complete && !saveWarning && !unsaved && rows.every(r=>!r.value || r.verified);
  return {rows,unchecked,missing,warnings,skuConflict,validCount,unresolved,complete,ready,unsaved};
}
