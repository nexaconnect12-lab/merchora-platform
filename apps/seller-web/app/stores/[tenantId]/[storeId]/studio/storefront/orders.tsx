'use client';
import {useState} from 'react';
import type {Line} from '../../../../../../lib/cart.ts';
export type Receipt={splitPayment?:boolean;returnState?:string;id:string;status:string;revision:number;address:string;mode:string;mine:boolean;total:number;currency:string;
  quote:number|null;holdUntil?:string;tracking:string;history:{status:string;at:string}[];
  lines:{title:string;size:string;color:string;input:{draft:string;variant:string;quantity:number;price:string}}[]};
export type Desk={orders:Receipt[];canConfirm:boolean};
export type Send=(input:object,decision?:boolean)=>Promise<number>;

export function Checkout({lines,send,storage,clear}:{lines:Line[];send:Send;storage:string;clear:()=>void}){
  const [busy,lock]=useState(false);
  const [note,say]=useState('');
  return <form onSubmit={async e=>{
    e.preventDefault();
    const data=new FormData(e.currentTarget);
    lock(true);
    try{
      const address=data.get('address');
      const items=lines.map(({product,draft,variant,listing,revision,quantity,price,currency})=>
        ({product,draft,variant,listing,revision,quantity,price,currency}));
      const key=storage+'.pending';
      const body={address,lines:items,confirmed:data.has('confirm')};
      const serialized=JSON.stringify(body);
      const prior=JSON.parse(sessionStorage.getItem(key)??'null');
      const id=prior?.serialized===serialized?prior.id:crypto.randomUUID();
      sessionStorage.setItem(key,JSON.stringify({serialized,id}));
      const status=await send({...body,id});
      if(status===200){
        sessionStorage.removeItem(key);
        clear();
        location.reload();
      }else say(status===409?'Recheck listing prices, quantities and availability. Remove outdated items and add them again.':
        'Check request history before retrying this same cart.');
    }catch{say('Check tab storage and request history before retrying.');}
    finally{lock(false);}
  }}>
    <fieldset disabled={busy}>
      <legend>Test checkout</legend>
      <label className="field">Simulated delivery address<select name="address"><option>Demo home</option><option>Demo office</option></select></label>
      <label><input type="checkbox" required name="confirm"/> I reviewed this test request. No payment or delivery will occur.</label>
      <button>Submit test request</button>
      <p role="status">{note}</p>
    </fieldset>
  </form>;
}

export function Orders({studio,desk,send}:{studio:string;desk:Desk;send:Send}){
  return <section className="form-panel" style={{overflowWrap:'anywhere'}}>
    <h2>Test order history</h2>
    <p>{desk.canConfirm?'Seller and requester':'Requester'} inbox · refresh for updates. Only simulated payments and shipments.</p>
    <button className="secondary" onClick={()=>location.reload()}>Refresh updates</button>
    {!desk.orders.length && <p>No test requests yet.</p>}
    {desk.orders.map(r=><article id={'order-'+r.id} key={r.id}>
      <h3>{r.status} · {r.id.slice(0,8)}</h3>
      <p>{r.mode} · {r.address}</p>
      {r.lines.map((l,i)=><p key={i}>{l.title} {l.size} {l.color} · {l.input.quantity} × {l.input.price}</p>)}
      {r.holdUntil && <p>Stock held until <time dateTime={r.holdUntil}>{r.holdUntil}</time> · refresh to check expiry</p>}
      <p>Subtotal · {r.currency} {r.total}</p>
      {r.quote!==null && <p>Final quote · {r.currency} {r.quote}</p>}
      <p>Payment · {r.status==='Refunded (mock)'?'Refunded (mock)':r.history.some(h=>h.status==='Paid (mock)')?'Paid (mock)':'Unpaid'}</p>
      {['Received','Refunded'].includes(r.returnState??'') && r.lines.map(l=>
        <p key={l.input.variant}><a className="text-link" href={studio+'/products?draft='+l.input.draft+'#return-'+r.id+'-'+l.input.variant}>
          Inspect return · {l.title} {l.size} {l.color} →</a></p>)}
      {r.returnState && <p>Return · {r.returnState}{r.returnState==='Received'?' · Refund the remaining balance from Test payments and settlements. Keep goods aside for inspection.':''}</p>}
      {r.tracking && <p>Test tracking · {r.tracking}</p>}
      <details><summary>Activity ({r.history.length})</summary>
        <ol>{r.history.map((h,i)=><li key={i}>{h.status} · <time dateTime={h.at}>{h.at}</time></li>)}</ol>
      </details>
      {r.splitPayment && r.status==='Accepted' && <p>Waiting for Customer test payment.</p>}
      <Actions r={r} seller={desk.canConfirm} send={send}/>
    </article>)}
  </section>;
}

function Actions({r,seller,send}:{r:Receipt;seller:boolean;send:Send}){
  const [busy,lock]=useState(false);
  const [message,say]=useState('');
  const actions:Record<string,string>={};
  if(seller && r.status==='Requested'){
    if(r.mode==='ready-stock') actions.reserve='Confirm and reserve test stock';
    else actions.quote='Confirm sourcing and quote final price';
  }
  if(seller && ['Requested','Quoted'].includes(r.status)) actions.decline='Decline request';
  if(seller && !r.splitPayment && r.status==='Accepted') actions.pay='Record mock payment';
  if(seller && r.status==='Paid (mock)') actions.pack='Start packing';
  if(seller && !r.splitPayment && ['Paid (mock)','Packing'].includes(r.status)) actions.refund='Simulate refund and release';
  if(seller && r.status==='Packing') actions.ship='Simulate shipment';
  if(seller && r.splitPayment && r.status==='Shipped') actions.transit='Mark in transit';
  if(seller && r.returnState==='Requested'){
    actions['approve-return']='Approve return';
    actions['decline-return']='Decline return';
  }
  if(seller && r.returnState==='Approved')actions['receive-return']='Confirm returned goods received';
  if(seller && ['Shipped','In transit'].includes(r.status)) actions.deliver='Mark delivered';
  if(r.mine && r.status==='Quoted') actions.accept='Accept final quote';
  if(r.mine && ['Requested','Quoted','Accepted'].includes(r.status)) actions.cancel='Cancel request';
  return <>
    {Object.entries(actions).map(([action,label])=><details key={action}>
      <summary>{label}</summary>
      <form onSubmit={async e=>{
        e.preventDefault();
        const data=new FormData(e.currentTarget);
        lock(true);
        try{
          const status=await send({id:r.id,revision:r.revision,action,confirmed:data.has('confirm'),amount:data.get('amount')??'',tracking:data.get('tracking')??''},true);
          if(status===200) location.reload();
          else say('Check current permissions, stock and order history. Reload before retrying.');
        }catch{say('Outcome unknown. Reload to check order history.');}
        finally{lock(false);}
      }}>
        {action==='ship' && <label className="field">Test tracking reference<input name="tracking" required maxLength={32} pattern="TEST-[A-Za-z0-9\\-]+" placeholder="TEST-100"/></label>}
        {action==='quote' && <label className="field">Final total ({r.currency})<input required name="amount" inputMode="decimal" maxLength={18}/></label>}
        <label><input name="confirm" type="checkbox" required/> {action==='quote'?'I verified sourcing availability and this price.':'I confirm this test action.'}</label>
        <button disabled={busy}>Confirm · {label}</button>
      </form>
    </details>)}
    <p role="status">{message}</p>
  </>;
}
