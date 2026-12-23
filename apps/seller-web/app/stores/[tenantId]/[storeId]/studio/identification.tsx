'use client';

import {useEffect,useRef,useState} from 'react';
import {collect,withoutReference,resolveReview,type Key,type Review} from '../../../../../lib/identification.ts';
import {targets,labels} from '../../../../../lib/label-text.ts';
import Recognition from './recognition';
import Scanner from './scanner';
import LabelReader from './label-reader';

export default function Identification({saved,current,allowed,apply,capture}:{
  capture:string|null;
  saved:(key:Key)=>string; current:(key:Key)=>string; allowed:(key:Key)=>boolean;
  apply:(changes:Partial<Record<Key,string>>,sources:Record<string,string>,outcome?:string)=>void;
}) {
  const dialog=useRef<HTMLDialogElement>(null);
  const [review,setReview]=useState<Review|null>(null);
  const [sources,setSources]=useState<Record<string,string>>({});
  const [outcome,setOutcome]=useState<string>();
  const [notice,setNotice]=useState('');
  const {pending,edits}=resolveReview(review ?? {},allowed);
  const count=Object.keys(edits).length;

  useEffect(()=>{
    const element=dialog.current!;
    function leave() { element.close(); setReview(null); }
    window.addEventListener('pagehide',leave);
    return ()=>window.removeEventListener('pagehide',leave);
  },[]);

  function add(key:Key,value:string,source?:string) {
    if (!allowed(key)) return;
    const id=key+'|'+value;
    if (!review) return;
    // A repeated scan must also preserve suggestions from the current lookup.
    if (key==='gtin' && collect(review,key,value,current(key))===review) {
      setNotice('This GTIN already matches the editor or a scan in review.');
      return;
    }
    const reset=!source && ['gtin','name','brand','model'].includes(key);
    if (reset) setSources({});
    if(source) setSources(old=>({...old,[id]:source}));
    setNotice('Matching values are skipped. Choose how to handle each difference below.');
    setReview(previous=>previous && collect(reset?withoutReference(previous,sources):previous,key,value,current(key)));
  }

  return <>
    <button type="button" id="recognition" onClick={()=>{
      setOutcome(undefined);
      setReview({});setSources({});setNotice('');dialog.current?.showModal();
    }}>Review product identification</button>
    <dialog className="barcode-scan identification" aria-label="Product identification review"
      ref={dialog} onClose={event=>{
        // React propagates close events from the nested camera and label dialogs.
        if (event.target===event.currentTarget && !event.currentTarget.open) setReview(null);
      }}>
      {review && <>
        <h3>Product identification review</h3>
        <p>Scan a barcode or read a label. Repeat to compare multiple readings. Confirmed details are locked.</p>
        <Scanner review current={current('gtin')} locked={!allowed('gtin')} onUse={value=>add('gtin',value)}/>
        <LabelReader review current={current} allowed={allowed} stage={add}/>
        <Recognition onOutcome={setOutcome} sources={sources} capture={capture} current={current} review={review} allowed={allowed} add={add}/>
        <p role="status">{notice}</p>
        {(['gtin',...targets] as const).map(key=>{
          const row=review[key];
          const before=saved(key), now=current(key);
          const title=key==='gtin'?'GTIN':labels[key];
          const source=key==='gtin'?'Barcode':'Label';
          if (!before && !now && !row) return null;
          function choose(choice:string|null) {
            if (!row) return;
            const next={...review,[key]:{...row,choice}};
            if (['gtin','name','brand','model'].includes(key) &&
                (row.choice && !sources[key+'|'+row.choice] || choice && !sources[key+'|'+choice])) {
              setReview(withoutReference(next,sources));
              setSources({});
            } else setReview(next);
          }
          return <section key={key} aria-label={title}>
            <h4>{title}</h4>
            {before!==now && <p>Saved · {before||'Empty'}</p>}
            <p>Editor · {now||'Empty'}</p>
            {!allowed(key)?<small>Confirmed or pending confirmation · Locked</small>:row && <>
              <small>{now || row.options.length>1?'Conflicting values':'New suggestion'} · {row.choice===undefined?'Choose one':'Reviewed'}</small>
              <label><input type="radio" name={'pick-'+key} checked={row.choice===null}
                onChange={()=>choose(null)}/>Keep editor value</label>
              {row.options.map(value=><label key={value}>
                <input type="radio" name={'pick-'+key} checked={row.choice===value}
                  onChange={()=>choose(value)}/>{sources[key+'|'+value] ?? source} · {value}
              </label>)}
            </>}
          </section>;
        })}
        <p>{pending?pending+' choices remaining. ':''}Apply to the editor only. Confirm separately and save to check for duplicates.</p>
        {outcome && <p>Applying the review stages the local result ({outcome}) for your next explicit save.</p>}
        <button type="button" disabled={!!pending || (!count && !outcome)} onClick={()=>{
          if (!pending && (count || outcome)) {apply(edits,sources,outcome);dialog.current?.close();}
        }}>{!count && outcome?'Stage recognition status':'Apply identification ('+count+')'}</button>
        <button type="button" className="secondary" onClick={()=>dialog.current?.close()}>Cancel review</button>
      </>}
    </dialog>
  </>;
}
