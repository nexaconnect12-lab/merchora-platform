'use client';

import {useEffect,useState} from 'react';
import {limit,mock,recognitionSession,type Report} from '../../../../../lib/recognition.ts';
import {labels,type Target} from '../../../../../lib/label-text.ts';
import type {Review,Key} from '../../../../../lib/identification.ts';

export default function Recognition({capture,current,review,allowed,add,sources,onOutcome}:{
  onOutcome:(value:string|undefined)=>void;
  sources:Record<string,string>;
  capture:string|null; current:(key:Key)=>string; review:Review; allowed:(key:Key)=>boolean;
  add:(key:Key,value:string,source:string)=>void;
}) {
  const [run]=useState(()=>recognitionSession(mock));
  const [enabled,setEnabled]=useState(false);
  const [last,setLast]=useState<{key:string;report:Report}>();
  const keys=['gtin','name','brand','model'] as const;
  // Never use a mock suggestion to corroborate its own reference.
  const unresolved=keys.some(k=>review[k]?.choice===undefined &&
    review[k]?.options.some(option=>!sources[k+'|'+option]));
  const value=(k:Key)=>{
    const choice=review[k]?.choice;
    return choice && !sources[k+'|'+choice]?choice:current(k);
  };
  const input={name:value('name'),brand:value('brand'),model:value('model'),gtin:value('gtin'),capture};
  const key=JSON.stringify(keys.map(value));
  const result=!unresolved && last?.key===key ? last.report : undefined;
  const outcome=enabled?result?.state:undefined;
  useEffect(()=>{onOutcome(outcome);},[outcome,onOutcome]);
  return <section aria-label="Local recognition">
    <h4>Local recognition</h4>
    <label>Provider
      <select value={enabled?'mock':'off'} onChange={e=>{setEnabled(e.target.value==='mock');setLast(undefined);}}>
        <option value="off">Off</option>
        <option value="mock">Local mock catalog</option>
      </select>
    </label>
    {enabled && <>
      <p>Demo entries only. Uses selected codes, label choices, editor text and the draft preview when present.
        No lookup leaves this device. Confidence measures agreement within the demo catalog.</p>
      {unresolved && <p>Choose the code and label values below before matching.</p>}
      <button type="button" className="secondary" disabled={unresolved}
        onClick={()=>setLast({key,report:run(input)})}>{result?.retryable?'Retry match':'Check local references'}</button>
      {result && <div role="status">
        {result.state==='matched' ? <>
          <h4>Mock reference · {result.reference.id}</h4>
          <p>{result.confidence} confidence · Matched on {result.evidence.join(', ')}</p>
          <p>Demo GTIN · {result.reference.gtin}. Verify each suggestion against the actual label.</p>
          {(Object.entries(result.reference.fields) as [Target,string][]).map(([field,text])=>
            <p key={field}>{labels[field]} · {text} · {!allowed(field)?'Locked':current(field)===text?'Already in editor':
              review[field]?.options.includes(text)?'In review':
              <button type="button" className="secondary" onClick={()=>add(field,text,'Mock '+result.reference.id)}>
                Review {labels[field]}</button>}</p>)}
        </> : result.state==='error' ?
          <p>Match unavailable · {result.reason}. {result.retryable?'Retry or continue manually.':'Continue manually.'}</p> :
          <p>{result.state==='conflict'?'Conflicting evidence.':'No reliable match.'} Try another photo or a clearer label. No reference suggestions added.</p>}
        <small>{result.model} · {result.duration} ms · {result.cached?'Cached':'Local'} · {result.uses}/{limit} calls · $0</small>
      </div>}
    </>}
  </section>;
}
