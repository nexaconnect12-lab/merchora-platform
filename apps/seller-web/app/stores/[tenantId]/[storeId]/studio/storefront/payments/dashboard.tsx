'use client';
import {useState} from 'react';
import {terms,thb,refundCents,allowed,type Line,type Report,type Command} from '../../../../../../../lib/split-payments.ts';

type Send=(command:Command)=>Promise<number>;
export default function Dashboard({report,send}:{report:Report;send:Send}){
  return <>
    <section className="form-panel">
      <h2>{report.matched?'Ledger balanced':'Reconciliation required'}</h2>
      <dl style={{display:'grid',gridTemplateColumns:'repeat(auto-fit,minmax(145px,1fr))',gap:16}}>
      {(['captured','refunded','pending','fee','net'] as const).map((key,i)=>
        <div key={key}><dt>{['Captured','Refunded','Awaiting settlement','Fees','Net settled'][i]}</dt>
        <dd style={{margin:0,fontWeight:650}}>{thb(report[key])}</dd></div>)}</dl>
      <button className="secondary" onClick={()=>location.reload()}>Refresh statement</button>
    </section>
    {!report.lines.length&&<p>No test payments yet.</p>}
    {report.lines.map(row=><article key={row.id} className="form-panel" style={{overflowWrap:'anywhere'}}>
      <h2>{row.status} · {row.id.slice(0,8)}</h2>
      <p>Captured {thb(row.captured)} · Refunded {thb(row.refunded)} · Pending {thb(row.pending)}</p>
      {row.returnState&&<p>Return · {row.returnState}</p>}
      {row.settled&&<p>Settled {thb(row.net)} after {thb(row.fee)} fee</p>}
      <details><summary>Operation history ({row.entries.length})</summary>
        <p>Order {row.id} · Revision {row.revision}</p>
        <ol>{row.entries.map(e=><li key={e.operation}>{e.action} · {thb(e.cents)} · <time>{e.at}</time><br/>{e.operation}</li>)}</ol>
      </details>
      {report.matched&&<Adjustment row={row} send={send}/>}
    </article>)}
  </>;
}

function Adjustment({row,send}:{row:Line;send:Send}){
  const [value,setValue]=useState('');
  const [review,setReview]=useState<Command>();
  const [busy,lock]=useState(false);
  const [message,note]=useState('');
  const quote=terms(row);
  if(!quote)return null;
  function prepare(action:Command['action'],cents:number){
    const input={operation:crypto.randomUUID(),child:row.id,revision:row.revision,action,cents,confirmed:true} as const;
    if(!allowed(row,input)){note('Enter a positive amount up to the outstanding balance, with at most two decimals.');return;}
    note('');setReview(input);
  }
  async function confirm(input:Command){
    lock(true);
    const status=await send(input).catch(()=>503);
    if(status===200){location.reload();return;}
    note(status===409?'Order changed. Refresh the statement before another adjustment.':
      'Result unavailable. Refresh the statement and check operation '+input.operation+' before retrying.');
  }
  return <>
    {review?<fieldset disabled={busy}>
      <legend>Review {review.action}</legend>
      <p>{thb(review.cents)} · {review.action==='settle'?'Settlement closes refunds.':
        row.returnState==='Received'?'Refund the remaining balance. Returned stock stays aside for inspection.':
        review.cents===quote.balance&&!quote.deliver?'Full refund releases held stock.':'Stock counts will stay unchanged.'}</p>
      <button onClick={()=>confirm(review)}>Confirm test {review.action==='settle'?'settlement':'refund'}</button>
      <button className="secondary" onClick={()=>setReview(undefined)}>Go back</button>
    </fieldset>:row.returnState==='Received'?
      <button onClick={()=>prepare('refund',quote.balance)}>Review return refund · {thb(quote.balance)}</button>:<>
      <label className="field">Refund amount (THB)<input inputMode="decimal" value={value} placeholder="0.00" onChange={e=>setValue(e.target.value)}/></label>
      <button onClick={()=>prepare('refund',refundCents(value))}>Review refund</button>
      {quote.deliver&&<><p>2% fee {thb(quote.fee)} · Net {thb(quote.net)}</p>
        <button onClick={()=>prepare('settle',quote.net)}>Review settlement</button></>}
    </>}
    <p role="status">{message}</p>
  </>;
}
